namespace EngLearning.Api.Models;

public sealed class SpeechOptions
{
    public const string SectionName = "Speech";

    public string DefaultProviderId { get; set; } = "mimo";

    public string StorageFolder { get; set; } = "wwwroot/audio";

    public Dictionary<string, SpeechProviderOptions> Providers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
