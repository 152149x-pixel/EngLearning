using EngLearning.Api.Contracts;
using EngLearning.Api.Data;

namespace EngLearning.Api.Services;

public sealed class WordSpeechGenerationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly WordSpeechGenerationQueue _queue;
    private readonly DatabaseInitializationState _databaseState;
    private readonly ILogger<WordSpeechGenerationWorker> _logger;

    public WordSpeechGenerationWorker(
        IServiceScopeFactory scopeFactory,
        WordSpeechGenerationQueue queue,
        DatabaseInitializationState databaseState,
        ILogger<WordSpeechGenerationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _queue = queue;
        _databaseState = databaseState;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await WaitForDatabaseAsync(stoppingToken);

        await foreach (var batch in _queue.ReadAllAsync(stoppingToken))
        {
            await GenerateBatchAsync(batch, stoppingToken);
        }
    }

    private async Task GenerateBatchAsync(WordSpeechGenerationBatch batch, CancellationToken stoppingToken)
    {
        var words = batch.Words
            .Select(static word => word.Trim())
            .Where(static word => !string.IsNullOrWhiteSpace(word))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (words.Length == 0)
        {
            return;
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        var generationJobService = scope.ServiceProvider.GetRequiredService<GenerationJobService>();

        foreach (var word in words)
        {
            try
            {
                await generationJobService.GenerateSpeechLoggedAsync(
                    batch.UserId,
                    new GenerateSpeechRequest(
                        ArticleId: null,
                        Text: word,
                        SourceKind: "word",
                        ProviderId: null,
                        Voice: null,
                        ResponseFormat: null,
                        Speed: null,
                        Instructions: "Read this vocabulary item clearly as a standalone English word or phrase."),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Failed to generate TTS for word '{Word}' for user {UserId}.", word, batch.UserId);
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
}
