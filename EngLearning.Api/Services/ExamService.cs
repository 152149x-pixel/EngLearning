using System.Text.Json;
using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class ExamService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly MySqlConnectionFactory _connectionFactory;

    public ExamService(MySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<DailyExamResponse> GetOrCreateDailyExamAsync(long userId, CreateDailyExamRequest request, CancellationToken cancellationToken)
    {
        var timezoneOffsetMinutes = Math.Clamp(request.TimezoneOffsetMinutes ?? 480, -720, 840);
        var examDay = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(timezoneOffsetMinutes)).Date);
        var requestedCount = Math.Clamp(request.QuestionCount ?? 10, 5, 50);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var existingExamId = await FindExamIdByDayAsync(connection, userId, examDay, cancellationToken);
        if (existingExamId.HasValue)
        {
            return await GetExamAsync(connection, userId, existingExamId.Value, cancellationToken);
        }

        var candidateWords = await LoadCandidateWordsAsync(connection, userId, request.LibraryId, Math.Max(requestedCount * 4, 24), cancellationToken);
        if (candidateWords.Count < 4)
        {
            throw new AppException(StatusCodes.Status409Conflict, "At least 4 drawn words are required to create a daily exam.");
        }

        var pool = candidateWords.Take(Math.Min(candidateWords.Count, Math.Max(requestedCount * 3, 12)))
            .OrderBy(_ => Random.Shared.Next())
            .ToList();
        var selectedWords = pool.Take(Math.Min(requestedCount, pool.Count)).ToList();
        if (selectedWords.Count < 4)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Not enough words are available to build today's exam.");
        }

        var createdAt = DateTimeOffset.UtcNow;
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await using var examCommand = new MySqlCommand(
                """
                INSERT INTO daily_exams (user_id, exam_day, timezone_offset_minutes, library_id, status, question_count, created_at)
                VALUES (@userId, @examDay, @timezoneOffsetMinutes, @libraryId, 'draft', @questionCount, @createdAt)
                """,
                connection,
                transaction);
            examCommand.Parameters.AddWithValue("@userId", userId);
            examCommand.Parameters.AddWithValue("@examDay", examDay.ToDateTime(TimeOnly.MinValue));
            examCommand.Parameters.AddWithValue("@timezoneOffsetMinutes", timezoneOffsetMinutes);
            examCommand.Parameters.AddWithValue("@libraryId", request.LibraryId ?? (object)DBNull.Value);
            examCommand.Parameters.AddWithValue("@questionCount", selectedWords.Count);
            examCommand.Parameters.AddWithValue("@createdAt", createdAt.UtcDateTime);
            await examCommand.ExecuteNonQueryAsync(cancellationToken);
            var examId = examCommand.LastInsertedId;

            var questions = new List<ExamQuestionRow>();
            foreach (var word in selectedWords)
            {
                var questionType = Random.Shared.Next(0, 2) == 0 ? "en_to_zh" : "zh_to_en";
                var builtQuestion = BuildQuestion(word, pool, questionType);
                questions.Add(builtQuestion);
            }

            await InsertQuestionsAsync(connection, transaction, examId, questions, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return await GetExamAsync(connection, userId, examId, cancellationToken);
        }
        catch (MySqlException exception) when (exception.Number == 1062)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            var existingId = await FindExamIdByDayAsync(connection, userId, examDay, cancellationToken);
            if (existingId.HasValue)
            {
                return await GetExamAsync(connection, userId, existingId.Value, cancellationToken);
            }

            throw;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<DailyExamResponse?> GetTodayExamAsync(long userId, int timezoneOffsetMinutes, CancellationToken cancellationToken)
    {
        var examDay = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(Math.Clamp(timezoneOffsetMinutes, -720, 840))).Date);
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var examId = await FindExamIdByDayAsync(connection, userId, examDay, cancellationToken);
        return examId.HasValue ? await GetExamAsync(connection, userId, examId.Value, cancellationToken) : null;
    }

    public async Task<DailyExamResponse> GetExamAsync(long userId, long examId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        return await GetExamAsync(connection, userId, examId, cancellationToken);
    }

    public async Task<SubmitExamResponse> SubmitAsync(long userId, long examId, SubmitExamRequest request, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var exam = await GetExamHeaderAsync(connection, transaction, userId, examId, cancellationToken)
                ?? throw new AppException(StatusCodes.Status404NotFound, "Exam not found.");
            if (string.Equals(exam.Status, "submitted", StringComparison.OrdinalIgnoreCase))
            {
                throw new AppException(StatusCodes.Status409Conflict, "This exam has already been submitted.");
            }

            var questions = await GetQuestionRowsAsync(connection, transaction, examId, cancellationToken);
            var answerMap = (request.Answers ?? []).ToDictionary(static item => item.QuestionId, static item => item.SelectedIndex);
            var now = DateTimeOffset.UtcNow;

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
                    UPDATE daily_exam_questions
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
                question.IsCorrect = selected.HasValue && isCorrect;
            }

            var correctCount = questions.Count(static question => question.IsCorrect);
            var score = questions.Count == 0 ? 0 : (int)Math.Round(correctCount * 100.0 / questions.Count, MidpointRounding.AwayFromZero);

            await using var updateExamCommand = new MySqlCommand(
                """
                UPDATE daily_exams
                SET status = 'submitted', correct_count = @correctCount, score = @score, submitted_at = @submittedAt
                WHERE id = @examId
                """,
                connection,
                transaction);
            updateExamCommand.Parameters.AddWithValue("@correctCount", correctCount);
            updateExamCommand.Parameters.AddWithValue("@score", score);
            updateExamCommand.Parameters.AddWithValue("@submittedAt", now.UtcDateTime);
            updateExamCommand.Parameters.AddWithValue("@examId", examId);
            await updateExamCommand.ExecuteNonQueryAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return new SubmitExamResponse(
                examId,
                exam.ExamDay,
                "submitted",
                questions.Count,
                correctCount,
                score,
                now,
                questions.Select(ToQuestionResultResponse).ToArray());
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static ExamQuestionRow BuildQuestion(CandidateWord word, IReadOnlyList<CandidateWord> pool, string questionType)
    {
        var correctText = questionType == "en_to_zh" ? word.Chinese : word.English;
        var distractors = pool
            .Where(candidate => candidate.WordId != word.WordId)
            .Select(candidate => questionType == "en_to_zh" ? candidate.Chinese : candidate.English)
            .Where(text => !string.IsNullOrWhiteSpace(text) && !string.Equals(text, correctText, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(_ => Random.Shared.Next())
            .Take(3)
            .ToList();

        if (distractors.Count < 3)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Not enough distinct distractors are available to build the exam.");
        }

        var options = distractors.Append(correctText).OrderBy(_ => Random.Shared.Next()).ToList();
        var correctIndex = options.FindIndex(text => string.Equals(text, correctText, StringComparison.Ordinal));
        var prompt = questionType == "en_to_zh" ? word.English : word.Chinese;
        var explanation = $"{word.English} = {word.Chinese}";

        return new ExamQuestionRow
        {
            WordId = word.WordId,
            QuestionType = questionType,
            Prompt = prompt,
            Options = options,
            CorrectIndex = correctIndex,
            Explanation = explanation
        };
    }

    private async Task<IReadOnlyList<CandidateWord>> LoadCandidateWordsAsync(
        MySqlConnection connection,
        long userId,
        long? libraryId,
        int limit,
        CancellationToken cancellationToken)
    {
        var sql = """
                  SELECT w.id AS word_id, w.library_id, w.english, w.chinese,
                         COUNT(CASE WHEN e.status = 'submitted' THEN q.id END) AS tested_count,
                         MAX(CASE WHEN e.status = 'submitted' THEN e.exam_day END) AS last_exam_day,
                         MAX(dw.drawn_at) AS last_drawn_at
                  FROM drawn_words dw
                  INNER JOIN words w ON w.id = dw.word_id
                  LEFT JOIN daily_exam_questions q ON q.word_id = w.id
                  LEFT JOIN daily_exams e ON e.id = q.exam_id AND e.user_id = @userId
                  WHERE dw.user_id = @userId
                  """;
        if (libraryId.HasValue)
        {
            sql += " AND w.library_id = @libraryId";
        }

        sql += """
               
               GROUP BY w.id, w.library_id, w.english, w.chinese
               ORDER BY tested_count ASC, last_exam_day ASC, last_drawn_at DESC
               LIMIT @limit
               """;

        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@limit", limit);
        if (libraryId.HasValue)
        {
            command.Parameters.AddWithValue("@libraryId", libraryId.Value);
        }

        var words = new List<CandidateWord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            words.Add(new CandidateWord(
                reader.GetInt64("word_id"),
                reader.GetInt64("library_id"),
                reader.GetString("english"),
                reader.GetString("chinese")));
        }

        return words;
    }

    private async Task InsertQuestionsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long examId,
        IReadOnlyList<ExamQuestionRow> questions,
        CancellationToken cancellationToken)
    {
        foreach (var question in questions)
        {
            await using var command = new MySqlCommand(
                """
                INSERT INTO daily_exam_questions (exam_id, word_id, question_type, prompt_text, options_json, correct_index, explanation, created_at)
                VALUES (@examId, @wordId, @questionType, @promptText, @optionsJson, @correctIndex, @explanation, @createdAt)
                """,
                connection,
                transaction);
            command.Parameters.AddWithValue("@examId", examId);
            command.Parameters.AddWithValue("@wordId", question.WordId);
            command.Parameters.AddWithValue("@questionType", question.QuestionType);
            command.Parameters.AddWithValue("@promptText", question.Prompt);
            command.Parameters.AddWithValue("@optionsJson", JsonSerializer.Serialize(question.Options, JsonOptions));
            command.Parameters.AddWithValue("@correctIndex", question.CorrectIndex);
            command.Parameters.AddWithValue("@explanation", question.Explanation);
            command.Parameters.AddWithValue("@createdAt", DateTimeOffset.UtcNow.UtcDateTime);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private async Task<long?> FindExamIdByDayAsync(MySqlConnection connection, long userId, DateOnly examDay, CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT id
            FROM daily_exams
            WHERE user_id = @userId AND exam_day = @examDay
            LIMIT 1
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@examDay", examDay.ToDateTime(TimeOnly.MinValue));

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null or DBNull ? null : Convert.ToInt64(result);
    }

    private async Task<DailyExamResponse> GetExamAsync(MySqlConnection connection, long userId, long examId, CancellationToken cancellationToken)
    {
        var header = await GetExamHeaderAsync(connection, null, userId, examId, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "Exam not found.");
        var questions = await GetQuestionRowsAsync(connection, null, examId, cancellationToken);

        return new DailyExamResponse(
            header.ExamId,
            header.ExamDay,
            header.Status,
            header.QuestionCount,
            header.Score,
            header.CorrectCount,
            header.CreatedAt,
            header.SubmittedAt,
            questions.Select(ToQuestionResponse).ToArray());
    }

    private static async Task<ExamHeaderRow?> GetExamHeaderAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long userId,
        long examId,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT id, exam_day, status, question_count, score, correct_count, created_at, submitted_at
            FROM daily_exams
            WHERE id = @examId AND user_id = @userId
            LIMIT 1
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("@examId", examId);
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ExamHeaderRow(
            reader.GetInt64("id"),
            DateOnly.FromDateTime(reader.GetDateTime("exam_day")),
            reader.GetString("status"),
            reader.GetInt32("question_count"),
            reader.IsDBNull(reader.GetOrdinal("score")) ? null : reader.GetInt32("score"),
            reader.IsDBNull(reader.GetOrdinal("correct_count")) ? null : reader.GetInt32("correct_count"),
            new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("created_at"), DateTimeKind.Utc)),
            reader.IsDBNull(reader.GetOrdinal("submitted_at"))
                ? null
                : new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("submitted_at"), DateTimeKind.Utc)));
    }

    private static async Task<List<ExamQuestionRow>> GetQuestionRowsAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long examId,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT id, word_id, question_type, prompt_text, options_json, correct_index, selected_index, is_correct, explanation
            FROM daily_exam_questions
            WHERE exam_id = @examId
            ORDER BY id
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("@examId", examId);

        var questions = new List<ExamQuestionRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var options = JsonSerializer.Deserialize<List<string>>(reader.GetString("options_json"), JsonOptions) ?? [];
            questions.Add(new ExamQuestionRow
            {
                Id = reader.GetInt64("id"),
                WordId = reader.GetInt64("word_id"),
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

    private static ExamQuestionResponse ToQuestionResponse(ExamQuestionRow question)
    {
        var correctAnswer = question.CorrectIndex >= 0 && question.CorrectIndex < question.Options.Count
            ? question.Options[question.CorrectIndex]
            : string.Empty;

        return new ExamQuestionResponse(
            question.Id,
            question.WordId,
            question.QuestionType,
            question.Prompt,
            question.Options.Select((text, index) => new ExamOptionResponse(index, text)).ToArray(),
            question.CorrectIndex,
            correctAnswer,
            question.Explanation);
    }

    private static ExamQuestionResultResponse ToQuestionResultResponse(ExamQuestionRow question)
    {
        return new ExamQuestionResultResponse(
            question.Id,
            question.WordId,
            question.QuestionType,
            question.Prompt,
            question.Options.Select((text, index) => new ExamOptionResponse(index, text)).ToArray(),
            question.CorrectIndex,
            question.SelectedIndex,
            question.IsCorrect,
            question.Options[question.CorrectIndex],
            question.Explanation);
    }

    private sealed record CandidateWord(
        long WordId,
        long LibraryId,
        string English,
        string Chinese);

    private sealed record ExamHeaderRow(
        long ExamId,
        DateOnly ExamDay,
        string Status,
        int QuestionCount,
        int? Score,
        int? CorrectCount,
        DateTimeOffset CreatedAt,
        DateTimeOffset? SubmittedAt);

    private sealed class ExamQuestionRow
    {
        public long Id { get; set; }

        public long WordId { get; set; }

        public string QuestionType { get; set; } = string.Empty;

        public string Prompt { get; set; } = string.Empty;

        public List<string> Options { get; set; } = [];

        public int CorrectIndex { get; set; }

        public int? SelectedIndex { get; set; }

        public bool IsCorrect { get; set; }

        public string Explanation { get; set; } = string.Empty;
    }
}
