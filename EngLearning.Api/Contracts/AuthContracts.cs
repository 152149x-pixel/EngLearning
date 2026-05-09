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

/// <summary>
/// 内部使用：包含实际 token 值（用于设置 cookie）。
/// </summary>
public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserProfileResponse User);

/// <summary>
/// 返回给客户端的响应：不包含 token（token 通过 httpOnly cookie 传递）。
/// </summary>
public sealed record AuthPublicResponse(
    DateTimeOffset AccessTokenExpiresAt,
    DateTimeOffset RefreshTokenExpiresAt,
    UserProfileResponse User);

public sealed record UserProfileResponse(
    long Id,
    string Username,
    string? DisplayName);
