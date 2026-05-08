namespace EngLearning.Api.Models;

public sealed class OpenAiOfficialPresetOptions
{
    public const string SectionName = "OpenAIOfficialDefault";

    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = "gpt-4.1";

    public string BaseUrl { get; set; } = "https://api.openai.com";

    public string ApiFormat { get; set; } = "Responses";

    public string EndpointPath { get; set; } = string.Empty;

    public int MaxTokens { get; set; } = 1200;

    public double Temperature { get; set; } = 0.7;

    public bool UseJsonResponseFormat { get; set; } = false;

    public int TimeoutSeconds { get; set; } = 120;

    public List<OpenAiProviderOptions> Providers { get; set; } = [];

    public OpenAiOptions ToOpenAiOptions()
    {
        return new OpenAiOptions
        {
            ApiKey = ApiKey,
            Model = Model,
            BaseUrl = BaseUrl,
            ApiFormat = ApiFormat,
            EndpointPath = EndpointPath,
            MaxTokens = MaxTokens,
            Temperature = Temperature,
            UseJsonResponseFormat = UseJsonResponseFormat,
            TimeoutSeconds = TimeoutSeconds
        };
    }
}
