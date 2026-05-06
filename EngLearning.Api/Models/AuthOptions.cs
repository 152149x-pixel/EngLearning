namespace EngLearning.Api.Models;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public int SessionDays { get; set; } = 30;
}
