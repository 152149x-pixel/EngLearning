using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using MySqlConnector;
using System.Text.Json;

namespace EngLearning.Api.Services;

public sealed class UserOpenAiSettingsService
{
    private const string OfficialDefaultProviderId = "official-default";
    private const string SystemDefaultProviderId = "system-default";
    private const string ProtectorPurpose = "EngLearning.Api.UserOpenAiSettings.v1";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly IDataProtector _protector;
    private readonly OpenAiOptions _defaults;
    private readonly OpenAiOfficialPresetOptions _officialPreset;

    public UserOpenAiSettingsService(
        MySqlConnectionFactory connectionFactory,
        IDataProtectionProvider dataProtectionProvider,
        IOptions<OpenAiOptions> defaults,
        IOptions<OpenAiOfficialPresetOptions> officialPreset)
    {
        _connectionFactory = connectionFactory;
        _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
        _defaults = defaults.Value;
        _officialPreset = officialPreset.Value;
    }

    public async Task<AiSettingsCatalogResponse> GetAsync(long userId, CancellationToken cancellationToken)
    {
        var stored = await GetStoredSettingsAsync(userId, cancellationToken);
        var userOptions = ResolveUserOptions(stored);
        var effectiveSource = ResolveEffectiveSource(stored, userOptions);

        return new AiSettingsCatalogResponse(
            ToUserResponse(userOptions, stored?.UpdatedAt, ResolveSelectedProviderId(stored, userOptions), ResolveUserProviders(stored, userOptions)),
            ToEffectiveResponse(effectiveSource),
            BuildPresets());
    }

