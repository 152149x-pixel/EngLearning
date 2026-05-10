using System.Text.Json;
using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class AiPracticeService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly OpenAiArticleService _openAiArticleService;

    public AiPracticeService(MySqlConnectionFactory connectionFactory, OpenAiArticleService openAiArticleService)
    {
        _connectionFactory = connectionFactory;
        _openAiArticleService = openAiArticleService;
    }

    public async Task<AiPracticeResponse> GenerateAsync(long userId, GenerateAiPracticeRequest request, CancellationToken cancellationToken)
    {
        var practiceType = StudyGenerationOptions.NormalizePracticeType(request.PracticeType);
        var difficultyLevel = StudyGenerationOptions.NormalizeDifficultyLevel(request.DifficultyLevel);
        var questionCount = StudyGenerationOptions.NormalizePracticeQuestionCount(request.QuestionCount);
        var topic = NormalizeNullable(request.Topic);
        var genre = NormalizeNullable(request.Genre);
        var level = StudyGenerationOptions.ResolveLevelName(null, difficultyLevel);

        var generated = await _openAiArticleService.GeneratePracticeAsync(
            userId,
            practiceType,
            topic,
            genre,
            difficultyLevel,
            questionCount,
            cancellationToken);

        var practiceId = await SavePracticeAsync(
            userId,
            generated,
            topic,
            genre,
            level,
            difficultyLevel,
            DateTimeOffset.UtcNow,
            cancellationToken);

        return await GetAsync(userId, practiceId, cancellationToken);
    }

    public async Task<IReadOnlyList<AiPracticeSummaryResponse>> GetListAsync(
        long userId,
        string? practiceType,
        string? status,
        int limit,
        CancellationToken cancellationToken)
    {
        var normalizedPracticeType = NormalizePracticeTypeOrNull(practiceType);
        var normalizedStatus = NormalizeStatusOrNull(status);
        var normalizedLimit = Math.Clamp(limit, 1, 200);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var sql = """
                  SELECT id, practice_type, title, topic, genre, level_name, difficulty_level,
                         status, question_count, score, correct_count, created_at, submitted_at
                  FROM ai_practices
                  WHERE user_id = @userId
                  """;

        if (normalizedPracticeType is not null)
        {
            sql += " AND practice_type = @practiceType";
        }

        if (normalizedStatus is not null)
        {
            sql += " AND status = @status";
        }

        sql += """

               ORDER BY created_at DESC, id DESC
               LIMIT @limit
               """;

        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@limit", normalizedLimit);
        if (normalizedPracticeType is not null)
        {
            command.Parameters.AddWithValue("@practiceType", normalizedPracticeType);
        }

        if (normalizedStatus is not null)
        {
            command.Parameters.AddWithValue("@status", normalizedStatus);
        }

        var results = new List<AiPracticeSummaryResponse>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new AiPracticeSummaryResponse(
                reader.GetInt64("id"),
                reader.GetString("practice_type"),
                reader.GetString("title"),
                GetNullableString(reader, "topic"),
                GetNullableString(reader, "genre"),
                reader.GetString("level_name"),
                reader.GetInt32("difficulty_level"),
                reader.GetString("status"),
                reader.GetInt32("question_count"),
                reader.IsDBNull(reader.GetOrdinal("score")) ? null : reader.GetInt32("score"),
                reader.IsDBNull(reader.GetOrdinal("correct_count")) ? null : reader.GetInt32("correct_count"),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("created_at"), DateTimeKind.Utc)),
                reader.IsDBNull(reader.GetOrdinal("submitted_at"))
                    ? null
                    : new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("submitted_at"), DateTimeKind.Utc))));
        }

        return results;
    }

    public async Task<AiPracticeResponse> GetAsync(long userId, long practiceId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var header = await GetPracticeHeaderAsync(connection, null, userId, practiceId, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "Practice not found.");
        var questions = await GetQuestionRowsAsync(connection, null, practiceId, cancellationToken);

        return new AiPracticeResponse(
            header.PracticeId,
            header.PracticeType,
            header.Title,
            header.Topic,
            header.Genre,
            header.Level,
            header.DifficultyLevel,
            header.Passage,
            header.Translation,
            header.Status,
            header.QuestionCount,
            header.Score,
            header.CorrectCount,
            header.ReviewSummary,
            header.CreatedAt,
            header.SubmittedAt,
            questions.Select(ToQuestionResponse).ToArray());
    }

    public async Task DeleteAsync(long userId, long practiceId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            DELETE FROM ai_practices
            WHERE id = @practiceId AND user_id = @userId
            """,
            connection);
        command.Parameters.AddWithValue("@practiceId", practiceId);
        command.Parameters.AddWithValue("@userId", userId);

        var affected = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affected == 0)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Practice not found.");
        }
    }

    public async Task<SubmitAiPracticeResponse> SubmitAsync(long userId, long practiceId, SubmitAiPracticeRequest request, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        PracticeHeaderRow? header = null;
        List<PracticeQuestionRow>? questions = null;
        var submittedAt = DateTimeOffset.UtcNow;
        var correctCount = 0;
        var score = 0;

        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            try
            {
                header = await GetPracticeHeaderAsync(connection, transaction, userId, practiceId, cancellationToken)
                    ?? throw new AppException(StatusCodes.Status404NotFound, "Practice not found.");
                if (string.Equals(header.Status, "submitted", StringComparison.OrdinalIgnoreCase))
                {
                    throw new AppException(StatusCodes.Status409Conflict, "This practice has already been submitted.");
                }

                questions = await GetQuestionRowsAsync(connection, transaction, practiceId, cancellationToken);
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
                        UPDATE ai_practice_questions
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
                score = questions.Count == 0
                    ? 0
                    : (int)Math.Round(correctCount * 100.0 / questions.Count, MidpointRounding.AwayFromZero);

                await using var updatePracticeCommand = new MySqlCommand(
                    """
                    UPDATE ai_practices
                    SET status = 'submitted',
                        correct_count = @correctCount,
                        score = @score,
                        submitted_at = @submittedAt
                    WHERE id = @practiceId
                    """,
                    connection,
                    transaction);
                updatePracticeCommand.Parameters.AddWithValue("@correctCount", correctCount);
                updatePracticeCommand.Parameters.AddWithValue("@score", score);
                updatePracticeCommand.Parameters.AddWithValue("@submittedAt", submittedAt.UtcDateTime);
                updatePracticeCommand.Parameters.AddWithValue("@practiceId", practiceId);
                await updatePracticeCommand.ExecuteNonQueryAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        var reviewSummary = await TryBuildReviewSummaryAsync(userId, header!, questions!, score, cancellationToken);
        await UpdateReviewSummaryAsync(connection, practiceId, reviewSummary, cancellationToken);

        return new SubmitAiPracticeResponse(
            header!.PracticeId,
            header.PracticeType,
            header.Title,
            header.Topic,
            header.Genre,
            header.Level,
            header.DifficultyLevel,
            header.Passage,
            header.Translation,
            "submitted",
            questions!.Count,
            correctCount,
            score,
            reviewSummary,
            submittedAt,
            questions.Select(ToQuestionResultResponse).ToArray());
    }

    private async Task<long> SavePracticeAsync(
        long userId,
        GeneratedAiPractice practice,
        string? topic,
        string? genre,
        string level,
        int difficultyLevel,
        DateTimeOffset createdAt,
        CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await using var practiceCommand = new MySqlCommand(
                """
                INSERT INTO ai_practices (
                    user_id, practice_type, title, topic, genre, level_name, difficulty_level,
                    passage, translation, status, question_count, openai_response_id, raw_openai_text, created_at)
                VALUES (
                    @userId, @practiceType, @title, @topic, @genre, @levelName, @difficultyLevel,
                    @passage, @translation, 'draft', @questionCount, @openAiResponseId, @rawOpenAiText, @createdAt)
                """,
                connection,
                transaction);
            practiceCommand.Parameters.AddWithValue("@userId", userId);
            practiceCommand.Parameters.AddWithValue("@practiceType", practice.PracticeType);
            practiceCommand.Parameters.AddWithValue("@title", practice.Title);
            practiceCommand.Parameters.AddWithValue("@topic", ToDbValue(topic));
            practiceCommand.Parameters.AddWithValue("@genre", ToDbValue(genre));
            practiceCommand.Parameters.AddWithValue("@levelName", level);
            practiceCommand.Parameters.AddWithValue("@difficultyLevel", difficultyLevel);
            practiceCommand.Parameters.AddWithValue("@passage", practice.Passage);
            practiceCommand.Parameters.AddWithValue("@translation", practice.Translation);
            practiceCommand.Parameters.AddWithValue("@questionCount", practice.Questions.Count);
            practiceCommand.Parameters.AddWithValue("@openAiResponseId", ToDbValue(practice.OpenAiResponseId));
            practiceCommand.Parameters.AddWithValue("@rawOpenAiText", practice.RawText);
            practiceCommand.Parameters.AddWithValue("@createdAt", createdAt.UtcDateTime);
            await practiceCommand.ExecuteNonQueryAsync(cancellationToken);
            var practiceId = practiceCommand.LastInsertedId;

            foreach (var question in practice.Questions)
            {
                await using var command = new MySqlCommand(
                    """
                    INSERT INTO ai_practice_questions (
                        practice_id, order_index, question_type, prompt_text, options_json,
                        correct_index, explanation, created_at)
                    VALUES (
                        @practiceId, @orderIndex, @questionType, @promptText, @optionsJson,
                        @correctIndex, @explanation, @createdAt)
                    """,
                    connection,
                    transaction);
                command.Parameters.AddWithValue("@practiceId", practiceId);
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
            return practiceId;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task<string> TryBuildReviewSummaryAsync(
        long userId,
        PracticeHeaderRow header,
        IReadOnlyList<PracticeQuestionRow> questions,
        int score,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _openAiArticleService.GeneratePracticeReviewAsync(
                userId,
                header.PracticeType,
                header.Title,
                header.Passage,
                header.Translation,
                score,
                questions.Select(static question => new AiPracticeReviewItem(
                    question.OrderIndex,
                    question.Prompt,
                    question.Options,
                    question.CorrectIndex,
                    question.SelectedIndex,
                    question.Explanation)).ToArray(),
                cancellationToken);
        }
        catch
        {
            var wrongCount = questions.Count(static question => !question.IsCorrect);
            if (wrongCount == 0)
            {
                return "本次训练全部答对。可以继续提高阅读速度、定位关键信息和排除干扰项的能力。";
            }

            return $"本次训练得分 {score} 分，共错 {wrongCount} 题。请重点回看错题讲解，注意题干关键词、上下文逻辑和选项排除过程。";
        }
    }

    private static async Task UpdateReviewSummaryAsync(
        MySqlConnection connection,
        long practiceId,
        string? reviewSummary,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            UPDATE ai_practices
            SET review_summary = @reviewSummary
            WHERE id = @practiceId
            """,
            connection);
        command.Parameters.AddWithValue("@reviewSummary", string.IsNullOrWhiteSpace(reviewSummary) ? DBNull.Value : reviewSummary);
        command.Parameters.AddWithValue("@practiceId", practiceId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<PracticeHeaderRow?> GetPracticeHeaderAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long userId,
        long practiceId,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT id, practice_type, title, topic, genre, level_name, difficulty_level,
                   passage, translation, status, question_count, score, correct_count, review_summary,
                   created_at, submitted_at
            FROM ai_practices
            WHERE id = @practiceId AND user_id = @userId
            LIMIT 1
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("@practiceId", practiceId);
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new PracticeHeaderRow(
            reader.GetInt64("id"),
            reader.GetString("practice_type"),
            reader.GetString("title"),
            GetNullableString(reader, "topic"),
            GetNullableString(reader, "genre"),
            reader.GetString("level_name"),
            reader.GetInt32("difficulty_level"),
            reader.GetString("passage"),
            reader.GetString("translation"),
            reader.GetString("status"),
            reader.GetInt32("question_count"),
            reader.IsDBNull(reader.GetOrdinal("score")) ? null : reader.GetInt32("score"),
            reader.IsDBNull(reader.GetOrdinal("correct_count")) ? null : reader.GetInt32("correct_count"),
            GetNullableString(reader, "review_summary"),
            new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("created_at"), DateTimeKind.Utc)),
            reader.IsDBNull(reader.GetOrdinal("submitted_at"))
                ? null
                : new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("submitted_at"), DateTimeKind.Utc)));
    }

    private static async Task<List<PracticeQuestionRow>> GetQuestionRowsAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long practiceId,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT id, order_index, question_type, prompt_text, options_json, correct_index, selected_index, is_correct, explanation
            FROM ai_practice_questions
            WHERE practice_id = @practiceId
            ORDER BY order_index, id
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("@practiceId", practiceId);

        var questions = new List<PracticeQuestionRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var options = JsonSerializer.Deserialize<List<string>>(reader.GetString("options_json"), JsonOptions) ?? [];
            questions.Add(new PracticeQuestionRow
            {
                Id = reader.GetInt64("id"),
                OrderIndex = reader.GetInt32("order_index"),
                QuestionType = reader.GetString("question_type"),
                Prompt = reader.GetString("prompt_text"),
                Options = options,
                CorrectIndex = reader.GetInt32("correct_index"),
                SelectedIndex = reader.IsDBNull(reader.GetOrdinal("selected_index")) ? null : reader.GetInt32("selected_index"),
                IsCorrect = !reader.IsDBNull(reader.GetOrdinal("is_correct")) && reader.GetBoolean("is_correct"),
                Explanation = reader.IsDBNull(reader.GetOrdinal("explanation")) ? string.Empty : reader.GetString("explanation")
            });
        }

        return questions;
    }

    private static AiPracticeQuestionResponse ToQuestionResponse(PracticeQuestionRow question)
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

    private static AiPracticeQuestionResultResponse ToQuestionResultResponse(PracticeQuestionRow question)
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

    private static object ToDbValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? DBNull.Value : value;
    }

    private static string? NormalizeNullable(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? NormalizePracticeTypeOrNull(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return StudyGenerationOptions.NormalizePracticeType(value);
    }

    private static string? NormalizeStatusOrNull(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return string.Equals(value, "submitted", StringComparison.OrdinalIgnoreCase)
            ? "submitted"
            : "draft";
    }

    private static string? GetNullableString(MySqlDataReader reader, string columnName)
    {
        return reader.IsDBNull(reader.GetOrdinal(columnName))
            ? null
            : reader.GetString(columnName);
    }

    private sealed record PracticeHeaderRow(
        long PracticeId,
        string PracticeType,
        string Title,
        string? Topic,
        string? Genre,
        string Level,
        int DifficultyLevel,
        string Passage,
        string Translation,
        string Status,
        int QuestionCount,
        int? Score,
        int? CorrectCount,
        string? ReviewSummary,
        DateTimeOffset CreatedAt,
        DateTimeOffset? SubmittedAt);

    private sealed class PracticeQuestionRow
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
