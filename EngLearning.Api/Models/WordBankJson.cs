using System.Text.Json.Serialization;

namespace EngLearning.Api.Models;

public sealed class WordBankJson
{
    [JsonPropertyName("word")]
    public string? Word { get; set; }

    [JsonPropertyName("translations")]
    public List<WordTranslationJson>? Translations { get; set; }

    [JsonPropertyName("phrases")]
    public List<WordPhraseJson>? Phrases { get; set; }
}

public sealed class WordTranslationJson
{
    [JsonPropertyName("translation")]
    public string? Translation { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }
}

public sealed class WordPhraseJson
{
    [JsonPropertyName("phrase")]
    public string? Phrase { get; set; }

    [JsonPropertyName("translation")]
    public string? Translation { get; set; }
}
