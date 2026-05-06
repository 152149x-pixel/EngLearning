namespace EngLearning.Api.Models;

public sealed class WordBankImportOptions
{
    public const string SectionName = "WordBankImport";

    public string DirectoryPath { get; set; } = "wordbanks";

    public bool AutoImportOnStartup { get; set; } = true;

    public bool Recursive { get; set; } = true;
}
