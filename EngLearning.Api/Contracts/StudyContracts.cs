namespace EngLearning.Api.Contracts;

public sealed record DailyStudyRecordResponse(
    DateOnly Day,
    int DrawnWords,
    int GeneratedArticles,
    int GeneratedArticleWords,
    int GeneratedPractices,
    int CompletedPractices,
    int AveragePracticeScore,
    int CompletedExams,
    int AverageExamScore,
    bool Studied);

public sealed record DailyStudyStatsResponse(
    DateOnly Today,
    int RequestedDays,
    int ActiveDays,
    int CurrentStreakDays,
    int TotalDrawnWords,
    int TotalArticles,
    int TotalCompletedPractices,
    int TotalCompletedExams,
    int TodayDrawnWords,
    int TodayGeneratedArticles,
    int TodayGeneratedPractices,
    int TodayCompletedPractices,
    int TodayAveragePracticeScore,
    int TodayCompletedExams,
    int TodayAverageExamScore,
    IReadOnlyList<DailyStudyRecordResponse> Days);
