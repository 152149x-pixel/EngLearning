namespace EngLearning.Api.Models;

public sealed record SentenceAnalysisItem(
    string Sentence,
    string Translation,
    string Pattern,
    string Analysis);
