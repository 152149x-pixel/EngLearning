namespace EngLearning.Api.Contracts;

public sealed record WordLibraryResponse(
    long Id,
    string Name,
    string SourceFile,
    int TotalWords,
    int LearnedWords,
    int RemainingWords,
    DateTimeOffset CreatedAt,
    bool IsAggregate = false);

public sealed record DrawWordsRequest(
    int Count,
    IReadOnlyList<int>? DifficultyLevels = null);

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
    string? ExampleTranslation = null,
    int? DifficultyLevel = null,
    string? DifficultyName = null);

public sealed record LibraryWordResponse(
    long Id,
    long LibraryId,
    string English,
    string Chinese,
    int Position,
    int? DifficultyLevel,
    string? DifficultyName);

public sealed record LibraryWordsResponse(
    long LibraryId,
    IReadOnlyList<LibraryWordResponse> Words,
    int Total,
    int Offset,
    int Limit,
    bool HasMore = false,
    int? NextOffset = null);

public sealed record WordTestWordsRequest(
    IReadOnlyList<DateOnly>? Days,
    int? TimezoneOffsetMinutes);

public sealed record WordTestWordResponse(
    long Id,
    long LibraryId,
    string English,
    string Chinese,
    int Position,
    DateTimeOffset DrawnAt,
    int ErrorCount);

public sealed record WordTestWordsResponse(
    IReadOnlyList<WordTestWordResponse> Words);

public sealed record WordTestSubmitRequest(
    IReadOnlyList<DateOnly>? Days,
    IReadOnlyList<long> WordIds,
    IReadOnlyList<long> IncorrectWordIds,
    int? RoundNumber,
    int? TimezoneOffsetMinutes);

public sealed record WordTestSubmitResponse(
    long SessionId,
    int TotalWords,
    int IncorrectWords,
    int Score,
    DateTimeOffset CompletedAt);

public sealed record PersonalWordResponse(
    long Id,
    long LibraryId,
    string LibraryName,
    string English,
    string Chinese,
    int Position,
    DateTimeOffset DrawnAt,
    int ErrorCount,
    DateTimeOffset? LastWrongAt);

public sealed record PersonalWordsResponse(
    IReadOnlyList<PersonalWordResponse> Words);

public sealed record DrawnWordsResponse(
    IReadOnlyList<DrawnWordResponse> Words);

public sealed record ImportWordLibrariesRequest(
    string? DirectoryPath,
    bool ReplaceExisting = false);

public sealed record ImportWordLibrariesResponse(
    int ImportedLibraries,
    int ImportedWords,
    IReadOnlyList<string> SkippedFiles);
