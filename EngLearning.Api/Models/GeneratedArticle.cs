namespace EngLearning.Api.Models;

public sealed record GeneratedArticle(
    string Title,
    string OutputMode,
    GeneratedContentBlock? Article,
    GeneratedContentBlock? Dialogue,
    string? OpenAiResponseId,
    string RawText);
