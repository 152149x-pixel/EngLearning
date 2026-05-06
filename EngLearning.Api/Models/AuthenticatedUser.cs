namespace EngLearning.Api.Models;

public sealed record AuthenticatedUser(
    long Id,
    string Username,
    string? DisplayName);
