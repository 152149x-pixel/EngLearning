namespace EngLearning.Api.Contracts;

public sealed record SaveUserOpenAiSettingsRequest(
    string? ApiKey,
    string? BaseUrl,
    string? Model,
    string? ApiFormat,
    string? EndpointPath,
    int? MaxTokens,
    double? Temperature,
    bool? UseJsonResponseFormat,
    int? TimeoutSeconds,
    bool ClearApiKey = false,
    string? SelectedProviderId = null,
    IReadOnlyList<SaveUserOpenAiProviderRequest>? Providers = null);

public sealed record SaveUserOpenAiProviderRequest(
    string? Id,
    string? Name,
    string? ApiKey,
    string? BaseUrl,
    string? Model,
    string? ApiFormat,
    string? EndpointPath,
    int? MaxTokens,
    double? Temperature,
    bool? UseJsonResponseFormat,
    int? TimeoutSeconds,
    bool ClearApiKey = false);

public sealed record UserOpenAiSettingsResponse(
    bool HasUserApiKey,
    string? MaskedApiKey,
    string BaseUrl,
    string Model,
    string ApiFormat,
    string EndpointPath,
    int MaxTokens,
    double Temperature,
    bool UseJsonResponseFormat,
    int TimeoutSeconds,
    DateTimeOffset? UpdatedAt,
    string? SelectedProviderId,
    IReadOnlyList<UserOpenAiProviderResponse> Providers);

public sealed record UserOpenAiProviderResponse(
    string Id,
    string Name,
    bool HasApiKey,
    string? MaskedApiKey,
    string BaseUrl,
    string Model,
    string ApiFormat,
    string EndpointPath,
    int MaxTokens,
    double Temperature,
    bool UseJsonResponseFormat,
    int TimeoutSeconds);

public sealed record EffectiveAiSettingsResponse(
    bool IsAvailable,
    string SourceId,
    string SourceName,
    bool UsesServerManagedApiKey,
    string BaseUrl,
    string Model,
    string ApiFormat,
    string EndpointPath,
    int MaxTokens,
    double Temperature,
    bool UseJsonResponseFormat,
    int TimeoutSeconds);

public sealed record AiSettingsPresetResponse(
    string Id,
    string Name,
    string Description,
    bool IsAvailable,
    bool UsesServerManagedApiKey,
    string BaseUrl,
    string Model,
    string ApiFormat,
    string EndpointPath,
    int MaxTokens,
    double Temperature,
    bool UseJsonResponseFormat,
    int TimeoutSeconds);

public sealed record AiSettingsCatalogResponse(
    UserOpenAiSettingsResponse UserSettings,
    EffectiveAiSettingsResponse EffectiveSettings,
    IReadOnlyList<AiSettingsPresetResponse> Presets);

public sealed record TestAiModelRequest(
    string Source);

public sealed record TestAiModelResponse(
    string Source,
    string SourceName,
    bool Success,
    string BaseUrl,
    string Model,
    string ApiFormat,
    string EndpointPath,
    int TimeoutSeconds,
    long ElapsedMilliseconds,
    string? ResponseId,
    string? Output,
    string? Error);
