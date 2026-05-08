using EngLearning.Api.Data;

namespace EngLearning.Api.Services;

public sealed class GenerationJobWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly GenerationJobQueue _queue;
    private readonly DatabaseInitializationState _databaseState;
    private readonly ILogger<GenerationJobWorker> _logger;

    public GenerationJobWorker(
        IServiceScopeFactory scopeFactory,
        GenerationJobQueue queue,
        DatabaseInitializationState databaseState,
        ILogger<GenerationJobWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _queue = queue;
        _databaseState = databaseState;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await WaitForDatabaseAsync(stoppingToken);
        await RequeueUnfinishedJobsAsync(stoppingToken);

        await foreach (var jobId in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<GenerationJobService>();
                await service.RunJobAsync(jobId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Generation job {JobId} failed before it could be marked.", jobId);
            }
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
