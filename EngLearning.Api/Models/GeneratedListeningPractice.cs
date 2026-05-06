namespace EngLearning.Api.Models;

public sealed record GeneratedListeningPractice(
    string Title,
    string ContentType,
    string Content,
    string Translation,
    IReadOnlyList<GeneratedAiPracticeQuestion> Questions,
    string? OpenAiResponseId,
    string RawText);
