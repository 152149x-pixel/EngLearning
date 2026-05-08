namespace EngLearning.Api.Contracts;

public sealed record CreateDailyExamRequest(
    int? QuestionCount,
    int? TimezoneOffsetMinutes,
    long? LibraryId);

public sealed record ExamOptionResponse(
    int Index,
    string Text);

public sealed record ExamQuestionResponse(
    long Id,
    long WordId,
    string QuestionType,
    string Prompt,
    IReadOnlyList<ExamOptionResponse> Options,
    int CorrectIndex,
    string CorrectAnswer,
    string Explanation);

public sealed record DailyExamResponse(
    long ExamId,
    DateOnly ExamDay,
    string Status,
    int QuestionCount,
    int? Score,
    int? CorrectCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SubmittedAt,
    IReadOnlyList<ExamQuestionResponse> Questions);

public sealed record SubmitExamRequest(
    IReadOnlyList<SubmitExamAnswerRequest> Answers);

public sealed record SubmitExamAnswerRequest(
    long QuestionId,
    int SelectedIndex);

public sealed record ExamQuestionResultResponse(
    long QuestionId,
    long WordId,
    string QuestionType,
    string Prompt,
    IReadOnlyList<ExamOptionResponse> Options,
    int CorrectIndex,
    int? SelectedIndex,
    bool IsCorrect,
    string CorrectAnswer,
    string Explanation);

public sealed record SubmitExamResponse(
    long ExamId,
    DateOnly ExamDay,
    string Status,
    int QuestionCount,
    int CorrectCount,
    int Score,
    DateTimeOffset SubmittedAt,
    IReadOnlyList<ExamQuestionResultResponse> Results);
