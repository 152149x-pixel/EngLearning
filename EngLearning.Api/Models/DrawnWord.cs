namespace EngLearning.Api.Models;

public sealed record DrawnWord(
    long Id,
    long LibraryId,
    string English,
    string Chinese,
    int Position,
    DateTimeOffset? DrawnAt = null,
    string? ExampleSentence = null,
    string? ExampleTranslation = null);
