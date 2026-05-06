namespace EngLearning.Api.Contracts;

public sealed record GenerateListeningPracticeRequest(
    string? ContentType,
    string? Topic,
    string? Genre,
    int? MaterialDifficultyLevel,
    bool? GenerateQuestions,
    int? QuestionDifficultyLevel,
    int? QuestionCount,
    string? ProviderId,
    string? Voice,
    string? ResponseFormat,
    double? Speed,
    string? Instructions);

public sealed record ListeningPracticeSummaryResponse(
    long ListeningId,
    string Title,
    string ContentType,
    string? Topic,
    string? Genre,
    string MaterialLevel,
    int MaterialDifficultyLevel,
    string QuestionLevel,
    int QuestionDifficultyLevel,
    string Status,
    int QuestionCount,
    int? Score,
    int? CorrectCount,
    string AudioUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SubmittedAt);

public sealed record ListeningPracticeResponse(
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
    DateTimeOffset? SubmittedAt,
    IReadOnlyList<AiPracticeQuestionResponse> Questions);

public sealed record SubmitListeningPracticeRequest(
    IReadOnlyList<AiPracticeAnswerRequest> Answers);

public sealed record SubmitListeningPracticeResponse(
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
    int CorrectCount,
    int Score,
    long AudioId,
    string AudioUrl,
    string AudioContentType,
    DateTimeOffset SubmittedAt,
    IReadOnlyList<AiPracticeQuestionResultResponse> Results);
