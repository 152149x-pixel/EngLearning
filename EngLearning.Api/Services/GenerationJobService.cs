using System.Text.Json;
using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class GenerationJobService
{
    public const string ArticlePreview = "article_preview";
    public const string AiPractice = "ai_practice";
    public const string ListeningPractice = "listening_practice";
    public const string WritingPractice = "writing_practice";
    public const string SpeechAudio = "speech_audio";
    public const string WordAiSelect = "word_ai_select";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly GenerationJobQueue _queue;
    private readonly ArticleService _articleService;
    private readonly AiPracticeService _aiPracticeService;
    private readonly ListeningPracticeService _listeningPracticeService;
    private readonly WritingPracticeService _writingPracticeService;
    private readonly SpeechService _speechService;
    private readonly WordLibraryService _wordLibraryService;

    public GenerationJobService(
        MySqlConnectionFactory connectionFactory,
        GenerationJobQueue queue,
        ArticleService articleService,
        AiPracticeService aiPracticeService,
        ListeningPracticeService listeningPracticeService,
        WritingPracticeService writingPracticeService,
        SpeechService speechService,
        WordLibraryService wordLibraryService)
    {
        _connectionFactory = connectionFactory;
        _queue = queue;
        _articleService = articleService;
        _aiPracticeService = aiPracticeService;
        _listeningPracticeService = listeningPracticeService;
        _writingPracticeService = writingPracticeService;
        _speechService = speechService;
        _wordLibraryService = wordLibraryService;
    }

    public Task<GenerationJobAcceptedResponse> EnqueueArticlePreviewAsync(long userId, GenerateArticleRequest request, CancellationToken cancellationToken)
    {
        return EnqueueAsync(userId, ArticlePreview, BuildArticleTitle(request), request, cancellationToken);
    }

    public Task<GenerationJobAcceptedResponse> EnqueueAiPracticeAsync(long userId, GenerateAiPracticeRequest request, CancellationToken cancellationToken)
    {
        return EnqueueAsync(userId, AiPractice, BuildPracticeTitle(request), request, cancellationToken);
    }

    public Task<GenerationJobAcceptedResponse> EnqueueListeningPracticeAsync(long userId, GenerateListeningPracticeRequest request, CancellationToken cancellationToken)
    {
        return EnqueueAsync(userId, ListeningPractice, BuildListeningTitle(request), request, cancellationToken);
    }

    public Task<GenerationJobAcceptedResponse> EnqueueWritingPracticeAsync(long userId, GenerateWritingPracticeRequest request, CancellationToken cancellationToken)
    {
        return EnqueueAsync(userId, WritingPractice, BuildWritingTitle(request), request, cancellationToken);
    }

    public Task<GenerateArticleResponse> GenerateArticlePreviewLoggedAsync(long userId, GenerateArticleRequest request, CancellationToken cancellationToken)
    {
        return RunImmediateAsync(
            userId,
            ArticlePreview,
            BuildArticleTitle(request),
            request,
            async token =>
            {
                var result = await _articleService.PreviewGenerateAsync(userId, request, token);
                return (result, "article_preview", (long?)null);
            },
            cancellationToken);
    }

    public Task<AiPracticeResponse> GenerateAiPracticeLoggedAsync(long userId, GenerateAiPracticeRequest request, CancellationToken cancellationToken)
    {
        return RunImmediateAsync(
            userId,
            AiPractice,
            BuildPracticeTitle(request),
            request,
            async token =>
            {
                var result = await _aiPracticeService.GenerateAsync(userId, request, token);
                return (result, "ai_practice", (long?)result.PracticeId);
            },
            cancellationToken);
    }

    public Task<ListeningPracticeResponse> GenerateListeningPracticeLoggedAsync(long userId, GenerateListeningPracticeRequest request, CancellationToken cancellationToken)
    {
        return RunImmediateAsync(
            userId,
            ListeningPractice,
            BuildListeningTitle(request),
            request,
            async token =>
            {
                var result = await _listeningPracticeService.GenerateAsync(userId, request, token);
                return (result, "listening_practice", (long?)result.ListeningId);
            },
            cancellationToken);
    }

    public Task<WritingPracticeResponse> GenerateWritingPracticeLoggedAsync(long userId, GenerateWritingPracticeRequest request, CancellationToken cancellationToken)
    {
        return RunImmediateAsync(
            userId,
            WritingPractice,
            BuildWritingTitle(request),
            request,
            async token =>
            {
                var result = await _writingPracticeService.GenerateAsync(userId, request, token);
                return (result, "writing_practice", (long?)result.WritingId);
            },
            cancellationToken);
    }

    public Task<SpeechResponse> GenerateSpeechLoggedAsync(long userId, GenerateSpeechRequest request, CancellationToken cancellationToken)
    {
        return RunImmediateAsync(
            userId,
            SpeechAudio,
            BuildSpeechTitle(request),
            request,
            async token =>
            {
                var result = await _speechService.GenerateSpeechAsync(userId, request, token);
                return (result, "speech_audio", (long?)result.Id);
            },
            cancellationToken);
    }

    public Task<AiSelectWordsResponse> PreviewAiSelectWordsLoggedAsync(long userId, long libraryId, AiSelectWordsRequest request, CancellationToken cancellationToken)
    {
        var payload = new { libraryId, request };
        return RunImmediateAsync(
            userId,
            WordAiSelect,
            BuildWordAiSelectTitle(libraryId, request),
            payload,
            async token =>
            {
                var result = await _wordLibraryService.PreviewAiSelectWordsAsync(userId, libraryId, request, token);
                return (result, "word_ai_select", (long?)result.LibraryId);
            },
            cancellationToken);
    }

    public async Task<IReadOnlyList<GenerationJobSummaryResponse>> GetListAsync(
        long userId,
        string? jobType,
        string? status,
        int limit,
        CancellationToken cancellationToken)
    {
        var normalizedLimit = Math.Clamp(limit, 1, 200);
        var filters = new List<string> { "user_id = @userId" };
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@limit", normalizedLimit);

        if (!string.IsNullOrWhiteSpace(jobType))
        {
            filters.Add("job_type = @jobType");
            command.Parameters.AddWithValue("@jobType", NormalizeJobType(jobType));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            filters.Add("status = @status");
            command.Parameters.AddWithValue("@status", NormalizeStatus(status));
        }

        command.CommandText =
            $"""
            SELECT id, job_type, status, title, result_resource_type, result_resource_id,
                   error_message, created_at, started_at, completed_at
            FROM generation_jobs
            WHERE {string.Join(" AND ", filters)}
            ORDER BY created_at DESC, id DESC
            LIMIT @limit
            """;

        var results = new List<GenerationJobSummaryResponse>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(ToSummary(reader));
        }

        return results;
    }

    public async Task<GenerationJobDetailResponse> GetAsync(long userId, long jobId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT id, job_type, status, title, request_payload_json, result_payload_json,
                   result_resource_type, result_resource_id, error_message,
                   created_at, started_at, completed_at
            FROM generation_jobs
            WHERE id = @jobId AND user_id = @userId
            LIMIT 1
            """,
            connection);
        command.Parameters.AddWithValue("@jobId", jobId);
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new AppException(StatusCodes.Status404NotFound, "Generation job not found.");
        }

        return ToDetail(reader);
    }

    public async Task RequeueUnfinishedJobsAsync(CancellationToken cancellationToken)
    {
        var jobIds = new List<long>();
        await using (var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken))
        {
            await using (var resetCommand = new MySqlCommand(
                "UPDATE generation_jobs SET status = 'queued', started_at = NULL WHERE status IN ('queued', 'running')",
                connection))
            {
                await resetCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await using var command = new MySqlCommand(
                "SELECT id FROM generation_jobs WHERE status = 'queued' ORDER BY created_at, id",
                connection);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                jobIds.Add(reader.GetInt64("id"));
            }
        }

        foreach (var jobId in jobIds)
        {
            await _queue.EnqueueAsync(jobId, cancellationToken);
        }
    }

    public async Task RunJobAsync(long jobId, CancellationToken cancellationToken)
    {
        var job = await TryStartAsync(jobId, cancellationToken);
        if (job is null)
        {
            return;
        }

        try
        {
            var (payload, resourceType, resourceId) = await ExecuteAsync(job, cancellationToken);
            await MarkSucceededAsync(job.Id, payload, resourceType, resourceId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            await MarkFailedAsync(job.Id, exception, CancellationToken.None);
        }
    }

    private async Task<GenerationJobAcceptedResponse> EnqueueAsync<TRequest>(
        long userId,
        string jobType,
        string title,
        TRequest request,
        CancellationToken cancellationToken)
    {
        var createdAt = DateTimeOffset.UtcNow;
        var requestJson = JsonSerializer.Serialize(request, JsonOptions);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            INSERT INTO generation_jobs (
                user_id, job_type, status, title, request_payload_json, created_at)
            VALUES (
                @userId, @jobType, 'queued', @title, @requestPayloadJson, @createdAt)
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@jobType", jobType);
        command.Parameters.AddWithValue("@title", title);
        command.Parameters.AddWithValue("@requestPayloadJson", requestJson);
        command.Parameters.AddWithValue("@createdAt", createdAt.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var jobId = command.LastInsertedId;
        await _queue.EnqueueAsync(jobId, cancellationToken);
        return new GenerationJobAcceptedResponse(jobId, jobType, "queued", title, createdAt);
    }

    private async Task<TResult> RunImmediateAsync<TRequest, TResult>(
        long userId,
        string jobType,
        string title,
        TRequest request,
        Func<CancellationToken, Task<(TResult Result, string? ResourceType, long? ResourceId)>> execute,
        CancellationToken cancellationToken)
    {
        var jobId = await CreateRunningJobAsync(userId, jobType, title, request, cancellationToken);

        try
        {
            var (result, resourceType, resourceId) = await execute(cancellationToken);
            await MarkSucceededAsync(jobId, result!, resourceType, resourceId, CancellationToken.None);
            return result;
        }
        catch (Exception exception)
        {
            await MarkFailedAsync(jobId, exception, CancellationToken.None);
            throw;
        }
    }

    private async Task<long> CreateRunningJobAsync<TRequest>(
        long userId,
        string jobType,
        string title,
        TRequest request,
        CancellationToken cancellationToken)
    {
        var createdAt = DateTimeOffset.UtcNow;
        var requestJson = JsonSerializer.Serialize(request, JsonOptions);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            INSERT INTO generation_jobs (
                user_id, job_type, status, title, request_payload_json, created_at, started_at)
            VALUES (
                @userId, @jobType, 'running', @title, @requestPayloadJson, @createdAt, @startedAt)
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@jobType", jobType);
        command.Parameters.AddWithValue("@title", title);
        command.Parameters.AddWithValue("@requestPayloadJson", requestJson);
        command.Parameters.AddWithValue("@createdAt", createdAt.UtcDateTime);
        command.Parameters.AddWithValue("@startedAt", createdAt.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);

        return command.LastInsertedId;
    }

    private async Task<GenerationJobRow?> TryStartAsync(long jobId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var updateCommand = new MySqlCommand(
            """
            UPDATE generation_jobs
            SET status = 'running', started_at = COALESCE(started_at, @startedAt), error_message = NULL
            WHERE id = @jobId AND status = 'queued'
            """,
            connection,
            transaction))
        {
            updateCommand.Parameters.AddWithValue("@jobId", jobId);
            updateCommand.Parameters.AddWithValue("@startedAt", DateTimeOffset.UtcNow.UtcDateTime);
            var affected = await updateCommand.ExecuteNonQueryAsync(cancellationToken);
            if (affected == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return null;
            }
        }

        await using var selectCommand = new MySqlCommand(
            """
            SELECT id, user_id, job_type, request_payload_json
            FROM generation_jobs
            WHERE id = @jobId
            LIMIT 1
            """,
            connection,
            transaction);
        selectCommand.Parameters.AddWithValue("@jobId", jobId);

        await using var reader = await selectCommand.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var row = new GenerationJobRow(
            reader.GetInt64("id"),
            reader.GetInt64("user_id"),
            reader.GetString("job_type"),
            reader.GetString("request_payload_json"));
        await reader.DisposeAsync();
        await transaction.CommitAsync(cancellationToken);
        return row;
    }

    private async Task<(object Payload, string? ResourceType, long? ResourceId)> ExecuteAsync(GenerationJobRow job, CancellationToken cancellationToken)
    {
        return job.JobType switch
        {
            ArticlePreview => await ExecuteArticlePreviewAsync(job, cancellationToken),
            AiPractice => await ExecuteAiPracticeAsync(job, cancellationToken),
            ListeningPractice => await ExecuteListeningPracticeAsync(job, cancellationToken),
            WritingPractice => await ExecuteWritingPracticeAsync(job, cancellationToken),
            _ => throw new AppException(StatusCodes.Status400BadRequest, $"Unsupported generation job type: {job.JobType}")
        };
    }

    private async Task<(object Payload, string? ResourceType, long? ResourceId)> ExecuteArticlePreviewAsync(GenerationJobRow job, CancellationToken cancellationToken)
    {
        var request = DeserializeRequest<GenerateArticleRequest>(job.RequestPayloadJson);
        var result = await _articleService.PreviewGenerateAsync(job.UserId, request, cancellationToken);
        return (result, "article_preview", null);
    }

    private async Task<(object Payload, string? ResourceType, long? ResourceId)> ExecuteAiPracticeAsync(GenerationJobRow job, CancellationToken cancellationToken)
    {
        var request = DeserializeRequest<GenerateAiPracticeRequest>(job.RequestPayloadJson);
        var result = await _aiPracticeService.GenerateAsync(job.UserId, request, cancellationToken);
        return (result, "ai_practice", result.PracticeId);
    }

    private async Task<(object Payload, string? ResourceType, long? ResourceId)> ExecuteListeningPracticeAsync(GenerationJobRow job, CancellationToken cancellationToken)
    {
        var request = DeserializeRequest<GenerateListeningPracticeRequest>(job.RequestPayloadJson);
        var result = await _listeningPracticeService.GenerateAsync(job.UserId, request, cancellationToken);
        return (result, "listening_practice", result.ListeningId);
    }

    private async Task<(object Payload, string? ResourceType, long? ResourceId)> ExecuteWritingPracticeAsync(GenerationJobRow job, CancellationToken cancellationToken)
    {
        var request = DeserializeRequest<GenerateWritingPracticeRequest>(job.RequestPayloadJson);
        var result = await _writingPracticeService.GenerateAsync(job.UserId, request, cancellationToken);
        return (result, "writing_practice", result.WritingId);
    }

    private async Task MarkSucceededAsync(
        long jobId,
        object payload,
        string? resourceType,
        long? resourceId,
        CancellationToken cancellationToken)
    {
        var completedAt = DateTimeOffset.UtcNow;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            UPDATE generation_jobs
            SET status = 'succeeded',
                result_payload_json = @resultPayloadJson,
                result_resource_type = @resultResourceType,
                result_resource_id = @resultResourceId,
                completed_at = @completedAt
            WHERE id = @jobId
            """,
            connection);
        command.Parameters.AddWithValue("@jobId", jobId);
        command.Parameters.AddWithValue("@resultPayloadJson", JsonSerializer.Serialize(payload, JsonOptions));
        command.Parameters.AddWithValue("@resultResourceType", ToDbValue(resourceType));
        command.Parameters.AddWithValue("@resultResourceId", resourceId ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("@completedAt", completedAt.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task MarkFailedAsync(long jobId, Exception exception, CancellationToken cancellationToken)
    {
        var completedAt = DateTimeOffset.UtcNow;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            UPDATE generation_jobs
            SET status = 'failed',
                error_message = @errorMessage,
                completed_at = @completedAt
            WHERE id = @jobId
            """,
            connection);
        command.Parameters.AddWithValue("@jobId", jobId);
        command.Parameters.AddWithValue("@errorMessage", Truncate(exception.Message, 2000));
        command.Parameters.AddWithValue("@completedAt", completedAt.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static TRequest DeserializeRequest<TRequest>(string json)
    {
        return JsonSerializer.Deserialize<TRequest>(json, JsonOptions)
            ?? throw new AppException(StatusCodes.Status400BadRequest, "Generation job request payload is invalid.");
    }

    private static GenerationJobSummaryResponse ToSummary(MySqlDataReader reader)
    {
        var createdAt = ToUtcOffset(reader.GetDateTime("created_at"));
        DateTimeOffset? startedAt = reader.IsDBNull(reader.GetOrdinal("started_at")) ? null : ToUtcOffset(reader.GetDateTime("started_at"));
        DateTimeOffset? completedAt = reader.IsDBNull(reader.GetOrdinal("completed_at")) ? null : ToUtcOffset(reader.GetDateTime("completed_at"));
        return new GenerationJobSummaryResponse(
            reader.GetInt64("id"),
            reader.GetString("job_type"),
            reader.GetString("status"),
            GetNullableString(reader, "title"),
            GetNullableString(reader, "result_resource_type"),
            reader.IsDBNull(reader.GetOrdinal("result_resource_id")) ? null : reader.GetInt64("result_resource_id"),
            GetNullableString(reader, "error_message"),
            createdAt,
            startedAt,
            completedAt,
            CalculateDurationMs(startedAt, completedAt));
    }

    private static GenerationJobDetailResponse ToDetail(MySqlDataReader reader)
    {
        var createdAt = ToUtcOffset(reader.GetDateTime("created_at"));
        DateTimeOffset? startedAt = reader.IsDBNull(reader.GetOrdinal("started_at")) ? null : ToUtcOffset(reader.GetDateTime("started_at"));
        DateTimeOffset? completedAt = reader.IsDBNull(reader.GetOrdinal("completed_at")) ? null : ToUtcOffset(reader.GetDateTime("completed_at"));
        return new GenerationJobDetailResponse(
            reader.GetInt64("id"),
            reader.GetString("job_type"),
            reader.GetString("status"),
            GetNullableString(reader, "title"),
            GetNullableString(reader, "result_resource_type"),
            reader.IsDBNull(reader.GetOrdinal("result_resource_id")) ? null : reader.GetInt64("result_resource_id"),
            GetNullableString(reader, "error_message"),
            ParseJson(GetNullableString(reader, "request_payload_json")),
            ParseJson(GetNullableString(reader, "result_payload_json")),
            createdAt,
            startedAt,
            completedAt,
            CalculateDurationMs(startedAt, completedAt));
    }

    private static JsonElement? ParseJson(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        using var document = JsonDocument.Parse(value);
        return document.RootElement.Clone();
    }

    private static string NormalizeJobType(string value)
    {
        return value.Trim().ToLowerInvariant().Replace('-', '_');
    }

    private static string NormalizeStatus(string value)
    {
        return value.Trim().ToLowerInvariant();
    }

    private static string BuildArticleTitle(GenerateArticleRequest request)
    {
        return BuildTitle("Article preview", request.Topic, request.Genre);
    }

    private static string BuildPracticeTitle(GenerateAiPracticeRequest request)
    {
        return BuildTitle($"{StudyGenerationOptions.NormalizePracticeType(request.PracticeType)} practice", request.Topic, request.Genre);
    }

    private static string BuildListeningTitle(GenerateListeningPracticeRequest request)
    {
        return BuildTitle($"{StudyGenerationOptions.NormalizeListeningContentType(request.ContentType)} listening", request.Topic, request.Genre);
    }

    private static string BuildWritingTitle(GenerateWritingPracticeRequest request)
    {
        return BuildTitle("Writing practice", request.Topic ?? request.Prompt, request.Genre);
    }

    private static string BuildSpeechTitle(GenerateSpeechRequest request)
    {
        var source = !string.IsNullOrWhiteSpace(request.SourceKind)
            ? request.SourceKind
            : request.ArticleId.HasValue
                ? $"article #{request.ArticleId.Value}"
                : "custom text";
        var voice = !string.IsNullOrWhiteSpace(request.Voice) ? $" / {request.Voice.Trim()}" : string.Empty;
        return Truncate($"Speech audio: {source}{voice}", 180);
    }

    private static string BuildWordAiSelectTitle(long libraryId, AiSelectWordsRequest request)
    {
        var baseTitle = $"Word AI select: library #{libraryId}";
        if (!string.IsNullOrWhiteSpace(request.Topic))
        {
            return Truncate($"{baseTitle}: {request.Topic.Trim()}", 180);
        }

        if (!string.IsNullOrWhiteSpace(request.Genre))
        {
            return Truncate($"{baseTitle}: {request.Genre.Trim()}", 180);
        }

        return Truncate($"{baseTitle}: {request.Count} words", 180);
    }

    private static string BuildTitle(string prefix, string? topic, string? genre)
    {
        var suffix = !string.IsNullOrWhiteSpace(topic)
            ? topic.Trim()
            : !string.IsNullOrWhiteSpace(genre)
                ? genre.Trim()
                : "AI generation";
        return Truncate($"{prefix}: {suffix}", 180);
    }

    private static long? CalculateDurationMs(DateTimeOffset? startedAt, DateTimeOffset? completedAt)
    {
        if (!startedAt.HasValue || !completedAt.HasValue)
        {
            return null;
        }

        return Math.Max(0, (long)(completedAt.Value - startedAt.Value).TotalMilliseconds);
    }

    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }

    private static DateTimeOffset ToUtcOffset(DateTime value)
    {
        return new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc));
    }

    private static string? GetNullableString(MySqlDataReader reader, string columnName)
    {
        return reader.IsDBNull(reader.GetOrdinal(columnName)) ? null : reader.GetString(columnName);
    }

    private static object ToDbValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? DBNull.Value : value;
    }

    private sealed record GenerationJobRow(
        long Id,
        long UserId,
        string JobType,
        string RequestPayloadJson);
}
