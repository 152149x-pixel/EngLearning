namespace EngLearning.Api.Models;

public sealed record AiPracticeReviewItem(
    int OrderIndex,
    string Prompt,
    IReadOnlyList<string> Options,
    int CorrectIndex,
    int? SelectedIndex,
    string Explanation);
