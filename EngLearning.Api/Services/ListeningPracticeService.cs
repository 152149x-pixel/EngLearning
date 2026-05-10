using System.Text.Json;
using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class ListeningPracticeService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly OpenAiArticleService _openAiArticleService;
    private readonly SpeechService _speechService;

    public ListeningPracticeService(
        MySqlConnectionFactory connectionFactory,
        OpenAiArticleService openAiArticleService,
        SpeechService speechService)
    {
        _connectionFactory = connectionFactory;
        _openAiArticleService = openAiArticleService;
        _speechService = speechService;
    }

    public async Task<ListeningPracticeResponse> GenerateAsync(
        long userId,
        GenerateListeningPracticeRequest request,
        CancellationToken cancellationToken)
    {
        var contentType = StudyGenerationOptions.NormalizeListeningContentType(request.ContentType);
        var materialDifficulty = StudyGenerationOptions.NormalizeDifficultyLevel(request.MaterialDifficultyLevel);
        var questionDifficulty = StudyGenerationOptions.NormalizeDifficultyLevel(request.QuestionDifficultyLevel ?? materialDifficulty);
        var questionCount = request.GenerateQuestions == false
            ? 0
            : StudyGenerationOptions.NormalizePracticeQuestionCount(request.QuestionCount);
        var generateQuestions = request.GenerateQuestions != false;
        var topic = NormalizeNullable(request.Topic);
        var genre = NormalizeNullable(request.Genre);

        var generated = await _openAiArticleService.GenerateListeningPracticeAsync(
            userId,
            contentType,
            topic,
            genre,
            materialDifficulty,
            questionDifficulty,
            questionCount,
            generateQuestions,
            cancellationToken);

        var speechSourceKind = contentType == StudyGenerationOptions.Dialogue
            ? "dialogue"
            : "listening";
        var speech = await _speechService.GenerateSpeechAsync(
            userId,
            new GenerateSpeechRequest(
                null,
                generated.Content,
                speechSourceKind,
                request.ProviderId,
                request.Voice,
                request.ResponseFormat,
                request.Speed,
                request.Instructions),
            cancellationToken);

        var listeningId = await SaveAsync(
            userId,
            generated,
            topic,
            genre,
            StudyGenerationOptions.ResolveLevelName(null, materialDifficulty),
            materialDifficulty,
            StudyGenerationOptions.ResolveLevelName(null, questionDifficulty),
            questionDifficulty,
            speech,
            DateTimeOffset.UtcNow,
            cancellationToken);

        return await GetAsync(userId, listeningId, cancellationToken);
    }

    public async Task<IReadOnlyList<ListeningPracticeSummaryResponse>> GetListAsync(long userId, int limit, CancellationToken cancellationToken)
    {
        var normalizedLimit = Math.Clamp(limit, 1, 200);
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT id, title, content_type, topic, genre, material_level_name, material_difficulty_level,
                   question_level_name, question_difficulty_level, status, question_count, score, correct_count,
                   audio_url, created_at, submitted_at
            FROM listening_practices
            WHERE user_id = @userId
            ORDER BY created_at DESC, id DESC
            LIMIT @limit
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@limit", normalizedLimit);

        var results = new List<ListeningPracticeSummaryResponse>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new ListeningPracticeSummaryResponse(
                reader.GetInt64("id"),
                reader.GetString("title"),
                reader.GetString("content_type"),
                GetNullableString(reader, "topic"),
                GetNullableString(reader, "genre"),
                reader.GetString("material_level_name"),
                reader.GetInt32("material_difficulty_level"),
                reader.GetString("question_level_name"),
                reader.GetInt32("question_difficulty_level"),
                reader.GetString("status"),
                reader.GetInt32("question_count"),
                reader.IsDBNull(reader.GetOrdinal("score")) ? null : reader.GetInt32("score"),
                reader.IsDBNull(reader.GetOrdinal("correct_count")) ? null : reader.GetInt32("correct_count"),
                reader.GetString("audio_url"),
                ToUtcOffset(reader.GetDateTime("created_at")),
                reader.IsDBNull(reader.GetOrdinal("submitted_at")) ? null : ToUtcOffset(reader.GetDateTime("submitted_at"))));
        }

        return results;
    }

    public async Task<ListeningPracticeResponse> GetAsync(long userId, long listeningId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var header = await GetHeaderAsync(connection, null, userId, listeningId, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "Listening practice not found.");
        var questions = await GetQuestionRowsAsync(connection, null, listeningId, cancellationToken);

        return new ListeningPracticeResponse(
            header.ListeningId,
            header.Title,
            header.ContentType,
            header.Topic,
            header.Genre,
            header.MaterialLevel,
            header.MaterialDifficultyLevel,
            header.QuestionLevel,
            header.QuestionDifficultyLevel,
            header.Content,
            header.Translation,
            header.Status,
            header.QuestionCount,
            header.Score,
            header.CorrectCount,
            header.AudioId,
            header.AudioUrl,
            header.AudioContentType,
            header.AudioCached,
            header.CreatedAt,
            header.SubmittedAt,
            questions.Select(ToQuestionResponse).ToArray());
    }

    public async Task DeleteAsync(long userId, long listeningId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            DELETE FROM listening_practices
            WHERE id = @listeningId AND user_id = @userId
            """,
            connection);
        command.Parameters.AddWithValue("@listeningId", listeningId);
        command.Parameters.AddWithValue("@userId", userId);

        var affected = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affected == 0)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Listening practice not found.");
        }
    }

    public async Task<SubmitListeningPracticeResponse> SubmitAsync(
        long userId,
        long listeningId,
        SubmitListeningPracticeRequest request,
        CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        ListeningHeaderRow? header = null;
        List<ListeningQuestionRow>? questions = null;
        var submittedAt = DateTimeOffset.UtcNow;
        var correctCount = 0;
        var score = 0;

        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            try
            {
                header = await GetHeaderAsync(connection, transaction, userId, listeningId, cancellationToken)
                    ?? throw new AppException(StatusCodes.Status404NotFound, "Listening practice not found.");
                if (string.Equals(header.Status, "submitted", StringComparison.OrdinalIgnoreCase))
                {
                    throw new AppException(StatusCodes.Status409Conflict, "This listening practice has already been submitted.");
                }

                questions = await GetQuestionRowsAsync(connection, transaction, listeningId, cancellationToken);
                if (questions.Count == 0)
                {
                    throw new AppException(StatusCodes.Status400BadRequest, "This listening practice has no questions to submit.");
                }

                var answerMap = (request.Answers ?? []).ToDictionary(static item => item.QuestionId, static item => item.SelectedIndex);
                foreach (var question in questions)
                {
                    answerMap.TryGetValue(question.Id, out var selectedIndex);
                    int? selected = answerMap.ContainsKey(question.Id) ? selectedIndex : null;
                    if (selected.HasValue && (selected.Value < 0 || selected.Value >= question.Options.Count))
                    {
                        throw new AppException(StatusCodes.Status400BadRequest, $"Invalid selectedIndex for question {question.Id}.");
                    }

                    var isCorrect = selected.HasValue && selected.Value == question.CorrectIndex;
                    await using var updateQuestionCommand = new MySqlCommand(
                        """
                        UPDATE listening_practice_questions
                        SET selected_index = @selectedIndex, is_correct = @isCorrect
                        WHERE id = @questionId
                        """,
                        connection,
                        transaction);
                    updateQuestionCommand.Parameters.AddWithValue("@selectedIndex", selected ?? (object)DBNull.Value);
                    updateQuestionCommand.Parameters.AddWithValue("@isCorrect", selected.HasValue ? isCorrect : (object)DBNull.Value);
                    updateQuestionCommand.Parameters.AddWithValue("@questionId", question.Id);
                    await updateQuestionCommand.ExecuteNonQueryAsync(cancellationToken);

                    question.SelectedIndex = selected;
                    question.IsCorrect = isCorrect;
                }

                correctCount = questions.Count(static question => question.IsCorrect);
                score = (int)Math.Round(correctCount * 100.0 / questions.Count, MidpointRounding.AwayFromZero);

                await using var updatePracticeCommand = new MySqlCommand(
                    """
                    UPDATE listening_practices
                    SET status = 'submitted',
                        correct_count = @correctCount,
                        score = @score,
                        submitted_at = @submittedAt
                    WHERE id = @listeningId
                    """,
                    connection,
                    transaction);
                updatePracticeCommand.Parameters.AddWithValue("@correctCount", correctCount);
                updatePracticeCommand.Parameters.AddWithValue("@score", score);
                updatePracticeCommand.Parameters.AddWithValue("@submittedAt", submittedAt.UtcDateTime);
                updatePracticeCommand.Parameters.AddWithValue("@listeningId", listeningId);
                await updatePracticeCommand.ExecuteNonQueryAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        return new SubmitListeningPracticeResponse(
            header!.ListeningId,
            header.Title,
            header.ContentType,
            header.Topic,
            header.Genre,
            header.MaterialLevel,
            header.MaterialDifficultyLevel,
            header.QuestionLevel,
            header.QuestionDifficultyLevel,
            header.Content,
            header.Translation,
            "submitted",
            questions!.Count,
            correctCount,
            score,
            header.AudioId,
            header.AudioUrl,
            header.AudioContentType,
            submittedAt,
            questions.Select(ToQuestionResultResponse).ToArray());
    }

    private async Task<long> SaveAsync(
        long userId,
        GeneratedListeningPractice practice,
        string? topic,
        string? genre,
        string materialLevel,
        int materialDifficulty,
        string questionLevel,
        int questionDifficulty,
        SpeechResponse speech,
        DateTimeOffset createdAt,
        CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await using var practiceCommand = new MySqlCommand(
                """
                INSERT INTO listening_practices (
                    user_id, title, content_type, topic, genre, material_level_name, material_difficulty_level,
                    question_level_name, question_difficulty_level, content, translation, status, question_count,
                    audio_id, audio_url, audio_content_type, audio_cached, openai_response_id, raw_openai_text, created_at)
                VALUES (
                    @userId, @title, @contentType, @topic, @genre, @materialLevelName, @materialDifficultyLevel,
                    @questionLevelName, @questionDifficultyLevel, @content, @translation, 'draft', @questionCount,
                    @audioId, @audioUrl, @audioContentType, @audioCached, @openAiResponseId, @rawOpenAiText, @createdAt)
                """,
                connection,
                transaction);
            practiceCommand.Parameters.AddWithValue("@userId", userId);
            practiceCommand.Parameters.AddWithValue("@title", practice.Title);
            practiceCommand.Parameters.AddWithValue("@contentType", practice.ContentType);
            practiceCommand.Parameters.AddWithValue("@topic", ToDbValue(topic));
            practiceCommand.Parameters.AddWithValue("@genre", ToDbValue(genre));
            practiceCommand.Parameters.AddWithValue("@materialLevelName", materialLevel);
            practiceCommand.Parameters.AddWithValue("@materialDifficultyLevel", materialDifficulty);
            practiceCommand.Parameters.AddWithValue("@questionLevelName", questionLevel);
            practiceCommand.Parameters.AddWithValue("@questionDifficultyLevel", questionDifficulty);
            practiceCommand.Parameters.AddWithValue("@content", practice.Content);
            practiceCommand.Parameters.AddWithValue("@translation", practice.Translation);
            practiceCommand.Parameters.AddWithValue("@questionCount", practice.Questions.Count);
            practiceCommand.Parameters.AddWithValue("@audioId", speech.Id);
            practiceCommand.Parameters.AddWithValue("@audioUrl", speech.Url);
            practiceCommand.Parameters.AddWithValue("@audioContentType", speech.ContentType);
            practiceCommand.Parameters.AddWithValue("@audioCached", speech.Cached);
            practiceCommand.Parameters.AddWithValue("@openAiResponseId", ToDbValue(practice.OpenAiResponseId));
            practiceCommand.Parameters.AddWithValue("@rawOpenAiText", practice.RawText);
            practiceCommand.Parameters.AddWithValue("@createdAt", createdAt.UtcDateTime);
            await practiceCommand.ExecuteNonQueryAsync(cancellationToken);
            var listeningId = practiceCommand.LastInsertedId;

            foreach (var question in practice.Questions)
            {
                await using var command = new MySqlCommand(
                    """
                    INSERT INTO listening_practice_questions (
                        listening_id, order_index, question_type, prompt_text, options_json,
                        correct_index, explanation, created_at)
                    VALUES (
                        @listeningId, @orderIndex, @questionType, @promptText, @optionsJson,
                        @correctIndex, @explanation, @createdAt)
                    """,
                    connection,
                    transaction);
                command.Parameters.AddWithValue("@listeningId", listeningId);
                command.Parameters.AddWithValue("@orderIndex", question.OrderIndex);
                command.Parameters.AddWithValue("@questionType", question.QuestionType);
                command.Parameters.AddWithValue("@promptText", question.Prompt);
                command.Parameters.AddWithValue("@optionsJson", JsonSerializer.Serialize(question.Options, JsonOptions));
                command.Parameters.AddWithValue("@correctIndex", question.CorrectIndex);
                command.Parameters.AddWithValue("@explanation", question.Explanation);
                command.Parameters.AddWithValue("@createdAt", createdAt.UtcDateTime);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return listeningId;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static async Task<ListeningHeaderRow?> GetHeaderAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long userId,
        long listeningId,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT id, title, content_type, topic, genre, material_level_name, material_difficulty_level,
                   question_level_name, question_difficulty_level, content, translation, status, question_count,
                   score, correct_count, audio_id, audio_url, audio_content_type, audio_cached, created_at, submitted_at
            FROM listening_practices
            WHERE id = @listeningId AND user_id = @userId
            LIMIT 1
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("@listeningId", listeningId);
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ListeningHeaderRow(
            reader.GetInt64("id"),
            reader.GetString("title"),
            reader.GetString("content_type"),
            GetNullableString(reader, "topic"),
            GetNullableString(reader, "genre"),
            reader.GetString("material_level_name"),
            reader.GetInt32("material_difficulty_level"),
            reader.GetString("question_level_name"),
            reader.GetInt32("question_difficulty_level"),
            reader.GetString("content"),
            reader.GetString("translation"),
            reader.GetString("status"),
            reader.GetInt32("question_count"),
            reader.IsDBNull(reader.GetOrdinal("score")) ? null : reader.GetInt32("score"),
            reader.IsDBNull(reader.GetOrdinal("correct_count")) ? null : reader.GetInt32("correct_count"),
            reader.GetInt64("audio_id"),
            reader.GetString("audio_url"),
            reader.GetString("audio_content_type"),
            reader.GetBoolean("audio_cached"),
            ToUtcOffset(reader.GetDateTime("created_at")),
            reader.IsDBNull(reader.GetOrdinal("submitted_at")) ? null : ToUtcOffset(reader.GetDateTime("submitted_at")));
    }

    private static async Task<List<ListeningQuestionRow>> GetQuestionRowsAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long listeningId,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT id, order_index, question_type, prompt_text, options_json, correct_index, selected_index, is_correct, explanation
            FROM listening_practice_questions
            WHERE listening_id = @listeningId
            ORDER BY order_index, id
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("@listeningId", listeningId);

        var questions = new List<ListeningQuestionRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            questions.Add(new ListeningQuestionRow
            {
                Id = reader.GetInt64("id"),
                OrderIndex = reader.GetInt32("order_index"),
                QuestionType = reader.GetString("question_type"),
                Prompt = reader.GetString("prompt_text"),
                Options = JsonSerializer.Deserialize<List<string>>(reader.GetString("options_json"), JsonOptions) ?? [],
                CorrectIndex = reader.GetInt32("correct_index"),
                SelectedIndex = reader.IsDBNull(reader.GetOrdinal("selected_index")) ? null : reader.GetInt32("selected_index"),
                IsCorrect = !reader.IsDBNull(reader.GetOrdinal("is_correct")) && reader.GetBoolean("is_correct"),
                Explanation = reader.IsDBNull(reader.GetOrdinal("explanation")) ? string.Empty : reader.GetString("explanation")
            });
        }

        return questions;
    }

    private static AiPracticeQuestionResponse ToQuestionResponse(ListeningQuestionRow question)
    {
        var correctAnswer = question.CorrectIndex >= 0 && question.CorrectIndex < question.Options.Count
            ? question.Options[question.CorrectIndex]
            : string.Empty;

        return new AiPracticeQuestionResponse(
            question.Id,
            question.OrderIndex,
            question.QuestionType,
            question.Prompt,
            question.Options.Select((text, index) => new ExamOptionResponse(index, text)).ToArray(),
            question.CorrectIndex,
            correctAnswer,
            question.Explanation);
    }

    private static AiPracticeQuestionResultResponse ToQuestionResultResponse(ListeningQuestionRow question)
    {
        var correctAnswer = question.CorrectIndex >= 0 && question.CorrectIndex < question.Options.Count
            ? question.Options[question.CorrectIndex]
            : string.Empty;

        return new AiPracticeQuestionResultResponse(
            question.Id,
            question.OrderIndex,
            question.QuestionType,
            question.Prompt,
            question.Options.Select((text, index) => new ExamOptionResponse(index, text)).ToArray(),
            question.CorrectIndex,
            question.SelectedIndex,
            question.IsCorrect,
            correctAnswer,
            question.Explanation);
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

    private sealed record ListeningHeaderRow(
        long ListeningId,
        string Title,
        string ContentType,
        string? Topic,
        string? Genre,
        string MaterialLevel,
        int MaterialDifficultyLevel,
        string QuestionLevel,
        int QuestionDifficultyLevel,
        string Content,
        string Translation,
        string Status,
        int QuestionCount,
        int? Score,
        int? CorrectCount,
        long AudioId,
        string AudioUrl,
        string AudioContentType,
        bool AudioCached,
        DateTimeOffset CreatedAt,
        DateTimeOffset? SubmittedAt);

    private sealed class ListeningQuestionRow
    {
        public long Id { get; set; }

        public int OrderIndex { get; set; }

        public string QuestionType { get; set; } = string.Empty;

        public string Prompt { get; set; } = string.Empty;

        public List<string> Options { get; set; } = [];

        public int CorrectIndex { get; set; }

        public int? SelectedIndex { get; set; }

        public bool IsCorrect { get; set; }

        public string Explanation { get; set; } = string.Empty;
    }
}
