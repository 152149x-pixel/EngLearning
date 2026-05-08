namespace EngLearning.Api.Models;

public sealed record GeneratedWritingPractice(
    string Title,
    string Prompt,
    string Requirements,
    string SampleEssay,
    string SampleTranslation,
    string SampleAnalysis,
    string? OpenAiResponseId,
    string RawText);

public sealed record GeneratedWritingEvaluation(
    int Score,
    string OverallFeedback,
    string CorrectedEssay,
    IReadOnlyList<WritingErrorItem> Errors,
    string? OpenAiResponseId,
    string RawText);

public sealed record WritingErrorItem(
    int OrderIndex,
    string ErrorType,
    string Original,
    string Correction,
    string Explanation);
