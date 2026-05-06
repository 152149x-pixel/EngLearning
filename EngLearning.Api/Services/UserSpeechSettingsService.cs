using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class UserSpeechSettingsService
{
    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly SpeechProviderCatalogService _catalogService;

    public UserSpeechSettingsService(
        MySqlConnectionFactory connectionFactory,
        SpeechProviderCatalogService catalogService)
    {
        _connectionFactory = connectionFactory;
        _catalogService = catalogService;
    }

    public async Task<SpeechSettingsCatalogResponse> GetAsync(long userId, CancellationToken cancellationToken)
    {
        var stored = await GetStoredSettingsAsync(userId, cancellationToken);
        return BuildCatalogResponse(stored?.ProviderId, stored?.Voice, stored?.UpdatedAt);
    }

    public async Task<SpeechSettingsCatalogResponse> SaveAsync(long userId, SaveUserSpeechSettingsRequest request, CancellationToken cancellationToken)
    {
        var providerId = NormalizeProviderId(request.ProviderId);
        if (string.IsNullOrWhiteSpace(providerId))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Speech provider is required.");
        }

        var provider = _catalogService.FindProvider(providerId);
        if (provider is null)
        {
            throw new AppException(StatusCodes.Status400BadRequest, $"Speech provider '{providerId}' is not configured.");
        }

        var voice = NormalizeVoice(request.Voice);
        if (string.IsNullOrWhiteSpace(voice))
        {
            voice = !string.IsNullOrWhiteSpace(provider.DefaultVoice)
                ? provider.DefaultVoice
                : provider.Voices.FirstOrDefault()?.Id ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(voice))
        {
            throw new AppException(StatusCodes.Status400BadRequest, $"Speech provider '{provider.DisplayName}' does not have a default voice.");
        }

        if (voice.Length > 120)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Speech voice is too long.");
        }

        var now = DateTimeOffset.UtcNow;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            INSERT INTO user_speech_settings (user_id, provider_id, voice, created_at, updated_at)
            VALUES (@userId, @providerId, @voice, @createdAt, @updatedAt)
            ON DUPLICATE KEY UPDATE
                provider_id = VALUES(provider_id),
                voice = VALUES(voice),
                updated_at = VALUES(updated_at)
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@providerId", provider.Id);
        command.Parameters.AddWithValue("@voice", voice);
        command.Parameters.AddWithValue("@createdAt", now.UtcDateTime);
        command.Parameters.AddWithValue("@updatedAt", now.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);

        return BuildCatalogResponse(provider.Id, voice, now);
    }

    public async Task<ResolvedSpeechSettings> GetResolvedSettingsAsync(
        long userId,
        string? overrideProviderId,
        string? overrideVoice,
        CancellationToken cancellationToken)
    {
        var stored = await GetStoredSettingsAsync(userId, cancellationToken);
        var providerId = NormalizeProviderId(overrideProviderId) ?? NormalizeProviderId(stored?.ProviderId);
        var voice = NormalizeVoice(overrideVoice) ?? NormalizeVoice(stored?.Voice);
        var selection = _catalogService.ResolveSelection(providerId, voice);
        if (!selection.Provider.IsAvailable)
        {
            throw new AppException(
                StatusCodes.Status400BadRequest,
                "No speech provider is available. Check the server Speech:Providers configuration.");
        }

        if (string.IsNullOrWhiteSpace(selection.Voice))
        {
            throw new AppException(StatusCodes.Status400BadRequest, $"Speech provider '{selection.Provider.DisplayName}' does not have an available voice.");
        }

        return new ResolvedSpeechSettings(selection.Provider, selection.Voice);
    }

    private SpeechSettingsCatalogResponse BuildCatalogResponse(
        string? preferredProviderId,
        string? preferredVoice,
        DateTimeOffset? updatedAt)
    {
        var providers = _catalogService.GetProviders();
        var effective = _catalogService.ResolveSelection(preferredProviderId, preferredVoice);
        var userProvider = _catalogService.FindProvider(preferredProviderId) ?? effective.Provider;
        var userVoice = NormalizeVoice(preferredVoice)
            ?? (!string.IsNullOrWhiteSpace(userProvider.DefaultVoice)
                ? userProvider.DefaultVoice
                : userProvider.Voices.FirstOrDefault()?.Id
                    ?? effective.Voice);

        return new SpeechSettingsCatalogResponse(
            new UserSpeechSettingsResponse(userProvider.Id, userVoice, updatedAt),
            new EffectiveSpeechSettingsResponse(
                effective.Provider.IsAvailable,
                effective.Provider.Id,
                effective.Provider.DisplayName,
                effective.Voice,
                effective.Provider.Model,
                effective.Provider.ResponseFormat),
            providers.Select(ToProviderResponse).ToList());
    }

    private static SpeechProviderOptionResponse ToProviderResponse(SpeechProviderDefinition provider)
    {
        return new SpeechProviderOptionResponse(
            provider.Id,
            provider.DisplayName,
            provider.Description,
            provider.IsAvailable,
            provider.Model,
            provider.ResponseFormat,
            provider.DefaultVoice,
            provider.Voices.Select(voice => new SpeechVoiceOptionResponse(voice.Id, voice.Name)).ToList());
    }

    private async Task<StoredUserSpeechSettings?> GetStoredSettingsAsync(long userId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT user_id, provider_id, voice, updated_at
            FROM user_speech_settings
            WHERE user_id = @userId
            LIMIT 1
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new StoredUserSpeechSettings(
            reader.GetInt64("user_id"),
            reader.GetString("provider_id"),
            reader.GetString("voice"),
            new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("updated_at"), DateTimeKind.Utc)));
    }

    private static string? NormalizeProviderId(string? value)
    {
        var providerId = value?.Trim();
        if (string.IsNullOrWhiteSpace(providerId))
        {
            return null;
        }

        if (providerId.Length > 40)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Speech provider id is too long.");
        }

        return providerId;
    }

    private static string? NormalizeVoice(string? value)
    {
        var voice = value?.Trim();
        return string.IsNullOrWhiteSpace(voice) ? null : voice;
    }

    private sealed record StoredUserSpeechSettings(
        long UserId,
        string ProviderId,
        string Voice,
        DateTimeOffset UpdatedAt);
}

public sealed record ResolvedSpeechSettings(
    SpeechProviderDefinition Provider,
    string Voice);
