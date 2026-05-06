using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using EngLearning.Api.Security;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class UserService
{
    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly PasswordHasher _passwordHasher;
    private readonly SessionTokenService _tokenService;
    private readonly AuthOptions _authOptions;

    public UserService(
        MySqlConnectionFactory connectionFactory,
        PasswordHasher passwordHasher,
        SessionTokenService tokenService,
        IOptions<AuthOptions> authOptions)
    {
        _connectionFactory = connectionFactory;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _authOptions = authOptions.Value;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var username = NormalizeUsername(request.Username);
        ValidatePassword(request.Password);

        var now = DateTimeOffset.UtcNow;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        try
        {
            await using var command = new MySqlCommand(
                """
                INSERT INTO users (username, display_name, password_hash, created_at)
                VALUES (@username, @displayName, @passwordHash, @createdAt)
                """,
                connection);
            command.Parameters.AddWithValue("@username", username);
            command.Parameters.AddWithValue("@displayName", string.IsNullOrWhiteSpace(request.DisplayName) ? DBNull.Value : request.DisplayName.Trim());
            command.Parameters.AddWithValue("@passwordHash", _passwordHasher.Hash(request.Password));
            command.Parameters.AddWithValue("@createdAt", now.UtcDateTime);

            await command.ExecuteNonQueryAsync(cancellationToken);
            var userId = command.LastInsertedId;
            var user = new UserProfileResponse(userId, username, request.DisplayName?.Trim());
            return await CreateSessionAsync(connection, user, cancellationToken);
        }
        catch (MySqlException exception) when (exception.Number == 1062)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Username already exists.");
        }
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var username = NormalizeUsername(request.Username);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT id, username, display_name, password_hash
            FROM users
            WHERE username = @username
            LIMIT 1
            """,
            connection);
        command.Parameters.AddWithValue("@username", username);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new AppException(StatusCodes.Status401Unauthorized, "Invalid username or password.");
        }

        var userId = reader.GetInt64("id");
        var storedUsername = reader.GetString("username");
        var displayName = reader.IsDBNull(reader.GetOrdinal("display_name")) ? null : reader.GetString("display_name");
        var passwordHash = reader.GetString("password_hash");
        await reader.CloseAsync();

        if (!_passwordHasher.Verify(request.Password, passwordHash))
        {
            throw new AppException(StatusCodes.Status401Unauthorized, "Invalid username or password.");
        }

        return await CreateSessionAsync(connection, new UserProfileResponse(userId, storedUsername, displayName), cancellationToken);
    }

    public async Task<AuthenticatedUser?> ValidateSessionAsync(string token, CancellationToken cancellationToken)
    {
        var tokenHash = _tokenService.HashToken(token);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT u.id, u.username, u.display_name
            FROM user_sessions s
            INNER JOIN users u ON u.id = s.user_id
            WHERE s.token_hash = @tokenHash
              AND s.revoked_at IS NULL
              AND s.expires_at > @now
            LIMIT 1
            """,
            connection);
        command.Parameters.AddWithValue("@tokenHash", tokenHash);
        command.Parameters.AddWithValue("@now", DateTimeOffset.UtcNow.UtcDateTime);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new AuthenticatedUser(
            reader.GetInt64("id"),
            reader.GetString("username"),
            reader.IsDBNull(reader.GetOrdinal("display_name")) ? null : reader.GetString("display_name"));
    }

    public async Task LogoutAsync(long userId, string token, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            UPDATE user_sessions
            SET revoked_at = @now
            WHERE user_id = @userId AND token_hash = @tokenHash AND revoked_at IS NULL
            """,
            connection);
        command.Parameters.AddWithValue("@now", DateTimeOffset.UtcNow.UtcDateTime);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@tokenHash", _tokenService.HashToken(token));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<AuthResponse> CreateSessionAsync(MySqlConnection connection, UserProfileResponse user, CancellationToken cancellationToken)
    {
        var token = _tokenService.CreateToken();
        var expiresAt = DateTimeOffset.UtcNow.AddDays(Math.Max(1, _authOptions.SessionDays));

        await using var command = new MySqlCommand(
            """
            INSERT INTO user_sessions (user_id, token_hash, created_at, expires_at)
            VALUES (@userId, @tokenHash, @createdAt, @expiresAt)
            """,
            connection);
        command.Parameters.AddWithValue("@userId", user.Id);
        command.Parameters.AddWithValue("@tokenHash", _tokenService.HashToken(token));
        command.Parameters.AddWithValue("@createdAt", DateTimeOffset.UtcNow.UtcDateTime);
        command.Parameters.AddWithValue("@expiresAt", expiresAt.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);

        return new AuthResponse(token, expiresAt, user);
    }

    private static string NormalizeUsername(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Username is required.");
        }

        username = username.Trim().ToLowerInvariant();
        if (username.Length is < 3 or > 64)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Username length must be between 3 and 64 characters.");
        }

        return username;
    }

    private static void ValidatePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Password must be at least 6 characters.");
        }
    }
}
