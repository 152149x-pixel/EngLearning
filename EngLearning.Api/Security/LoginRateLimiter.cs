using EngLearning.Api.Data;
using MySqlConnector;

namespace EngLearning.Api.Security;

/// <summary>
/// 基于 IP 的登录失败次数限制器，使用数据库存储。
/// 支持多实例部署和服务重启后状态保持。
/// </summary>
public sealed class LoginRateLimiter
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly MySqlConnectionFactory _connectionFactory;

    public LoginRateLimiter(MySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>
    /// 检查该 IP 是否已被锁定（失败次数达到上限）。
    /// </summary>
    public async Task<bool> IsBlockedAsync(string ipAddress, CancellationToken cancellationToken = default)
    {
        var count = await GetFailureCountAsync(ipAddress, cancellationToken);
        return count >= MaxFailedAttempts;
    }

    /// <summary>
    /// 记录一次登录失败。
    /// </summary>
    public async Task RecordFailureAsync(string ipAddress, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            INSERT INTO login_attempts (ip_address, attempted_at)
            VALUES (@ip, @now)
            """,
            connection);
        command.Parameters.AddWithValue("@ip", ipAddress);
        command.Parameters.AddWithValue("@now", DateTimeOffset.UtcNow.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// 登录成功后清除该 IP 的失败记录。
    /// </summary>
    public async Task RecordSuccessAsync(string ipAddress, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            DELETE FROM login_attempts WHERE ip_address = @ip
            """,
            connection);
        command.Parameters.AddWithValue("@ip", ipAddress);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// 获取该 IP 剩余的锁定时间。
    /// </summary>
    public async Task<TimeSpan?> GetRemainingLockoutAsync(string ipAddress, CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT MIN(attempted_at) as oldest
            FROM login_attempts
            WHERE ip_address = @ip AND attempted_at > @cutoff
            """,
            connection);
        command.Parameters.AddWithValue("@ip", ipAddress);
        command.Parameters.AddWithValue("@cutoff", (DateTimeOffset.UtcNow - Window).UtcDateTime);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        if (result is DateTime oldest)
        {
            var unlockAt = new DateTimeOffset(oldest, TimeSpan.Zero) + Window;
            var remaining = unlockAt - DateTimeOffset.UtcNow;
            return remaining > TimeSpan.Zero ? remaining : null;
        }

        return null;
    }

    /// <summary>
    /// 清理过期的失败记录（由 SessionCleanupHostedService 调用）。
    /// </summary>
    public async Task CleanupExpiredAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            DELETE FROM login_attempts WHERE attempted_at < @cutoff
            """,
            connection);
        command.Parameters.AddWithValue("@cutoff", (DateTimeOffset.UtcNow - Window).UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<int> GetFailureCountAsync(string ipAddress, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT COUNT(*)
            FROM login_attempts
            WHERE ip_address = @ip AND attempted_at > @cutoff
            """,
            connection);
        command.Parameters.AddWithValue("@ip", ipAddress);
        command.Parameters.AddWithValue("@cutoff", (DateTimeOffset.UtcNow - Window).UtcDateTime);

        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }
}
