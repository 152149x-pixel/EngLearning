namespace EngLearning.Api.Models;

public sealed record GeneratedAiPractice(
    string Title,
    string PracticeType,
    string Passage,
    string Translation,
    IReadOnlyList<GeneratedAiPracticeQuestion> Questions,
    string? OpenAiResponseId,
    string RawText);

public sealed record GeneratedAiPracticeQuestion(
    int OrderIndex,
    string QuestionType,
    string Prompt,
    IReadOnlyList<string> Options,
    int CorrectIndex,
    string Explanation);
