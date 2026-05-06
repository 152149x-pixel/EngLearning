namespace EngLearning.Api.Models;

public sealed record AiSelectedWords(
    IReadOnlyList<long> WordIds,
    string? Reason,
    string? OpenAiResponseId,
    string RawText);

public sealed record GeneratedPhraseExample(
    string Phrase,
    string Sentence,
    string Translation);
