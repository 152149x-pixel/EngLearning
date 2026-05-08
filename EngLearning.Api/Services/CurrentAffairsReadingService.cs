using System.Text.Json;
using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class CurrentAffairsReadingService
{
    private const int MinimumDailyReadings = 3;
    private const string CurrentTopic = "Global news hotspot v7";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeZoneInfo AppTimeZone = ResolveAppTimeZone();
    private static readonly SemaphoreSlim EnsureLock = new(1, 1);

    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly CurrentAffairsSearchSkill _currentAffairsSearchSkill;

    public CurrentAffairsReadingService(
        MySqlConnectionFactory connectionFactory,
        CurrentAffairsSearchSkill currentAffairsSearchSkill)
    {
        _connectionFactory = connectionFactory;
        _currentAffairsSearchSkill = currentAffairsSearchSkill;
    }

    public async Task<CurrentAffairsReadingResponse> GetTodayAsync(CancellationToken cancellationToken)
    {
        var day = GetToday();
        var reading = (await GetByDayAsync(day, cancellationToken)).FirstOrDefault();
        if (reading is not null)
        {
            return reading;
        }

        await EnsureTodayAsync(cancellationToken);
        return (await GetByDayAsync(day, cancellationToken)).FirstOrDefault()
            ?? throw new AppException(StatusCodes.Status503ServiceUnavailable, "Today's current-affairs reading is not ready yet.");
    }

    public async Task<IReadOnlyList<CurrentAffairsReadingResponse>> GetTodayListAsync(CancellationToken cancellationToken)
    {
        var day = GetToday();
        if (await CountForDayAsync(day, cancellationToken) >= MinimumDailyReadings)
        {
            return await GetByDayAsync(day, cancellationToken);
        }

        await EnsureTodayAsync(cancellationToken);
        var readings = await GetByDayAsync(day, cancellationToken);
        if (readings.Count == 0)
        {
            throw new AppException(StatusCodes.Status503ServiceUnavailable, "Today's current-affairs readings are not ready yet.");
        }

        return readings;
    }

    public async Task EnsureTodayAsync(CancellationToken cancellationToken)
    {
        var day = GetToday();
        if (await CountForDayAsync(day, cancellationToken) >= MinimumDailyReadings)
        {
            return;
        }

        await EnsureLock.WaitAsync(cancellationToken);
        try
        {
            if (await CountForDayAsync(day, cancellationToken) >= MinimumDailyReadings)
            {
                return;
            }

            var searchResult = await _currentAffairsSearchSkill.SearchAndGenerateAsync(
                day,
                difficultyLevel: 3,
                questionCount: 5,
                cancellationToken);

            await SaveAsync(day, searchResult.Practices, searchResult.Headlines, cancellationToken);
        }
        finally
        {
            EnsureLock.Release();
        }
    }

    public async Task<SubmitCurrentAffairsReadingResponse> SubmitTodayAsync(
        SubmitCurrentAffairsReadingRequest request,
        CancellationToken cancellationToken)
    {
        var reading = await GetTodayAsync(cancellationToken);
        return await SubmitAsync(reading.Id, request, cancellationToken);
    }

    public async Task<SubmitCurrentAffairsReadingResponse> SubmitAsync(
        long readingId,
        SubmitCurrentAffairsReadingRequest request,
        CancellationToken cancellationToken)
    {
        var reading = await GetByIdAsync(readingId, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "Current-affairs reading not found.");
        var answerMap = (request.Answers ?? []).ToDictionary(static item => item.QuestionId, static item => item.SelectedIndex);
        var rows = await GetQuestionRowsByReadingIdAsync(reading.Id, cancellationToken);
        var results = new List<CurrentAffairsQuestionResultResponse>();

        foreach (var question in rows)
        {
            answerMap.TryGetValue(question.Id, out var selectedIndex);
            int? selected = answerMap.ContainsKey(question.Id) ? selectedIndex : null;
            if (selected.HasValue && (selected.Value < 0 || selected.Value >= question.Options.Count))
            {
                throw new AppException(StatusCodes.Status400BadRequest, $"Invalid selectedIndex for question {question.Id}.");
            }

            var correctAnswer = question.CorrectIndex >= 0 && question.CorrectIndex < question.Options.Count
                ? question.Options[question.CorrectIndex]
                : string.Empty;
            var isCorrect = selected.HasValue && selected.Value == question.CorrectIndex;

            results.Add(new CurrentAffairsQuestionResultResponse(
                question.Id,
                question.OrderIndex,
                question.QuestionType,
                question.Prompt,
                question.Options.Select((text, index) => new ExamOptionResponse(index, text)).ToArray(),
                question.CorrectIndex,
                selected,
                isCorrect,
                correctAnswer,
                question.Explanation));
        }

        var correctCount = results.Count(static item => item.IsCorrect);
        var score = results.Count == 0
            ? 0
            : (int)Math.Round(correctCount * 100.0 / results.Count, MidpointRounding.AwayFromZero);

        return new SubmitCurrentAffairsReadingResponse(
            reading.Id,
            reading.Day,
            reading.Title,
            results.Count,
            correctCount,
            score,
            results);
    }

    private async Task SaveAsync(
        DateOnly day,
        IReadOnlyList<GeneratedAiPractice> practices,
        IReadOnlyList<string> headlines,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await using (var deleteExistingCommand = new MySqlCommand(
                "DELETE FROM current_affairs_readings WHERE reading_day = @readingDay",
                connection,
                transaction))
            {
                deleteExistingCommand.Parameters.AddWithValue("@readingDay", day.ToDateTime(TimeOnly.MinValue));
                await deleteExistingCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            var articleIndex = 1;
            foreach (var practice in practices.Take(5))
            {
                await using var readingCommand = new MySqlCommand(
                    """
                    INSERT INTO current_affairs_readings (
                        reading_day, article_index, title, topic, genre, level_name, difficulty_level,
                        passage, translation, headlines_json, openai_response_id, raw_openai_text, generated_at)
                    VALUES (
                        @readingDay, @articleIndex, @title, @topic, @genre, @levelName, @difficultyLevel,
                        @passage, @translation, @headlinesJson, @openAiResponseId, @rawOpenAiText, @generatedAt)
                    """,
                    connection,
                    transaction);
                readingCommand.Parameters.AddWithValue("@readingDay", day.ToDateTime(TimeOnly.MinValue));
                readingCommand.Parameters.AddWithValue("@articleIndex", articleIndex);
                readingCommand.Parameters.AddWithValue("@title", practice.Title);
                readingCommand.Parameters.AddWithValue("@topic", CurrentTopic);
                readingCommand.Parameters.AddWithValue("@genre", "current affairs");
                readingCommand.Parameters.AddWithValue("@levelName", StudyGenerationOptions.GetDifficultyLabel(3));
                readingCommand.Parameters.AddWithValue("@difficultyLevel", 3);
                readingCommand.Parameters.AddWithValue("@passage", practice.Passage);
                readingCommand.Parameters.AddWithValue("@translation", practice.Translation);
                readingCommand.Parameters.AddWithValue("@headlinesJson", JsonSerializer.Serialize(GetHeadlineSlice(headlines, articleIndex), JsonOptions));
                readingCommand.Parameters.AddWithValue("@openAiResponseId", ToDbValue(practice.OpenAiResponseId));
                readingCommand.Parameters.AddWithValue("@rawOpenAiText", practice.RawText);
                readingCommand.Parameters.AddWithValue("@generatedAt", now.UtcDateTime);
                await readingCommand.ExecuteNonQueryAsync(cancellationToken);

                var readingId = readingCommand.LastInsertedId;
                foreach (var question in practice.Questions)
                {
                    await using var questionCommand = new MySqlCommand(
                        """
                        INSERT INTO current_affairs_questions (
                            reading_id, order_index, question_type, prompt_text, options_json,
                            correct_index, explanation, created_at)
                        VALUES (
                            @readingId, @orderIndex, @questionType, @promptText, @optionsJson,
                            @correctIndex, @explanation, @createdAt)
                        """,
                        connection,
                        transaction);
                    questionCommand.Parameters.AddWithValue("@readingId", readingId);
                    questionCommand.Parameters.AddWithValue("@orderIndex", question.OrderIndex);
                    questionCommand.Parameters.AddWithValue("@questionType", question.QuestionType);
                    questionCommand.Parameters.AddWithValue("@promptText", question.Prompt);
                    questionCommand.Parameters.AddWithValue("@optionsJson", JsonSerializer.Serialize(question.Options, JsonOptions));
                    questionCommand.Parameters.AddWithValue("@correctIndex", question.CorrectIndex);
                    questionCommand.Parameters.AddWithValue("@explanation", question.Explanation);
                    questionCommand.Parameters.AddWithValue("@createdAt", now.UtcDateTime);
                    await questionCommand.ExecuteNonQueryAsync(cancellationToken);
                }

                articleIndex++;
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task<IReadOnlyList<CurrentAffairsReadingResponse>> GetByDayAsync(DateOnly day, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT id, reading_day, title, topic, genre, level_name, difficulty_level,
                   passage, translation, headlines_json, generated_at
            FROM current_affairs_readings
            WHERE reading_day = @readingDay
              AND topic = @topic
            ORDER BY article_index, id
            """,
            connection);
        command.Parameters.AddWithValue("@readingDay", day.ToDateTime(TimeOnly.MinValue));
        command.Parameters.AddWithValue("@topic", CurrentTopic);

        return await ReadReadingsAsync(connection, command, cancellationToken);
    }

    private async Task<CurrentAffairsReadingResponse?> GetByIdAsync(long readingId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT id, reading_day, title, topic, genre, level_name, difficulty_level,
                   passage, translation, headlines_json, generated_at
            FROM current_affairs_readings
            WHERE id = @readingId
            LIMIT 1
            """,
            connection);
        command.Parameters.AddWithValue("@readingId", readingId);

        return (await ReadReadingsAsync(connection, command, cancellationToken)).FirstOrDefault();
    }

    private static async Task<IReadOnlyList<CurrentAffairsReadingResponse>> ReadReadingsAsync(
        MySqlConnection connection,
        MySqlCommand command,
        CancellationToken cancellationToken)
    {
        var rows = new List<(long ReadingId, DateOnly ReadingDay, string Title, string Topic, string Genre, string Level, int DifficultyLevel, string Passage, string Translation, string HeadlinesJson, DateTimeOffset GeneratedAt)>();
        long readingId;
        DateOnly readingDay;
        string title;
        string topic;
        string genre;
        string level;
        int difficultyLevel;
        string passage;
        string translation;
        string headlinesJson;
        DateTimeOffset generatedAt;

        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                readingId = reader.GetInt64("id");
                readingDay = DateOnly.FromDateTime(reader.GetDateTime("reading_day"));
                title = reader.GetString("title");
                topic = reader.GetString("topic");
                genre = reader.GetString("genre");
                level = reader.GetString("level_name");
                difficultyLevel = reader.GetInt32("difficulty_level");
                passage = reader.GetString("passage");
                translation = reader.GetString("translation");
                headlinesJson = reader.GetString("headlines_json");
                generatedAt = new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("generated_at"), DateTimeKind.Utc));
                rows.Add((readingId, readingDay, title, topic, genre, level, difficultyLevel, passage, translation, headlinesJson, generatedAt));
            }
        }

        var responses = new List<CurrentAffairsReadingResponse>();
        foreach (var row in rows)
        {
            var questions = await GetQuestionRowsAsync(connection, row.ReadingId, cancellationToken);
            responses.Add(new CurrentAffairsReadingResponse(
                row.ReadingId,
                row.ReadingDay,
                row.Title,
                row.Topic,
                row.Genre,
                row.Level,
                row.DifficultyLevel,
                row.Passage,
                row.Translation,
                row.GeneratedAt,
                DeserializeHeadlines(row.HeadlinesJson),
                questions.Select(ToQuestionResponse).ToArray()));
        }

        return responses;
    }

    private async Task<int> CountForDayAsync(DateOnly day, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            "SELECT COUNT(*) FROM current_affairs_readings WHERE reading_day = @readingDay AND topic = @topic",
            connection);
        command.Parameters.AddWithValue("@readingDay", day.ToDateTime(TimeOnly.MinValue));
        command.Parameters.AddWithValue("@topic", CurrentTopic);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }

    private async Task<List<QuestionRow>> GetQuestionRowsByReadingIdAsync(long readingId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        return await GetQuestionRowsAsync(connection, readingId, cancellationToken);
    }

    private static async Task<List<QuestionRow>> GetQuestionRowsAsync(
        MySqlConnection connection,
        long readingId,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT id, order_index, question_type, prompt_text, options_json, correct_index, explanation
            FROM current_affairs_questions
            WHERE reading_id = @readingId
            ORDER BY order_index, id
            """,
            connection);
        command.Parameters.AddWithValue("@readingId", readingId);
        return await ReadQuestionRowsAsync(command, cancellationToken);
    }

    private static async Task<List<QuestionRow>> ReadQuestionRowsAsync(MySqlCommand command, CancellationToken cancellationToken)
    {
        var questions = new List<QuestionRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            questions.Add(new QuestionRow(
                reader.GetInt64("id"),
                reader.GetInt32("order_index"),
                reader.GetString("question_type"),
                reader.GetString("prompt_text"),
                JsonSerializer.Deserialize<List<string>>(reader.GetString("options_json"), JsonOptions) ?? [],
                reader.GetInt32("correct_index"),
                reader.IsDBNull(reader.GetOrdinal("explanation")) ? string.Empty : reader.GetString("explanation")));
        }

        return questions;
    }

    private static CurrentAffairsQuestionResponse ToQuestionResponse(QuestionRow question)
    {
        var correctAnswer = question.CorrectIndex >= 0 && question.CorrectIndex < question.Options.Count
            ? question.Options[question.CorrectIndex]
            : string.Empty;

        return new CurrentAffairsQuestionResponse(
            question.Id,
            question.OrderIndex,
            question.QuestionType,
            question.Prompt,
            question.Options.Select((text, index) => new ExamOptionResponse(index, text)).ToArray(),
            question.CorrectIndex,
            correctAnswer,
            question.Explanation);
    }

    private static DateOnly GetToday()
    {
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, AppTimeZone).DateTime);
    }

    private static TimeZoneInfo ResolveAppTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        }
        catch
        {
            return TimeZoneInfo.CreateCustomTimeZone("UTC+08", TimeSpan.FromHours(8), "UTC+08", "UTC+08");
        }
    }

    private static IReadOnlyList<string> DeserializeHeadlines(string value)
    {
        return JsonSerializer.Deserialize<List<string>>(value, JsonOptions) ?? [];
    }

    private static object ToDbValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? DBNull.Value : value;
    }

    private static IReadOnlyList<string> GetHeadlineSlice(IReadOnlyList<string> headlines, int articleIndex)
    {
        if (headlines.Count == 0)
        {
            return [];
        }

        var index = Math.Clamp(articleIndex - 1, 0, headlines.Count - 1);
        return [headlines[index]];
    }

    private sealed record QuestionRow(
        long Id,
        int OrderIndex,
        string QuestionType,
        string Prompt,
        List<string> Options,
        int CorrectIndex,
        string Explanation);
}
