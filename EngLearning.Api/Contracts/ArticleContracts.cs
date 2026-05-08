namespace EngLearning.Api.Contracts;

public sealed record GenerateArticleRequest(
    IReadOnlyList<long> WordIds,
    string? Topic,
    string? Level,
    int? Paragraphs,
    string? Length,
    string? OutputMode,
    string? Genre,
    int? DifficultyLevel);

public sealed record GeneratedContentResponse(
    string Content,
    string Translation,
    IReadOnlyList<SentenceAnalysisResponse> SentenceAnalyses);

public sealed record GenerateArticleResponse(
    long ArticleId,
    string Title,
    string OutputMode,
    string? Topic,
    string? Genre,
    string Level,
    int DifficultyLevel,
    string Length,
    GeneratedContentResponse? Article,
    GeneratedContentResponse? Dialogue,
    IReadOnlyList<DrawnWordResponse> Words,
    string? OpenAiResponseId,
    DateTimeOffset CreatedAt,
    IReadOnlyList<GeneratedArticleItemResponse> Items);

public sealed record GeneratedArticleItemResponse(
    int Index,
    long ArticleId,
    string Title,
    string OutputMode,
    string? Topic,
    string? Genre,
    string Level,
    int DifficultyLevel,
    string Length,
    GeneratedContentResponse? Article,
    GeneratedContentResponse? Dialogue,
    IReadOnlyList<DrawnWordResponse> Words,
    string? OpenAiResponseId,
    DateTimeOffset CreatedAt);

public sealed record SaveGeneratedArticleRequest(
    string Title,
    string? OutputMode,
    string? Topic,
    string? Genre,
    string? Level,
    int? DifficultyLevel,
    string? Length,
    GeneratedContentResponse? Article,
    GeneratedContentResponse? Dialogue,
    IReadOnlyList<DrawnWordResponse> Words,
    string? OpenAiResponseId);

public sealed record ArticleSummaryResponse(
    long Id,
    string Title,
    string? Topic,
    string Level,
    int DifficultyLevel,
    string Length,
    string OutputMode,
    string? Genre,
    DateTimeOffset CreatedAt);

public sealed record ArticleDetailResponse(
    long Id,
    string Title,
    string OutputMode,
    string? Topic,
    string? Genre,
    string Level,
    int DifficultyLevel,
    string Length,
    GeneratedContentResponse? Article,
    GeneratedContentResponse? Dialogue,
    string? OpenAiResponseId,
    IReadOnlyList<DrawnWordResponse> Words,
    DateTimeOffset CreatedAt);

public sealed record SentenceAnalysisResponse(
    string Sentence,
    string Translation,
    string Pattern,
    string Analysis);