    public async Task<AiSettingsCatalogResponse> SaveAsync(long userId, SaveUserOpenAiSettingsRequest request, CancellationToken cancellationToken)
    {
        var stored = await GetStoredSettingsAsync(userId, cancellationToken);
        var currentUserOptions = ResolveUserOptions(stored);
        var currentProviders = ResolveUserProviders(stored, currentUserOptions);

        var apiKey = request.ClearApiKey
            ? string.Empty
            : string.IsNullOrWhiteSpace(request.ApiKey)
                ? currentUserOptions.ApiKey
                : request.ApiKey.Trim();

        var legacyUserOptions = new OpenAiOptions
        {
            ApiKey = apiKey,
            BaseUrl = NormalizeBaseUrl(request.BaseUrl, currentUserOptions.BaseUrl),
            Model = NormalizeModel(request.Model, currentUserOptions.Model),
            ApiFormat = NormalizeApiFormat(request.ApiFormat, currentUserOptions.ApiFormat),
            EndpointPath = NormalizeEndpointPath(request.EndpointPath, currentUserOptions.EndpointPath),
            MaxTokens = NormalizeMaxTokens(request.MaxTokens, currentUserOptions.MaxTokens),
            Temperature = NormalizeTemperature(request.Temperature, currentUserOptions.Temperature),
            UseJsonResponseFormat = request.UseJsonResponseFormat ?? currentUserOptions.UseJsonResponseFormat,
            TimeoutSeconds = NormalizeTimeoutSeconds(request.TimeoutSeconds, currentUserOptions.TimeoutSeconds)
        };
        var providers = request.Providers is { Count: > 0 }
            ? BuildUserProviders(request.Providers, currentProviders, legacyUserOptions)
            : currentProviders.Count > 0
                ? currentProviders
                : [CreateDefaultUserProvider(legacyUserOptions)];
        var selectedProviderId = NormalizeProviderId(request.SelectedProviderId)
            ?? NormalizeProviderId(stored?.SelectedProviderId)
            ?? providers[0].Id;
        if (IsServerManagedProviderId(selectedProviderId))
        {
            selectedProviderId = ResolveServerManagedSource(selectedProviderId).Id;
        }
        else if (providers.All(provider => !string.Equals(provider.Id, selectedProviderId, StringComparison.OrdinalIgnoreCase)))
        {
            selectedProviderId = providers[0].Id;
        }
        var userOptions = providers.FirstOrDefault(provider => string.Equals(provider.Id, selectedProviderId, StringComparison.OrdinalIgnoreCase))?.Options
            ?? providers[0].Options;

        var now = DateTimeOffset.UtcNow;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            INSERT INTO user_openai_settings (
                user_id, api_key_protected, base_url, model, api_format, endpoint_path,
                max_tokens, temperature, use_json_response_format, selected_provider_id, providers_json, created_at, updated_at)
            VALUES (
                @userId, @apiKeyProtected, @baseUrl, @model, @apiFormat, @endpointPath,
                @maxTokens, @temperature, @useJsonResponseFormat, @selectedProviderId, @providersJson, @createdAt, @updatedAt)
            ON DUPLICATE KEY UPDATE
                api_key_protected = VALUES(api_key_protected),
                base_url = VALUES(base_url),
                model = VALUES(model),
                api_format = VALUES(api_format),
                endpoint_path = VALUES(endpoint_path),
                max_tokens = VALUES(max_tokens),
                temperature = VALUES(temperature),
                use_json_response_format = VALUES(use_json_response_format),
                selected_provider_id = VALUES(selected_provider_id),
                providers_json = VALUES(providers_json),
                updated_at = VALUES(updated_at)
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@apiKeyProtected", string.IsNullOrWhiteSpace(userOptions.ApiKey) ? DBNull.Value : Protect(userOptions.ApiKey));
        command.Parameters.AddWithValue("@baseUrl", userOptions.BaseUrl);
        command.Parameters.AddWithValue("@model", userOptions.Model);
        command.Parameters.AddWithValue("@apiFormat", userOptions.ApiFormat);
        command.Parameters.AddWithValue("@endpointPath", string.IsNullOrWhiteSpace(userOptions.EndpointPath) ? DBNull.Value : userOptions.EndpointPath);
        command.Parameters.AddWithValue("@maxTokens", userOptions.MaxTokens);
        command.Parameters.AddWithValue("@temperature", userOptions.Temperature);
        command.Parameters.AddWithValue("@useJsonResponseFormat", userOptions.UseJsonResponseFormat);
        command.Parameters.AddWithValue("@selectedProviderId", selectedProviderId);
        command.Parameters.AddWithValue("@providersJson", SerializeProviders(providers));
        command.Parameters.AddWithValue("@createdAt", now.UtcDateTime);
        command.Parameters.AddWithValue("@updatedAt", now.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var effectiveSource = ResolveEffectiveSource(selectedProviderId, userOptions);
        return new AiSettingsCatalogResponse(
            ToUserResponse(userOptions, now, selectedProviderId, providers),
            ToEffectiveResponse(effectiveSource),
            BuildPresets());
    }

    public async Task<AiSettingsCatalogResponse> UseSystemAsync(long userId, CancellationToken cancellationToken)
    {
        var serverSource = ResolveServerManagedSource();
        if (!serverSource.IsAvailable)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "System AI is not configured on the server.");
        }

        var stored = await GetStoredSettingsAsync(userId, cancellationToken);
        var userOptions = ResolveUserOptions(stored);
        var providers = ResolveUserProviders(stored, userOptions);
        var selectedProviderId = serverSource.Id;
        var now = DateTimeOffset.UtcNow;

        await SaveStoredSettingsAsync(userId, userOptions, providers, selectedProviderId, now, cancellationToken);

