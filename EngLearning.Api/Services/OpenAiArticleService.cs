using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using EngLearning.Api.Models;

namespace EngLearning.Api.Services;

public sealed class OpenAiArticleService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false
    };

    private const string PreferredTopicFallback = "real-world topics such as social issues, biographies, science, technology, education, culture, or public life";
    private const string PreferredGenreFallback = "fact-based, realistic, educational learning content";

    private readonly HttpClient _httpClient;
    private readonly UserOpenAiSettingsService _userOpenAiSettingsService;

    public OpenAiArticleService(HttpClient httpClient, UserOpenAiSettingsService userOpenAiSettingsService)
    {
        _httpClient = httpClient;
        _userOpenAiSettingsService = userOpenAiSettingsService;
    }

    public async Task<GeneratedArticle> GenerateArticleAsync(
        long userId,
        IReadOnlyList<DrawnWord> words,
        string? topic,
        string? level,
        int? paragraphs,
        string? length,
        string? outputMode,
        string? genre,
        int? difficultyLevel,
        CancellationToken cancellationToken)
    {
        var options = await _userOpenAiSettingsService.GetRequiredOptionsAsync(userId, cancellationToken);

        var normalizedOutputMode = StudyGenerationOptions.NormalizeOutputMode(outputMode);
        var normalizedDifficulty = StudyGenerationOptions.NormalizeDifficultyLevel(difficultyLevel);
        var normalizedLength = StudyGenerationOptions.NormalizeArticleLength(length);
        options = ResolveArticleTokenBudget(options, normalizedLength, words.Count);
        var prompt = BuildArticlePrompt(words, topic, level, paragraphs, normalizedLength, normalizedOutputMode, genre, normalizedDifficulty);
        var (openAiResponseId, outputText) = await RequestTextAsync(
            options,
            BuildArticleSystemPrompt(),
            prompt,
            cancellationToken);
        var parsedArticle = ParseArticleJson(outputText, normalizedOutputMode);

        return parsedArticle with
        {
            OpenAiResponseId = openAiResponseId,
            RawText = outputText
        };
    }

    public async Task<AiSelectedWords> SelectWordsAsync(
        long userId,
        string libraryName,
        IReadOnlyList<DrawnWord> candidateWords,
        IReadOnlyList<DrawnWord> alreadyGeneratedWords,
        string? topic,
        string? genre,
        string? outputMode,
        int? difficultyLevel,
        int count,
        CancellationToken cancellationToken)
    {
        var options = await _userOpenAiSettingsService.GetRequiredOptionsAsync(userId, cancellationToken);

        var normalizedOutputMode = StudyGenerationOptions.NormalizeOutputMode(outputMode);
        var normalizedDifficulty = StudyGenerationOptions.NormalizeDifficultyLevel(difficultyLevel);
        var prompt = BuildWordSelectionPrompt(
            libraryName,
            candidateWords,
            alreadyGeneratedWords,
            topic,
            genre,
            normalizedOutputMode,
            normalizedDifficulty,
            count);
        var (openAiResponseId, outputText) = await RequestTextAsync(
            options,
            BuildWordSelectionSystemPrompt(),
            prompt,
            cancellationToken);
        var parsedSelection = ParseWordSelection(outputText, candidateWords, count);

        return parsedSelection with
        {
            OpenAiResponseId = openAiResponseId,
            RawText = outputText
        };
    }

    public async Task<GeneratedAiPractice> GeneratePracticeAsync(
        long userId,
        string practiceType,
        string? topic,
        string? genre,
        int difficultyLevel,
        int questionCount,
        CancellationToken cancellationToken)
    {
        var options = await _userOpenAiSettingsService.GetRequiredOptionsAsync(userId, cancellationToken);

        var normalizedPracticeType = StudyGenerationOptions.NormalizePracticeType(practiceType);
        var normalizedDifficulty = StudyGenerationOptions.NormalizeDifficultyLevel(difficultyLevel);
        var normalizedQuestionCount = StudyGenerationOptions.NormalizePracticeQuestionCount(questionCount);
        var prompt = BuildPracticePrompt(normalizedPracticeType, topic, genre, normalizedDifficulty, normalizedQuestionCount);
        var (openAiResponseId, outputText) = await RequestTextAsync(
            options,
            BuildPracticeSystemPrompt(),
            prompt,
            cancellationToken);
        var parsedPractice = ParsePracticeJson(outputText, normalizedPracticeType);

        return parsedPractice with
        {
            OpenAiResponseId = openAiResponseId,
            RawText = outputText
        };
    }

    public async Task<(IReadOnlyList<GeneratedPhraseExample> Examples, string? OpenAiResponseId, string RawText)> GeneratePhraseExamplesAsync(
        long userId,
        IReadOnlyList<DrawnWord> words,
        CancellationToken cancellationToken)
    {
        if (words.Count == 0)
        {
            return ([], null, string.Empty);
        }

        var options = await _userOpenAiSettingsService.GetRequiredOptionsAsync(userId, cancellationToken);
        var prompt = BuildPhraseExamplesPrompt(words);
        var (openAiResponseId, outputText) = await RequestTextAsync(
            options,
            BuildPhraseExamplesSystemPrompt(),
            prompt,
            cancellationToken);

        return (ParsePhraseExamples(outputText, words), openAiResponseId, outputText);
    }

    public async Task<GeneratedListeningPractice> GenerateListeningPracticeAsync(
        long userId,
        string contentType,
        string? topic,
        string? genre,
        int materialDifficultyLevel,
        int questionDifficultyLevel,
        int questionCount,
        bool generateQuestions,
        CancellationToken cancellationToken)
    {
        var options = await _userOpenAiSettingsService.GetRequiredOptionsAsync(userId, cancellationToken);

        var normalizedContentType = StudyGenerationOptions.NormalizeListeningContentType(contentType);
        var normalizedMaterialDifficulty = StudyGenerationOptions.NormalizeDifficultyLevel(materialDifficultyLevel);
        var normalizedQuestionDifficulty = StudyGenerationOptions.NormalizeDifficultyLevel(questionDifficultyLevel);
        var normalizedQuestionCount = generateQuestions
            ? StudyGenerationOptions.NormalizePracticeQuestionCount(questionCount)
            : 0;
        var prompt = BuildListeningPracticePrompt(
            normalizedContentType,
            topic,
            genre,
            normalizedMaterialDifficulty,
            normalizedQuestionDifficulty,
            normalizedQuestionCount,
            generateQuestions);
        var (openAiResponseId, outputText) = await RequestTextAsync(
            options,
            BuildListeningPracticeSystemPrompt(),
            prompt,
            cancellationToken);
        var parsedPractice = ParseListeningPracticeJson(outputText, normalizedContentType, generateQuestions);

        return parsedPractice with
        {
            OpenAiResponseId = openAiResponseId,
            RawText = outputText
        };
    }

    public async Task<string> GeneratePracticeReviewAsync(
        long userId,
        string practiceType,
        string title,
        string passage,
        string translation,
        int score,
        IReadOnlyList<AiPracticeReviewItem> questions,
        CancellationToken cancellationToken)
    {
        var options = await _userOpenAiSettingsService.GetRequiredOptionsAsync(userId, cancellationToken);

        var prompt = BuildPracticeReviewPrompt(
            StudyGenerationOptions.NormalizePracticeType(practiceType),
            title,
            passage,
            translation,
            score,
            questions);
        var (_, outputText) = await RequestTextAsync(
            options,
            BuildPracticeReviewSystemPrompt(),
            prompt,
            cancellationToken,
            useJsonResponseFormatOverride: false);

        return ParseReviewSummary(outputText);
    }

    public async Task<GeneratedWritingPractice> GenerateWritingPracticeAsync(
        long userId,
        string? promptText,
        string? topic,
        string? genre,
        int difficultyLevel,
        int wordCount,
        CancellationToken cancellationToken)
    {
        var options = await _userOpenAiSettingsService.GetRequiredOptionsAsync(userId, cancellationToken);

        var normalizedDifficulty = StudyGenerationOptions.NormalizeDifficultyLevel(difficultyLevel);
        var normalizedWordCount = StudyGenerationOptions.NormalizeWritingWordCount(wordCount, normalizedDifficulty);
        var prompt = BuildWritingPracticePrompt(promptText, topic, genre, normalizedDifficulty, normalizedWordCount);
        var (openAiResponseId, outputText) = await RequestTextAsync(
            options,
            BuildWritingPracticeSystemPrompt(),
            prompt,
            cancellationToken);
        var parsedPractice = ParseWritingPracticeJson(outputText);

        return parsedPractice with
        {
            OpenAiResponseId = openAiResponseId,
            RawText = outputText
        };
    }

    public async Task<GeneratedWritingEvaluation> EvaluateWritingPracticeAsync(
        long userId,
        string title,
        string promptText,
        string requirements,
        string sampleEssay,
        string sampleTranslation,
        string userEssay,
        bool viewedSampleEssay,
        bool usedOtherReference,
        string? referenceNote,
        int difficultyLevel,
        int wordCount,
        CancellationToken cancellationToken)
    {
        var options = await _userOpenAiSettingsService.GetRequiredOptionsAsync(userId, cancellationToken);

        var prompt = BuildWritingEvaluationPrompt(
            title,
            promptText,
            requirements,
            sampleEssay,
            sampleTranslation,
            userEssay,
            viewedSampleEssay,
            usedOtherReference,
            referenceNote,
            StudyGenerationOptions.NormalizeDifficultyLevel(difficultyLevel),
            StudyGenerationOptions.NormalizeWritingWordCount(wordCount, difficultyLevel));
        var (openAiResponseId, outputText) = await RequestTextAsync(
            options,
            BuildWritingEvaluationSystemPrompt(),
            prompt,
            cancellationToken);
        var parsedEvaluation = ParseWritingEvaluationJson(outputText);

        return parsedEvaluation with
        {
            OpenAiResponseId = openAiResponseId,
            RawText = outputText
        };
    }

    private static string BuildArticlePrompt(
        IReadOnlyList<DrawnWord> words,
        string? topic,
        string? level,
        int? paragraphs,
        string length,
        string outputMode,
        string? genre,
        int difficultyLevel)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Create English study material for a Chinese learner.");
        builder.AppendLine($"Output mode: {outputMode}");
        builder.AppendLine($"Topic: {NormalizeFreeText(topic, PreferredTopicFallback)}");
        builder.AppendLine($"Genre: {NormalizeFreeText(genre, PreferredGenreFallback)}");
        builder.AppendLine($"Difficulty label: {StudyGenerationOptions.ResolveLevelName(level, difficultyLevel)}");
        builder.AppendLine($"Difficulty description: {StudyGenerationOptions.GetDifficultyDescription(difficultyLevel)}");
        builder.AppendLine($"Length option: {StudyGenerationOptions.NormalizeArticleLength(length)}");
        builder.AppendLine($"Length description: {StudyGenerationOptions.GetArticleLengthDescription(length, outputMode)}");
        builder.AppendLine($"Structural target: about {StudyGenerationOptions.ResolveParagraphTarget(paragraphs, length, outputMode)} {(outputMode == StudyGenerationOptions.Dialogue ? "dialogue turns" : "paragraphs")} for each requested content block.");
        builder.AppendLine("Rules:");
        builder.AppendLine("1. Use every listed English word or phrase naturally at least once in every requested content block.");
        builder.AppendLine("2. Return JSON only.");
        builder.AppendLine("3. JSON root fields must be: title, article, dialogue.");
        builder.AppendLine("4. article and dialogue must each be either null or an object with content, translation, sentenceAnalyses.");
        builder.AppendLine("5. sentenceAnalyses must contain 3 to 8 key sentences or lines.");
        builder.AppendLine("6. Each sentenceAnalyses item must contain sentence, translation, pattern, analysis.");
        builder.AppendLine("7. pattern should name the grammar or sentence structure in English.");
        builder.AppendLine("8. analysis should explain the sentence pattern in Simplified Chinese.");
        builder.AppendLine("9. content must be plain text, not markdown.");
        builder.AppendLine("10. translation must be a full Simplified Chinese translation of the whole article or dialogue.");
        builder.AppendLine("11. If output mode is article, set dialogue to null.");
        builder.AppendLine("12. If output mode is dialogue, set article to null.");
        builder.AppendLine("13. If output mode is both, generate both article and dialogue around the same topic and difficulty.");
        builder.AppendLine("14. Keep the material coherent, natural, and useful for study.");
        builder.AppendLine("15. Prefer realistic and educational themes such as social issues, public life, biographies, science, technology, culture, or other fact-based topics.");
        builder.AppendLine("16. If real people or events are mentioned, keep facts broad and commonly known. Do not invent precise statistics, quotes, dates, or unverifiable claims.");
        builder.AppendLine("17. Do not omit any selected item. Preserve multi-word phrases exactly as written when using them.");
        if (outputMode is StudyGenerationOptions.Dialogue or StudyGenerationOptions.Both)
        {
            builder.AppendLine("18. Dialogue content must be a real two-person conversation between one randomly chosen common female English name and one randomly chosen common male English name.");
            builder.AppendLine("19. Every dialogue turn must be on its own line and must start with the chosen speaker name followed by a colon, for example `Ava: ...` and `Noah: ...`. The first turn must be the female speaker, then alternate speakers naturally.");
            builder.AppendLine("20. Do not use narration, stage directions, bullet points, or one-person monologues. Dialogue translation must keep the same speaker-name line labels and translate each turn into Simplified Chinese.");
        }
        builder.AppendLine("Selected words or phrases that must appear:");

        foreach (var word in words)
        {
            builder.AppendLine($"- {word.English}: {word.Chinese}");
        }

        return builder.ToString();
    }

    private static string BuildWordSelectionPrompt(
        string libraryName,
        IReadOnlyList<DrawnWord> candidateWords,
        IReadOnlyList<DrawnWord> alreadyGeneratedWords,
        string? topic,
        string? genre,
        string outputMode,
        int difficultyLevel,
        int count)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Select study words for a Chinese learner.");
        builder.AppendLine($"Library: {libraryName}");
        builder.AppendLine($"Target word count: {count}");
        builder.AppendLine($"Output mode: {outputMode}");
        builder.AppendLine($"Topic: {NormalizeFreeText(topic, PreferredTopicFallback)}");
        builder.AppendLine($"Genre: {NormalizeFreeText(genre, PreferredGenreFallback)}");
        builder.AppendLine($"Difficulty: {StudyGenerationOptions.GetDifficultyLabel(difficultyLevel)}");
        builder.AppendLine($"Difficulty description: {StudyGenerationOptions.GetDifficultyDescription(difficultyLevel)}");
        builder.AppendLine("Rules:");
        builder.AppendLine("1. Select exactly the requested number of words from the candidate list only.");
        builder.AppendLine("2. Prefer words that can naturally support the requested topic, genre, output mode, and difficulty.");
        builder.AppendLine("3. Keep a useful balance of nouns, verbs, adjectives, adverbs, and practical expressions when possible.");
        builder.AppendLine("4. The already generated word list is for diversity reference; avoid repeating the same meaning if possible.");
        builder.AppendLine("5. Return JSON only.");
        builder.AppendLine("6. JSON fields must be: selectedWordIds, reason.");
        builder.AppendLine("7. If topic or genre points to real-world articles or dialogues, prioritize words that fit biographies, social issues, science, technology, culture, education, or public life.");
        builder.AppendLine("Candidate words:");

        foreach (var word in candidateWords)
        {
            builder.AppendLine($"- {word.Id} | {word.English} | {word.Chinese}");
        }

        builder.AppendLine("Already generated words in this library:");
        if (alreadyGeneratedWords.Count == 0)
        {
            builder.AppendLine("- none");
        }
        else
        {
            foreach (var word in alreadyGeneratedWords)
            {
                builder.AppendLine($"- {word.English} | {word.Chinese}");
            }
        }

        return builder.ToString();
    }

    private static string BuildPracticePrompt(
        string practiceType,
        string? topic,
        string? genre,
        int difficultyLevel,
        int questionCount)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Create an English practice set for a Chinese learner.");
        builder.AppendLine($"Practice type: {practiceType}");
        builder.AppendLine($"Topic: {NormalizeFreeText(topic, PreferredTopicFallback)}");
        builder.AppendLine($"Genre: {NormalizeFreeText(genre, PreferredGenreFallback)}");
        builder.AppendLine($"Difficulty: {StudyGenerationOptions.GetDifficultyLabel(difficultyLevel)}");
        builder.AppendLine($"Difficulty description: {StudyGenerationOptions.GetDifficultyDescription(difficultyLevel)}");
        builder.AppendLine($"Question count: {questionCount}");
        builder.AppendLine("Rules:");
        builder.AppendLine("1. Prefer realistic and educational themes, especially social issues, biographies, science, technology, public life, culture, education, or health.");
        builder.AppendLine("2. Keep the content broadly accurate and credible. Avoid fabricated precise facts, fake breaking news, fake quotes, or unverifiable statistics.");
        builder.AppendLine("3. Return JSON only.");
        builder.AppendLine("4. JSON root fields must be: title, passage, translation, questions.");
        builder.AppendLine("5. translation must be a full Simplified Chinese translation of the whole passage.");
        builder.AppendLine("6. Each questions item must contain: orderIndex, questionType, prompt, options, correctIndex, explanation.");
        builder.AppendLine("7. options must be an array of exactly 4 strings.");
        builder.AppendLine("8. correctIndex must be zero-based.");
        builder.AppendLine("9. explanation must explain the answer in Simplified Chinese.");
        if (practiceType == StudyGenerationOptions.Cloze)
        {
            builder.AppendLine("10. passage must be a single coherent cloze passage with numbered blanks like (1) ____.");
            builder.AppendLine("11. Create one multiple-choice question for each blank.");
            builder.AppendLine("12. questionType should be cloze.");
        }
        else
        {
            builder.AppendLine("10. passage must read like a complete English article, not isolated sentences or notes.");
            builder.AppendLine("11. Use 4 to 6 connected paragraphs with a clear introduction, development, and conclusion.");
            builder.AppendLine("12. Include enough detail for comprehension questions while keeping the topic coherent.");
            builder.AppendLine("13. Include question types such as detail, main_idea, inference, vocabulary, or structure when appropriate.");
            builder.AppendLine("14. questionType should describe the question skill.");
        }

        return builder.ToString();
    }

    private static string BuildPhraseExamplesPrompt(IReadOnlyList<DrawnWord> words)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Create one example sentence for each English phrase or word for a Chinese learner.");
        builder.AppendLine("Rules:");
        builder.AppendLine("1. Each English sentence must contain the exact phrase or word naturally.");
        builder.AppendLine("2. Keep each sentence practical, natural, and no longer than 22 words.");
        builder.AppendLine("3. Translate each sentence into Simplified Chinese.");
        builder.AppendLine("4. Return JSON only.");
        builder.AppendLine("5. JSON root field must be examples.");
        builder.AppendLine("6. Each examples item must contain phrase, sentence, translation.");
        builder.AppendLine("Items:");

        foreach (var word in words)
        {
            builder.AppendLine($"- {word.English}: {word.Chinese}");
        }

        return builder.ToString();
    }

    private static string BuildListeningPracticePrompt(
        string contentType,
        string? topic,
        string? genre,
        int materialDifficultyLevel,
        int questionDifficultyLevel,
        int questionCount,
        bool generateQuestions)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Create English listening training material for a Chinese learner.");
        builder.AppendLine($"Content type: {contentType}");
        builder.AppendLine($"Topic: {NormalizeFreeText(topic, PreferredTopicFallback)}");
        builder.AppendLine($"Genre: {NormalizeFreeText(genre, PreferredGenreFallback)}");
        builder.AppendLine($"Material difficulty: {StudyGenerationOptions.GetDifficultyLabel(materialDifficultyLevel)}");
        builder.AppendLine($"Material difficulty description: {StudyGenerationOptions.GetDifficultyDescription(materialDifficultyLevel)}");
        builder.AppendLine($"Generate questions: {generateQuestions}");
        builder.AppendLine($"Question difficulty: {StudyGenerationOptions.GetDifficultyLabel(questionDifficultyLevel)}");
        builder.AppendLine($"Question difficulty description: {StudyGenerationOptions.GetDifficultyDescription(questionDifficultyLevel)}");
        builder.AppendLine($"Question count: {questionCount}");
        builder.AppendLine("Rules:");
        builder.AppendLine("1. Return JSON only.");
        builder.AppendLine("2. JSON root fields must be: title, contentType, content, translation, questions.");
        builder.AppendLine("3. contentType must be article or dialogue.");
        builder.AppendLine("4. content must be plain English text for TTS, not markdown.");
        builder.AppendLine("5. translation must be a full Simplified Chinese translation of the listening content.");
        builder.AppendLine("6. Make the listening material natural when read aloud, with clear discourse markers and no visual-only references.");
        builder.AppendLine("7. Prefer realistic and educational topics. Avoid fabricated precise statistics, fake quotes, or unverifiable claims.");
        if (contentType == StudyGenerationOptions.Dialogue)
        {
            builder.AppendLine("8. For dialogue, write a real two-person conversation between one randomly chosen common female English name and one randomly chosen common male English name.");
            builder.AppendLine("9. Every turn must be on its own line and must start with the chosen speaker name followed by a colon, for example `Ava: ...` and `Noah: ...`. The first turn must be the female speaker, then alternate speakers naturally.");
            builder.AppendLine("10. Do not use narration, stage directions, bullet points, or one-person monologues. Keep the conversation coherent and suitable for listening comprehension.");
        }
        else
        {
            builder.AppendLine("8. For article, write a coherent short listening passage with 2 to 4 paragraphs.");
            builder.AppendLine("9. Keep paragraphs connected and easy to follow by ear.");
        }

        if (generateQuestions)
        {
            builder.AppendLine("11. questions must contain exactly the requested number of multiple-choice listening comprehension questions.");
            builder.AppendLine("12. Each question must contain: orderIndex, questionType, prompt, options, correctIndex, explanation.");
            builder.AppendLine("13. options must be an array of exactly 4 strings.");
            builder.AppendLine("14. correctIndex must be zero-based.");
            builder.AppendLine("15. explanation must explain the answer in Simplified Chinese.");
            builder.AppendLine("16. Question types may include gist, detail, inference, speaker_attitude, sequence, or vocabulary.");
            builder.AppendLine("17. Questions should test what a learner can understand from listening, not from seeing the transcript.");
        }
        else
        {
            builder.AppendLine("11. Set questions to an empty array.");
        }

        return builder.ToString();
    }

    private static string BuildPracticeReviewPrompt(
        string practiceType,
        string title,
        string passage,
        string translation,
        int score,
        IReadOnlyList<AiPracticeReviewItem> questions)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Review an English practice result for a Chinese learner.");
        builder.AppendLine($"Practice type: {practiceType}");
        builder.AppendLine($"Title: {title}");
        builder.AppendLine($"Score: {score}/100");
        builder.AppendLine("Passage:");
        builder.AppendLine(passage);
        if (!string.IsNullOrWhiteSpace(translation))
        {
            builder.AppendLine("Chinese translation:");
            builder.AppendLine(translation);
        }

        builder.AppendLine("Question results:");
        foreach (var question in questions.OrderBy(static item => item.OrderIndex))
        {
            builder.AppendLine($"Question {question.OrderIndex}: {question.Prompt}");
            builder.AppendLine($"Options: {FormatOptions(question.Options)}");
            builder.AppendLine($"Correct answer: {FormatOptionWithIndex(question.CorrectIndex, question.Options)}");
            builder.AppendLine($"Learner answer: {FormatOptionWithIndex(question.SelectedIndex, question.Options)}");
            builder.AppendLine($"Stored explanation: {question.Explanation}");
        }

        builder.AppendLine("Output requirements:");
        builder.AppendLine("1. Use Simplified Chinese.");
        builder.AppendLine("2. Give a concise overall evaluation first.");
        builder.AppendLine("3. Then explain the main mistakes or weak points based on wrong or unanswered questions.");
        builder.AppendLine("4. Finally give 2 or 3 practical improvement suggestions.");
        builder.AppendLine("5. Plain text only, no JSON, no markdown table.");
        builder.AppendLine("6. Keep it focused and useful for study review.");

        return builder.ToString();
    }

    private static string BuildWritingPracticePrompt(
        string? promptText,
        string? topic,
        string? genre,
        int difficultyLevel,
        int wordCount)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Create an English writing practice for a Chinese learner.");
        builder.AppendLine($"Given writing prompt, if any: {NormalizeFreeText(promptText, "none; create a suitable prompt")}");
        builder.AppendLine($"Topic: {NormalizeFreeText(topic, PreferredTopicFallback)}");
        builder.AppendLine($"Genre: {NormalizeFreeText(genre, "school exam writing, practical essay, email, opinion paragraph, story, or report")}");
        builder.AppendLine($"Difficulty: {StudyGenerationOptions.GetDifficultyLabel(difficultyLevel)}");
        builder.AppendLine($"Difficulty description: {StudyGenerationOptions.GetDifficultyDescription(difficultyLevel)}");
        builder.AppendLine($"Target word count: about {wordCount} English words.");
        builder.AppendLine("Rules:");
        builder.AppendLine("1. Return JSON only.");
        builder.AppendLine("2. JSON root fields must be: title, prompt, requirements, sampleEssay, sampleTranslation, sampleAnalysis.");
        builder.AppendLine("3. If a writing prompt was provided, preserve its core task and make it clearer if needed.");
        builder.AppendLine("4. If no writing prompt was provided, generate a complete writing prompt suitable for the topic, genre, and difficulty.");
        builder.AppendLine("5. requirements must be Simplified Chinese guidance that states task type, key points, length, and scoring focus.");
        builder.AppendLine("6. sampleEssay must be a natural English model essay at the requested difficulty and approximate word count.");
        builder.AppendLine("7. sampleTranslation must be a full Simplified Chinese translation of sampleEssay.");
        builder.AppendLine("8. sampleAnalysis must be in Simplified Chinese and explain structure, useful phrases, grammar, and why the model answer is strong.");
        builder.AppendLine("9. Avoid fabricated precise facts, fake quotes, or unverifiable statistics.");

        return builder.ToString();
    }

    private static string BuildWritingEvaluationPrompt(
        string title,
        string promptText,
        string requirements,
        string sampleEssay,
        string sampleTranslation,
        string userEssay,
        bool viewedSampleEssay,
        bool usedOtherReference,
        string? referenceNote,
        int difficultyLevel,
        int wordCount)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Evaluate a Chinese learner's English writing.");
        builder.AppendLine($"Title: {title}");
        builder.AppendLine($"Difficulty: {StudyGenerationOptions.GetDifficultyLabel(difficultyLevel)}");
        builder.AppendLine($"Difficulty description: {StudyGenerationOptions.GetDifficultyDescription(difficultyLevel)}");
        builder.AppendLine($"Target word count: about {wordCount} words.");
        builder.AppendLine("Writing prompt:");
        builder.AppendLine(promptText);
        builder.AppendLine("Requirements:");
        builder.AppendLine(requirements);
        builder.AppendLine("Reference sample essay:");
        builder.AppendLine(sampleEssay);
        if (!string.IsNullOrWhiteSpace(sampleTranslation))
        {
            builder.AppendLine("Reference sample essay Chinese translation:");
            builder.AppendLine(sampleTranslation);
        }
        builder.AppendLine("Learner reference-use declaration:");
        builder.AppendLine($"Viewed the sample essay before/during writing: {(viewedSampleEssay ? "yes" : "no")}");
        builder.AppendLine($"Used other references before/during writing: {(usedOtherReference ? "yes" : "no")}");
        if (!string.IsNullOrWhiteSpace(referenceNote))
        {
            builder.AppendLine("Learner reference note:");
            builder.AppendLine(referenceNote.Trim());
        }
        builder.AppendLine("Learner essay:");
        builder.AppendLine(userEssay);
        builder.AppendLine("Output requirements:");
        builder.AppendLine("1. Return JSON only.");
        builder.AppendLine("2. JSON root fields must be: score, overallFeedback, correctedEssay, errors.");
        builder.AppendLine("3. score must be an integer from 0 to 100, judging task completion, organization, grammar, vocabulary, coherence, and difficulty fit.");
        builder.AppendLine("4. If the learner viewed the sample essay or used other references, account for that when judging independence and originality. Do not punish automatically, but lower the score if the essay appears copied, paraphrased too closely, or above the learner's declared difficulty because of references.");
        builder.AppendLine("5. Mention the reference-use declaration in overallFeedback and explain how it affected the score.");
        builder.AppendLine("6. overallFeedback must be Simplified Chinese, concise but specific.");
        builder.AppendLine("7. correctedEssay must be a polished English version preserving the learner's meaning as much as possible.");
        builder.AppendLine("8. errors must be an array of concrete problems. Each item must contain: orderIndex, errorType, original, correction, explanation.");
        builder.AppendLine("9. errorType should be grammar, vocabulary, spelling, punctuation, structure, coherence, task_response, or originality.");
        builder.AppendLine("10. original must quote the problematic learner text fragment. correction must provide the improved English fragment.");
        builder.AppendLine("11. explanation must be in Simplified Chinese and explain why it is wrong or weak.");
        builder.AppendLine("12. If the essay is very short or off-topic, still mark task_response and organization problems.");

        return builder.ToString();
    }

    private async Task<(string? ResponseId, string OutputText)> RequestTextAsync(
        OpenAiOptions options,
        string systemPrompt,
        string prompt,
        CancellationToken cancellationToken,
        bool? useJsonResponseFormatOverride = null)
    {
        var useJsonResponseFormat = useJsonResponseFormatOverride ?? options.UseJsonResponseFormat;
        var normalizedFormat = NormalizeFormat(options.ApiFormat);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var timeoutSeconds = Math.Clamp(options.TimeoutSeconds, 5, 600);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        try
        {
            return normalizedFormat == "responses"
                ? await CallResponsesApiAsync(options, systemPrompt, prompt, useJsonResponseFormat, timeoutCts.Token)
                : await CallChatCompletionsAsync(options, systemPrompt, prompt, useJsonResponseFormat, timeoutCts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AppException(StatusCodes.Status504GatewayTimeout, $"AI provider request timed out after {timeoutSeconds} seconds.");
        }
    }

    private static OpenAiOptions ResolveArticleTokenBudget(OpenAiOptions options, string length, int termCount)
    {
        var minimum = StudyGenerationOptions.NormalizeArticleLength(length) switch
        {
            StudyGenerationOptions.Short => 1800,
            StudyGenerationOptions.Long => 6000,
            StudyGenerationOptions.ExtraLong => 18000,
            _ => 3500
        };
        if (termCount >= 80)
        {
            minimum = Math.Max(minimum, 16000);
        }
        else if (termCount >= 50)
        {
            minimum = Math.Max(minimum, 12000);
        }

        if (options.MaxTokens >= minimum)
        {
            return options;
        }

        var copy = options.Clone();
        copy.MaxTokens = minimum;
        return copy;
    }

    private async Task<(string? ResponseId, string OutputText)> CallResponsesApiAsync(
        OpenAiOptions options,
        string systemPrompt,
        string prompt,
        bool useJsonResponseFormat,
        CancellationToken cancellationToken)
    {
        var requestBody = new Dictionary<string, object?>
        {
            ["model"] = options.Model,
            ["instructions"] = systemPrompt,
            ["input"] = prompt,
            ["max_output_tokens"] = Math.Clamp(options.MaxTokens, 200, 25600),
            ["stream"] = false
        };
        if (useJsonResponseFormat)
        {
            requestBody["text"] = new
            {
                format = new
                {
                    type = "json_object"
                }
            };
        }

        using var document = await SendRequestAsync(options, requestBody, ResolveEndpoint(options, "responses"), cancellationToken);
        var root = document.RootElement;
        var responseId = root.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
        return (responseId, ExtractResponsesOutputText(root));
    }

    private async Task<(string? ResponseId, string OutputText)> CallChatCompletionsAsync(
        OpenAiOptions options,
        string systemPrompt,
        string prompt,
        bool useJsonResponseFormat,
        CancellationToken cancellationToken)
    {
        var requestBody = new Dictionary<string, object?>
        {
            ["model"] = options.Model,
            ["messages"] = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = prompt }
            },
            ["temperature"] = options.Temperature,
            ["max_tokens"] = Math.Clamp(options.MaxTokens, 200, 25600),
            ["stream"] = false
        };
        if (useJsonResponseFormat)
        {
            requestBody["response_format"] = new
            {
                type = "json_object"
            };
        }

        using var document = await SendRequestAsync(options, requestBody, ResolveEndpoint(options, "chatcompletions"), cancellationToken);
        var root = document.RootElement;
        var responseId = root.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
        return (responseId, ExtractChatCompletionsOutputText(root));
    }

    private async Task<JsonDocument> SendRequestAsync(OpenAiOptions options, object requestBody, string endpoint, CancellationToken cancellationToken)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        httpRequest.Content = new StringContent(JsonSerializer.Serialize(requestBody, JsonOptions), Encoding.UTF8, "application/json");

        using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new AppException(StatusCodes.Status502BadGateway, $"AI provider request failed: {(int)response.StatusCode} {responseText}");
        }

        try
        {
            return JsonDocument.Parse(responseText);
        }
        catch (JsonException)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "AI provider returned invalid JSON.");
        }
    }

    private static string ExtractResponsesOutputText(JsonElement root)
    {
        if (root.TryGetProperty("output_text", out var outputTextElement) && outputTextElement.ValueKind == JsonValueKind.String)
        {
            return outputTextElement.GetString() ?? string.Empty;
        }

        if (!root.TryGetProperty("output", out var outputElement) || outputElement.ValueKind != JsonValueKind.Array)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "AI response does not contain output.");
        }

        var builder = new StringBuilder();
        foreach (var outputItem in outputElement.EnumerateArray())
        {
            if (!outputItem.TryGetProperty("content", out var contentElement) || contentElement.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var contentItem in contentElement.EnumerateArray())
            {
                if (contentItem.TryGetProperty("text", out var textElement) && textElement.ValueKind == JsonValueKind.String)
                {
                    builder.AppendLine(textElement.GetString());
                }
            }
        }

        var text = builder.ToString().Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new AppException(StatusCodes.Status502BadGateway, "AI response text is empty.");
        }

        return text;
    }

    private static string ExtractChatCompletionsOutputText(JsonElement root)
    {
        if (!root.TryGetProperty("choices", out var choicesElement) || choicesElement.ValueKind != JsonValueKind.Array)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "AI response does not contain choices.");
        }

        foreach (var choice in choicesElement.EnumerateArray())
        {
            if (!choice.TryGetProperty("message", out var messageElement))
            {
                continue;
            }

            if (messageElement.TryGetProperty("content", out var contentElement))
            {
                if (contentElement.ValueKind == JsonValueKind.String)
                {
                    var value = contentElement.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        return value;
                    }
                }

                if (contentElement.ValueKind == JsonValueKind.Array)
                {
                    var builder = new StringBuilder();
                    foreach (var part in contentElement.EnumerateArray())
                    {
                        if (part.TryGetProperty("text", out var textElement) && textElement.ValueKind == JsonValueKind.String)
                        {
                            builder.Append(textElement.GetString());
                        }
                    }

                    var value = builder.ToString().Trim();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        return value;
                    }
                }
            }
        }

        throw new AppException(StatusCodes.Status502BadGateway, "AI response content is empty.");
    }

    private static GeneratedArticle ParseArticleJson(string outputText, string outputMode)
    {
        try
        {
            using var articleDocument = JsonDocument.Parse(PrepareJsonText(outputText));
            var root = articleDocument.RootElement;
            var title = TryGetStringProperty(root, "title");

            var article = TryParseContentBlock(root, "article")
                ?? TryParseFlatContentBlock(root, "article");
            var dialogue = TryParseContentBlock(root, "dialogue")
                ?? TryParseFlatContentBlock(root, "dialogue");
            var legacyContent = TryParseLegacyContentBlock(root);

            if (outputMode == StudyGenerationOptions.Dialogue && dialogue is null)
            {
                dialogue = legacyContent;
            }
            else if (article is null)
            {
                article = legacyContent;
            }

            return new GeneratedArticle(
                string.IsNullOrWhiteSpace(title) ? "AI English Study Material" : title.Trim(),
                outputMode,
                article,
                dialogue,
                null,
                outputText.Trim());
        }
        catch (JsonException)
        {
        }

        var fallback = string.IsNullOrWhiteSpace(outputText)
            ? null
            : new GeneratedContentBlock(outputText.Trim(), string.Empty, []);

        return outputMode == StudyGenerationOptions.Dialogue
            ? new GeneratedArticle("AI English Study Material", outputMode, null, fallback, null, outputText.Trim())
            : new GeneratedArticle("AI English Study Material", outputMode, fallback, null, null, outputText.Trim());
    }

    private static GeneratedAiPractice ParsePracticeJson(string outputText, string practiceType)
    {
        try
        {
            using var document = JsonDocument.Parse(PrepareJsonText(outputText));
            var root = document.RootElement;

            var title = TryGetStringProperty(root, "title", "name");
            var passage = TryGetStringProperty(root, "passage", "content", "text");
            var translation = TryGetStringProperty(root, "translation", "passageTranslation", "contentTranslation") ?? string.Empty;

            if (string.IsNullOrWhiteSpace(passage)
                && TryGetPropertyIgnoreCase(root, "article", out var articleElement)
                && articleElement.ValueKind == JsonValueKind.Object)
            {
                passage = TryGetStringProperty(articleElement, "content", "text");
                if (string.IsNullOrWhiteSpace(translation))
                {
                    translation = TryGetStringProperty(articleElement, "translation") ?? string.Empty;
                }
            }

            var questions = ParsePracticeQuestions(root, practiceType);
            if (string.IsNullOrWhiteSpace(passage))
            {
                throw new AppException(StatusCodes.Status502BadGateway, "AI practice response does not contain a passage.");
            }

            if (questions.Count == 0)
            {
                throw new AppException(StatusCodes.Status502BadGateway, "AI practice response does not contain valid questions.");
            }

            return new GeneratedAiPractice(
                string.IsNullOrWhiteSpace(title)
                    ? practiceType == StudyGenerationOptions.Cloze
                        ? "AI Cloze Practice"
                        : "AI Reading Practice"
                    : title.Trim(),
                practiceType,
                passage.Trim(),
                translation.Trim(),
                questions,
                null,
                outputText.Trim());
        }
        catch (JsonException)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "AI provider returned invalid practice JSON.");
        }
    }

    private static GeneratedListeningPractice ParseListeningPracticeJson(
        string outputText,
        string fallbackContentType,
        bool expectQuestions)
    {
        try
        {
            using var document = JsonDocument.Parse(PrepareJsonText(outputText));
            var root = document.RootElement;

            var title = TryGetStringProperty(root, "title", "name");
            var contentType = StudyGenerationOptions.NormalizeListeningContentType(
                TryGetStringProperty(root, "contentType", "type", "mode") ?? fallbackContentType);
            var content = TryGetStringProperty(root, "content", "passage", "article", "dialogue", "text");
            var translation = TryGetStringProperty(root, "translation", "contentTranslation") ?? string.Empty;
            var questions = ParsePracticeQuestions(root, "listening");

            if (string.IsNullOrWhiteSpace(content)
                && TryGetPropertyIgnoreCase(root, contentType, out var contentElement)
                && contentElement.ValueKind == JsonValueKind.Object)
            {
                content = TryGetStringProperty(contentElement, "content", "text");
                if (string.IsNullOrWhiteSpace(translation))
                {
                    translation = TryGetStringProperty(contentElement, "translation") ?? string.Empty;
                }
            }

            if (string.IsNullOrWhiteSpace(content))
            {
                throw new AppException(StatusCodes.Status502BadGateway, "AI listening response does not contain content.");
            }

            if (expectQuestions && questions.Count == 0)
            {
                throw new AppException(StatusCodes.Status502BadGateway, "AI listening response does not contain valid questions.");
            }

            return new GeneratedListeningPractice(
                string.IsNullOrWhiteSpace(title) ? "AI Listening Practice" : title.Trim(),
                contentType,
                content.Trim(),
                translation.Trim(),
                questions,
                null,
                outputText.Trim());
        }
        catch (JsonException)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "AI provider returned invalid listening JSON.");
        }
    }

    private static GeneratedWritingPractice ParseWritingPracticeJson(string outputText)
    {
        try
        {
            using var document = JsonDocument.Parse(PrepareJsonText(outputText));
            var root = document.RootElement;
            var title = TryGetStringProperty(root, "title", "name");
            var prompt = TryGetStringProperty(root, "prompt", "topic", "task");
            var requirements = TryGetStringProperty(root, "requirements", "instructions", "criteria") ?? string.Empty;
            var sampleEssay = TryGetStringProperty(root, "sampleEssay", "modelEssay", "essay", "sample");
            var sampleTranslation = TryGetStringProperty(root, "sampleTranslation", "translation", "sampleEssayTranslation", "modelEssayTranslation", "chineseTranslation") ?? string.Empty;
            var sampleAnalysis = TryGetStringProperty(root, "sampleAnalysis", "analysis", "explanation") ?? string.Empty;

            if (string.IsNullOrWhiteSpace(prompt))
            {
                throw new AppException(StatusCodes.Status502BadGateway, "AI writing response does not contain a prompt.");
            }

            if (string.IsNullOrWhiteSpace(sampleEssay))
            {
                throw new AppException(StatusCodes.Status502BadGateway, "AI writing response does not contain a sample essay.");
            }

            if (string.IsNullOrWhiteSpace(sampleTranslation))
            {
                throw new AppException(StatusCodes.Status502BadGateway, "AI writing response does not contain a sample translation.");
            }

            return new GeneratedWritingPractice(
                string.IsNullOrWhiteSpace(title) ? "AI Writing Practice" : title.Trim(),
                prompt.Trim(),
                requirements.Trim(),
                sampleEssay.Trim(),
                sampleTranslation.Trim(),
                sampleAnalysis.Trim(),
                null,
                outputText.Trim());
        }
        catch (JsonException)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "AI provider returned invalid writing JSON.");
        }
    }

    private static GeneratedWritingEvaluation ParseWritingEvaluationJson(string outputText)
    {
        try
        {
            using var document = JsonDocument.Parse(PrepareJsonText(outputText));
            var root = document.RootElement;
            var score = Math.Clamp(ReadIntValue(root, "score", "grade") ?? 0, 0, 100);
            var overallFeedback = TryGetStringProperty(root, "overallFeedback", "feedback", "summary") ?? string.Empty;
            var correctedEssay = TryGetStringProperty(root, "correctedEssay", "revisedEssay", "polishedEssay") ?? string.Empty;
            var errors = ParseWritingErrors(root);

            return new GeneratedWritingEvaluation(
                score,
                overallFeedback.Trim(),
                correctedEssay.Trim(),
                errors,
                null,
                outputText.Trim());
        }
        catch (JsonException)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "AI provider returned invalid writing evaluation JSON.");
        }
    }

    private static IReadOnlyList<WritingErrorItem> ParseWritingErrors(JsonElement root)
    {
        if (!TryGetPropertyIgnoreCase(root, "errors", out var errorsElement)
            && !TryGetPropertyIgnoreCase(root, "mistakes", out errorsElement)
            && !TryGetPropertyIgnoreCase(root, "issues", out errorsElement))
        {
            return [];
        }

        if (errorsElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var items = new List<WritingErrorItem>();
        var fallbackOrder = 1;
        foreach (var element in errorsElement.EnumerateArray())
        {
            var original = TryGetStringProperty(element, "original", "source", "text");
            var correction = TryGetStringProperty(element, "correction", "corrected", "suggestion");
            var explanation = TryGetStringProperty(element, "explanation", "reason", "analysis") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(original) && string.IsNullOrWhiteSpace(correction))
            {
                fallbackOrder++;
                continue;
            }

            items.Add(new WritingErrorItem(
                Math.Max(ReadIntValue(element, "orderIndex", "index", "number") ?? fallbackOrder, 1),
                (TryGetStringProperty(element, "errorType", "type", "category") ?? "grammar").Trim(),
                original?.Trim() ?? string.Empty,
                correction?.Trim() ?? string.Empty,
                explanation.Trim()));
            fallbackOrder++;
        }

        return items.OrderBy(static item => item.OrderIndex).ToArray();
    }

    private static GeneratedContentBlock? TryParseContentBlock(JsonElement root, string propertyName)
    {
        if (!TryGetPropertyIgnoreCase(root, propertyName, out var blockElement) || blockElement.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (blockElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var content = TryGetStringProperty(blockElement, "content", "text");
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var translation = TryGetStringProperty(blockElement, "translation");
        var analyses = TryGetPropertyIgnoreCase(blockElement, "sentenceAnalyses", out var analysesElement)
            ? ParseSentenceAnalyses(analysesElement)
            : [];

        return new GeneratedContentBlock(content.Trim(), translation?.Trim() ?? string.Empty, analyses);
    }

    private static GeneratedContentBlock? TryParseFlatContentBlock(JsonElement root, string prefix)
    {
        var contentKey = $"{prefix}Content";
        var translationKey = $"{prefix}Translation";
        var analysesKey = $"{prefix}SentenceAnalyses";

        var content = TryGetStringProperty(root, contentKey);
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var translation = TryGetStringProperty(root, translationKey);
        var analyses = TryGetPropertyIgnoreCase(root, analysesKey, out var analysesElement)
            ? ParseSentenceAnalyses(analysesElement)
            : [];

        return new GeneratedContentBlock(content.Trim(), translation?.Trim() ?? string.Empty, analyses);
    }

    private static GeneratedContentBlock? TryParseLegacyContentBlock(JsonElement root)
    {
        var content = TryGetStringProperty(root, "content");
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var translation = TryGetStringProperty(root, "translation");
        var analyses = TryGetPropertyIgnoreCase(root, "sentenceAnalyses", out var analysesElement)
            ? ParseSentenceAnalyses(analysesElement)
            : [];

        return new GeneratedContentBlock(content.Trim(), translation?.Trim() ?? string.Empty, analyses);
    }

    private static IReadOnlyList<SentenceAnalysisItem> ParseSentenceAnalyses(JsonElement analysesElement)
    {
        if (analysesElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var items = new List<SentenceAnalysisItem>();
        foreach (var element in analysesElement.EnumerateArray())
        {
            var sentence = TryGetStringProperty(element, "sentence");
            var translation = TryGetStringProperty(element, "translation");
            var pattern = TryGetStringProperty(element, "pattern");
            var analysis = TryGetStringProperty(element, "analysis");

            if (string.IsNullOrWhiteSpace(sentence))
            {
                continue;
            }

            items.Add(new SentenceAnalysisItem(
                sentence.Trim(),
                translation?.Trim() ?? string.Empty,
                pattern?.Trim() ?? string.Empty,
                analysis?.Trim() ?? string.Empty));
        }

        return items;
    }

    private static AiSelectedWords ParseWordSelection(string outputText, IReadOnlyList<DrawnWord> candidateWords, int count)
    {
        string? reason = null;
        var selectedIds = new List<long>();
        var candidateIds = candidateWords.Select(static word => word.Id).ToHashSet();

        try
        {
            using var document = JsonDocument.Parse(PrepareJsonText(outputText));
            var root = document.RootElement;
            reason = TryGetStringProperty(root, "reason");

            if (TryGetPropertyIgnoreCase(root, "selectedWordIds", out var idElement))
            {
                AppendIds(idElement, candidateIds, selectedIds);
            }
            else if (TryGetPropertyIgnoreCase(root, "wordIds", out var wordIdsElement))
            {
                AppendIds(wordIdsElement, candidateIds, selectedIds);
            }
            else if (TryGetPropertyIgnoreCase(root, "ids", out var idsElement))
            {
                AppendIds(idsElement, candidateIds, selectedIds);
            }
            else if (TryGetPropertyIgnoreCase(root, "selectedWords", out var selectedWordsElement))
            {
                AppendIds(selectedWordsElement, candidateIds, selectedIds);
            }
        }
        catch (JsonException)
        {
        }

        foreach (var word in candidateWords)
        {
            if (selectedIds.Count >= count)
            {
                break;
            }

            if (!selectedIds.Contains(word.Id))
            {
                selectedIds.Add(word.Id);
            }
        }

        return new AiSelectedWords(selectedIds.Take(count).ToArray(), reason, null, outputText.Trim());
    }

    private static IReadOnlyList<GeneratedPhraseExample> ParsePhraseExamples(string outputText, IReadOnlyList<DrawnWord> words)
    {
        var wordMap = words.ToDictionary(static word => word.English, StringComparer.OrdinalIgnoreCase);
        var examples = new Dictionary<string, GeneratedPhraseExample>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var document = JsonDocument.Parse(PrepareJsonText(outputText));
            if (TryGetPropertyIgnoreCase(document.RootElement, "examples", out var examplesElement)
                && examplesElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in examplesElement.EnumerateArray())
                {
                    var phrase = TryGetStringProperty(element, "phrase", "word", "english");
                    var sentence = TryGetStringProperty(element, "sentence", "exampleSentence", "example");
                    var translation = TryGetStringProperty(element, "translation", "sentenceTranslation", "chinese");
                    if (string.IsNullOrWhiteSpace(phrase)
                        || string.IsNullOrWhiteSpace(sentence)
                        || string.IsNullOrWhiteSpace(translation)
                        || !wordMap.ContainsKey(phrase))
                    {
                        continue;
                    }

                    examples[phrase] = new GeneratedPhraseExample(phrase.Trim(), sentence.Trim(), translation.Trim());
                }
            }
        }
        catch (JsonException)
        {
        }

        return words
            .Select(word => examples.TryGetValue(word.English, out var example)
                ? example
                : new GeneratedPhraseExample(
                    word.English,
                    $"I want to use {word.English} correctly in a sentence.",
                    $"我想在句子中正确使用 {word.English}。"))
            .ToArray();
    }

    private static IReadOnlyList<GeneratedAiPracticeQuestion> ParsePracticeQuestions(JsonElement root, string practiceType)
    {
        if (!TryGetPropertyIgnoreCase(root, "questions", out var questionsElement)
            && !TryGetPropertyIgnoreCase(root, "items", out questionsElement)
            && !TryGetPropertyIgnoreCase(root, "problems", out questionsElement))
        {
            return [];
        }

        if (questionsElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var results = new List<GeneratedAiPracticeQuestion>();
        var fallbackOrder = 1;
        foreach (var questionElement in questionsElement.EnumerateArray())
        {
            var prompt = TryGetStringProperty(questionElement, "prompt", "question", "stem");
            var options = ParseOptions(questionElement);
            if (string.IsNullOrWhiteSpace(prompt) || options.Count < 2)
            {
                fallbackOrder++;
                continue;
            }

            var correctIndex = ResolveCorrectIndex(questionElement, options);
            if (correctIndex < 0 || correctIndex >= options.Count)
            {
                fallbackOrder++;
                continue;
            }

            results.Add(new GeneratedAiPracticeQuestion(
                Math.Max(ReadIntValue(questionElement, "orderIndex", "index", "number") ?? fallbackOrder, 1),
                (TryGetStringProperty(questionElement, "questionType", "type", "category") ?? practiceType).Trim(),
                prompt.Trim(),
                options,
                correctIndex,
                (TryGetStringProperty(questionElement, "explanation", "analysis", "reason") ?? string.Empty).Trim()));
            fallbackOrder++;
        }

        return results
            .OrderBy(static item => item.OrderIndex)
            .ToArray();
    }

    private static IReadOnlyList<string> ParseOptions(JsonElement questionElement)
    {
        var options = new List<string>();

        if (TryGetPropertyIgnoreCase(questionElement, "options", out var optionsElement)
            && optionsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var optionElement in optionsElement.EnumerateArray())
            {
                var optionText = optionElement.ValueKind == JsonValueKind.String
                    ? optionElement.GetString()
                    : TryGetStringProperty(optionElement, "text", "label", "content", "value");
                if (!string.IsNullOrWhiteSpace(optionText))
                {
                    options.Add(optionText.Trim());
                }
            }
        }

        if (options.Count == 0)
        {
            foreach (var optionName in new[] { "optionA", "optionB", "optionC", "optionD" })
            {
                var optionText = TryGetStringProperty(questionElement, optionName);
                if (!string.IsNullOrWhiteSpace(optionText))
                {
                    options.Add(optionText.Trim());
                }
            }
        }

        return options
            .Where(static text => !string.IsNullOrWhiteSpace(text))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static int ResolveCorrectIndex(JsonElement questionElement, IReadOnlyList<string> options)
    {
        var numericIndex = ReadIntValue(questionElement, "correctIndex", "answerIndex");
        if (numericIndex.HasValue && numericIndex.Value >= 0 && numericIndex.Value < options.Count)
        {
            return numericIndex.Value;
        }

        var token = TryGetStringProperty(questionElement, "correctAnswer", "answer", "correctOption", "correct");
        if (string.IsNullOrWhiteSpace(token))
        {
            return -1;
        }

        if (int.TryParse(token, out var parsedIndex) && parsedIndex >= 0 && parsedIndex < options.Count)
        {
            return parsedIndex;
        }

        token = token.Trim();
        if (token.Length == 1 && char.IsLetter(token[0]))
        {
            var letterIndex = char.ToUpperInvariant(token[0]) - 'A';
            if (letterIndex >= 0 && letterIndex < options.Count)
            {
                return letterIndex;
            }
        }

        for (var index = 0; index < options.Count; index++)
        {
            if (string.Equals(options[index], token, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private static void AppendIds(JsonElement element, ISet<long> candidateIds, ICollection<long> target)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var item in element.EnumerateArray())
        {
            long? id = null;
            if (item.ValueKind == JsonValueKind.Number && item.TryGetInt64(out var numericId))
            {
                id = numericId;
            }
            else if (item.ValueKind == JsonValueKind.String && long.TryParse(item.GetString(), out var parsedId))
            {
                id = parsedId;
            }
            else if (item.ValueKind == JsonValueKind.Object
                && TryGetPropertyIgnoreCase(item, "id", out var idElement))
            {
                if (idElement.ValueKind == JsonValueKind.Number && idElement.TryGetInt64(out var objectId))
                {
                    id = objectId;
                }
                else if (idElement.ValueKind == JsonValueKind.String && long.TryParse(idElement.GetString(), out var objectStringId))
                {
                    id = objectStringId;
                }
            }

            if (id.HasValue && candidateIds.Contains(id.Value) && !target.Contains(id.Value))
            {
                target.Add(id.Value);
            }
        }
    }

    private static string ParseReviewSummary(string outputText)
    {
        var trimmed = outputText.Trim();
        try
        {
            using var document = JsonDocument.Parse(PrepareJsonText(trimmed));
            return TryGetStringProperty(document.RootElement, "reviewSummary", "review", "summary", "feedback")
                ?? trimmed;
        }
        catch (JsonException)
        {
            return trimmed;
        }
    }

    private static string ResolveEndpoint(OpenAiOptions options, string normalizedFormat)
    {
        var endpointPath = !string.IsNullOrWhiteSpace(options.EndpointPath)
            ? options.EndpointPath
            : normalizedFormat == "responses"
                ? "/v1/responses"
                : "/v1/chat/completions";

        if (Uri.TryCreate(endpointPath, UriKind.Absolute, out var absoluteUri))
        {
            return absoluteUri.ToString();
        }

        var baseUrl = string.IsNullOrWhiteSpace(options.BaseUrl) ? "https://api.deepseek.com" : options.BaseUrl;
        return new Uri(new Uri(AppendTrailingSlash(baseUrl)), endpointPath.TrimStart('/')).ToString();
    }

    private static string NormalizeFormat(string? apiFormat)
    {
        if (string.Equals(apiFormat, "responses", StringComparison.OrdinalIgnoreCase))
        {
            return "responses";
        }

        return "chatcompletions";
    }

    private static string BuildArticleSystemPrompt()
    {
        return "You are an English teacher. Generate study materials exactly as requested. Keep content coherent, realistic, and suitable for Chinese learners. Return JSON only.";
    }

    private static string BuildWordSelectionSystemPrompt()
    {
        return "You are an English learning assistant. Select candidate words for study generation, with preference for realistic and educational themes when requested. Return JSON only.";
    }

    private static string BuildPhraseExamplesSystemPrompt()
    {
        return "You are an English teacher. Generate clear example sentences and Simplified Chinese translations for vocabulary or phrases. Return JSON only.";
    }

    private static string BuildPracticeSystemPrompt()
    {
        return "You are an English teacher. Create high-quality reading or cloze practices for Chinese learners. Prefer realistic, fact-based topics. Return JSON only.";
    }

    private static string BuildListeningPracticeSystemPrompt()
    {
        return "You are an English listening teacher. Create natural listening materials and optional comprehension questions for Chinese learners. Return JSON only.";
    }

    private static string BuildWritingPracticeSystemPrompt()
    {
        return "You are an English writing teacher. Create writing prompts, model essays, and clear analysis for Chinese learners. Return JSON only.";
    }

    private static string BuildWritingEvaluationSystemPrompt()
    {
        return "You are an English writing examiner. Score learner essays, identify concrete errors, and provide practical correction feedback. Return JSON only.";
    }

    private static string BuildPracticeReviewSystemPrompt()
    {
        return "You are an English teacher. Review the learner's answers and write concise, practical feedback in Simplified Chinese.";
    }

    private static string NormalizeFreeText(string? value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    private static string AppendTrailingSlash(string value)
    {
        return value.EndsWith("/", StringComparison.Ordinal) ? value : $"{value}/";
    }

    private static string PrepareJsonText(string value)
    {
        var trimmed = value.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var normalized = trimmed.Replace("\r\n", "\n", StringComparison.Ordinal);
        var lines = normalized.Split('\n');
        if (lines.Length < 2)
        {
            return trimmed;
        }

        var endIndex = Array.FindLastIndex(lines, static line => line.StartsWith("```", StringComparison.Ordinal));
        if (endIndex <= 0)
        {
            return trimmed;
        }

        return string.Join("\n", lines[1..endIndex]).Trim();
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    private static string? TryGetStringProperty(JsonElement element, params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            if (!TryGetPropertyIgnoreCase(element, propertyName, out var propertyValue))
            {
                continue;
            }

            var text = propertyValue.ValueKind switch
            {
                JsonValueKind.String => propertyValue.GetString(),
                JsonValueKind.Number => propertyValue.ToString(),
                JsonValueKind.True => bool.TrueString,
                JsonValueKind.False => bool.FalseString,
                JsonValueKind.Object => TryGetStringProperty(propertyValue, "text", "content", "value"),
                _ => null
            };

            if (!string.IsNullOrWhiteSpace(text))
            {
                return text.Trim();
            }
        }

        return null;
    }

    private static int? ReadIntValue(JsonElement element, params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            if (!TryGetPropertyIgnoreCase(element, propertyName, out var propertyValue))
            {
                continue;
            }

            if (propertyValue.ValueKind == JsonValueKind.Number && propertyValue.TryGetInt32(out var number))
            {
                return number;
            }

            if (propertyValue.ValueKind == JsonValueKind.String && int.TryParse(propertyValue.GetString(), out number))
            {
                return number;
            }
        }

        return null;
    }

    private static string FormatOptions(IReadOnlyList<string> options)
    {
        return string.Join(" | ", options.Select((option, index) => $"{(char)('A' + index)}. {option}"));
    }

    private static string FormatOptionWithIndex(int? index, IReadOnlyList<string> options)
    {
        if (!index.HasValue || index.Value < 0 || index.Value >= options.Count)
        {
            return "未作答";
        }

        return $"{(char)('A' + index.Value)}. {options[index.Value]}";
    }
}
