namespace EngLearning.Api.Contracts;

public sealed record SaveUserSpeechSettingsRequest(
    string? ProviderId,
    string? Voice,
    string? MaleVoice,
    string? FemaleVoice,
    double? Speed);

public sealed record SpeechVoiceOptionResponse(
    string Id,
    string Name,
    string Gender,
    string PreviewUrl);

public sealed record SpeechProviderOptionResponse(
    string Id,
    string Name,
    string Description,
    bool IsAvailable,
    string Model,
    string ResponseFormat,
    string DefaultVoice,
    string DefaultMaleVoice,
    string DefaultFemaleVoice,
    double DefaultSpeed,
    IReadOnlyList<SpeechVoiceOptionResponse> Voices);

public sealed record UserSpeechSettingsResponse(
    string ProviderId,
    string Voice,
    string MaleVoice,
    string FemaleVoice,
    double Speed,
    DateTimeOffset? UpdatedAt);

public sealed record EffectiveSpeechSettingsResponse(
    bool IsAvailable,
    string ProviderId,
    string ProviderName,
    string Voice,
    string MaleVoice,
    string FemaleVoice,
    string Model,
    string ResponseFormat,
    double Speed);

public sealed record SpeechSettingsCatalogResponse(
    UserSpeechSettingsResponse UserSettings,
    EffectiveSpeechSettingsResponse EffectiveSettings,
    IReadOnlyList<SpeechProviderOptionResponse> Providers);