        return new AiSettingsCatalogResponse(
            ToUserResponse(userOptions, now, selectedProviderId, providers),
            ToEffectiveResponse(serverSource),
            BuildPresets());
    }

    public async Task<OpenAiOptions> GetRequiredOptionsAsync(long userId, CancellationToken cancellationToken)
    {
        var stored = await GetStoredSettingsAsync(userId, cancellationToken);
        var userOptions = ResolveUserOptions(stored);
        var effectiveSource = ResolveEffectiveSource(stored, userOptions);
        if (!effectiveSource.IsAvailable)
        {
            throw new AppException(
                StatusCodes.Status400BadRequest,
                "No AI provider is available. Configure your own API key or set OpenAIOfficialDefault.ApiKey on the server.");
        }

        return effectiveSource.Options;
    }

    public async Task<(string SourceId, string SourceName, OpenAiOptions Options)> GetModelTestOptionsAsync(
        long userId,
        string? source,
        CancellationToken cancellationToken)
    {
        source = string.IsNullOrWhiteSpace(source) ? "effective" : source.Trim();
        if (string.Equals(source, "official", StringComparison.OrdinalIgnoreCase)
            || string.Equals(source, "official-default", StringComparison.OrdinalIgnoreCase))
        {
            var officialOptions = ResolveOfficialDefaultOptions();
            if (!HasApiKey(officialOptions.ApiKey))
            {
                throw new AppException(StatusCodes.Status400BadRequest, "Official default AI is not configured with an API key.");
            }

            return ("official-default", "Official Default AI", officialOptions);
        }

        var stored = await GetStoredSettingsAsync(userId, cancellationToken);
        var userOptions = ResolveUserOptions(stored);
        if (string.Equals(source, "user", StringComparison.OrdinalIgnoreCase)
            || string.Equals(source, "personal", StringComparison.OrdinalIgnoreCase)
            || string.Equals(source, "user-personal", StringComparison.OrdinalIgnoreCase))
        {
            if (!HasApiKey(userOptions.ApiKey))
            {
                throw new AppException(StatusCodes.Status400BadRequest, "Your personal AI provider is not configured with an API key.");
            }

            return ("user-personal", "Personal AI", userOptions);
        }

        var effectiveSource = ResolveEffectiveSource(stored, userOptions);
        if (!effectiveSource.IsAvailable)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "No AI provider is available to test.");
        }

        return (effectiveSource.Id, effectiveSource.Name, effectiveSource.Options);
    }

    private async Task<StoredUserOpenAiSettings?> GetStoredSettingsAsync(long userId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT user_id, api_key_protected, base_url, model, api_format, endpoint_path,
                   max_tokens, temperature, use_json_response_format,
                   selected_provider_id, providers_json, updated_at
            FROM user_openai_settings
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

        return new StoredUserOpenAiSettings(
            reader.GetInt64("user_id"),
            GetNullableString(reader, "api_key_protected"),
            GetNullableString(reader, "base_url"),
            GetNullableString(reader, "model"),
            GetNullableString(reader, "api_format"),
            GetNullableString(reader, "endpoint_path"),
            reader.IsDBNull(reader.GetOrdinal("max_tokens")) ? null : reader.GetInt32("max_tokens"),
            reader.IsDBNull(reader.GetOrdinal("temperature")) ? null : reader.GetDouble("temperature"),
            reader.IsDBNull(reader.GetOrdinal("use_json_response_format")) ? null : reader.GetBoolean("use_json_response_format"),
            GetNullableString(reader, "selected_provider_id"),
            GetNullableString(reader, "providers_json"),
            new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("updated_at"), DateTimeKind.Utc)));
    }

    private async Task SaveStoredSettingsAsync(
        long userId,
        OpenAiOptions userOptions,
        IReadOnlyList<UserOpenAiProvider> providers,
        string selectedProviderId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            INSERT INTO user_openai_settings (
                user_id, api_key_protected, base_url, model, api_format, endpoint_path,
                max_tokens, temperature, use_json_response_format, selected_provider_id, providers_json, created_at, updated_at)
            VALUES (
                @userId, @apiKeyProtected, @baseUrl, @model, @apiFormat, @endpointPath,
                @maxTokens, @temperature, @useJsonResponseFormat, @selectedProviderId, @providersJson, @createdAt, @updatedAt)
            ON DUPLICATE KEY UPDATE
                selected_provider_id = VALUES(selected_provider_id),
                providers_json = VALUES(providers_json),
                updated_at = VALUES(updated_at)
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@apiKeyProtected", string.IsNullOrWhiteSpace(userOptions.ApiKey) ? DBNull.Value : Protect(userOptions.ApiKey));
        command.Parameters.AddWithValue("@baseUrl", userOptions.BaseUrl);
        command.Parameters.AddWithValue("@model", userOptions.Model);
        command.Parameters.AddWithValue("@apiFormat", userOptions.ApiFormat);
        command.Parameters.AddWithValue("@endpointPath", string.IsNullOrWhiteSpace(userOptions.EndpointPath) ? DBNull.Value : userOptions.EndpointPath);
        command.Parameters.AddWithValue("@maxTokens", userOptions.MaxTokens);
        command.Parameters.AddWithValue("@temperature", userOptions.Temperature);
        command.Parameters.AddWithValue("@useJsonResponseFormat", userOptions.UseJsonResponseFormat);
        command.Parameters.AddWithValue("@selectedProviderId", selectedProviderId);
        command.Parameters.AddWithValue("@providersJson", SerializeProviders(providers));
        command.Parameters.AddWithValue("@createdAt", now.UtcDateTime);
        command.Parameters.AddWithValue("@updatedAt", now.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private OpenAiOptions ResolveUserOptions(StoredUserOpenAiSettings? stored)
    {
        var fallbackOptions = stored is null
            ? ResolveDefaultPersonalOptions()
            : ResolveStoredUserOptions(stored);
        var providers = ResolveUserProviders(stored, fallbackOptions);
        var selectedProviderId = ResolveSelectedProviderId(stored, fallbackOptions);
        return providers.FirstOrDefault(provider => string.Equals(provider.Id, selectedProviderId, StringComparison.OrdinalIgnoreCase))?.Options
            ?? fallbackOptions;
    }

    private OpenAiOptions ResolveStoredUserOptions(StoredUserOpenAiSettings stored)
    {
        return new OpenAiOptions
        {
            ApiKey = string.IsNullOrWhiteSpace(stored.ApiKeyProtected) ? string.Empty : TryUnprotect(stored.ApiKeyProtected!).Trim(),
            BaseUrl = NormalizeBaseUrl(stored.BaseUrl, _defaults.BaseUrl),
            Model = NormalizeModel(stored.Model, _defaults.Model),
            ApiFormat = NormalizeApiFormat(stored.ApiFormat, _defaults.ApiFormat),
            EndpointPath = NormalizeEndpointPath(stored.EndpointPath, _defaults.EndpointPath),
            MaxTokens = NormalizeMaxTokens(stored.MaxTokens, _defaults.MaxTokens),
            Temperature = NormalizeTemperature(stored.Temperature, _defaults.Temperature),
            UseJsonResponseFormat = stored.UseJsonResponseFormat ?? _defaults.UseJsonResponseFormat,
            TimeoutSeconds = NormalizeTimeoutSeconds(null, _defaults.TimeoutSeconds)
        };
    }

    private IReadOnlyList<UserOpenAiProvider> ResolveUserProviders(StoredUserOpenAiSettings? stored, OpenAiOptions legacyOptions)
    {
        var providers = DeserializeProviders(stored?.ProvidersJson);
        if (providers.Count == 0)
        {
            return [CreateDefaultUserProvider(legacyOptions)];
        }

        return providers;
    }

    private string ResolveSelectedProviderId(StoredUserOpenAiSettings? stored, OpenAiOptions legacyOptions)
    {
        var providers = ResolveUserProviders(stored, legacyOptions);
        var selectedProviderId = NormalizeProviderId(stored?.SelectedProviderId);
        if (IsServerManagedProviderId(selectedProviderId))
        {
            return selectedProviderId!;
        }

        if (!string.IsNullOrWhiteSpace(selectedProviderId)
            && providers.Any(provider => string.Equals(provider.Id, selectedProviderId, StringComparison.OrdinalIgnoreCase)))
        {
            return selectedProviderId;
        }

        return providers[0].Id;
    }

    private static UserOpenAiProvider CreateDefaultUserProvider(OpenAiOptions options)
    {
        return new UserOpenAiProvider("default", "Personal AI 1", options.Clone());
    }

    private static OpenAiOptions ResolveDefaultPersonalOptions()
    {
        return new OpenAiOptions
        {
            ApiKey = string.Empty,
            BaseUrl = "https://api.openai.com",
            Model = "gpt-4.1",
            ApiFormat = "Responses",
            EndpointPath = string.Empty,
            MaxTokens = 1200,
            Temperature = 0.7,
            UseJsonResponseFormat = false,
            TimeoutSeconds = 120
        };
    }

    private OpenAiOptions ResolveSystemDefaultOptions()
    {
        return new OpenAiOptions
        {
            ApiKey = _defaults.ApiKey?.Trim() ?? string.Empty,
            BaseUrl = NormalizeBaseUrl(_defaults.BaseUrl, "https://api.openai.com"),
            Model = NormalizeModel(_defaults.Model, "gpt-4.1"),
            ApiFormat = NormalizeApiFormat(_defaults.ApiFormat, "Responses"),
            EndpointPath = NormalizeEndpointPath(_defaults.EndpointPath, string.Empty),
            MaxTokens = NormalizeMaxTokens(_defaults.MaxTokens, 1200),
            Temperature = NormalizeTemperature(_defaults.Temperature, 0.7),
            UseJsonResponseFormat = _defaults.UseJsonResponseFormat,
            TimeoutSeconds = NormalizeTimeoutSeconds(_defaults.TimeoutSeconds, 120)
        };
    }

    private OpenAiOptions ResolveOfficialDefaultOptions()
    {
        return new OpenAiOptions
        {
            ApiKey = _officialPreset.ApiKey?.Trim() ?? string.Empty,
            BaseUrl = NormalizeBaseUrl(_officialPreset.BaseUrl, _defaults.BaseUrl),
            Model = NormalizeModel(_officialPreset.Model, _defaults.Model),
            ApiFormat = NormalizeApiFormat(_officialPreset.ApiFormat, _defaults.ApiFormat),
            EndpointPath = NormalizeEndpointPath(_officialPreset.EndpointPath, _defaults.EndpointPath),
            MaxTokens = NormalizeMaxTokens(_officialPreset.MaxTokens, _defaults.MaxTokens),
            Temperature = NormalizeTemperature(_officialPreset.Temperature, _defaults.Temperature),
            UseJsonResponseFormat = _officialPreset.UseJsonResponseFormat,
            TimeoutSeconds = NormalizeTimeoutSeconds(_officialPreset.TimeoutSeconds, _defaults.TimeoutSeconds)
        };
    }

    private EffectiveAiSource ResolveEffectiveSource(StoredUserOpenAiSettings? stored, OpenAiOptions userOptions)
    {
        return ResolveEffectiveSource(ResolveSelectedProviderId(stored, userOptions), userOptions);
    }

    private EffectiveAiSource ResolveEffectiveSource(string? selectedProviderId, OpenAiOptions userOptions)
    {
        if (IsServerManagedProviderId(selectedProviderId))
        {
            return ResolveServerManagedSource(selectedProviderId);
        }

        if (HasApiKey(userOptions.ApiKey))
        {
            return new EffectiveAiSource(
                "user-personal",
                "Personal AI",
                true,
                false,
                userOptions);
        }

        var serverSource = ResolveServerManagedSource();
        if (serverSource.IsAvailable)
        {
            return serverSource;
        }

        var officialOptions = ResolveOfficialDefaultOptions();
        return new EffectiveAiSource(
            "none",
            "No available AI",
            false,
            false,
            officialOptions);
    }

    private EffectiveAiSource ResolveServerManagedSource(string? preferredProviderId = null)
    {
        var officialOptions = ResolveOfficialDefaultOptions();
        var systemOptions = ResolveSystemDefaultOptions();

        if (string.Equals(preferredProviderId, SystemDefaultProviderId, StringComparison.OrdinalIgnoreCase)
            && HasApiKey(systemOptions.ApiKey))
        {
            return new EffectiveAiSource(
                SystemDefaultProviderId,
                "System Default AI",
                true,
                true,
                systemOptions);
        }

        if (HasApiKey(officialOptions.ApiKey))
        {
            return new EffectiveAiSource(
                OfficialDefaultProviderId,
                "Official Default AI",
                true,
                true,
                officialOptions);
        }

        if (HasApiKey(systemOptions.ApiKey))
        {
            return new EffectiveAiSource(
                SystemDefaultProviderId,
                "System Default AI",
                true,
                true,
                systemOptions);
        }

        return new EffectiveAiSource(
            "none",
            "No available AI",
            false,
            false,
            officialOptions);
    }

    private static UserOpenAiSettingsResponse ToUserResponse(
        OpenAiOptions options,
        DateTimeOffset? updatedAt,
        string? selectedProviderId,
        IReadOnlyList<UserOpenAiProvider> providers)
    {
        var hasUserApiKey = HasApiKey(options.ApiKey);
        return new UserOpenAiSettingsResponse(
            hasUserApiKey,
            hasUserApiKey ? MaskApiKey(options.ApiKey) : null,
            options.BaseUrl,
            options.Model,
            options.ApiFormat,
            options.EndpointPath,
            options.MaxTokens,
            options.Temperature,
            options.UseJsonResponseFormat,
            options.TimeoutSeconds,
            updatedAt,
            selectedProviderId,
            providers.Select(ToUserProviderResponse).ToArray());
    }

    private static UserOpenAiProviderResponse ToUserProviderResponse(UserOpenAiProvider provider)
    {
        var hasApiKey = HasApiKey(provider.Options.ApiKey);
        return new UserOpenAiProviderResponse(
            provider.Id,
            provider.Name,
            hasApiKey,
            hasApiKey ? MaskApiKey(provider.Options.ApiKey) : null,
            provider.Options.BaseUrl,
            provider.Options.Model,
            provider.Options.ApiFormat,
            provider.Options.EndpointPath,
            provider.Options.MaxTokens,
            provider.Options.Temperature,
            provider.Options.UseJsonResponseFormat,
            provider.Options.TimeoutSeconds);
    }

    private static EffectiveAiSettingsResponse ToEffectiveResponse(EffectiveAiSource source)
    {
        var baseUrl = source.UsesServerManagedApiKey ? null : source.Options.BaseUrl;
        var apiFormat = source.UsesServerManagedApiKey ? null : source.Options.ApiFormat;
        var endpointPath = source.UsesServerManagedApiKey ? null : source.Options.EndpointPath;

        return new EffectiveAiSettingsResponse(
            source.IsAvailable,
            source.Id,
            source.Name,
            source.UsesServerManagedApiKey,
            baseUrl,
            source.Options.Model,
            apiFormat,
            endpointPath,
            source.Options.MaxTokens,
            source.Options.Temperature,
            source.Options.UseJsonResponseFormat,
            source.Options.TimeoutSeconds);
    }

    private IReadOnlyList<AiSettingsPresetResponse> BuildPresets()
    {
        var officialOptions = ResolveOfficialDefaultOptions();
        var systemOptions = ResolveSystemDefaultOptions();

        var presets = new List<AiSettingsPresetResponse>
        {
            ToPreset(
                OfficialDefaultProviderId,
                "Official Default AI",
                "Server-managed shared AI. The URL and key stay on the server.",
                officialOptions,
                HasApiKey(officialOptions.ApiKey),
                true)
        };

        if (!HasSameProviderShape(officialOptions, systemOptions))
        {
            presets.Add(
                ToPreset(
                    SystemDefaultProviderId,
                    "System Default AI",
                    "Server-managed fallback AI. The URL and key stay on the server.",
                    systemOptions,
                    HasApiKey(systemOptions.ApiKey),
                    true));
        }

        return presets;
    }

    private static AiSettingsPresetResponse ToPreset(
        string id,
        string name,
        string description,
        OpenAiOptions options,
        bool isAvailable,
        bool usesServerManagedApiKey)
    {
        return new AiSettingsPresetResponse(
            id,
            name,
            description,
            isAvailable,
            usesServerManagedApiKey,
            options.Model,
            options.MaxTokens,
            options.Temperature,
            options.UseJsonResponseFormat,
            options.TimeoutSeconds);
    }

    private IReadOnlyList<UserOpenAiProvider> BuildUserProviders(
        IReadOnlyList<SaveUserOpenAiProviderRequest> requests,
        IReadOnlyList<UserOpenAiProvider> existingProviders,
        OpenAiOptions fallbackOptions)
    {
        var existingById = existingProviders.ToDictionary(static provider => provider.Id, StringComparer.OrdinalIgnoreCase);
        var providers = new List<UserOpenAiProvider>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < requests.Count; index++)
        {
            var request = requests[index];
            var id = NormalizeProviderId(request.Id) ?? $"provider-{index + 1}";
            if (!seen.Add(id))
            {
                id = $"{id}-{index + 1}";
                seen.Add(id);
            }

            existingById.TryGetValue(id, out var existing);
            var baseOptions = existing?.Options ?? fallbackOptions;
            var apiKey = request.ClearApiKey
                ? string.Empty
                : string.IsNullOrWhiteSpace(request.ApiKey)
                    ? baseOptions.ApiKey
                    : request.ApiKey.Trim();

            providers.Add(new UserOpenAiProvider(
                id,
                string.IsNullOrWhiteSpace(request.Name) ? $"Personal AI {index + 1}" : request.Name.Trim(),
                new OpenAiOptions
                {
                    ApiKey = apiKey,
                    BaseUrl = NormalizeBaseUrl(request.BaseUrl, baseOptions.BaseUrl),
                    Model = NormalizeModel(request.Model, baseOptions.Model),
                    ApiFormat = NormalizeApiFormat(request.ApiFormat, baseOptions.ApiFormat),
                    EndpointPath = NormalizeEndpointPath(request.EndpointPath, baseOptions.EndpointPath),
                    MaxTokens = NormalizeMaxTokens(request.MaxTokens, baseOptions.MaxTokens),
                    Temperature = NormalizeTemperature(request.Temperature, baseOptions.Temperature),
                    UseJsonResponseFormat = request.UseJsonResponseFormat ?? baseOptions.UseJsonResponseFormat,
                    TimeoutSeconds = NormalizeTimeoutSeconds(request.TimeoutSeconds, baseOptions.TimeoutSeconds)
                }));
        }

        return providers.Count == 0 ? [CreateDefaultUserProvider(fallbackOptions)] : providers;
    }

    private string SerializeProviders(IReadOnlyList<UserOpenAiProvider> providers)
    {
        var storedProviders = providers.Select(provider => new StoredOpenAiProvider(
            provider.Id,
            provider.Name,
            string.IsNullOrWhiteSpace(provider.Options.ApiKey) ? null : Protect(provider.Options.ApiKey),
            provider.Options.BaseUrl,
            provider.Options.Model,
            provider.Options.ApiFormat,
            provider.Options.EndpointPath,
            provider.Options.MaxTokens,
            provider.Options.Temperature,
            provider.Options.UseJsonResponseFormat,
            provider.Options.TimeoutSeconds)).ToArray();

        return JsonSerializer.Serialize(storedProviders, JsonOptions);
    }

    private IReadOnlyList<UserOpenAiProvider> DeserializeProviders(string? providersJson)
    {
        if (string.IsNullOrWhiteSpace(providersJson))
        {
            return [];
        }

        try
        {
            var storedProviders = JsonSerializer.Deserialize<List<StoredOpenAiProvider>>(providersJson, JsonOptions) ?? [];
            return storedProviders
                .Where(static provider => !string.IsNullOrWhiteSpace(provider.Id))
                .Select(provider => new UserOpenAiProvider(
                    NormalizeProviderId(provider.Id) ?? Guid.NewGuid().ToString("N")[..8],
                    string.IsNullOrWhiteSpace(provider.Name) ? "Personal AI" : provider.Name.Trim(),
                    new OpenAiOptions
                    {
                        ApiKey = string.IsNullOrWhiteSpace(provider.ApiKeyProtected) ? string.Empty : TryUnprotect(provider.ApiKeyProtected!).Trim(),
                        BaseUrl = NormalizeBaseUrl(provider.BaseUrl, _defaults.BaseUrl),
                        Model = NormalizeModel(provider.Model, _defaults.Model),
                        ApiFormat = NormalizeApiFormat(provider.ApiFormat, _defaults.ApiFormat),
                        EndpointPath = NormalizeEndpointPath(provider.EndpointPath, _defaults.EndpointPath),
                        MaxTokens = NormalizeMaxTokens(provider.MaxTokens, _defaults.MaxTokens),
                        Temperature = NormalizeTemperature(provider.Temperature, _defaults.Temperature),
                        UseJsonResponseFormat = provider.UseJsonResponseFormat,
                        TimeoutSeconds = NormalizeTimeoutSeconds(provider.TimeoutSeconds, _defaults.TimeoutSeconds)
                    }))
                .ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private string Protect(string value)
    {
        return _protector.Protect(value);
    }

    private string TryUnprotect(string value)
    {
        try
        {
            return _protector.Unprotect(value);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string NormalizeBaseUrl(string? value, string fallback)
    {
        value = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        if (!Uri.TryCreate(value, UriKind.Absolute, out _))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "AI BaseUrl must be a valid absolute URL.");
        }

        return value;
    }

    private static string NormalizeModel(string? value, string fallback)
    {
        value = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        if (value.Length > 120)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "AI model name is too long.");
        }

        return value;
    }

    private static string NormalizeApiFormat(string? value, string fallback)
    {
        value = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        if (string.Equals(value, "responses", StringComparison.OrdinalIgnoreCase))
        {
            return "Responses";
        }

        if (string.Equals(value, "chatcompletions", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "chat-completions", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "chat_completions", StringComparison.OrdinalIgnoreCase))
        {
            return "ChatCompletions";
        }

        throw new AppException(StatusCodes.Status400BadRequest, "AI ApiFormat must be Responses or ChatCompletions.");
    }

    private static string NormalizeEndpointPath(string? value, string fallback)
    {
        value = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        if (value.Length > 255)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "AI EndpointPath is too long.");
        }

        return value;
    }

    private static string? NormalizeProviderId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = new string(value.Trim()
            .Select(static character => char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '-')
            .ToArray()).Trim('-');

        return string.IsNullOrWhiteSpace(normalized) ? null : normalized[..Math.Min(normalized.Length, 80)];
    }

    private static int NormalizeMaxTokens(int? value, int fallback)
    {
        return Math.Clamp(value ?? fallback, 200, 25600);
    }

    private static double NormalizeTemperature(double? value, double fallback)
    {
        return Math.Clamp(value ?? fallback, 0, 2);
    }

    private static int NormalizeTimeoutSeconds(int? value, int fallback)
    {
        return Math.Clamp(Math.Max(value ?? fallback, 120), 120, 600);
    }

    private static string? GetNullableString(MySqlDataReader reader, string columnName)
    {
        return reader.IsDBNull(reader.GetOrdinal(columnName))
            ? null
            : reader.GetString(columnName);
    }

    private static bool HasApiKey(string? value)
    {
        return !string.IsNullOrWhiteSpace(value);
    }

    private static bool IsServerManagedProviderId(string? value)
    {
        return string.Equals(value, OfficialDefaultProviderId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, SystemDefaultProviderId, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasSameProviderShape(OpenAiOptions left, OpenAiOptions right)
    {
        return string.Equals(left.BaseUrl, right.BaseUrl, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.Model, right.Model, StringComparison.Ordinal)
            && string.Equals(left.ApiFormat, right.ApiFormat, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.EndpointPath, right.EndpointPath, StringComparison.OrdinalIgnoreCase)
            && left.MaxTokens == right.MaxTokens
            && Math.Abs(left.Temperature - right.Temperature) < 0.0001
            && left.UseJsonResponseFormat == right.UseJsonResponseFormat
            && left.TimeoutSeconds == right.TimeoutSeconds;
    }

    private static string MaskApiKey(string apiKey)
    {
        var trimmed = apiKey.Trim();
        if (trimmed.Length <= 8)
        {
            return "****";
        }

        return $"{trimmed[..4]}****{trimmed[^4..]}";
    }

    private sealed record StoredUserOpenAiSettings(
        long UserId,
        string? ApiKeyProtected,
        string? BaseUrl,
        string? Model,
        string? ApiFormat,
        string? EndpointPath,
        int? MaxTokens,
        double? Temperature,
        bool? UseJsonResponseFormat,
        string? SelectedProviderId,
        string? ProvidersJson,
        DateTimeOffset UpdatedAt);

    private sealed record StoredOpenAiProvider(
        string Id,
        string Name,
        string? ApiKeyProtected,
        string BaseUrl,
        string Model,
        string ApiFormat,
        string EndpointPath,
        int MaxTokens,
        double Temperature,
        bool UseJsonResponseFormat,
        int? TimeoutSeconds);

    private sealed record UserOpenAiProvider(
        string Id,
        string Name,
        OpenAiOptions Options);

    private sealed record EffectiveAiSource(
        string Id,
        string Name,
        bool IsAvailable,
        bool UsesServerManagedApiKey,
        OpenAiOptions Options);
}
