using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class SpeechService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> AllowedFormats = ["mp3", "wav", "opus", "aac", "flac", "pcm"];
    private static readonly Regex DialogueLabelRegex = new(
        @"(?:^|\n|\s)(?:[-*]\s*)?(?:\d+[\).]\s*)?(?:\*\*)?(?<speaker>[A-Z][A-Za-z0-9 .'\-]{0,38})(?:\*\*)?\s*[:\uFF1A]\s*",
        RegexOptions.Compiled);
    private static readonly Regex DialogueLinePrefixRegex = new(
        @"^(?:[-*]\s*)?(?:\d+[\).]\s*)?(?:\*\*)?(?<speaker>[A-Za-z][A-Za-z0-9 .'\-]{0,38})(?:\*\*)?\s*[:\uFF1A]\s*(?<text>.+)$",
        RegexOptions.Compiled);

    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly HttpClient _httpClient;
    private readonly SpeechOptions _options;
    private readonly UserSpeechSettingsService _userSpeechSettingsService;
    private readonly IWebHostEnvironment _environment;

    public SpeechService(
        MySqlConnectionFactory connectionFactory,
        HttpClient httpClient,
        IOptions<SpeechOptions> options,
        UserSpeechSettingsService userSpeechSettingsService,
        IWebHostEnvironment environment)
    {
        _connectionFactory = connectionFactory;
        _httpClient = httpClient;
        _options = options.Value;
        _userSpeechSettingsService = userSpeechSettingsService;
        _environment = environment;
    }

    public async Task<SpeechResponse> GenerateSpeechAsync(long userId, GenerateSpeechRequest request, CancellationToken cancellationToken)
    {
        var settings = await _userSpeechSettingsService.GetResolvedSettingsAsync(
            userId,
            request.ProviderId,
            request.Voice,
            request.Speed,
            cancellationToken);
        var provider = settings.Provider;
        var voice = settings.Voice;
        var speed = settings.Speed;

        var sourceKind = NormalizeSourceKind(request.SourceKind, request.ArticleId, request.Text);
        var (articleId, text) = await ResolveSourceTextAsync(userId, request.ArticleId, request.Text, sourceKind, cancellationToken);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Speech source text is empty.");
        }

        if (text.Length > Math.Max(1, provider.MaxInputLength))
        {
            throw new AppException(StatusCodes.Status400BadRequest, $"Speech text is too long. Max length is {provider.MaxInputLength} characters.");
        }

        var responseFormat = NormalizeFormat(request.ResponseFormat, provider.ResponseFormat);
        var instructions = ResolveInstructions(provider, request.Instructions);
        var dialogueTurns = sourceKind == "dialogue" ? ParseDialogueTurns(text) : [];
        var isDialogueSpeech = dialogueTurns.Count > 1;
        var cacheVoice = isDialogueSpeech ? $"dialogue-v3:{settings.FemaleVoice}|{settings.MaleVoice}" : voice;
        var storedVoice = isDialogueSpeech ? "dialogue" : voice;
        var cacheKey = BuildCacheKey(provider.Id, provider.Model, cacheVoice, responseFormat, speed, instructions, text);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var existing = await TryGetCachedAudioAsync(connection, userId, cacheKey, cancellationToken);
        if (existing is not null)
        {
            return existing with { Cached = true };
        }

        var bytes = dialogueTurns.Count > 1
            ? await RequestDialogueSpeechAsync(provider, dialogueTurns, settings.MaleVoice, settings.FemaleVoice, responseFormat, speed, instructions, cancellationToken)
            : await RequestSpeechAsync(provider, text, voice, responseFormat, speed, instructions, cancellationToken);
        var contentType = GetContentType(responseFormat);
        var relativePath = await SaveAudioAsync(bytes, provider, storedVoice, responseFormat, cancellationToken);
        var createdAt = DateTimeOffset.UtcNow;

        await using var command = new MySqlCommand(
            """
            INSERT INTO generated_audio (
                user_id, article_id, source_kind, provider_id, cache_key, voice, model_name,
                response_format, speed, content_type, text_length, relative_path, created_at)
            VALUES (
                @userId, @articleId, @sourceKind, @providerId, @cacheKey, @voice, @modelName,
                @responseFormat, @speed, @contentType, @textLength, @relativePath, @createdAt)
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@articleId", articleId ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("@sourceKind", sourceKind);
        command.Parameters.AddWithValue("@providerId", provider.Id);
        command.Parameters.AddWithValue("@cacheKey", cacheKey);
        command.Parameters.AddWithValue("@voice", storedVoice);
        command.Parameters.AddWithValue("@modelName", provider.Model);
        command.Parameters.AddWithValue("@responseFormat", responseFormat);
        command.Parameters.AddWithValue("@speed", speed);
        command.Parameters.AddWithValue("@contentType", contentType);
        command.Parameters.AddWithValue("@textLength", text.Length);
        command.Parameters.AddWithValue("@relativePath", relativePath);
        command.Parameters.AddWithValue("@createdAt", createdAt.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);

        return new SpeechResponse(
            command.LastInsertedId,
            sourceKind,
            articleId,
            provider.Id,
            storedVoice,
            provider.Model,
            responseFormat,
            speed,
            text.Length,
            BuildPublicUrl(relativePath),
            contentType,
            createdAt,
            false);
    }

    public async Task<SpeechResponse> GetSpeechAsync(long userId, long audioId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT id, article_id, source_kind, provider_id, voice, model_name, response_format, speed, content_type, text_length, relative_path, created_at
            FROM generated_audio
            WHERE id = @audioId AND user_id = @userId
            LIMIT 1
            """,
            connection);
        command.Parameters.AddWithValue("@audioId", audioId);
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new AppException(StatusCodes.Status404NotFound, "Audio file not found.");
        }

        var relativePath = reader.GetString("relative_path");
        return new SpeechResponse(
            reader.GetInt64("id"),
            reader.GetString("source_kind"),
            reader.IsDBNull(reader.GetOrdinal("article_id")) ? null : reader.GetInt64("article_id"),
            reader.GetString("provider_id"),
            reader.GetString("voice"),
            reader.GetString("model_name"),
            reader.GetString("response_format"),
            Convert.ToDouble(reader.GetDecimal("speed")),
            reader.GetInt32("text_length"),
            BuildPublicUrl(relativePath),
            reader.GetString("content_type"),
            new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("created_at"), DateTimeKind.Utc)),
            true);
    }

    private async Task<byte[]> RequestSpeechAsync(
        SpeechProviderDefinition provider,
        string text,
        string voice,
        string responseFormat,
        double speed,
        string instructions,
        CancellationToken cancellationToken)
    {
        return provider.Protocol switch
        {
            SpeechProviderProtocols.MimoChatCompletions => await RequestMimoSpeechAsync(
                provider,
                text,
                voice,
                responseFormat,
                speed,
                instructions,
                cancellationToken),
            SpeechProviderProtocols.OpenAiSpeechBinary => await RequestBinarySpeechAsync(
                provider,
                text,
                voice,
                responseFormat,
                speed,
                instructions,
                cancellationToken),
            _ => throw new AppException(
                StatusCodes.Status500InternalServerError,
                $"Speech provider '{provider.DisplayName}' uses unsupported protocol '{provider.Protocol}'.")
        };
    }

    private async Task<byte[]> RequestDialogueSpeechAsync(
        SpeechProviderDefinition provider,
        IReadOnlyList<DialogueTurn> turns,
        string maleVoice,
        string femaleVoice,
        string responseFormat,
        double speed,
        string instructions,
        CancellationToken cancellationToken)
    {
        femaleVoice = ResolveDialogueVoice(provider, femaleVoice, "Female", maleVoice);
        maleVoice = ResolveDialogueVoice(provider, maleVoice, "Male", femaleVoice);
        var speakerVoices = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var hasTwoNamedSpeakers = turns.Select(static turn => turn.Speaker)
            .Where(static speaker => !string.IsNullOrWhiteSpace(speaker))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(2)
            .Count() >= 2;
        var nextVoiceIsFemale = true;
        var parts = new List<byte[]>(turns.Count);

        for (var index = 0; index < turns.Count; index++)
        {
            var turn = turns[index];
            string voice;
            if (!hasTwoNamedSpeakers)
            {
                voice = index % 2 == 0 ? femaleVoice : maleVoice;
            }
            else if (!speakerVoices.TryGetValue(turn.Speaker, out voice!))
            {
                voice = nextVoiceIsFemale ? femaleVoice : maleVoice;
                nextVoiceIsFemale = !nextVoiceIsFemale;
                speakerVoices[turn.Speaker] = voice;
            }

            parts.Add(await RequestSpeechAsync(provider, turn.Text, voice, responseFormat, speed, instructions, cancellationToken));
        }

        return CombineAudioParts(parts, responseFormat);
    }

    private async Task<byte[]> RequestMimoSpeechAsync(
        SpeechProviderDefinition provider,
        string text,
        string voice,
        string responseFormat,
        double speed,
        string instructions,
        CancellationToken cancellationToken)
    {
        var endpoint = ResolveEndpoint(provider.BaseUrl, provider.EndpointPath);
        var requestBody = new Dictionary<string, object?>
        {
            ["model"] = provider.Model,
            ["messages"] = new object[]
            {
                new
                {
                    role = "user",
                    content = BuildSpeechStylePrompt(instructions, speed)
                },
                new
                {
                    role = "assistant",
                    content = text
                }
            },
            ["audio"] = new
            {
                format = responseFormat,
                voice
            }
        };

        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, endpoint);
        ApplyApiKeyHeader(requestMessage, provider);
        requestMessage.Content = new StringContent(JsonSerializer.Serialize(requestBody, JsonOptions), Encoding.UTF8, "application/json");

        try
        {
            using var response = await _httpClient.SendAsync(requestMessage, cancellationToken);
            var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new AppException(StatusCodes.Status502BadGateway, $"Speech provider request failed: {(int)response.StatusCode} {responseText}");
            }

            return ExtractAudioBytes(responseText);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AppException(StatusCodes.Status504GatewayTimeout, $"Speech provider request timed out: {exception.Message}");
        }
        catch (HttpRequestException exception)
        {
            throw new AppException(StatusCodes.Status502BadGateway, $"Speech provider connection failed: {exception.Message}");
        }
    }

    private async Task<byte[]> RequestBinarySpeechAsync(
        SpeechProviderDefinition provider,
        string text,
        string voice,
        string responseFormat,
        double speed,
        string instructions,
        CancellationToken cancellationToken)
    {
        var endpoint = ResolveEndpoint(provider.BaseUrl, provider.EndpointPath);
        var requestBody = new Dictionary<string, object?>
        {
            ["model"] = provider.Model,
            ["voice"] = voice,
            ["input"] = text,
            ["response_format"] = responseFormat
        };

        if (provider.SupportsInstructions && !string.IsNullOrWhiteSpace(instructions))
        {
            requestBody["instructions"] = instructions;
        }

        if (Math.Abs(speed - 1.0) > 0.001)
        {
            requestBody["speed"] = speed;
        }

        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, endpoint);
        ApplyApiKeyHeader(requestMessage, provider);
        requestMessage.Content = new StringContent(JsonSerializer.Serialize(requestBody, JsonOptions), Encoding.UTF8, "application/json");

        try
        {
            using var response = await _httpClient.SendAsync(requestMessage, cancellationToken);
            var responseBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new AppException(
                    StatusCodes.Status502BadGateway,
                    $"Speech provider request failed: {(int)response.StatusCode} {DecodeBodyAsText(responseBytes)}");
            }

            if (responseBytes.Length == 0)
            {
                throw new AppException(StatusCodes.Status502BadGateway, "Speech provider returned empty audio data.");
            }

            return responseBytes;
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AppException(StatusCodes.Status504GatewayTimeout, $"Speech provider request timed out: {exception.Message}");
        }
        catch (HttpRequestException exception)
        {
            throw new AppException(StatusCodes.Status502BadGateway, $"Speech provider connection failed: {exception.Message}");
        }
    }

    private async Task<(long? ArticleId, string Text)> ResolveSourceTextAsync(
        long userId,
        long? articleId,
        string? rawText,
        string sourceKind,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(rawText))
        {
            return (articleId, rawText.Trim());
        }

        if (!articleId.HasValue)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Either articleId or text is required.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT content, translation, dialogue_content, dialogue_translation
            FROM articles
            WHERE id = @articleId AND user_id = @userId
            LIMIT 1
            """,
            connection);
        command.Parameters.AddWithValue("@articleId", articleId.Value);
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new AppException(StatusCodes.Status404NotFound, "Article not found.");
        }

        var content = GetNullableString(reader, "content");
        var translation = GetNullableString(reader, "translation");
        var dialogueContent = GetNullableString(reader, "dialogue_content");
        var dialogueTranslation = GetNullableString(reader, "dialogue_translation");
        var text = sourceKind switch
        {
            "translation" => translation,
            "dialogue" => dialogueContent,
            "dialogue_translation" => dialogueTranslation,
            _ => content
        };

        return (articleId, text?.Trim() ?? string.Empty);
    }

    private async Task<SpeechResponse?> TryGetCachedAudioAsync(MySqlConnection connection, long userId, string cacheKey, CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT id, article_id, source_kind, provider_id, voice, model_name, response_format, speed, content_type, text_length, relative_path, created_at
            FROM generated_audio
            WHERE user_id = @userId AND cache_key = @cacheKey
            LIMIT 1
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@cacheKey", cacheKey);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var relativePath = reader.GetString("relative_path");
        var fullPath = Path.Combine(_environment.ContentRootPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath))
        {
            return null;
        }

        return new SpeechResponse(
            reader.GetInt64("id"),
            reader.GetString("source_kind"),
            reader.IsDBNull(reader.GetOrdinal("article_id")) ? null : reader.GetInt64("article_id"),
            reader.GetString("provider_id"),
            reader.GetString("voice"),
            reader.GetString("model_name"),
            reader.GetString("response_format"),
            Convert.ToDouble(reader.GetDecimal("speed")),
            reader.GetInt32("text_length"),
            BuildPublicUrl(relativePath),
            reader.GetString("content_type"),
            new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("created_at"), DateTimeKind.Utc)),
            true);
    }

    private async Task<string> SaveAudioAsync(
        byte[] bytes,
        SpeechProviderDefinition provider,
        string voice,
        string responseFormat,
        CancellationToken cancellationToken)
    {
        var rootFolder = _options.StorageFolder.Replace('\\', '/').TrimStart('/');
        var providerFolder = SanitizePathSegment(provider.Id);
        var voiceFolder = SanitizePathSegment(voice);
        var dayFolder = $"{DateTime.UtcNow:yyyyMMdd}";
        var relativePath = $"{rootFolder}/{providerFolder}/{voiceFolder}/{dayFolder}/{Guid.NewGuid():N}.{responseFormat}";
        var fullPath = Path.Combine(_environment.ContentRootPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllBytesAsync(fullPath, bytes, cancellationToken);
        return relativePath;
    }

    private static string ResolveEndpoint(string baseUrl, string endpointPath)
    {
        if (Uri.TryCreate(endpointPath, UriKind.Absolute, out var absoluteUri))
        {
            return absoluteUri.ToString();
        }

        var resolvedBaseUrl = baseUrl.EndsWith("/", StringComparison.Ordinal)
            ? baseUrl
            : $"{baseUrl}/";
        return new Uri(new Uri(resolvedBaseUrl), endpointPath.TrimStart('/')).ToString();
    }

    private string BuildPublicUrl(string relativePath)
    {
        var publicPath = relativePath.Replace('\\', '/');
        var marker = "/wwwroot/";
        var index = publicPath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index >= 0)
        {
            return publicPath[(index + marker.Length - 1)..];
        }

        if (publicPath.StartsWith("wwwroot/", StringComparison.OrdinalIgnoreCase))
        {
            return $"/{publicPath["wwwroot/".Length..]}";
        }

        return $"/{publicPath.TrimStart('/')}";
    }

    private static string NormalizeSourceKind(string? sourceKind, long? articleId, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            if (string.Equals(sourceKind, "dialogue", StringComparison.OrdinalIgnoreCase))
            {
                return "dialogue";
            }

            if (string.Equals(sourceKind, "word", StringComparison.OrdinalIgnoreCase))
            {
                return "word";
            }

            return "text";
        }

        if (!articleId.HasValue)
        {
            return "text";
        }

        if (string.Equals(sourceKind, "translation", StringComparison.OrdinalIgnoreCase))
        {
            return "translation";
        }

        if (string.Equals(sourceKind, "dialogue", StringComparison.OrdinalIgnoreCase))
        {
            return "dialogue";
        }

        if (string.Equals(sourceKind, "dialogue_translation", StringComparison.OrdinalIgnoreCase)
            || string.Equals(sourceKind, "dialogue-translation", StringComparison.OrdinalIgnoreCase))
        {
            return "dialogue_translation";
        }

        return "content";
    }

    private static string NormalizeFormat(string? format, string fallback)
    {
        var defaultFormat = string.IsNullOrWhiteSpace(fallback) ? "wav" : fallback.Trim().ToLowerInvariant();
        var value = string.IsNullOrWhiteSpace(format) ? defaultFormat : format.Trim().ToLowerInvariant();
        if (!AllowedFormats.Contains(value))
        {
            throw new AppException(StatusCodes.Status400BadRequest, $"Unsupported speech format: {value}");
        }

        return value;
    }

    private static string BuildCacheKey(string providerId, string model, string voice, string format, double speed, string instructions, string text)
    {
        var content = $"{providerId}\n{model}\n{voice}\n{format}\n{speed:F2}\n{instructions}\n{text}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
    }

    private static string ResolveDialogueVoice(
        SpeechProviderDefinition provider,
        string requestedVoice,
        string gender,
        string otherVoice)
    {
        if (!string.IsNullOrWhiteSpace(requestedVoice)
            && !string.Equals(requestedVoice, otherVoice, StringComparison.OrdinalIgnoreCase))
        {
            return requestedVoice;
        }

        var genderVoice = provider.Voices.FirstOrDefault(voice =>
            string.Equals(voice.Gender, gender, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(voice.Id, otherVoice, StringComparison.OrdinalIgnoreCase));
        if (genderVoice is not null)
        {
            return genderVoice.Id;
        }

        var anyDifferentVoice = provider.Voices.FirstOrDefault(voice =>
            !string.Equals(voice.Id, otherVoice, StringComparison.OrdinalIgnoreCase));
        return anyDifferentVoice?.Id
            ?? (string.IsNullOrWhiteSpace(requestedVoice) ? provider.DefaultVoice : requestedVoice);
    }

    private static List<DialogueTurn> ParseDialogueTurns(string text)
    {
        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        var labelledTurns = ParseLabelledDialogueTurns(normalized);
        if (labelledTurns.Count > 1)
        {
            return labelledTurns;
        }

        var turns = new List<DialogueTurn>();
        var fallbackIndex = 0;
        foreach (var rawLine in normalized.Split('\n'))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var match = DialogueLinePrefixRegex.Match(line);
            if (match.Success)
            {
                var speaker = match.Groups["speaker"].Value.Trim().Trim('*');
                var spokenText = match.Groups["text"].Value.Trim();
                if (!string.IsNullOrWhiteSpace(speaker) && !string.IsNullOrWhiteSpace(spokenText))
                {
                    turns.Add(new DialogueTurn(speaker, spokenText));
                    continue;
                }
            }

            turns.Add(new DialogueTurn(fallbackIndex++ % 2 == 0 ? "Emma" : "Liam", line));
        }

        return turns;
    }

    private static List<DialogueTurn> ParseLabelledDialogueTurns(string text)
    {
        var matches = DialogueLabelRegex.Matches(text);
        if (matches.Count == 0)
        {
            return [];
        }

        var turns = new List<DialogueTurn>();
        for (var index = 0; index < matches.Count; index++)
        {
            var match = matches[index];
            var speaker = match.Groups["speaker"].Value.Trim().Trim('*');
            var textStart = match.Index + match.Length;
            var textEnd = index + 1 < matches.Count ? matches[index + 1].Index : text.Length;
            if (textEnd <= textStart)
            {
                continue;
            }

            var spokenText = text[textStart..textEnd].Trim();
            if (!string.IsNullOrWhiteSpace(speaker) && !string.IsNullOrWhiteSpace(spokenText))
            {
                turns.Add(new DialogueTurn(speaker, spokenText));
            }
        }

        return turns;
    }

    private static byte[] CombineAudioParts(IReadOnlyList<byte[]> parts, string responseFormat)
    {
        if (parts.Count == 0)
        {
            return [];
        }

        if (parts.Count == 1)
        {
            return parts[0];
        }

        if (string.Equals(responseFormat, "wav", StringComparison.OrdinalIgnoreCase))
        {
            return CombineWaveParts(parts);
        }

        using var output = new MemoryStream();
        foreach (var part in parts)
        {
            output.Write(part, 0, part.Length);
        }

        return output.ToArray();
    }

    private static byte[] CombineWaveParts(IReadOnlyList<byte[]> parts)
    {
        var first = ParseWaveHeader(parts[0]);
        var dataChunks = new List<byte[]>(parts.Count);
        var totalDataLength = 0;

        foreach (var part in parts)
        {
            var header = ParseWaveHeader(part);
            if (header.FormatChunkLength != first.FormatChunkLength
                || !part.AsSpan(header.FormatChunkOffset, header.FormatChunkLength)
                    .SequenceEqual(parts[0].AsSpan(first.FormatChunkOffset, first.FormatChunkLength)))
            {
                throw new AppException(StatusCodes.Status502BadGateway, "Speech provider returned incompatible WAV fragments for dialogue audio.");
            }

            var data = part.AsSpan(header.DataOffset, header.DataLength).ToArray();
            dataChunks.Add(data);
            totalDataLength += data.Length;
        }

        using var output = new MemoryStream();
        output.Write(Encoding.ASCII.GetBytes("RIFF"));
        WriteInt32LittleEndian(output, 4 + (8 + first.FormatChunkLength) + 8 + totalDataLength);
        output.Write(Encoding.ASCII.GetBytes("WAVE"));
        output.Write(Encoding.ASCII.GetBytes("fmt "));
        WriteInt32LittleEndian(output, first.FormatChunkLength);
        output.Write(parts[0], first.FormatChunkOffset, first.FormatChunkLength);
        output.Write(Encoding.ASCII.GetBytes("data"));
        WriteInt32LittleEndian(output, totalDataLength);
        foreach (var data in dataChunks)
        {
            output.Write(data, 0, data.Length);
        }

        return output.ToArray();
    }

    private static WaveHeader ParseWaveHeader(byte[] bytes)
    {
        if (bytes.Length < 44
            || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
        {
            throw new AppException(StatusCodes.Status502BadGateway, "Speech provider returned invalid WAV audio.");
        }

        var offset = 12;
        int? formatOffset = null;
        int? formatLength = null;
        int? dataOffset = null;
        int? dataLength = null;

        while (offset + 8 <= bytes.Length)
        {
            var chunkId = Encoding.ASCII.GetString(bytes, offset, 4);
            var chunkLength = BitConverter.ToInt32(bytes, offset + 4);
            var chunkDataOffset = offset + 8;
            if (chunkLength < 0 || chunkDataOffset + chunkLength > bytes.Length)
            {
                break;
            }

            if (chunkId == "fmt ")
            {
                formatOffset = chunkDataOffset;
                formatLength = chunkLength;
            }
            else if (chunkId == "data")
            {
                dataOffset = chunkDataOffset;
                dataLength = chunkLength;
                break;
            }

            offset = chunkDataOffset + chunkLength + (chunkLength % 2);
        }

        if (!formatOffset.HasValue || !formatLength.HasValue || !dataOffset.HasValue || !dataLength.HasValue)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "Speech provider returned WAV audio without fmt/data chunks.");
        }

        return new WaveHeader(formatOffset.Value, formatLength.Value, dataOffset.Value, dataLength.Value);
    }

    private static void WriteInt32LittleEndian(Stream stream, int value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BitConverter.TryWriteBytes(buffer, value);
        stream.Write(buffer);
    }

    private static byte[] ExtractAudioBytes(string responseText)
    {
        try
        {
            using var document = JsonDocument.Parse(responseText);
            if (!document.RootElement.TryGetProperty("choices", out var choicesElement)
                || choicesElement.ValueKind != JsonValueKind.Array)
            {
                throw new AppException(StatusCodes.Status502BadGateway, "Speech provider response does not contain choices.");
            }

            foreach (var choice in choicesElement.EnumerateArray())
            {
                if (!choice.TryGetProperty("message", out var messageElement)
                    || messageElement.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (!messageElement.TryGetProperty("audio", out var audioElement)
                    || audioElement.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (!audioElement.TryGetProperty("data", out var dataElement)
                    || dataElement.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var base64 = dataElement.GetString();
                if (string.IsNullOrWhiteSpace(base64))
                {
                    continue;
                }

                return Convert.FromBase64String(base64);
            }

            throw new AppException(StatusCodes.Status502BadGateway, "Speech provider response does not contain audio data.");
        }
        catch (JsonException)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "Speech provider returned invalid JSON.");
        }
        catch (FormatException exception)
        {
            throw new AppException(StatusCodes.Status502BadGateway, $"Speech provider returned invalid base64 audio data: {exception.Message}");
        }
    }

    private static string GetContentType(string format)
    {
        return format switch
        {
            "wav" => "audio/wav",
            "opus" => "audio/ogg",
            "aac" => "audio/aac",
            "flac" => "audio/flac",
            "pcm" => "audio/L16",
            _ => "audio/mpeg"
        };
    }

    private static string ResolveInstructions(SpeechProviderDefinition provider, string? requestInstructions)
    {
        if (!provider.SupportsInstructions)
        {
            return string.Empty;
        }

        return string.IsNullOrWhiteSpace(requestInstructions) ? provider.Instructions : requestInstructions.Trim();
    }

    private static string BuildSpeechStylePrompt(string instructions, double speed)
    {
        var builder = new StringBuilder("Read the following text aloud exactly as written. Keep the original language natural, clear, and fluent. For English text, use the delivery of an expressive English-language broadcaster: polished articulation, warm confidence, natural emotional emphasis, and well-placed pauses.");
        builder.Append(' ');
        builder.Append(DescribeSpeed(speed));

        if (!string.IsNullOrWhiteSpace(instructions))
        {
            builder.Append(" Style notes: ");
            builder.Append(instructions.Trim());
        }

        return builder.ToString().Trim();
    }

    private static string DescribeSpeed(double speed)
    {
        return speed switch
        {
            <= 0.75 => "Use a noticeably slower pace than normal.",
            < 0.95 => "Use a slightly slower pace than normal.",
            > 1.35 => "Use a noticeably faster pace than normal.",
            > 1.05 => "Use a slightly faster pace than normal.",
            _ => "Use a natural conversational pace."
        };
    }

    private static void ApplyApiKeyHeader(HttpRequestMessage requestMessage, SpeechProviderDefinition provider)
    {
        if (string.IsNullOrWhiteSpace(provider.ApiKey))
        {
            return;
        }

        var headerName = string.IsNullOrWhiteSpace(provider.ApiKeyHeaderName)
            ? "Authorization"
            : provider.ApiKeyHeaderName.Trim();
        var headerValue = string.IsNullOrWhiteSpace(provider.ApiKeyPrefix)
            ? provider.ApiKey
            : $"{provider.ApiKeyPrefix} {provider.ApiKey}";
        requestMessage.Headers.TryAddWithoutValidation(headerName, headerValue);
    }

    private static string DecodeBodyAsText(byte[] bytes)
    {
        return bytes.Length == 0 ? string.Empty : Encoding.UTF8.GetString(bytes);
    }

    private static string? GetNullableString(MySqlDataReader reader, string columnName)
    {
        return reader.IsDBNull(reader.GetOrdinal(columnName))
            ? null
            : reader.GetString(columnName);
    }

    private static string SanitizePathSegment(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "default";
        }

        var builder = new StringBuilder(value.Length);
        var previousWasDash = false;
        foreach (var ch in value.Trim())
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(char.ToLowerInvariant(ch));
                previousWasDash = false;
                continue;
            }

            if (previousWasDash)
            {
                continue;
            }

            builder.Append('-');
            previousWasDash = true;
        }

        var sanitized = builder.ToString().Trim('-');
        return string.IsNullOrWhiteSpace(sanitized) ? "default" : sanitized;
    }

    private sealed record DialogueTurn(string Speaker, string Text);

    private sealed record WaveHeader(
        int FormatChunkOffset,
        int FormatChunkLength,
        int DataOffset,
        int DataLength);
}
