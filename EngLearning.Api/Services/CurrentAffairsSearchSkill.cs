using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using EngLearning.Api.Models;
using Microsoft.Extensions.Options;

namespace EngLearning.Api.Services;

public sealed class CurrentAffairsSearchSkill
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false
    };

    private static readonly Uri[] NewsFeeds =
    [
        new("https://news.google.com/rss/headlines/section/topic/WORLD?hl=en-US&gl=US&ceid=US:en"),
        new("https://feeds.bbci.co.uk/news/world/rss.xml"),
        new("https://www.aljazeera.com/xml/rss/all.xml"),
        new("https://www.theguardian.com/world/rss"),
        new("https://www.france24.com/en/rss"),
        new("https://rss.dw.com/rdf/rss-en-all")
    ];

    private readonly HttpClient _httpClient;
    private readonly CurrentAffairsSearchOpenAiOptions _searchOptions;
    private readonly OpenAiOfficialPresetOptions _officialOptions;
    private readonly OpenAiOptions _systemOptions;
    private readonly ILogger<CurrentAffairsSearchSkill> _logger;

    public CurrentAffairsSearchSkill(
        HttpClient httpClient,
        IOptions<CurrentAffairsSearchOpenAiOptions> searchOptions,
        IOptions<OpenAiOfficialPresetOptions> officialOptions,
        IOptions<OpenAiOptions> systemOptions,
        ILogger<CurrentAffairsSearchSkill> logger)
    {
        _httpClient = httpClient;
        _searchOptions = searchOptions.Value;
        _officialOptions = officialOptions.Value;
        _systemOptions = systemOptions.Value;
        _logger = logger;
    }

    public async Task<CurrentAffairsSearchResult> SearchAndGenerateAsync(
        DateOnly day,
        int difficultyLevel,
        int questionCount,
        CancellationToken cancellationToken)
    {
        var headlines = await FetchTodayHeadlinesAsync(cancellationToken);
        var selectedHeadlines = headlines.Take(12).ToArray();
        var generated = await GenerateReadingsAsync(day, selectedHeadlines, difficultyLevel, questionCount, cancellationToken);
        return new CurrentAffairsSearchResult(selectedHeadlines, generated);
    }

    private async Task<IReadOnlyList<string>> FetchTodayHeadlinesAsync(CancellationToken cancellationToken)
    {
        var feedHeadlines = new List<IReadOnlyList<string>>();
        foreach (var feed in NewsFeeds)
        {
            try
            {
                using var response = await _httpClient.GetAsync(feed, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Current-affairs feed {Feed} returned {StatusCode}.", feed, response.StatusCode);
                    continue;
                }

                var xml = await response.Content.ReadAsStringAsync(cancellationToken);
                var document = XDocument.Parse(xml);
                var titles = document.Descendants("item")
                    .Select(static item => item.Element("title")?.Value)
                    .Where(static title => !string.IsNullOrWhiteSpace(title))
                    .Select(static title => WebUtility.HtmlDecode(title!.Trim()))
                    .Where(static title => !string.IsNullOrWhiteSpace(title))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(8)
                    .ToArray();
                if (titles.Length > 0)
                {
                    feedHeadlines.Add(titles);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "Failed to fetch current-affairs feed {Feed}.", feed);
            }
        }

        return SelectRoundRobinHeadlines(feedHeadlines, 18);
    }

    private async Task<IReadOnlyList<GeneratedAiPractice>> GenerateReadingsAsync(
        DateOnly day,
        IReadOnlyList<string> headlines,
        int difficultyLevel,
        int questionCount,
        CancellationToken cancellationToken)
    {
        var options = ResolveOptions();
        if (options.MaxTokens < 14000)
        {
            options = options.Clone();
            options.MaxTokens = 14000;
        }
        var normalizedDifficulty = StudyGenerationOptions.NormalizeDifficultyLevel(difficultyLevel);
        var normalizedQuestionCount = StudyGenerationOptions.NormalizePracticeQuestionCount(questionCount);
        var selectedHeadlines = headlines.Count == 0 ? ["A broad global public-affairs issue"] : headlines.Take(4).ToArray();
        var practices = new List<GeneratedAiPractice>();
        foreach (var batch in selectedHeadlines.Chunk(2))
        {
            var prompt = BuildCurrentAffairsReadingPrompt(day, batch, normalizedDifficulty, normalizedQuestionCount, batch.Length);
            var (openAiResponseId, outputText) = await RequestTextAsync(
                options,
                "You are a current-affairs search and English reading-practice generator. Use the supplied headline evidence carefully. Return JSON only.",
                prompt,
                cancellationToken);

            practices.AddRange(ParsePracticeJson(outputText)
                .Take(batch.Length)
                .Select(practice => practice with
                {
                    PracticeType = StudyGenerationOptions.Reading,
                    OpenAiResponseId = openAiResponseId,
                    RawText = outputText
                }));
        }

        return practices
            .Take(4)
            .ToArray();

    }

    private static string BuildCurrentAffairsReadingPrompt(
        DateOnly day,
        IReadOnlyList<string> headlines,
        int difficultyLevel,
        int questionCount,
        int articleCount)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Create multiple independent English reading-comprehension practices from today's current-affairs headline feed.");
        builder.AppendLine($"Date: {day:yyyy-MM-dd}");
        builder.AppendLine("Practice type: reading");
        builder.AppendLine("Topic: individual global news hotspots and public affairs from around the world");
        builder.AppendLine("Genre: international current affairs news analysis");
        builder.AppendLine($"Difficulty: {StudyGenerationOptions.GetDifficultyLabel(difficultyLevel)}");
        builder.AppendLine($"Difficulty description: {StudyGenerationOptions.GetDifficultyDescription(difficultyLevel)}");
        builder.AppendLine($"Question count: {questionCount}");
        builder.AppendLine("Reference headlines gathered today:");
        if (headlines.Count == 0)
        {
            builder.AppendLine("- No live headline feed was available. Create one cautious international current-affairs style reading about broad public issues without pretending to report specific breaking facts.");
        }
        else
        {
            foreach (var headline in headlines)
            {
                builder.AppendLine($"- {headline}");
            }
        }

        builder.AppendLine("Rules:");
        builder.AppendLine("1. Return JSON only.");
        builder.AppendLine("2. JSON root field must be: articles.");
        builder.AppendLine($"3. articles must be an array with exactly {Math.Max(1, articleCount)} article objects, one for each supplied headline in this batch.");
        builder.AppendLine("4. Each article object must contain: sourceHeadline, title, passage, translation, questions.");
        builder.AppendLine("5. passage must be plain English text, not markdown.");
        builder.AppendLine("6. Each passage must be a medium-long standalone article with exactly 6 connected paragraphs.");
        builder.AppendLine("7. Each paragraph must contain 80 to 110 English words, so each passage should be about 480 to 660 English words. A passage below 450 words is invalid and must not be returned.");
        builder.AppendLine("8. Each passage must focus on its own sourceHeadline only. Do not write a broad daily news roundup or headline list.");
        builder.AppendLine("9. Use cautious wording: do not invent precise statistics, quotes, names, dates, or outcomes not supported by the sourceHeadline.");
        builder.AppendLine("10. The whole daily set is selected before batching to cover several different hotspots. Keep this batch distinct and do not turn different headlines into the same theme.");
        builder.AppendLine("11. Avoid sports and entertainment unless the headline is clearly a public-affairs story.");
        builder.AppendLine("12. translation must be a full Simplified Chinese translation of the whole passage.");
        builder.AppendLine("13. questions must contain exactly the requested number of multiple-choice reading comprehension questions for that article.");
        builder.AppendLine("14. Each questions item must contain: orderIndex, questionType, prompt, options, correctIndex, explanation.");
        builder.AppendLine("15. options must be an array of exactly 4 strings.");
        builder.AppendLine("16. correctIndex must be zero-based.");
        builder.AppendLine("17. explanation must explain the answer in Simplified Chinese.");
        builder.AppendLine("18. Include question types such as main_idea, detail, inference, vocabulary, and structure.");

        return builder.ToString();
    }

    private OpenAiOptions ResolveOptions()
    {
        if (HasApiKey(_searchOptions.ApiKey))
        {
            return Clone(_searchOptions);
        }

        if (HasApiKey(_officialOptions.ApiKey))
        {
            return _officialOptions.ToOpenAiOptions();
        }

        if (HasApiKey(_systemOptions.ApiKey))
        {
            return Clone(_systemOptions);
        }

        throw new AppException(
            StatusCodes.Status400BadRequest,
            "No current-affairs search AI provider is available. Set CurrentAffairsSearchOpenAI.ApiKey, OpenAIOfficialDefault.ApiKey, or OpenAI.ApiKey on the server.");
    }

    private async Task<(string? ResponseId, string OutputText)> RequestTextAsync(
        OpenAiOptions options,
        string systemPrompt,
        string prompt,
        CancellationToken cancellationToken)
    {
        var normalizedFormat = NormalizeFormat(options.ApiFormat);
        return normalizedFormat == "responses"
            ? await CallResponsesApiAsync(options, systemPrompt, prompt, cancellationToken)
            : await CallChatCompletionsAsync(options, systemPrompt, prompt, cancellationToken);
    }

    private async Task<(string? ResponseId, string OutputText)> CallResponsesApiAsync(
        OpenAiOptions options,
        string systemPrompt,
        string prompt,
        CancellationToken cancellationToken)
    {
        var requestBody = new Dictionary<string, object?>
        {
            ["model"] = options.Model,
            ["instructions"] = systemPrompt,
            ["input"] = prompt,
            ["max_output_tokens"] = Math.Clamp(options.MaxTokens, 200, 25600),
            ["stream"] = false
        };
        if (options.UseJsonResponseFormat)
        {
            requestBody["text"] = new
            {
                format = new
                {
                    type = "json_object"
                }
            };
        }

        using var document = await SendRequestAsync(options, requestBody, ResolveEndpoint(options), cancellationToken);
        var root = document.RootElement;
        var responseId = root.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
        return (responseId, ExtractResponsesOutputText(root));
    }

    private async Task<(string? ResponseId, string OutputText)> CallChatCompletionsAsync(
        OpenAiOptions options,
        string systemPrompt,
        string prompt,
        CancellationToken cancellationToken)
    {
        var requestBody = new Dictionary<string, object?>
        {
            ["model"] = options.Model,
            ["messages"] = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = prompt }
            },
            ["temperature"] = options.Temperature,
            ["max_tokens"] = Math.Clamp(options.MaxTokens, 200, 25600),
            ["stream"] = false
        };
        if (options.UseJsonResponseFormat)
        {
            requestBody["response_format"] = new
            {
                type = "json_object"
            };
        }

        using var document = await SendRequestAsync(options, requestBody, ResolveEndpoint(options), cancellationToken);
        var root = document.RootElement;
        var responseId = root.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
        return (responseId, ExtractChatCompletionsOutputText(root));
    }

    private async Task<JsonDocument> SendRequestAsync(OpenAiOptions options, object requestBody, string endpoint, CancellationToken cancellationToken)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        httpRequest.Content = new StringContent(JsonSerializer.Serialize(requestBody, JsonOptions), Encoding.UTF8, "application/json");

        using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new AppException(StatusCodes.Status502BadGateway, $"Current-affairs search AI request failed: {(int)response.StatusCode} {responseText}");
        }

        try
        {
            return JsonDocument.Parse(responseText);
        }
        catch (JsonException)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "Current-affairs search AI returned invalid JSON.");
        }
    }

    private static IReadOnlyList<GeneratedAiPractice> ParsePracticeJson(string outputText)
    {
        try
        {
            using var document = JsonDocument.Parse(ExtractJsonObject(outputText));
            var root = document.RootElement;
            if (TryGetPropertyIgnoreCase(root, "articles", out var articlesElement)
                && articlesElement.ValueKind == JsonValueKind.Array)
            {
                var practices = new List<GeneratedAiPractice>();
                foreach (var articleElement in articlesElement.EnumerateArray())
                {
                    var practice = ParsePracticeObject(articleElement, outputText);
                    practices.Add(practice);
                }

                if (practices.Count > 0)
                {
                    return practices;
                }
            }

            return [ParsePracticeObject(root, outputText)];
        }
        catch (JsonException)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "Current-affairs search AI returned invalid practice JSON.");
        }
    }

    private static GeneratedAiPractice ParsePracticeObject(JsonElement root, string outputText)
    {
        var title = TryGetStringProperty(root, "title") ?? "Current Affairs Reading";
        var passage = TryGetStringProperty(root, "passage", "content", "text");
        var translation = TryGetStringProperty(root, "translation", "passageTranslation", "contentTranslation") ?? string.Empty;
        var questions = ParseQuestions(root);

        if (string.IsNullOrWhiteSpace(passage))
        {
            throw new AppException(StatusCodes.Status502BadGateway, "Current-affairs search AI response does not contain a passage.");
        }

        if (questions.Count == 0)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "Current-affairs search AI response does not contain valid questions.");
        }

        return new GeneratedAiPractice(
            title.Trim(),
            StudyGenerationOptions.Reading,
            passage.Trim(),
            translation.Trim(),
            questions,
            null,
            outputText);
    }

    private static IReadOnlyList<GeneratedAiPracticeQuestion> ParseQuestions(JsonElement root)
    {
        if (!TryGetPropertyIgnoreCase(root, "questions", out var questionsElement)
            || questionsElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var questions = new List<GeneratedAiPracticeQuestion>();
        var fallbackOrder = 1;
        foreach (var questionElement in questionsElement.EnumerateArray())
        {
            if (questionElement.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var prompt = TryGetStringProperty(questionElement, "prompt", "question", "text");
            var options = ParseOptions(questionElement);
            if (string.IsNullOrWhiteSpace(prompt) || options.Count != 4)
            {
                continue;
            }

            var orderIndex = TryGetIntProperty(questionElement, "orderIndex", "order", "number") ?? fallbackOrder;
            var questionType = TryGetStringProperty(questionElement, "questionType", "type", "category") ?? "reading";
            var correctIndex = Math.Clamp(TryGetIntProperty(questionElement, "correctIndex", "answerIndex") ?? 0, 0, options.Count - 1);
            var explanation = TryGetStringProperty(questionElement, "explanation", "analysis") ?? string.Empty;
            questions.Add(new GeneratedAiPracticeQuestion(orderIndex, questionType.Trim(), prompt.Trim(), options, correctIndex, explanation.Trim()));
            fallbackOrder++;
        }

        return questions;
    }

    private static IReadOnlyList<string> ParseOptions(JsonElement questionElement)
    {
        if (!TryGetPropertyIgnoreCase(questionElement, "options", out var optionsElement)
            || optionsElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var options = new List<string>();
        foreach (var optionElement in optionsElement.EnumerateArray())
        {
            var option = optionElement.ValueKind == JsonValueKind.String
                ? optionElement.GetString()
                : TryGetStringProperty(optionElement, "text", "label", "content", "value");
            if (!string.IsNullOrWhiteSpace(option))
            {
                options.Add(option.Trim());
            }
        }

        return options;
    }

    private static string ExtractResponsesOutputText(JsonElement root)
    {
        if (root.TryGetProperty("output_text", out var outputTextElement) && outputTextElement.ValueKind == JsonValueKind.String)
        {
            return outputTextElement.GetString() ?? string.Empty;
        }

        if (!root.TryGetProperty("output", out var outputElement) || outputElement.ValueKind != JsonValueKind.Array)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "Current-affairs search AI response does not contain output.");
        }

        var builder = new StringBuilder();
        foreach (var outputItem in outputElement.EnumerateArray())
        {
            if (!outputItem.TryGetProperty("content", out var contentElement) || contentElement.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var contentItem in contentElement.EnumerateArray())
            {
                if (contentItem.TryGetProperty("text", out var textElement) && textElement.ValueKind == JsonValueKind.String)
                {
                    builder.AppendLine(textElement.GetString());
                }
            }
        }

        var text = builder.ToString().Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new AppException(StatusCodes.Status502BadGateway, "Current-affairs search AI response text is empty.");
        }

        return text;
    }

    private static string ExtractChatCompletionsOutputText(JsonElement root)
    {
        if (!root.TryGetProperty("choices", out var choicesElement) || choicesElement.ValueKind != JsonValueKind.Array)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "Current-affairs search AI response does not contain choices.");
        }

        foreach (var choice in choicesElement.EnumerateArray())
        {
            if (!choice.TryGetProperty("message", out var messageElement))
            {
                continue;
            }

            var value = TryGetStringProperty(messageElement, "content");
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        throw new AppException(StatusCodes.Status502BadGateway, "Current-affairs search AI response content is empty.");
    }

    private static string ResolveEndpoint(OpenAiOptions options)
    {
        var baseUrl = options.BaseUrl.TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(options.EndpointPath))
        {
            return $"{baseUrl}/{options.EndpointPath.TrimStart('/')}";
        }

        return NormalizeFormat(options.ApiFormat) == "responses"
            ? $"{baseUrl}/v1/responses"
            : $"{baseUrl}/v1/chat/completions";
    }

    private static string NormalizeFormat(string? value)
    {
        if (string.Equals(value, "Responses", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "responses", StringComparison.OrdinalIgnoreCase))
        {
            return "responses";
        }

        return "chatcompletions";
    }

    private static string ExtractJsonObject(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewline = trimmed.IndexOf('\n');
            var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (firstNewline >= 0 && lastFence > firstNewline)
            {
                trimmed = trimmed[(firstNewline + 1)..lastFence].Trim();
            }
        }

        var start = trimmed.IndexOf('{');
        var end = trimmed.LastIndexOf('}');
        return start >= 0 && end > start
            ? trimmed[start..(end + 1)]
            : trimmed;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string? TryGetStringProperty(JsonElement element, params string[] propertyNames)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var propertyName in propertyNames)
        {
            if (TryGetPropertyIgnoreCase(element, propertyName, out var propertyValue))
            {
                if (propertyValue.ValueKind == JsonValueKind.String)
                {
                    return propertyValue.GetString();
                }

                if (propertyValue.ValueKind == JsonValueKind.Object)
                {
                    return TryGetStringProperty(propertyValue, "text", "content", "value");
                }
            }
        }

        return null;
    }

    private static int? TryGetIntProperty(JsonElement element, params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            if (!TryGetPropertyIgnoreCase(element, propertyName, out var propertyValue))
            {
                continue;
            }

            if (propertyValue.ValueKind == JsonValueKind.Number && propertyValue.TryGetInt32(out var number))
            {
                return number;
            }

            if (propertyValue.ValueKind == JsonValueKind.String && int.TryParse(propertyValue.GetString(), out var parsed))
            {
                return parsed;
            }
        }

        return null;
    }

    private static bool HasApiKey(string? value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && !value.Contains("set-in-user-secrets", StringComparison.OrdinalIgnoreCase)
            && !value.Contains("your-api-key", StringComparison.OrdinalIgnoreCase);
    }

    private static OpenAiOptions Clone(OpenAiOptions options)
    {
        return new OpenAiOptions
        {
            ApiKey = options.ApiKey?.Trim() ?? string.Empty,
            BaseUrl = string.IsNullOrWhiteSpace(options.BaseUrl) ? "https://api.openai.com" : options.BaseUrl.Trim(),
            Model = string.IsNullOrWhiteSpace(options.Model) ? "gpt-4.1" : options.Model.Trim(),
            ApiFormat = string.IsNullOrWhiteSpace(options.ApiFormat) ? "Responses" : options.ApiFormat.Trim(),
            EndpointPath = options.EndpointPath?.Trim() ?? string.Empty,
            MaxTokens = Math.Clamp(options.MaxTokens, 200, 25600),
            Temperature = Math.Clamp(options.Temperature, 0, 2),
            UseJsonResponseFormat = options.UseJsonResponseFormat,
            TimeoutSeconds = Math.Clamp(options.TimeoutSeconds, 5, 600)
        };
    }

    private static IReadOnlyList<string> SelectRoundRobinHeadlines(IReadOnlyList<IReadOnlyList<string>> feedHeadlines, int maxCount)
    {
        var selected = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var maxFeedLength = feedHeadlines.Count == 0 ? 0 : feedHeadlines.Max(static feed => feed.Count);

        for (var index = 0; index < maxFeedLength && selected.Count < maxCount; index++)
        {
            foreach (var feed in feedHeadlines)
            {
                if (index >= feed.Count)
                {
                    continue;
                }

                var headline = feed[index];
                if (IsLowPrioritySportsHeadline(headline))
                {
                    continue;
                }

                if (seen.Add(headline) && !selected.Any(existing => AreSimilarHeadlines(existing, headline)))
                {
                    selected.Add(headline);
                    if (selected.Count >= maxCount)
                    {
                        break;
                    }
                }
            }
        }

        return selected;
    }

    private static bool AreSimilarHeadlines(string left, string right)
    {
        var leftTokens = GetHeadlineTokens(left);
        var rightTokens = GetHeadlineTokens(right);
        if (leftTokens.Count == 0 || rightTokens.Count == 0)
        {
            return false;
        }

        var overlap = leftTokens.Intersect(rightTokens, StringComparer.OrdinalIgnoreCase).Count();
        var smaller = Math.Min(leftTokens.Count, rightTokens.Count);
        return overlap >= 2 && overlap * 1.0 / smaller >= 0.34;
    }

    private static HashSet<string> GetHeadlineTokens(string headline)
    {
        var sourceSeparator = headline.LastIndexOf(" - ", StringComparison.Ordinal);
        if (sourceSeparator > 0)
        {
            headline = headline[..sourceSeparator];
        }

        var stopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "after", "amid", "about", "from", "into", "over", "with", "that", "this", "will", "says", "latest", "updates", "live", "news"
        };

        return headline
            .Split([' ', '\t', '\r', '\n', ',', '.', ':', ';', '\'', '"', '“', '”', '‘', '’', '(', ')', '[', ']', '/', '\\', '-', '–', '—'], StringSplitOptions.RemoveEmptyEntries)
            .Select(static token => token.Trim().ToLowerInvariant())
            .Where(token => token.Length >= 4 && !stopWords.Contains(token))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsLowPrioritySportsHeadline(string headline)
    {
        var value = headline.ToLowerInvariant();
        return value.Contains("champions league", StringComparison.Ordinal)
            || value.Contains("world cup squad", StringComparison.Ordinal)
            || value.Contains("football", StringComparison.Ordinal)
            || value.Contains("soccer", StringComparison.Ordinal)
            || value.Contains("madrid captain", StringComparison.Ordinal)
            || value.Contains("fans celebrate", StringComparison.Ordinal);
    }
}

public sealed record CurrentAffairsSearchResult(
    IReadOnlyList<string> Headlines,
    IReadOnlyList<GeneratedAiPractice> Practices);
