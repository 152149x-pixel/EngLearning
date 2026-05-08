using System.Collections.Concurrent;

namespace EngLearning.Api.Services;

public sealed class GenerationConcurrencyLimiter
{
    public const int MaxConcurrentJobsPerUser = 10;

    private readonly ConcurrentDictionary<long, SemaphoreSlim> _userLimiters = new();

    public async Task RunAsync(long userId, Func<Task> action, CancellationToken cancellationToken)
    {
        var limiter = _userLimiters.GetOrAdd(userId, static _ => new SemaphoreSlim(MaxConcurrentJobsPerUser));
        await limiter.WaitAsync(cancellationToken);
        try
        {
            await action();
        }
        finally
        {
            limiter.Release();
        }
    }

    public async Task<T> RunAsync<T>(long userId, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        var limiter = _userLimiters.GetOrAdd(userId, static _ => new SemaphoreSlim(MaxConcurrentJobsPerUser));
        await limiter.WaitAsync(cancellationToken);
        try
        {
            return await action();
        }
        finally
        {
            limiter.Release();
        }
    }
}
