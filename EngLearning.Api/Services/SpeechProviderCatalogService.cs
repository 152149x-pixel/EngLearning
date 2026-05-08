using EngLearning.Api.Models;
using Microsoft.Extensions.Options;

namespace EngLearning.Api.Services;

public sealed class SpeechProviderCatalogService
{
    private readonly SpeechOptions _options;

    public SpeechProviderCatalogService(IOptions<SpeechOptions> options)
    {
        _options = options.Value;
    }

    public string GetDefaultProviderId()
    {
        var configured = NormalizeProviderId(_options.DefaultProviderId);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        return GetProviders().FirstOrDefault()?.Id ?? string.Empty;
    }

    public IReadOnlyList<SpeechProviderDefinition> GetProviders()
    {
        var providers = new List<SpeechProviderDefinition>();
        foreach (var pair in _options.Providers)
        {
            var providerId = NormalizeProviderId(pair.Key);
            if (string.IsNullOrWhiteSpace(providerId))
            {
                continue;
            }

            providers.Add(BuildProviderDefinition(providerId, pair.Value ?? new SpeechProviderOptions()));
        }

        var defaultProviderId = GetConfiguredDefaultProviderId();
        return providers
            .OrderByDescending(provider => string.Equals(provider.Id, defaultProviderId, StringComparison.OrdinalIgnoreCase))
            .ThenBy(provider => provider.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public SpeechProviderDefinition? FindProvider(string? providerId)
    {
        var normalized = NormalizeProviderId(providerId);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return null;
        }

        return GetProviders().FirstOrDefault(provider => string.Equals(provider.Id, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public SpeechProviderSelection ResolveSelection(string? preferredProviderId, string? preferredVoice)
    {
        var providers = GetProviders();
        if (providers.Count == 0)
        {
            throw new AppException(StatusCodes.Status500InternalServerError, "No speech providers are configured.");
        }

        var configuredDefaultId = GetConfiguredDefaultProviderId();
        var preferredProvider = FindProvider(preferredProviderId);
        var configuredDefaultProvider = providers.FirstOrDefault(provider =>
            string.Equals(provider.Id, configuredDefaultId, StringComparison.OrdinalIgnoreCase));
        var firstAvailableProvider = providers.FirstOrDefault(provider => provider.IsAvailable);

        var effectiveProvider = preferredProvider;
        if (effectiveProvider is null || !effectiveProvider.IsAvailable)
        {
            effectiveProvider = configuredDefaultProvider?.IsAvailable == true
                ? configuredDefaultProvider
                : firstAvailableProvider ?? preferredProvider ?? configuredDefaultProvider ?? providers[0];
        }

        var voice = ResolveVoice(effectiveProvider, preferredVoice);
        return new SpeechProviderSelection(effectiveProvider, voice);
    }

    private SpeechProviderDefinition BuildProviderDefinition(string providerId, SpeechProviderOptions options)
    {
        var protocol = NormalizeProtocol(options.Protocol);
        var displayName = string.IsNullOrWhiteSpace(options.DisplayName) ? providerId : options.DisplayName.Trim();
        var description = options.Description?.Trim() ?? string.Empty;
        var apiKey = options.ApiKey?.Trim() ?? string.Empty;
        var apiKeyHeaderName = string.IsNullOrWhiteSpace(options.ApiKeyHeaderName) ? "Authorization" : options.ApiKeyHeaderName.Trim();
        var apiKeyPrefix = options.ApiKeyPrefix?.Trim() ?? string.Empty;
        var baseUrl = options.BaseUrl?.Trim() ?? string.Empty;
        var endpointPath = options.EndpointPath?.Trim() ?? string.Empty;
        var model = options.Model?.Trim() ?? string.Empty;
        var responseFormat = NormalizeFormat(options.ResponseFormat);
        var defaultVoice = options.Voice?.Trim() ?? string.Empty;
        var voices = BuildVoiceDefinitions(options.Voices, defaultVoice);
        if (string.IsNullOrWhiteSpace(defaultVoice) && voices.Count > 0)
        {
            defaultVoice = voices[0].Id;
        }
        var maleVoice = ResolveGenderVoice(voices, options.MaleVoice, "Male") ?? defaultVoice;
        var femaleVoice = ResolveGenderVoice(voices, options.FemaleVoice, "Female") ?? defaultVoice;

        var isAvailable =
            !string.IsNullOrWhiteSpace(baseUrl)
            && !string.IsNullOrWhiteSpace(model)
            && IsSupportedProtocol(protocol)
            && (!options.RequiresApiKey || !string.IsNullOrWhiteSpace(apiKey));

        return new SpeechProviderDefinition(
            providerId,
            displayName,
            description,
            protocol,
            options.RequiresApiKey,
            apiKey,
            apiKeyHeaderName,
            apiKeyPrefix,
            baseUrl,
            endpointPath,
            model,
            defaultVoice,
            maleVoice,
            femaleVoice,
            responseFormat,
            Math.Clamp(options.Speed, 0.25, 4.0),
            options.Instructions?.Trim() ?? string.Empty,
            options.SupportsInstructions,
            Math.Clamp(options.MaxInputLength, 1, 20000),
            isAvailable,
            voices);
    }

    private static List<SpeechVoiceDefinition> BuildVoiceDefinitions(IEnumerable<SpeechVoiceOptions>? voices, string defaultVoice)
    {
        var results = new List<SpeechVoiceDefinition>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (voices is not null)
        {
            foreach (var voice in voices)
            {
                var id = voice.Id?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(id) || !seen.Add(id))
                {
                    continue;
                }

                results.Add(new SpeechVoiceDefinition(
                    id,
                    string.IsNullOrWhiteSpace(voice.Name) ? id : voice.Name.Trim(),
                    voice.Gender?.Trim() ?? string.Empty,
                    voice.PreviewUrl?.Trim() ?? string.Empty));
            }
        }

        if (!string.IsNullOrWhiteSpace(defaultVoice) && seen.Add(defaultVoice))
        {
            results.Insert(0, new SpeechVoiceDefinition(defaultVoice, defaultVoice, string.Empty, string.Empty));
        }

        return results;
    }

    private static string? ResolveGenderVoice(IReadOnlyList<SpeechVoiceDefinition> voices, string? configuredVoice, string gender)
    {
        var voice = configuredVoice?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(voice)
            && voices.Any(item => string.Equals(item.Id, voice, StringComparison.OrdinalIgnoreCase)))
        {
            return voice;
        }

        return voices.FirstOrDefault(item => string.Equals(item.Gender, gender, StringComparison.OrdinalIgnoreCase))?.Id;
    }

    private string GetConfiguredDefaultProviderId()
    {
        return NormalizeProviderId(_options.DefaultProviderId) ?? string.Empty;
    }

    private static string ResolveVoice(SpeechProviderDefinition provider, string? preferredVoice)
    {
        var voice = preferredVoice?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(voice))
        {
            if (provider.Voices.Count == 0
                || provider.Voices.Any(item => string.Equals(item.Id, voice, StringComparison.OrdinalIgnoreCase)))
            {
                return voice;
            }
        }

        if (!string.IsNullOrWhiteSpace(provider.DefaultVoice))
        {
            return provider.DefaultVoice;
        }

        return provider.Voices.FirstOrDefault()?.Id ?? string.Empty;
    }

    private static string NormalizeProtocol(string? value)
    {
        var protocol = value?.Trim() ?? string.Empty;
        if (string.Equals(protocol, SpeechProviderProtocols.MimoChatCompletions, StringComparison.OrdinalIgnoreCase))
        {
            return SpeechProviderProtocols.MimoChatCompletions;
        }

        if (string.Equals(protocol, SpeechProviderProtocols.OpenAiSpeechBinary, StringComparison.OrdinalIgnoreCase))
        {
            return SpeechProviderProtocols.OpenAiSpeechBinary;
        }

        return protocol;
    }

    private static bool IsSupportedProtocol(string protocol)
    {
        return string.Equals(protocol, SpeechProviderProtocols.MimoChatCompletions, StringComparison.Ordinal)
            || string.Equals(protocol, SpeechProviderProtocols.OpenAiSpeechBinary, StringComparison.Ordinal);
    }

    private static string NormalizeFormat(string? value)
    {
        var format = string.IsNullOrWhiteSpace(value) ? "wav" : value.Trim().ToLowerInvariant();
        return format;
    }

    private static string? NormalizeProviderId(string? value)
    {
        var providerId = value?.Trim();
        return string.IsNullOrWhiteSpace(providerId) ? null : providerId;
    }
}

public sealed record SpeechProviderDefinition(
    string Id,
    string DisplayName,
    string Description,
    string Protocol,
    bool RequiresApiKey,
    string ApiKey,
    string ApiKeyHeaderName,
    string ApiKeyPrefix,
    string BaseUrl,
    string EndpointPath,
    string Model,
    string DefaultVoice,
    string DefaultMaleVoice,
    string DefaultFemaleVoice,
    string ResponseFormat,
    double Speed,
    string Instructions,
    bool SupportsInstructions,
    int MaxInputLength,
    bool IsAvailable,
    IReadOnlyList<SpeechVoiceDefinition> Voices);

public sealed record SpeechVoiceDefinition(
    string Id,
    string Name,
    string Gender,
    string PreviewUrl);

public sealed record SpeechProviderSelection(
    SpeechProviderDefinition Provider,
    string Voice);

public static class SpeechProviderProtocols
{
    public const string MimoChatCompletions = "MimoChatCompletions";
    public const string OpenAiSpeechBinary = "OpenAiSpeechBinary";
}
