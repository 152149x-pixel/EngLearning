namespace EngLearning.Api.Contracts;

public sealed record WordLibraryResponse(
    long Id,
    string Name,
    string SourceFile,
    int TotalWords,
    int LearnedWords,
    int RemainingWords,
    DateTimeOffset CreatedAt);

public sealed record DrawWordsRequest(int Count);

public sealed record DrawWordsResponse(
    long LibraryId,
    string LibraryName,
    IReadOnlyList<DrawnWordResponse> Words,
    int RemainingWords);

public sealed record AiSelectWordsRequest(
    int Count,
    string? Topic,
    string? Genre,
    string? OutputMode,
    int? DifficultyLevel,
    int? CandidatePoolSize);

public sealed record AiSelectWordsResponse(
    long LibraryId,
    string LibraryName,
    string OutputMode,
    string? Topic,
    string? Genre,
    string Level,
    int DifficultyLevel,
    IReadOnlyList<DrawnWordResponse> Words,
    int RemainingWords,
    string? SelectionReason,
    string? OpenAiResponseId);

public sealed record SaveAiSelectedWordsRequest(
    string? OutputMode,
    string? Topic,
    string? Genre,
    int? DifficultyLevel,
    IReadOnlyList<DrawnWordResponse> Words,
    string? SelectionReason,
    string? OpenAiResponseId);

public sealed record DrawnWordResponse(
    long Id,
    long LibraryId,
    string English,
    string Chinese,
    int Position,
    DateTimeOffset? DrawnAt = null,
    string? ExampleSentence = null,
    string? ExampleTranslation = null);

public sealed record DrawnWordsResponse(
    IReadOnlyList<DrawnWordResponse> Words);

public sealed record ImportWordLibrariesRequest(
    string? DirectoryPath,
    bool ReplaceExisting = false);

public sealed record ImportWordLibrariesResponse(
    int ImportedLibraries,
    int ImportedWords,
    IReadOnlyList<string> SkippedFiles);
