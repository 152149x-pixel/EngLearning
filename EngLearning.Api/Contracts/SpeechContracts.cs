namespace EngLearning.Api.Contracts;

public sealed record GenerateSpeechRequest(
    long? ArticleId,
    string? Text,
    string? SourceKind,
    string? ProviderId,
    string? Voice,
    string? ResponseFormat,
    double? Speed,
    string? Instructions);

public sealed record SpeechResponse(
    long Id,
    string SourceKind,
    long? ArticleId,
    string ProviderId,
    string Voice,
    string Model,
    string ResponseFormat,
    double Speed,
    int TextLength,
    string Url,
    string ContentType,
    DateTimeOffset CreatedAt,
    bool Cached);
