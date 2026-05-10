using System.Text.Json;
using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class WritingPracticeService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly OpenAiArticleService _openAiArticleService;

    public WritingPracticeService(MySqlConnectionFactory connectionFactory, OpenAiArticleService openAiArticleService)
    {
        _connectionFactory = connectionFactory;
        _openAiArticleService = openAiArticleService;
    }

    public async Task<WritingPracticeResponse> GenerateAsync(
        long userId,
        GenerateWritingPracticeRequest request,
        CancellationToken cancellationToken)
    {
        var difficulty = StudyGenerationOptions.NormalizeDifficultyLevel(request.DifficultyLevel);
        var wordCount = StudyGenerationOptions.NormalizeWritingWordCount(request.WordCount, difficulty);
        var topic = NormalizeNullable(request.Topic);
        var genre = NormalizeNullable(request.Genre);
        var generated = await _openAiArticleService.GenerateWritingPracticeAsync(
            userId,
            request.Prompt,
            topic,
            genre,
            difficulty,
            wordCount,
            cancellationToken);

        var writingId = await SavePracticeAsync(
            userId,
            generated,
            topic,
            genre,
            StudyGenerationOptions.ResolveLevelName(null, difficulty),
            difficulty,
            wordCount,
            DateTimeOffset.UtcNow,
            cancellationToken);

        return await GetAsync(userId, writingId, cancellationToken);
    }

    public async Task<IReadOnlyList<WritingPracticeSummaryResponse>> GetListAsync(long userId, int limit, CancellationToken cancellationToken)
    {
        var normalizedLimit = Math.Clamp(limit, 1, 200);
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT id, title, topic, genre, level_name, difficulty_level, word_count,
                   status, score, created_at, submitted_at
            FROM writing_practices
            WHERE user_id = @userId
            ORDER BY created_at DESC, id DESC
            LIMIT @limit
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@limit", normalizedLimit);

        var results = new List<WritingPracticeSummaryResponse>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new WritingPracticeSummaryResponse(
                reader.GetInt64("id"),
                reader.GetString("title"),
                GetNullableString(reader, "topic"),
                GetNullableString(reader, "genre"),
                reader.GetString("level_name"),
                reader.GetInt32("difficulty_level"),
                reader.GetInt32("word_count"),
                reader.GetString("status"),
                reader.IsDBNull(reader.GetOrdinal("score")) ? null : reader.GetInt32("score"),
                ToUtcOffset(reader.GetDateTime("created_at")),
                reader.IsDBNull(reader.GetOrdinal("submitted_at")) ? null : ToUtcOffset(reader.GetDateTime("submitted_at"))));
        }

        return results;
    }

    public async Task<WritingPracticeResponse> GetAsync(long userId, long writingId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var row = await GetRowAsync(connection, userId, writingId, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "Writing practice not found.");

        return ToResponse(row);
    }

    public async Task DeleteAsync(long userId, long writingId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            DELETE FROM writing_practices
            WHERE id = @writingId AND user_id = @userId
            """,
            connection);
        command.Parameters.AddWithValue("@writingId", writingId);
        command.Parameters.AddWithValue("@userId", userId);

        var affected = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affected == 0)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Writing practice not found.");
        }
    }

    public async Task<WritingPracticeResponse> SubmitAsync(
        long userId,
        long writingId,
        SubmitWritingPracticeRequest request,
        CancellationToken cancellationToken)
    {
        var essay = NormalizeEssay(request.Essay);
        var submittedSampleEssay = NormalizeLongOptional(request.SampleEssay, 12000) ?? rowSampleFallbackMarker;
        var submittedSampleTranslation = NormalizeLongOptional(request.SampleTranslation, 12000) ?? rowSampleFallbackMarker;
        var viewedSampleEssay = request.ViewedSampleEssay ?? false;
        var usedOtherReference = request.UsedOtherReference ?? false;
        var referenceNote = NormalizeLongOptional(request.ReferenceNote, 4000);
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var row = await GetRowAsync(connection, userId, writingId, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "Writing practice not found.");
        if (string.Equals(row.Status, "submitted", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException(StatusCodes.Status409Conflict, "This writing practice has already been submitted.");
        }

        submittedSampleEssay = submittedSampleEssay == rowSampleFallbackMarker ? row.SampleEssay : submittedSampleEssay;
        submittedSampleTranslation = submittedSampleTranslation == rowSampleFallbackMarker ? row.SampleTranslation : submittedSampleTranslation;

        var evaluation = await _openAiArticleService.EvaluateWritingPracticeAsync(
            userId,
            row.Title,
            row.Prompt,
            row.Requirements,
            submittedSampleEssay,
            submittedSampleTranslation,
            essay,
            viewedSampleEssay,
            usedOtherReference,
            referenceNote,
            row.DifficultyLevel,
            row.WordCount,
            cancellationToken);
        var submittedAt = DateTimeOffset.UtcNow;

        await using var command = new MySqlCommand(
            """
            UPDATE writing_practices
            SET status = 'submitted',
                user_essay = @userEssay,
                submitted_sample_essay = @submittedSampleEssay,
                submitted_sample_translation = @submittedSampleTranslation,
                viewed_sample_essay = @viewedSampleEssay,
                used_other_reference = @usedOtherReference,
                reference_note = @referenceNote,
                score = @score,
                overall_feedback = @overallFeedback,
                corrected_essay = @correctedEssay,
                error_json = @errorJson,
                evaluation_openai_response_id = @evaluationOpenAiResponseId,
                raw_evaluation_text = @rawEvaluationText,
                submitted_at = @submittedAt
            WHERE id = @writingId AND user_id = @userId
            """,
            connection);
        command.Parameters.AddWithValue("@userEssay", essay);
        command.Parameters.AddWithValue("@submittedSampleEssay", submittedSampleEssay);
        command.Parameters.AddWithValue("@submittedSampleTranslation", submittedSampleTranslation);
        command.Parameters.AddWithValue("@viewedSampleEssay", viewedSampleEssay);
        command.Parameters.AddWithValue("@usedOtherReference", usedOtherReference);
        command.Parameters.AddWithValue("@referenceNote", ToDbValue(referenceNote));
        command.Parameters.AddWithValue("@score", evaluation.Score);
        command.Parameters.AddWithValue("@overallFeedback", evaluation.OverallFeedback);
        command.Parameters.AddWithValue("@correctedEssay", evaluation.CorrectedEssay);
        command.Parameters.AddWithValue("@errorJson", JsonSerializer.Serialize(evaluation.Errors, JsonOptions));
        command.Parameters.AddWithValue("@evaluationOpenAiResponseId", ToDbValue(evaluation.OpenAiResponseId));
        command.Parameters.AddWithValue("@rawEvaluationText", evaluation.RawText);
        command.Parameters.AddWithValue("@submittedAt", submittedAt.UtcDateTime);
        command.Parameters.AddWithValue("@writingId", writingId);
        command.Parameters.AddWithValue("@userId", userId);
        await command.ExecuteNonQueryAsync(cancellationToken);

        return await GetAsync(userId, writingId, cancellationToken);
    }

    private async Task<long> SavePracticeAsync(
        long userId,
        GeneratedWritingPractice practice,
        string? topic,
        string? genre,
        string level,
        int difficulty,
        int wordCount,
        DateTimeOffset createdAt,
        CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            INSERT INTO writing_practices (
                user_id, title, topic, genre, level_name, difficulty_level, word_count,
                prompt_text, requirements, sample_essay, sample_translation, sample_analysis, status,
                openai_response_id, raw_openai_text, created_at)
            VALUES (
                @userId, @title, @topic, @genre, @levelName, @difficultyLevel, @wordCount,
                @promptText, @requirements, @sampleEssay, @sampleTranslation, @sampleAnalysis, 'draft',
                @openAiResponseId, @rawOpenAiText, @createdAt)
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@title", practice.Title);
        command.Parameters.AddWithValue("@topic", ToDbValue(topic));
        command.Parameters.AddWithValue("@genre", ToDbValue(genre));
        command.Parameters.AddWithValue("@levelName", level);
        command.Parameters.AddWithValue("@difficultyLevel", difficulty);
        command.Parameters.AddWithValue("@wordCount", wordCount);
        command.Parameters.AddWithValue("@promptText", practice.Prompt);
        command.Parameters.AddWithValue("@requirements", practice.Requirements);
        command.Parameters.AddWithValue("@sampleEssay", practice.SampleEssay);
        command.Parameters.AddWithValue("@sampleTranslation", practice.SampleTranslation);
        command.Parameters.AddWithValue("@sampleAnalysis", practice.SampleAnalysis);
        command.Parameters.AddWithValue("@openAiResponseId", ToDbValue(practice.OpenAiResponseId));
        command.Parameters.AddWithValue("@rawOpenAiText", practice.RawText);
        command.Parameters.AddWithValue("@createdAt", createdAt.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return command.LastInsertedId;
    }

    private static async Task<WritingPracticeRow?> GetRowAsync(
        MySqlConnection connection,
        long userId,
        long writingId,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT id, title, topic, genre, level_name, difficulty_level, word_count,
                   prompt_text, requirements, sample_essay, sample_translation, sample_analysis, status,
                   user_essay, submitted_sample_essay, submitted_sample_translation,
                   viewed_sample_essay, used_other_reference, reference_note,
                   score, overall_feedback, corrected_essay, error_json,
                   created_at, submitted_at
            FROM writing_practices
            WHERE id = @writingId AND user_id = @userId
            LIMIT 1
            """,
            connection);
        command.Parameters.AddWithValue("@writingId", writingId);
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new WritingPracticeRow(
            reader.GetInt64("id"),
            reader.GetString("title"),
            GetNullableString(reader, "topic"),
            GetNullableString(reader, "genre"),
            reader.GetString("level_name"),
            reader.GetInt32("difficulty_level"),
            reader.GetInt32("word_count"),
            reader.GetString("prompt_text"),
            reader.GetString("requirements"),
            reader.GetString("sample_essay"),
            GetNullableString(reader, "sample_translation") ?? string.Empty,
            reader.GetString("sample_analysis"),
            reader.GetString("status"),
            GetNullableString(reader, "user_essay"),
            GetNullableString(reader, "submitted_sample_essay"),
            GetNullableString(reader, "submitted_sample_translation"),
            !reader.IsDBNull(reader.GetOrdinal("viewed_sample_essay")) && reader.GetBoolean("viewed_sample_essay"),
            !reader.IsDBNull(reader.GetOrdinal("used_other_reference")) && reader.GetBoolean("used_other_reference"),
            GetNullableString(reader, "reference_note"),
            reader.IsDBNull(reader.GetOrdinal("score")) ? null : reader.GetInt32("score"),
            GetNullableString(reader, "overall_feedback"),
            GetNullableString(reader, "corrected_essay"),
            ParseErrors(GetNullableString(reader, "error_json")),
            ToUtcOffset(reader.GetDateTime("created_at")),
            reader.IsDBNull(reader.GetOrdinal("submitted_at")) ? null : ToUtcOffset(reader.GetDateTime("submitted_at")));
    }

    private static WritingPracticeResponse ToResponse(WritingPracticeRow row)
    {
        return new WritingPracticeResponse(
            row.WritingId,
            row.Title,
            row.Topic,
            row.Genre,
            row.Level,
            row.DifficultyLevel,
            row.WordCount,
            row.Prompt,
            row.Requirements,
            row.SampleEssay,
            row.SampleTranslation,
            row.SampleAnalysis,
            row.Status,
            row.UserEssay,
            row.SubmittedSampleEssay,
            row.SubmittedSampleTranslation,
            row.ViewedSampleEssay,
            row.UsedOtherReference,
            row.ReferenceNote,
            row.Score,
            row.OverallFeedback,
            row.CorrectedEssay,
            row.Errors.Select(static item => new WritingErrorResponse(
                item.OrderIndex,
                item.ErrorType,
                item.Original,
                item.Correction,
                item.Explanation)).ToArray(),
            row.CreatedAt,
            row.SubmittedAt);
    }

    private static IReadOnlyList<WritingErrorItem> ParseErrors(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<WritingErrorItem>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string NormalizeEssay(string? essay)
    {
        var value = essay?.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Essay is required.");
        }

        if (value.Length > 12000)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Essay is too long.");
        }

        return value;
    }

    private const string rowSampleFallbackMarker = "\u0000__use_saved_sample__";

    private static string? NormalizeLongOptional(string? value, int maxLength)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return null;
        }

        if (normalized.Length > maxLength)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Submitted reference text is too long.");
        }

        return normalized;
    }

    private static string? NormalizeNullable(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static object ToDbValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? DBNull.Value : value;
    }

    private static string? GetNullableString(MySqlDataReader reader, string columnName)
    {
        return reader.IsDBNull(reader.GetOrdinal(columnName))
            ? null
            : reader.GetString(columnName);
    }

    private static DateTimeOffset ToUtcOffset(DateTime value)
    {
        return new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc));
    }

    private sealed record WritingPracticeRow(
        long WritingId,
        string Title,
        string? Topic,
        string? Genre,
        string Level,
        int DifficultyLevel,
        int WordCount,
        string Prompt,
        string Requirements,
        string SampleEssay,
        string SampleTranslation,
        string SampleAnalysis,
        string Status,
        string? UserEssay,
        string? SubmittedSampleEssay,
        string? SubmittedSampleTranslation,
        bool ViewedSampleEssay,
        bool UsedOtherReference,
        string? ReferenceNote,
        int? Score,
        string? OverallFeedback,
        string? CorrectedEssay,
        IReadOnlyList<WritingErrorItem> Errors,
        DateTimeOffset CreatedAt,
        DateTimeOffset? SubmittedAt);
}
