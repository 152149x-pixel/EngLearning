using EngLearning.Api.Models;
using EngLearning.Api.Services;

namespace EngLearning.Api.Data;

public sealed class DatabaseInitializationHostedService : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly IConfiguration _configuration;
    private readonly ILogger<DatabaseInitializationHostedService> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly DatabaseInitializationState _state;

    public DatabaseInitializationHostedService(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        DatabaseInitializationState state,
        ILogger<DatabaseInitializationHostedService> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _state = state;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            _state.MarkAttempt();

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
                await initializer.InitializeAsync(stoppingToken);

                _state.MarkReady();
                LogInformationSafely($"Database initialization succeeded for {_state.ConnectionTarget}.");

                await TryAutoImportAsync(scope.ServiceProvider, stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _state.MarkFailure(exception.Message);
                LogWarningSafely(
                    exception,
                    $"Database initialization failed for {_state.ConnectionTarget}. Retrying in {RetryDelay.TotalSeconds} seconds.");
            }

            try
            {
                await Task.Delay(RetryDelay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private async Task TryAutoImportAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var importOptions = _configuration.GetSection(WordBankImportOptions.SectionName).Get<WordBankImportOptions>()
            ?? new WordBankImportOptions();

        if (!importOptions.AutoImportOnStartup)
        {
            return;
        }

        try
        {
            var wordLibraryService = serviceProvider.GetRequiredService<WordLibraryService>();
            var importResult = await wordLibraryService.ImportFolderAsync(
                importOptions.DirectoryPath,
                replaceExisting: false,
                cancellationToken);

            LogInformationSafely(
                $"Auto-import completed from {importOptions.DirectoryPath}: {importResult.ImportedLibraries} libraries, {importResult.ImportedWords} words, {importResult.SkippedFiles.Count} skipped files.");
        }
        catch (Exception exception)
        {
            LogWarningSafely(exception, $"Auto-import failed from {importOptions.DirectoryPath}.");
        }
    }

    private void LogInformationSafely(string message)
    {
        try
        {
            _logger.LogInformation("{Message}", message);
        }
        catch
        {
            Console.WriteLine(message);
        }
    }

    private void LogWarningSafely(Exception exception, string message)
    {
        try
        {
            _logger.LogWarning(exception, "{Message}", message);
        }
        catch
        {
            Console.Error.WriteLine(message);
            Console.Error.WriteLine(exception);
        }
    }
}
