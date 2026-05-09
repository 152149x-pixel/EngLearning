using System.Collections.Concurrent;

namespace EngLearning.Api.Security;

/// <summary>
/// 基于 IP 的登录失败次数限制器。
/// 同一 IP 在滑动窗口内密码错误达到上限后，暂时拒绝登录请求。
/// </summary>
public sealed class LoginRateLimiter
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, IpRecord> _records = new();
    private DateTimeOffset _lastCleanup = DateTimeOffset.UtcNow;

    /// <summary>
    /// 检查该 IP 是否已被锁定（失败次数达到上限）。
    /// </summary>
    public bool IsBlocked(string ipAddress)
    {
        CleanupIfNeeded();

        if (_records.TryGetValue(ipAddress, out var record))
        {
            record.PruneExpired();
            return record.FailedCount >= MaxFailedAttempts;
        }

        return false;
    }

    /// <summary>
    /// 记录一次登录失败。
    /// </summary>
    public void RecordFailure(string ipAddress)
    {
        var record = _records.GetOrAdd(ipAddress, _ => new IpRecord());
        record.AddFailure();
    }

    /// <summary>
    /// 登录成功后清除该 IP 的失败记录。
    /// </summary>
    public void RecordSuccess(string ipAddress)
    {
        _records.TryRemove(ipAddress, out _);
    }

    /// <summary>
    /// 获取该 IP 剩余的锁定时间。
    /// </summary>
    public TimeSpan? GetRemainingLockout(string ipAddress)
    {
        if (_records.TryGetValue(ipAddress, out var record))
        {
            record.PruneExpired();
            if (record.FailedCount >= MaxFailedAttempts && record.OldestTimestamp is { } oldest)
            {
                var unlockAt = oldest + Window;
                var remaining = unlockAt - DateTimeOffset.UtcNow;
                return remaining > TimeSpan.Zero ? remaining : null;
            }
        }

        return null;
    }

    private void CleanupIfNeeded()
    {
        var now = DateTimeOffset.UtcNow;
        if (now - _lastCleanup < CleanupInterval) return;
        _lastCleanup = now;

        foreach (var (ip, record) in _records)
        {
            record.PruneExpired();
            if (record.FailedCount == 0)
            {
                _records.TryRemove(ip, out _);
            }
        }
    }

    private sealed class IpRecord
    {
        private readonly object _lock = new();
        private readonly List<DateTimeOffset> _timestamps = [];

        public int FailedCount
        {
            get
            {
                lock (_lock) return _timestamps.Count;
            }
        }

        public DateTimeOffset? OldestTimestamp
        {
            get
            {
                lock (_lock) return _timestamps.Count > 0 ? _timestamps[0] : null;
            }
        }

        public void AddFailure()
        {
            lock (_lock)
            {
                _timestamps.Add(DateTimeOffset.UtcNow);
            }
        }

        public void PruneExpired()
        {
            var cutoff = DateTimeOffset.UtcNow - Window;
            lock (_lock)
            {
                _timestamps.RemoveAll(t => t < cutoff);
            }
        }
    }
}
