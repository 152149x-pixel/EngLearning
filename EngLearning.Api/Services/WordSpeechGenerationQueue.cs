using System.Threading.Channels;

namespace EngLearning.Api.Services;

public sealed record WordSpeechGenerationBatch(long UserId, IReadOnlyList<string> Words);

public sealed class WordSpeechGenerationQueue
{
    private readonly Channel<WordSpeechGenerationBatch> _channel = Channel.CreateUnbounded<WordSpeechGenerationBatch>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false
    });

    public bool TryEnqueue(WordSpeechGenerationBatch batch)
    {
        if (batch.Words.Count == 0)
        {
            return false;
        }

        return _channel.Writer.TryWrite(batch);
    }

    public IAsyncEnumerable<WordSpeechGenerationBatch> ReadAllAsync(CancellationToken cancellationToken)
    {
        return _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
