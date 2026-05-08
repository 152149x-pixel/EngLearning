namespace EngLearning.Api.Contracts;

public sealed record GenerateAiPracticeRequest(
    string? PracticeType,
    string? Topic,
    string? Genre,
    int? DifficultyLevel,
    int? QuestionCount);

public sealed record AiPracticeQuestionResponse(
    long Id,
    int OrderIndex,
    string QuestionType,
    string Prompt,
    IReadOnlyList<ExamOptionResponse> Options,
    int CorrectIndex,
    string CorrectAnswer,
    string Explanation);

public sealed record AiPracticeSummaryResponse(
    long PracticeId,
    string PracticeType,
    string Title,
    string? Topic,
    string? Genre,
    string Level,
    int DifficultyLevel,
    string Status,
    int QuestionCount,
    int? Score,
    int? CorrectCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SubmittedAt);

public sealed record AiPracticeResponse(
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
    DateTimeOffset? SubmittedAt,
    IReadOnlyList<AiPracticeQuestionResponse> Questions);

public sealed record SubmitAiPracticeRequest(
    IReadOnlyList<AiPracticeAnswerRequest> Answers);

public sealed record AiPracticeAnswerRequest(
    long QuestionId,
    int SelectedIndex);

public sealed record AiPracticeQuestionResultResponse(
    long QuestionId,
    int OrderIndex,
    string QuestionType,
    string Prompt,
    IReadOnlyList<ExamOptionResponse> Options,
    int CorrectIndex,
    int? SelectedIndex,
    bool IsCorrect,
    string CorrectAnswer,
    string Explanation);

public sealed record SubmitAiPracticeResponse(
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
    int CorrectCount,
    int Score,
    string? ReviewSummary,
    DateTimeOffset SubmittedAt,
    IReadOnlyList<AiPracticeQuestionResultResponse> Results);

public sealed record CurrentAffairsReadingResponse(
    long Id,
    DateOnly Day,
    string Title,
    string Topic,
    string Genre,
    string Level,
    int DifficultyLevel,
    string Passage,
    string Translation,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<string> Headlines,
    IReadOnlyList<CurrentAffairsQuestionResponse> Questions);

public sealed record CurrentAffairsQuestionResponse(
    long Id,
    int OrderIndex,
    string QuestionType,
    string Prompt,
    IReadOnlyList<ExamOptionResponse> Options,
    int CorrectIndex,
    string CorrectAnswer,
    string Explanation);

public sealed record SubmitCurrentAffairsReadingRequest(
    IReadOnlyList<CurrentAffairsAnswerRequest> Answers);

public sealed record CurrentAffairsAnswerRequest(
    long QuestionId,
    int SelectedIndex);

public sealed record SubmitCurrentAffairsReadingResponse(
    long Id,
    DateOnly Day,
    string Title,
    int QuestionCount,
    int CorrectCount,
    int Score,
    IReadOnlyList<CurrentAffairsQuestionResultResponse> Results);

public sealed record CurrentAffairsQuestionResultResponse(
    long QuestionId,
    int OrderIndex,
    string QuestionType,
    string Prompt,
    IReadOnlyList<ExamOptionResponse> Options,
    int CorrectIndex,
    int? SelectedIndex,
    bool IsCorrect,
    string CorrectAnswer,
    string Explanation);
