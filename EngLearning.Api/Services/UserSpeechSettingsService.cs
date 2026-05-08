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
        return BuildCatalogResponse(stored?.ProviderId, stored?.Voice, stored?.MaleVoice, stored?.FemaleVoice, stored?.Speed, stored?.UpdatedAt);
    }

    public async Task<SpeechSettingsCatalogResponse> SaveAsync(long userId, SaveUserSpeechSettingsRequest request, CancellationToken cancellationToken)
    {
        var stored = await GetStoredSettingsAsync(userId, cancellationToken);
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

        var maleVoice = ResolveRequestedVoice(provider, request.MaleVoice, provider.DefaultMaleVoice);
        var femaleVoice = ResolveRequestedVoice(provider, request.FemaleVoice, provider.DefaultFemaleVoice);
        var speed = NormalizeSpeed(request.Speed) ?? NormalizeSpeed(stored?.Speed) ?? NormalizeSpeed(provider.Speed) ?? 1.0;
        var now = DateTimeOffset.UtcNow;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            INSERT INTO user_speech_settings (user_id, provider_id, voice, male_voice, female_voice, speed, created_at, updated_at)
            VALUES (@userId, @providerId, @voice, @maleVoice, @femaleVoice, @speed, @createdAt, @updatedAt)
            ON DUPLICATE KEY UPDATE
                provider_id = VALUES(provider_id),
                voice = VALUES(voice),
                male_voice = VALUES(male_voice),
                female_voice = VALUES(female_voice),
                speed = VALUES(speed),
                updated_at = VALUES(updated_at)
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@providerId", provider.Id);
        command.Parameters.AddWithValue("@voice", voice);
        command.Parameters.AddWithValue("@maleVoice", maleVoice);
        command.Parameters.AddWithValue("@femaleVoice", femaleVoice);
        command.Parameters.AddWithValue("@speed", speed);
        command.Parameters.AddWithValue("@createdAt", now.UtcDateTime);
        command.Parameters.AddWithValue("@updatedAt", now.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);

        return BuildCatalogResponse(provider.Id, voice, maleVoice, femaleVoice, speed, now);
    }

    public async Task<ResolvedSpeechSettings> GetResolvedSettingsAsync(
        long userId,
        string? overrideProviderId,
        string? overrideVoice,
        double? overrideSpeed,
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

        var speed = NormalizeSpeed(overrideSpeed) ?? NormalizeSpeed(stored?.Speed) ?? NormalizeSpeed(selection.Provider.Speed) ?? 1.0;
        var maleVoice = ResolveStoredVoice(selection.Provider, stored?.MaleVoice, selection.Provider.DefaultMaleVoice);
        var femaleVoice = ResolveStoredVoice(selection.Provider, stored?.FemaleVoice, selection.Provider.DefaultFemaleVoice);
        return new ResolvedSpeechSettings(selection.Provider, selection.Voice, maleVoice, femaleVoice, speed);
    }

    private SpeechSettingsCatalogResponse BuildCatalogResponse(
        string? preferredProviderId,
        string? preferredVoice,
        string? preferredMaleVoice,
        string? preferredFemaleVoice,
        double? preferredSpeed,
        DateTimeOffset? updatedAt)
    {
        var providers = _catalogService.GetProviders();
        var effective = _catalogService.ResolveSelection(preferredProviderId, preferredVoice);
        var userProvider = _catalogService.FindProvider(preferredProviderId) ?? effective.Provider;
        var userVoice = effective.Provider.Id.Equals(userProvider.Id, StringComparison.OrdinalIgnoreCase)
            ? effective.Voice
            : _catalogService.ResolveSelection(userProvider.Id, preferredVoice).Voice;
        var userSpeed = ResolveSpeed(userProvider, preferredSpeed);
        var effectiveSpeed = ResolveSpeed(effective.Provider, preferredSpeed);
        var userMaleVoice = ResolveStoredVoice(userProvider, preferredMaleVoice, userProvider.DefaultMaleVoice);
        var userFemaleVoice = ResolveStoredVoice(userProvider, preferredFemaleVoice, userProvider.DefaultFemaleVoice);
        var effectiveMaleVoice = ResolveStoredVoice(effective.Provider, preferredMaleVoice, effective.Provider.DefaultMaleVoice);
        var effectiveFemaleVoice = ResolveStoredVoice(effective.Provider, preferredFemaleVoice, effective.Provider.DefaultFemaleVoice);

        return new SpeechSettingsCatalogResponse(
            new UserSpeechSettingsResponse(userProvider.Id, userVoice, userMaleVoice, userFemaleVoice, userSpeed, updatedAt),
            new EffectiveSpeechSettingsResponse(
                effective.Provider.IsAvailable,
                effective.Provider.Id,
                effective.Provider.DisplayName,
                effective.Voice,
                effectiveMaleVoice,
                effectiveFemaleVoice,
                effective.Provider.Model,
                effective.Provider.ResponseFormat,
                effectiveSpeed),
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
            provider.DefaultMaleVoice,
            provider.DefaultFemaleVoice,
            ResolveSpeed(provider, null),
            provider.Voices.Select(voice => new SpeechVoiceOptionResponse(
                voice.Id,
                voice.Name,
                voice.Gender,
                voice.PreviewUrl)).ToList());
    }

    private async Task<StoredUserSpeechSettings?> GetStoredSettingsAsync(long userId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT user_id, provider_id, voice, male_voice, female_voice, speed, updated_at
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
            GetNullableString(reader, "male_voice"),
            GetNullableString(reader, "female_voice"),
            Convert.ToDouble(reader.GetDecimal("speed")),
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

    private static double? NormalizeSpeed(double? value)
    {
        if (!value.HasValue)
        {
            return null;
        }

        if (double.IsNaN(value.Value) || double.IsInfinity(value.Value))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Speech speed is invalid.");
        }

        return Math.Round(Math.Clamp(value.Value, 0.25, 4.0), 2, MidpointRounding.AwayFromZero);
    }

    private static double ResolveSpeed(SpeechProviderDefinition provider, double? preferredSpeed)
    {
        return NormalizeSpeed(preferredSpeed) ?? NormalizeSpeed(provider.Speed) ?? 1.0;
    }

    private static string ResolveRequestedVoice(SpeechProviderDefinition provider, string? requestedVoice, string fallbackVoice)
    {
        var voice = NormalizeVoice(requestedVoice) ?? fallbackVoice;
        return ResolveStoredVoice(provider, voice, fallbackVoice);
    }

    private static string ResolveStoredVoice(SpeechProviderDefinition provider, string? storedVoice, string fallbackVoice)
    {
        var voice = NormalizeVoice(storedVoice);
        if (!string.IsNullOrWhiteSpace(voice)
            && (provider.Voices.Count == 0 || provider.Voices.Any(item => string.Equals(item.Id, voice, StringComparison.OrdinalIgnoreCase))))
        {
            return voice;
        }

        if (!string.IsNullOrWhiteSpace(fallbackVoice))
        {
            return fallbackVoice;
        }

        return provider.DefaultVoice;
    }

    private static string? GetNullableString(MySqlDataReader reader, string columnName)
    {
        return reader.IsDBNull(reader.GetOrdinal(columnName)) ? null : reader.GetString(columnName);
    }

    private sealed record StoredUserSpeechSettings(
        long UserId,
        string ProviderId,
        string Voice,
        string? MaleVoice,
        string? FemaleVoice,
        double Speed,
        DateTimeOffset UpdatedAt);
}

public sealed record ResolvedSpeechSettings(
    SpeechProviderDefinition Provider,
    string Voice,
    string MaleVoice,
    string FemaleVoice,
    double Speed);
