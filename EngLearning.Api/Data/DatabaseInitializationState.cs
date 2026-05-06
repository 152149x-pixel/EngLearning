using MySqlConnector;

namespace EngLearning.Api.Data;

public sealed class DatabaseInitializationState
{
    private readonly object _sync = new();
    private int _attemptCount;
    private bool _isReady;
    private DateTimeOffset? _lastAttemptUtc;
    private string? _lastError;
    private DateTimeOffset? _lastSuccessUtc;

    public DatabaseInitializationState(IConfiguration configuration)
    {
        ConnectionTarget = DescribeConnectionTarget(configuration.GetConnectionString("Default"));
    }

    public string ConnectionTarget { get; }

    public DatabaseInitializationSnapshot GetSnapshot()
    {
        lock (_sync)
        {
            return new DatabaseInitializationSnapshot(
                _isReady,
                _attemptCount,
                _lastAttemptUtc,
                _lastSuccessUtc,
                _lastError,
                ConnectionTarget);
        }
    }

    public void MarkAttempt()
    {
        lock (_sync)
        {
            _attemptCount++;
            _lastAttemptUtc = DateTimeOffset.UtcNow;
        }
    }

    public void MarkReady()
    {
        lock (_sync)
        {
            _isReady = true;
            _lastError = null;
            _lastSuccessUtc = DateTimeOffset.UtcNow;
        }
    }

    public void MarkFailure(string message)
    {
        lock (_sync)
        {
            _isReady = false;
            _lastError = message;
        }
    }

    private static string DescribeConnectionTarget(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return "ConnectionStrings:Default not configured";
        }

        try
        {
            var builder = new MySqlConnectionStringBuilder(connectionString);
            var server = string.IsNullOrWhiteSpace(builder.Server) ? "(server not set)" : builder.Server;
            var database = string.IsNullOrWhiteSpace(builder.Database) ? "(database not set)" : builder.Database;
            return $"{server}:{builder.Port}/{database}";
        }
        catch
        {
            return "ConnectionStrings:Default is invalid";
        }
    }
}

public sealed record DatabaseInitializationSnapshot(
    bool IsReady,
    int AttemptCount,
    DateTimeOffset? LastAttemptUtc,
    DateTimeOffset? LastSuccessUtc,
    string? LastError,
    string ConnectionTarget);
