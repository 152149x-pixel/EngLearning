using MySqlConnector;

namespace EngLearning.Api.Data;

public sealed class MySqlConnectionFactory
{
    private readonly string _connectionString;

    public MySqlConnectionFactory(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing ConnectionStrings:Default MySQL connection string.");
        var builder = new MySqlConnectionStringBuilder(connectionString)
        {
            ConnectionReset = false
        };
        _connectionString = builder.ConnectionString;
    }

    public async ValueTask<MySqlConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
