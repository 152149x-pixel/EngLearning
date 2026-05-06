using System.Text.Json;
using MySqlConnector;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: SqlScriptRunner <appsettings-json-path> <sql-file-path>");
    return 1;
}

var configPath = Path.GetFullPath(args[0]);
var sqlPath = Path.GetFullPath(args[1]);

if (!File.Exists(configPath))
{
    Console.Error.WriteLine($"Config file not found: {configPath}");
    return 2;
}

if (!File.Exists(sqlPath))
{
    Console.Error.WriteLine($"SQL file not found: {sqlPath}");
    return 3;
}

var configJson = await File.ReadAllTextAsync(configPath);
using var configDocument = JsonDocument.Parse(configJson);
var connectionString = configDocument.RootElement
    .GetProperty("ConnectionStrings")
    .GetProperty("Default")
    .GetString();

if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("ConnectionStrings:Default is empty.");
    return 4;
}

var builder = new MySqlConnectionStringBuilder(connectionString)
{
    AllowUserVariables = true
};

var sql = await File.ReadAllTextAsync(sqlPath);

await using var connection = new MySqlConnection(builder.ConnectionString);
await connection.OpenAsync();

await using (var command = connection.CreateCommand())
{
    command.CommandTimeout = 0;
    command.CommandText = sql;
    await command.ExecuteNonQueryAsync();
}

await using (var verifyCommand = connection.CreateCommand())
{
    verifyCommand.CommandText = """
        SELECT COUNT(*) AS library_count,
               COALESCE(SUM(total_words), 0) AS total_words
        FROM word_libraries;
        """;

    await using var reader = await verifyCommand.ExecuteReaderAsync();
    if (await reader.ReadAsync())
    {
        Console.WriteLine($"LIBRARIES={reader.GetInt32("library_count")}");
        Console.WriteLine($"TOTAL_WORDS={reader.GetInt64("total_words")}");
    }
}

await using (var detailCommand = connection.CreateCommand())
{
    detailCommand.CommandText = """
        SELECT name, total_words
        FROM word_libraries
        ORDER BY id;
        """;

    await using var reader = await detailCommand.ExecuteReaderAsync();
    while (await reader.ReadAsync())
    {
        Console.WriteLine($"{reader.GetString("name")}|{reader.GetInt32("total_words")}");
    }
}

return 0;
