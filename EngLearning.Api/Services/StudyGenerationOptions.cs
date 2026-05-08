namespace EngLearning.Api.Services;

public static class StudyGenerationOptions
{
    public const string Article = "article";
    public const string Dialogue = "dialogue";
    public const string Both = "both";
    public const string Reading = "reading";
    public const string Cloze = "cloze";
    public const string Short = "short";
    public const string Medium = "medium";
    public const string Long = "long";
    public const string ExtraLong = "extra_long";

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

    public static string NormalizeArticleLength(string? length)
    {
        if (string.Equals(length, ExtraLong, StringComparison.OrdinalIgnoreCase)
            || string.Equals(length, "extra-long", StringComparison.OrdinalIgnoreCase)
            || string.Equals(length, "ultra_long", StringComparison.OrdinalIgnoreCase)
            || string.Equals(length, "ultra-long", StringComparison.OrdinalIgnoreCase))
        {
            return ExtraLong;
        }

        if (string.Equals(length, Long, StringComparison.OrdinalIgnoreCase))
        {
            return Long;
        }

        if (string.Equals(length, Short, StringComparison.OrdinalIgnoreCase))
        {
            return Short;
        }

        return Medium;
    }

    public static string GetArticleLengthDescription(string length, string outputMode)
    {
        var normalizedLength = NormalizeArticleLength(length);
        var isDialogue = string.Equals(outputMode, Dialogue, StringComparison.OrdinalIgnoreCase);
        return normalizedLength switch
        {
            Short => isDialogue
                ? "Short dialogue: about 8 to 12 turns, concise and easy to finish in one sitting."
                : "Short article: about 180 to 260 English words, concise and focused.",
            Long => isDialogue
                ? "Long dialogue: about 24 to 36 turns, with clear development and enough context."
                : "Long article: about 700 to 950 English words, with clear sections and detailed development.",
            ExtraLong => isDialogue
                ? "Extra-long dialogue: about 45 to 70 turns, rich context, multiple stages, and natural progression."
                : "Extra-long article: about 1200 to 1800 English words, with multiple sections, examples, and coherent development.",
            _ => isDialogue
                ? "Medium dialogue: about 14 to 22 turns, balanced detail and readability."
                : "Medium article: about 380 to 550 English words, balanced detail and readability."
        };
    }

    public static int ResolveParagraphTarget(int? paragraphs, string length, string outputMode)
    {
        if (paragraphs.HasValue)
        {
            return NormalizeParagraphs(paragraphs);
        }

        var normalizedLength = NormalizeArticleLength(length);
        var isDialogue = string.Equals(outputMode, Dialogue, StringComparison.OrdinalIgnoreCase);
        return normalizedLength switch
        {
            Short => isDialogue ? 8 : 2,
            Long => isDialogue ? 30 : 7,
            ExtraLong => isDialogue ? 55 : 12,
            _ => isDialogue ? 18 : 4
        };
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
        return Math.Clamp(questionCount ?? 5, 3, 30);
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
