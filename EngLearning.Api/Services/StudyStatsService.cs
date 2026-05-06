using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class StudyStatsService
{
    private readonly MySqlConnectionFactory _connectionFactory;

    public StudyStatsService(MySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<DailyStudyStatsResponse> GetDailyStatsAsync(
        long userId,
        int requestedDays,
        int timezoneOffsetMinutes,
        CancellationToken cancellationToken)
    {
        var days = Math.Clamp(requestedDays, 1, 365);
        var offset = TimeSpan.FromMinutes(Math.Clamp(timezoneOffsetMinutes, -720, 840));
        var nowLocal = DateTimeOffset.UtcNow.ToOffset(offset);
        var today = DateOnly.FromDateTime(nowLocal.Date);
        var startDay = today.AddDays(-(days - 1));
        var startUtc = new DateTimeOffset(startDay.ToDateTime(TimeOnly.MinValue), offset).UtcDateTime;
        var endUtcExclusive = new DateTimeOffset(today.AddDays(1).ToDateTime(TimeOnly.MinValue), offset).UtcDateTime;

        var records = Enumerable.Range(0, days)
            .Select(index => startDay.AddDays(index))
            .ToDictionary(
                static day => day,
                static day => new DailyAccumulator(day));

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        await LoadDrawStatsAsync(connection, userId, startUtc, endUtcExclusive, offset, records, cancellationToken);
        await LoadArticleStatsAsync(connection, userId, startUtc, endUtcExclusive, offset, records, cancellationToken);
        await LoadPracticeStatsAsync(connection, userId, startUtc, endUtcExclusive, offset, records, cancellationToken);
        await LoadExamStatsAsync(connection, userId, startDay, today, records, cancellationToken);

        var orderedDays = records.Values
            .OrderBy(static item => item.Day)
            .Select(static item => item.ToResponse())
            .ToArray();

        var activeDays = orderedDays.Count(static item => item.Studied);
        var currentStreakDays = 0;
        for (var index = orderedDays.Length - 1; index >= 0; index--)
        {
            if (!orderedDays[index].Studied)
            {
                break;
            }

            currentStreakDays++;
        }

        var todayRecord = orderedDays[^1];
        var totalDrawnWords = await CountAsync(connection, "SELECT COUNT(*) FROM drawn_words WHERE user_id = @userId", userId, cancellationToken);
        var totalArticles = await CountAsync(connection, "SELECT COUNT(*) FROM articles WHERE user_id = @userId", userId, cancellationToken);
        var totalCompletedPractices = await CountAsync(connection, "SELECT COUNT(*) FROM ai_practices WHERE user_id = @userId AND status = 'submitted'", userId, cancellationToken);
        var totalCompletedExams = await CountAsync(connection, "SELECT COUNT(*) FROM daily_exams WHERE user_id = @userId AND status = 'submitted'", userId, cancellationToken);

        return new DailyStudyStatsResponse(
            today,
            days,
            activeDays,
            currentStreakDays,
            totalDrawnWords,
            totalArticles,
            totalCompletedPractices,
            totalCompletedExams,
            todayRecord.DrawnWords,
            todayRecord.GeneratedArticles,
            todayRecord.GeneratedPractices,
            todayRecord.CompletedPractices,
            todayRecord.AveragePracticeScore,
            todayRecord.CompletedExams,
            todayRecord.AverageExamScore,
            orderedDays);
    }

    private static async Task LoadDrawStatsAsync(
        MySqlConnection connection,
        long userId,
        DateTime startUtc,
        DateTime endUtcExclusive,
        TimeSpan offset,
        Dictionary<DateOnly, DailyAccumulator> records,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT drawn_at
            FROM drawn_words
            WHERE user_id = @userId
              AND drawn_at >= @startUtc
              AND drawn_at < @endUtcExclusive
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@startUtc", startUtc);
        command.Parameters.AddWithValue("@endUtcExclusive", endUtcExclusive);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var day = ToLocalDay(reader.GetDateTime("drawn_at"), offset);
            if (records.TryGetValue(day, out var record))
            {
                record.DrawnWords++;
            }
        }
    }

    private static async Task LoadArticleStatsAsync(
        MySqlConnection connection,
        long userId,
        DateTime startUtc,
        DateTime endUtcExclusive,
        TimeSpan offset,
        Dictionary<DateOnly, DailyAccumulator> records,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT a.created_at, COUNT(aw.word_id) AS article_word_count
            FROM articles a
            LEFT JOIN article_words aw ON aw.article_id = a.id
            WHERE a.user_id = @userId
              AND a.created_at >= @startUtc
              AND a.created_at < @endUtcExclusive
            GROUP BY a.id, a.created_at
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@startUtc", startUtc);
        command.Parameters.AddWithValue("@endUtcExclusive", endUtcExclusive);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var day = ToLocalDay(reader.GetDateTime("created_at"), offset);
            if (records.TryGetValue(day, out var record))
            {
                record.GeneratedArticles++;
                record.GeneratedArticleWords += Convert.ToInt32(reader.GetInt64("article_word_count"));
            }
        }
    }

    private static async Task LoadPracticeStatsAsync(
        MySqlConnection connection,
        long userId,
        DateTime startUtc,
        DateTime endUtcExclusive,
        TimeSpan offset,
        Dictionary<DateOnly, DailyAccumulator> records,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT created_at, submitted_at, status, score
            FROM ai_practices
            WHERE user_id = @userId
              AND created_at < @endUtcExclusive
              AND (
                    created_at >= @startUtc
                 OR (submitted_at IS NOT NULL AND submitted_at >= @startUtc AND submitted_at < @endUtcExclusive)
              )
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@startUtc", startUtc);
        command.Parameters.AddWithValue("@endUtcExclusive", endUtcExclusive);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var createdDay = ToLocalDay(reader.GetDateTime("created_at"), offset);
            if (records.TryGetValue(createdDay, out var createdRecord))
            {
                createdRecord.GeneratedPractices++;
            }

            if (!string.Equals(reader.GetString("status"), "submitted", StringComparison.OrdinalIgnoreCase)
                || reader.IsDBNull(reader.GetOrdinal("submitted_at")))
            {
                continue;
            }

            var submittedDay = ToLocalDay(reader.GetDateTime("submitted_at"), offset);
            if (!records.TryGetValue(submittedDay, out var submittedRecord))
            {
                continue;
            }

            submittedRecord.CompletedPractices++;
            if (!reader.IsDBNull(reader.GetOrdinal("score")))
            {
                submittedRecord.PracticeScoreSum += reader.GetInt32("score");
                submittedRecord.PracticeScoreCount++;
            }
        }
    }

    private static async Task LoadExamStatsAsync(
        MySqlConnection connection,
        long userId,
        DateOnly startDay,
        DateOnly endDay,
        Dictionary<DateOnly, DailyAccumulator> records,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT exam_day, COUNT(*) AS completed_exam_count, AVG(score) AS average_score
            FROM daily_exams
            WHERE user_id = @userId
              AND status = 'submitted'
              AND exam_day >= @startDay
              AND exam_day <= @endDay
            GROUP BY exam_day
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@startDay", startDay.ToDateTime(TimeOnly.MinValue));
        command.Parameters.AddWithValue("@endDay", endDay.ToDateTime(TimeOnly.MinValue));

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var day = DateOnly.FromDateTime(reader.GetDateTime("exam_day"));
            if (records.TryGetValue(day, out var record))
            {
                record.CompletedExams = Convert.ToInt32(reader.GetInt64("completed_exam_count"));
                record.AverageExamScore = reader.IsDBNull(reader.GetOrdinal("average_score"))
                    ? 0
                    : Convert.ToInt32(Math.Round(reader.GetDouble("average_score"), MidpointRounding.AwayFromZero));
            }
        }
    }

    private static async Task<int> CountAsync(MySqlConnection connection, string sql, long userId, CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@userId", userId);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static DateOnly ToLocalDay(DateTime utcDateTime, TimeSpan offset)
    {
        var timestamp = new DateTimeOffset(DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc));
        return DateOnly.FromDateTime(timestamp.ToOffset(offset).Date);
    }

    private sealed class DailyAccumulator
    {
        public DailyAccumulator(DateOnly day)
        {
            Day = day;
        }

        public DateOnly Day { get; }

        public int DrawnWords { get; set; }

        public int GeneratedArticles { get; set; }

        public int GeneratedArticleWords { get; set; }

        public int GeneratedPractices { get; set; }

        public int CompletedPractices { get; set; }

        public int PracticeScoreSum { get; set; }

        public int PracticeScoreCount { get; set; }

        public int CompletedExams { get; set; }

        public int AverageExamScore { get; set; }

        public int AveragePracticeScore => PracticeScoreCount == 0
            ? 0
            : (int)Math.Round(PracticeScoreSum / (double)PracticeScoreCount, MidpointRounding.AwayFromZero);

        public DailyStudyRecordResponse ToResponse()
        {
            return new DailyStudyRecordResponse(
                Day,
                DrawnWords,
                GeneratedArticles,
                GeneratedArticleWords,
                GeneratedPractices,
                CompletedPractices,
                AveragePracticeScore,
                CompletedExams,
                AverageExamScore,
                DrawnWords > 0
                || GeneratedArticles > 0
                || GeneratedPractices > 0
                || CompletedPractices > 0
                || CompletedExams > 0);
        }
    }
}
