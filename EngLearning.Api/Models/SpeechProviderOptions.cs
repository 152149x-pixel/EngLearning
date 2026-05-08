namespace EngLearning.Api.Models;

public sealed class SpeechProviderOptions
{
    public string DisplayName { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Protocol { get; set; } = "MimoChatCompletions";

    public bool RequiresApiKey { get; set; } = true;

    public string ApiKey { get; set; } = string.Empty;

    public string ApiKeyHeaderName { get; set; } = "Authorization";

    public string ApiKeyPrefix { get; set; } = "Bearer";

    public string BaseUrl { get; set; } = string.Empty;

    public string EndpointPath { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string Voice { get; set; } = string.Empty;

    public string MaleVoice { get; set; } = string.Empty;

    public string FemaleVoice { get; set; } = string.Empty;

    public string ResponseFormat { get; set; } = "wav";

    public double Speed { get; set; } = 1.0;

    public string Instructions { get; set; } = string.Empty;

    public bool SupportsInstructions { get; set; } = true;

    public int MaxInputLength { get; set; } = 4000;

    public List<SpeechVoiceOptions> Voices { get; set; } = [];
}

public sealed class SpeechVoiceOptions
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Gender { get; set; } = string.Empty;

    public string PreviewUrl { get; set; } = string.Empty;
}
