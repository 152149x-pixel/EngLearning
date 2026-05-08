namespace EngLearning.Api.Models;

public class OpenAiOptions
{
    public const string SectionName = "OpenAI";

    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = "deepseek-chat";

    public string BaseUrl { get; set; } = "https://api.deepseek.com";

    public string ApiFormat { get; set; } = "ChatCompletions";

    public string EndpointPath { get; set; } = string.Empty;

    public int MaxTokens { get; set; } = 1200;

    public double Temperature { get; set; } = 0.7;

    public bool UseJsonResponseFormat { get; set; } = false;

    public int TimeoutSeconds { get; set; } = 120;

    public OpenAiOptions Clone()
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

public sealed class OpenAiProviderOptions : OpenAiOptions
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
}

public sealed class CurrentAffairsSearchOpenAiOptions : OpenAiOptions
{
    public new const string SectionName = "CurrentAffairsSearchOpenAI";
}
