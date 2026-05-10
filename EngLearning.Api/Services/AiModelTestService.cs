using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using EngLearning.Api.Contracts;
using EngLearning.Api.Models;

namespace EngLearning.Api.Services;

public sealed class AiModelTestService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false
    };

    private readonly HttpClient _httpClient;
    private readonly UserOpenAiSettingsService _settingsService;

    public AiModelTestService(HttpClient httpClient, UserOpenAiSettingsService settingsService)
    {
        _httpClient = httpClient;
        _settingsService = settingsService;
    }

    public async Task<TestAiModelResponse> TestAsync(long userId, TestAiModelRequest request, CancellationToken cancellationToken)
    {
        var (sourceId, sourceName, options) = await _settingsService.GetModelTestOptionsAsync(userId, request.Source, cancellationToken);
        var timeoutSeconds = Math.Clamp(options.TimeoutSeconds, 5, 600);
        var endpoint = ResolveEndpoint(options, NormalizeFormat(options.ApiFormat));
        var stopwatch = Stopwatch.StartNew();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        try
        {
            var (responseId, output) = await RequestTextAsync(options, timeoutCts.Token);
            stopwatch.Stop();
            return BuildResponse(
                sourceId,
                sourceName,
                options,
                endpoint,
                timeoutSeconds,
                stopwatch.ElapsedMilliseconds,
                true,
                responseId,
                output,
                null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();
            return BuildResponse(
                sourceId,
                sourceName,
                options,
                endpoint,
                timeoutSeconds,
                stopwatch.ElapsedMilliseconds,
                false,
                null,
                null,
                $"AI provider did not return within {timeoutSeconds} seconds.");
        }
        catch (Exception exception) when (exception is AppException or HttpRequestException or TaskCanceledException or JsonException)
        {
            stopwatch.Stop();
            return BuildResponse(
                sourceId,
                sourceName,
                options,
                endpoint,
                timeoutSeconds,
                stopwatch.ElapsedMilliseconds,
                false,
                null,
                null,
                exception.Message);
        }
    }

    private async Task<(string? ResponseId, string Output)> RequestTextAsync(OpenAiOptions options, CancellationToken cancellationToken)
    {
        var normalizedFormat = NormalizeFormat(options.ApiFormat);
        return normalizedFormat == "responses"
            ? await CallResponsesApiAsync(options, cancellationToken)
            : await CallChatCompletionsAsync(options, cancellationToken);
    }

    private async Task<(string? ResponseId, string Output)> CallResponsesApiAsync(OpenAiOptions options, CancellationToken cancellationToken)
    {
        var requestBody = new Dictionary<string, object?>
        {
            ["model"] = options.Model,
            ["instructions"] = "You are a concise English writing assistant. Return plain English only.",
            ["input"] = BuildTestPrompt(),
            ["max_output_tokens"] = 180,
            ["stream"] = false
        };

        using var document = await SendRequestAsync(options, requestBody, ResolveEndpoint(options, "responses"), cancellationToken);
        var root = document.RootElement;
        var responseId = root.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
        return (responseId, ExtractResponsesOutputText(root));
    }

    private async Task<(string? ResponseId, string Output)> CallChatCompletionsAsync(OpenAiOptions options, CancellationToken cancellationToken)
    {
        var requestBody = new Dictionary<string, object?>
        {
            ["model"] = options.Model,
            ["messages"] = new object[]
            {
                new { role = "system", content = "You are a concise English writing assistant. Return plain English only." },
                new { role = "user", content = BuildTestPrompt() }
            },
            ["temperature"] = 0.4,
            ["max_tokens"] = 180,
            ["stream"] = false
        };

        using var document = await SendRequestAsync(options, requestBody, ResolveEndpoint(options, "chatcompletions"), cancellationToken);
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
            throw new AppException(StatusCodes.Status502BadGateway, $"AI provider request failed: {(int)response.StatusCode} {responseText}");
        }

        return JsonDocument.Parse(responseText);
    }

    private static TestAiModelResponse BuildResponse(
        string sourceId,
        string sourceName,
        OpenAiOptions options,
        string endpoint,
        int timeoutSeconds,
        long elapsedMilliseconds,
        bool success,
        string? responseId,
        string? output,
        string? error)
    {
        var usesServerManagedProvider = string.Equals(sourceId, "official-default", StringComparison.OrdinalIgnoreCase)
            || string.Equals(sourceId, "system-default", StringComparison.OrdinalIgnoreCase);

        return new TestAiModelResponse(
            sourceId,
            sourceName,
            success,
            usesServerManagedProvider ? null : options.BaseUrl,
            options.Model,
            usesServerManagedProvider ? null : options.ApiFormat,
            usesServerManagedProvider ? null : endpoint,
            timeoutSeconds,
            elapsedMilliseconds,
            responseId,
            output,
            error);
    }

    private static string BuildTestPrompt()
    {
        return "Write a short English article of 60 to 90 words about how technology can help students learn English. Use a clear title and one paragraph.";
    }

    private static string ExtractResponsesOutputText(JsonElement root)
    {
        if (root.TryGetProperty("output_text", out var outputTextElement) && outputTextElement.ValueKind == JsonValueKind.String)
        {
            var value = outputTextElement.GetString()?.Trim();
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        if (!root.TryGetProperty("output", out var outputElement) || outputElement.ValueKind != JsonValueKind.Array)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "AI response does not contain output.");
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
            throw new AppException(StatusCodes.Status502BadGateway, "AI response text is empty.");
        }

        return text;
    }

    private static string ExtractChatCompletionsOutputText(JsonElement root)
    {
        if (!root.TryGetProperty("choices", out var choicesElement) || choicesElement.ValueKind != JsonValueKind.Array)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "AI response does not contain choices.");
        }

        foreach (var choice in choicesElement.EnumerateArray())
        {
            if (!choice.TryGetProperty("message", out var messageElement)
                || !messageElement.TryGetProperty("content", out var contentElement))
            {
                continue;
            }

            if (contentElement.ValueKind == JsonValueKind.String)
            {
                var value = contentElement.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }

            if (contentElement.ValueKind == JsonValueKind.Array)
            {
                var builder = new StringBuilder();
                foreach (var part in contentElement.EnumerateArray())
                {
                    if (part.TryGetProperty("text", out var textElement) && textElement.ValueKind == JsonValueKind.String)
                    {
                        builder.Append(textElement.GetString());
                    }
                }

                var value = builder.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }
        }

        throw new AppException(StatusCodes.Status502BadGateway, "AI response content is empty.");
    }

    private static string ResolveEndpoint(OpenAiOptions options, string normalizedFormat)
    {
        var endpointPath = !string.IsNullOrWhiteSpace(options.EndpointPath)
            ? options.EndpointPath
            : normalizedFormat == "responses"
                ? "/v1/responses"
                : "/v1/chat/completions";

        if (Uri.TryCreate(endpointPath, UriKind.Absolute, out var absoluteUri))
        {
            return absoluteUri.ToString();
        }

        var baseUrl = string.IsNullOrWhiteSpace(options.BaseUrl) ? "https://api.openai.com" : options.BaseUrl;
        return new Uri(new Uri(AppendTrailingSlash(baseUrl)), endpointPath.TrimStart('/')).ToString();
    }

    private static string NormalizeFormat(string? apiFormat)
    {
        return string.Equals(apiFormat, "responses", StringComparison.OrdinalIgnoreCase)
            ? "responses"
            : "chatcompletions";
    }

    private static string AppendTrailingSlash(string value)
    {
        return value.EndsWith('/') ? value : $"{value}/";
    }
}
