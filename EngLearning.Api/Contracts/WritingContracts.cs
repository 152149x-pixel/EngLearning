namespace EngLearning.Api.Contracts;

public sealed record GenerateWritingPracticeRequest(
    string? Prompt,
    string? Topic,
    string? Genre,
    int? DifficultyLevel,
    int? WordCount);

public sealed record SubmitWritingPracticeRequest(
    string Essay);

public sealed record WritingErrorResponse(
    int OrderIndex,
    string ErrorType,
    string Original,
    string Correction,
    string Explanation);

public sealed record WritingPracticeSummaryResponse(
    long WritingId,
    string Title,
    string? Topic,
    string? Genre,
    string Level,
    int DifficultyLevel,
    int WordCount,
    string Status,
    int? Score,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SubmittedAt);

public sealed record WritingPracticeResponse(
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
    string SampleAnalysis,
    string Status,
    string? UserEssay,
    int? Score,
    string? OverallFeedback,
    string? CorrectedEssay,
    IReadOnlyList<WritingErrorResponse> Errors,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SubmittedAt);
