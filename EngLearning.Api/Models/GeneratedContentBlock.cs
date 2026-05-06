namespace EngLearning.Api.Models;

public sealed record GeneratedContentBlock(
    string Content,
    string Translation,
    IReadOnlyList<SentenceAnalysisItem> SentenceAnalyses);
