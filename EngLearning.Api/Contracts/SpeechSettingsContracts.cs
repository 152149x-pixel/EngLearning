namespace EngLearning.Api.Contracts;

public sealed record SaveUserSpeechSettingsRequest(
    string? ProviderId,
    string? Voice);

public sealed record SpeechVoiceOptionResponse(
    string Id,
    string Name);

public sealed record SpeechProviderOptionResponse(
    string Id,
    string Name,
    string Description,
    bool IsAvailable,
    string Model,
    string ResponseFormat,
    string DefaultVoice,
    IReadOnlyList<SpeechVoiceOptionResponse> Voices);

public sealed record UserSpeechSettingsResponse(
    string ProviderId,
    string Voice,
    DateTimeOffset? UpdatedAt);

public sealed record EffectiveSpeechSettingsResponse(
    bool IsAvailable,
    string ProviderId,
    string ProviderName,
    string Voice,
    string Model,
    string ResponseFormat);

public sealed record SpeechSettingsCatalogResponse(
    UserSpeechSettingsResponse UserSettings,
    EffectiveSpeechSettingsResponse EffectiveSettings,
    IReadOnlyList<SpeechProviderOptionResponse> Providers);
