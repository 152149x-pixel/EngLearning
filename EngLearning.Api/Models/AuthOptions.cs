namespace EngLearning.Api.Models;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>
    /// Access token 有效时间（分钟）。默认 30 分钟。
    /// </summary>
    public int AccessTokenMinutes { get; set; } = 30;

    /// <summary>
    /// Refresh token 有效时间（天）。默认 30 天。
    /// </summary>
    public int RefreshTokenDays { get; set; } = 30;

    /// <summary>
    /// 兼容旧配置：如果设置了 SessionDays，用作 RefreshTokenDays 的回退值。
    /// </summary>
    public int SessionDays { get; set; } = 30;
}
