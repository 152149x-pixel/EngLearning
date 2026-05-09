using EngLearning.Api.Security;

namespace EngLearning.Api.Services;

/// <summary>
/// 后台定时任务，定期清理过期和已撤销的 session 记录。
/// </summary>
public sealed class SessionCleanupHostedService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SessionCleanupHostedService> _logger;

    public SessionCleanupHostedService(IServiceScopeFactory scopeFactory, ILogger<SessionCleanupHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // 启动后等待一段时间再开始清理，避免启动时数据库还未就绪
        await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var userService = scope.ServiceProvider.GetRequiredService<UserService>();
                await userService.CleanupExpiredSessionsAsync(stoppingToken);

                var rateLimiter = scope.ServiceProvider.GetRequiredService<LoginRateLimiter>();
                await rateLimiter.CleanupExpiredAsync(stoppingToken);

                _logger.LogInformation("Session and rate-limit cleanup completed.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Session cleanup failed.");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }
}
