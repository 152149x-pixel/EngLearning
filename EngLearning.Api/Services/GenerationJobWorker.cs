using EngLearning.Api.Data;
using System.Collections.Concurrent;

namespace EngLearning.Api.Services;

public sealed class GenerationJobWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly GenerationJobQueue _queue;
    private readonly DatabaseInitializationState _databaseState;
    private readonly ILogger<GenerationJobWorker> _logger;
    private readonly GenerationConcurrencyLimiter _concurrencyLimiter;
    private readonly ConcurrentDictionary<Task, byte> _runningTasks = new();

    public GenerationJobWorker(
        IServiceScopeFactory scopeFactory,
        GenerationJobQueue queue,
        DatabaseInitializationState databaseState,
        GenerationConcurrencyLimiter concurrencyLimiter,
        ILogger<GenerationJobWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _queue = queue;
        _databaseState = databaseState;
        _concurrencyLimiter = concurrencyLimiter;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await WaitForDatabaseAsync(stoppingToken);
        await RequeueUnfinishedJobsAsync(stoppingToken);

        await foreach (var jobId in _queue.ReadAllAsync(stoppingToken))
        {
            var task = ProcessJobAsync(jobId, stoppingToken);
            _runningTasks.TryAdd(task, 0);
            _ = task.ContinueWith(
                completedTask => _runningTasks.TryRemove(completedTask, out _),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        await Task.WhenAll(_runningTasks.Keys);
    }

    private async Task ProcessJobAsync(long jobId, CancellationToken stoppingToken)
    {
        try
        {
            await using var lookupScope = _scopeFactory.CreateAsyncScope();
            var lookupService = lookupScope.ServiceProvider.GetRequiredService<GenerationJobService>();
            var userId = await lookupService.GetJobUserIdAsync(jobId, stoppingToken);
            if (!userId.HasValue)
            {
                return;
            }

            await _concurrencyLimiter.RunAsync(userId.Value, async () =>
            {
                await using var runScope = _scopeFactory.CreateAsyncScope();
                var service = runScope.ServiceProvider.GetRequiredService<GenerationJobService>();
                await service.RunJobAsync(jobId, stoppingToken);
            }, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Generation job {JobId} failed before it could be marked.", jobId);
        }
    }

    private async Task WaitForDatabaseAsync(CancellationToken stoppingToken)
    {
        while (!_databaseState.GetSnapshot().IsReady)
        {
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task RequeueUnfinishedJobsAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<GenerationJobService>();
            await service.RequeueUnfinishedJobsAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to requeue unfinished generation jobs.");
        }
    }
}
