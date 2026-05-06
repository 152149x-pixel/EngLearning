namespace EngLearning.Api.Contracts;

public sealed record RegisterRequest(
    string Username,
    string Password,
    string? DisplayName);

public sealed record LoginRequest(
    string Username,
    string Password);

public sealed record AuthResponse(
    string Token,
    DateTimeOffset ExpiresAt,
    UserProfileResponse User);

public sealed record UserProfileResponse(
    long Id,
    string Username,
    string? DisplayName);
