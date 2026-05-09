namespace EngLearning.Api.Contracts;

public sealed record RegisterRequest(
    string Username,
    string Password,
    string? DisplayName);

public sealed record LoginRequest(
    string Username,
    string Password);

public sealed record RefreshTokenRequest(
    string RefreshToken);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserProfileResponse User);

public sealed record UserProfileResponse(
    long Id,
    string Username,
    string? DisplayName);
