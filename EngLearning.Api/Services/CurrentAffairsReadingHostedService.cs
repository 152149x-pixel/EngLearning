using EngLearning.Api.Data;

namespace EngLearning.Api.Services;

public sealed class CurrentAffairsReadingHostedService : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan StartupRetryDelay = TimeSpan.FromSeconds(10);

    private readonly IServiceProvider _serviceProvider;
    private readonly DatabaseInitializationState _databaseState;
    private readonly ILogger<CurrentAffairsReadingHostedService> _logger;

    public CurrentAffairsReadingHostedService(
        IServiceProvider serviceProvider,
        DatabaseInitializationState databaseState,
        ILogger<CurrentAffairsReadingHostedService> logger)
    {
        _serviceProvider = serviceProvider;
        _databaseState = databaseState;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested && !_databaseState.GetSnapshot().IsReady)
        {
            try
            {
                await Task.Delay(StartupRetryDelay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<CurrentAffairsReadingService>();
                await service.EnsureTodayAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Failed to ensure today's current-affairs reading.");
            }

            try
            {
                await Task.Delay(CheckInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
