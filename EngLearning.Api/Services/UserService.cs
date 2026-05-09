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
            // 不泄露用户名是否已存在，返回通用错误信息防止用户名枚举
            throw new AppException(StatusCodes.Status400BadRequest, "Registration failed. Please try a different username.");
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

    /// <summary>
    /// 使用 refresh token 刷新会话，返回新的 access token 和 refresh token。
    /// 旧的 refresh token 会被撤销（rotation）。
    /// </summary>
    public async Task<AuthResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Refresh token is required.");
        }

        var refreshTokenHash = _tokenService.HashToken(refreshToken);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        // 查找有效的 refresh token
        await using var findCommand = new MySqlCommand(
            """
            SELECT s.id, s.user_id, u.username, u.display_name
            FROM user_sessions s
            INNER JOIN users u ON u.id = s.user_id
            WHERE s.refresh_token_hash = @refreshTokenHash
              AND s.revoked_at IS NULL
              AND s.refresh_expires_at > @now
            LIMIT 1
            """,
            connection);
        findCommand.Parameters.AddWithValue("@refreshTokenHash", refreshTokenHash);
        findCommand.Parameters.AddWithValue("@now", DateTimeOffset.UtcNow.UtcDateTime);

        long sessionId;
        UserProfileResponse user;

        await using (var reader = await findCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new AppException(StatusCodes.Status401Unauthorized, "Invalid or expired refresh token.");
            }

            sessionId = reader.GetInt64("id");
            var userId = reader.GetInt64("user_id");
            var username = reader.GetString("username");
            var displayName = reader.IsDBNull(reader.GetOrdinal("display_name")) ? null : reader.GetString("display_name");
            user = new UserProfileResponse(userId, username, displayName);
        }

        // 撤销旧 session（refresh token rotation）
        await using var revokeCommand = new MySqlCommand(
            """
            UPDATE user_sessions SET revoked_at = @now WHERE id = @sessionId
            """,
            connection);
        revokeCommand.Parameters.AddWithValue("@now", DateTimeOffset.UtcNow.UtcDateTime);
        revokeCommand.Parameters.AddWithValue("@sessionId", sessionId);
        await revokeCommand.ExecuteNonQueryAsync(cancellationToken);

        // 创建新 session
        return await CreateSessionAsync(connection, user, cancellationToken);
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

    /// <summary>
    /// 清理过期和已撤销的 session 记录。
    /// </summary>
    public async Task CleanupExpiredSessionsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            DELETE FROM user_sessions
            WHERE (expires_at < @now AND refresh_expires_at < @now)
               OR (revoked_at IS NOT NULL AND revoked_at < @cutoff)
            """,
            connection);
        command.Parameters.AddWithValue("@now", DateTimeOffset.UtcNow.UtcDateTime);
        // 已撤销的 session 保留 7 天后删除（用于审计）
        command.Parameters.AddWithValue("@cutoff", DateTimeOffset.UtcNow.AddDays(-7).UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<AuthResponse> CreateSessionAsync(MySqlConnection connection, UserProfileResponse user, CancellationToken cancellationToken)
    {
        var accessToken = _tokenService.CreateToken();
        var refreshToken = _tokenService.CreateToken();

        var accessTokenMinutes = Math.Max(5, _authOptions.AccessTokenMinutes);
        var refreshTokenDays = Math.Max(1, _authOptions.RefreshTokenDays > 0 ? _authOptions.RefreshTokenDays : _authOptions.SessionDays);

        var accessExpiresAt = DateTimeOffset.UtcNow.AddMinutes(accessTokenMinutes);
        var refreshExpiresAt = DateTimeOffset.UtcNow.AddDays(refreshTokenDays);

        await using var command = new MySqlCommand(
            """
            INSERT INTO user_sessions (user_id, token_hash, refresh_token_hash, created_at, expires_at, refresh_expires_at)
            VALUES (@userId, @tokenHash, @refreshTokenHash, @createdAt, @expiresAt, @refreshExpiresAt)
            """,
            connection);
        command.Parameters.AddWithValue("@userId", user.Id);
        command.Parameters.AddWithValue("@tokenHash", _tokenService.HashToken(accessToken));
        command.Parameters.AddWithValue("@refreshTokenHash", _tokenService.HashToken(refreshToken));
        command.Parameters.AddWithValue("@createdAt", DateTimeOffset.UtcNow.UtcDateTime);
        command.Parameters.AddWithValue("@expiresAt", accessExpiresAt.UtcDateTime);
        command.Parameters.AddWithValue("@refreshExpiresAt", refreshExpiresAt.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);

        return new AuthResponse(accessToken, accessExpiresAt, refreshToken, refreshExpiresAt, user);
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
