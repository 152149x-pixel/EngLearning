namespace EngLearning.Api.Services;

public static class StudyGenerationOptions
{
    public const string Article = "article";
    public const string Dialogue = "dialogue";
    public const string Both = "both";
    public const string Reading = "reading";
    public const string Cloze = "cloze";

    public static string NormalizeOutputMode(string? outputMode)
    {
        if (string.Equals(outputMode, Dialogue, StringComparison.OrdinalIgnoreCase))
        {
            return Dialogue;
        }

        if (string.Equals(outputMode, Both, StringComparison.OrdinalIgnoreCase))
        {
            return Both;
        }

        return Article;
    }

    public static int NormalizeDifficultyLevel(int? difficultyLevel)
    {
        return Math.Clamp(difficultyLevel ?? 2, 1, 4);
    }

    public static int NormalizeParagraphs(int? paragraphs)
    {
        return Math.Clamp(paragraphs ?? 3, 1, 8);
    }

    public static int NormalizeCandidatePoolSize(int? candidatePoolSize, int count)
    {
        var fallback = Math.Clamp(count * 6, 60, 300);
        return Math.Clamp(candidatePoolSize ?? fallback, count, 300);
    }

    public static string NormalizePracticeType(string? practiceType)
    {
        if (string.Equals(practiceType, Cloze, StringComparison.OrdinalIgnoreCase))
        {
            return Cloze;
        }

        return Reading;
    }

    public static string NormalizeListeningContentType(string? contentType)
    {
        return string.Equals(contentType, Dialogue, StringComparison.OrdinalIgnoreCase)
            ? Dialogue
            : Article;
    }

    public static int NormalizePracticeQuestionCount(int? questionCount)
    {
        return Math.Clamp(questionCount ?? 5, 3, 10);
    }

    public static int NormalizeWritingWordCount(int? wordCount, int difficultyLevel)
    {
        var fallback = difficultyLevel switch
        {
            1 => 80,
            2 => 120,
            3 => 180,
            4 => 250,
            _ => 120
        };

        return Math.Clamp(wordCount ?? fallback, 50, 500);
    }

    public static string ResolveLevelName(string? level, int difficultyLevel)
    {
        return string.IsNullOrWhiteSpace(level)
            ? GetDifficultyLabel(difficultyLevel)
            : level.Trim();
    }

    public static string GetDifficultyLabel(int difficultyLevel)
    {
        return difficultyLevel switch
        {
            1 => "Level 1 - Basic",
            2 => "Level 2 - Elementary",
            3 => "Level 3 - Intermediate",
            4 => "Level 4 - Advanced",
            _ => "Level 2 - Elementary"
        };
    }

    public static string GetDifficultyDescription(int difficultyLevel)
    {
        return difficultyLevel switch
        {
            1 => "Use very common vocabulary, short sentences, and simple present or past tense.",
            2 => "Use familiar daily vocabulary with clear narration and a small amount of sentence variation.",
            3 => "Use intermediate vocabulary, richer description, and natural compound or complex sentences.",
            4 => "Use advanced vocabulary, abstract ideas, varied sentence patterns, and denser expression.",
            _ => "Use familiar daily vocabulary with clear narration and a small amount of sentence variation."
        };
    }
}
