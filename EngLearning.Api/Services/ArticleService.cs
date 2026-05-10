using System.Text.Json;
using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class ArticleService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const int MaxPreviewArticleItems = 4;
    private const int PreviewWordsPerArticle = 25;

    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly WordLibraryService _wordLibraryService;
    private readonly OpenAiArticleService _openAiArticleService;

    public ArticleService(
        MySqlConnectionFactory connectionFactory,
        WordLibraryService wordLibraryService,
        OpenAiArticleService openAiArticleService)
    {
        _connectionFactory = connectionFactory;
        _wordLibraryService = wordLibraryService;
        _openAiArticleService = openAiArticleService;
    }

    public async Task<GenerateArticleResponse> PreviewGenerateAsync(long userId, GenerateArticleRequest request, CancellationToken cancellationToken)
    {
        if (request.WordIds is null || request.WordIds.Count == 0)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Select at least one word.");
        }

        var distinctWordIds = request.WordIds.Distinct().ToArray();
        if (distinctWordIds.Length > MaxPreviewArticleItems * PreviewWordsPerArticle)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Select no more than 100 words.");
        }

        var words = await _wordLibraryService.GetWordsByIdsAsync(distinctWordIds, cancellationToken);
        var outputMode = StudyGenerationOptions.NormalizeOutputMode(request.OutputMode);
        var difficultyLevel = StudyGenerationOptions.NormalizeDifficultyLevel(request.DifficultyLevel);
        var length = StudyGenerationOptions.NormalizeArticleLength(request.Length);
        var levelName = StudyGenerationOptions.ResolveLevelName(request.Level, difficultyLevel);
        var topic = NormalizeNullable(request.Topic);
        var genre = NormalizeNullable(request.Genre);

        var wordChunks = SplitPreviewWords(words);
        var items = new List<GeneratedArticleItemResponse>(wordChunks.Count);
        var createdAt = DateTimeOffset.UtcNow;

        for (var index = 0; index < wordChunks.Count; index++)
        {
            var chunk = wordChunks[index];
            var itemTopic = wordChunks.Count == 1
                ? topic
                : BuildPartTopic(topic, index + 1, wordChunks.Count);
            var generatedArticle = await _openAiArticleService.GenerateArticleAsync(
                userId,
                chunk,
                itemTopic,
                levelName,
                request.Paragraphs,
                length,
                outputMode,
                genre,
                difficultyLevel,
                cancellationToken);
            generatedArticle = EnsureGeneratedArticleUsesAllTerms(generatedArticle, chunk, outputMode);

            items.Add(ToGeneratedArticleItemResponse(
                index + 1,
                0,
                generatedArticle,
                outputMode,
                itemTopic,
                genre,
                levelName,
                difficultyLevel,
                length,
                chunk,
                createdAt));
        }

        return ToGenerateArticleResponse(items);
    }

    public async Task<GenerateArticleResponse> SaveGeneratedAsync(long userId, SaveGeneratedArticleRequest request, CancellationToken cancellationToken)
    {
        if (request.Words.Count == 0)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Generated article must include at least one word.");
        }

        var wordIds = request.Words.Select(static word => word.Id).Distinct().ToArray();
        var words = await _wordLibraryService.GetWordsByIdsAsync(wordIds, cancellationToken);
        var difficultyLevel = StudyGenerationOptions.NormalizeDifficultyLevel(request.DifficultyLevel);
        var outputMode = StudyGenerationOptions.NormalizeOutputMode(request.OutputMode);
        var length = StudyGenerationOptions.NormalizeArticleLength(request.Length);
        var levelName = StudyGenerationOptions.ResolveLevelName(request.Level, difficultyLevel);
        var topic = NormalizeNullable(request.Topic);
        var genre = NormalizeNullable(request.Genre);
        var generatedArticle = new GeneratedArticle(
            string.IsNullOrWhiteSpace(request.Title) ? "AI English Study Material" : request.Title.Trim(),
            outputMode,
            ToGeneratedContentBlock(request.Article),
            ToGeneratedContentBlock(request.Dialogue),
            NormalizeNullable(request.OpenAiResponseId),
            string.Empty);

        var createdAt = DateTimeOffset.UtcNow;
        var articleId = await SaveArticleAsync(
            userId,
            words,
            generatedArticle,
            topic,
            levelName,
            outputMode,
            genre,
            difficultyLevel,
            length,
            createdAt,
            cancellationToken);

        var item = ToGeneratedArticleItemResponse(
            1,
            articleId,
            generatedArticle,
            outputMode,
            topic,
            genre,
            levelName,
            difficultyLevel,
            length,
            words,
            createdAt);

        return ToGenerateArticleResponse([item]);
    }

    public async Task<IReadOnlyList<ArticleSummaryResponse>> GetArticlesAsync(long userId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT id, title, topic, level_name, difficulty_level, article_length, output_mode, genre, created_at
            FROM articles
            WHERE user_id = @userId
            ORDER BY created_at DESC
            LIMIT 100
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);

        var articles = new List<ArticleSummaryResponse>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var difficultyLevel = NormalizeStoredDifficultyLevel(reader);
            articles.Add(new ArticleSummaryResponse(
                reader.GetInt64("id"),
                reader.GetString("title"),
                GetNullableString(reader, "topic"),
                StudyGenerationOptions.ResolveLevelName(GetNullableString(reader, "level_name"), difficultyLevel),
                difficultyLevel,
                StudyGenerationOptions.NormalizeArticleLength(GetNullableString(reader, "article_length")),
                StudyGenerationOptions.NormalizeOutputMode(GetNullableString(reader, "output_mode")),
                GetNullableString(reader, "genre"),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("created_at"), DateTimeKind.Utc))));
        }

        return articles;
    }

    public async Task<ArticleDetailResponse> GetArticleAsync(long userId, long articleId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT id, title, content, translation, sentence_analysis_json,
                   dialogue_content, dialogue_translation, dialogue_sentence_analysis_json,
                   topic, level_name, difficulty_level, output_mode, genre,
                   article_length,
                   openai_response_id, created_at
            FROM articles
            WHERE id = @articleId AND user_id = @userId
            LIMIT 1
            """,
            connection);
        command.Parameters.AddWithValue("@articleId", articleId);
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new AppException(StatusCodes.Status404NotFound, "Article not found.");
        }

        var title = reader.GetString("title");
        var articleContent = GetRequiredString(reader, "content");
        var articleTranslation = GetNullableString(reader, "translation") ?? string.Empty;
        var articleSentenceAnalyses = reader.IsDBNull(reader.GetOrdinal("sentence_analysis_json"))
            ? []
            : DeserializeSentenceAnalyses(reader.GetString("sentence_analysis_json"));
        var dialogueContent = GetNullableString(reader, "dialogue_content");
        var dialogueTranslation = GetNullableString(reader, "dialogue_translation") ?? string.Empty;
        var dialogueSentenceAnalyses = reader.IsDBNull(reader.GetOrdinal("dialogue_sentence_analysis_json"))
            ? []
            : DeserializeSentenceAnalyses(reader.GetString("dialogue_sentence_analysis_json"));
        var topic = GetNullableString(reader, "topic");
        var difficultyLevel = NormalizeStoredDifficultyLevel(reader);
        var levelName = StudyGenerationOptions.ResolveLevelName(GetNullableString(reader, "level_name"), difficultyLevel);
        var outputMode = StudyGenerationOptions.NormalizeOutputMode(GetNullableString(reader, "output_mode"));
        var length = StudyGenerationOptions.NormalizeArticleLength(GetNullableString(reader, "article_length"));
        var genre = GetNullableString(reader, "genre");
        var openAiResponseId = GetNullableString(reader, "openai_response_id");
        var createdAt = new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("created_at"), DateTimeKind.Utc));
        await reader.CloseAsync();

        var words = await GetArticleWordsAsync(connection, articleId, cancellationToken);
        return new ArticleDetailResponse(
            articleId,
            title,
            outputMode,
            topic,
            genre,
            levelName,
            difficultyLevel,
            length,
            CreateGeneratedContentResponse(articleContent, articleTranslation, articleSentenceAnalyses),
            CreateGeneratedContentResponse(dialogueContent, dialogueTranslation, dialogueSentenceAnalyses),
            openAiResponseId,
            words,
            createdAt);
    }

    public async Task DeleteAsync(long userId, long articleId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            DELETE FROM articles
            WHERE id = @articleId AND user_id = @userId
            """,
            connection);
        command.Parameters.AddWithValue("@articleId", articleId);
        command.Parameters.AddWithValue("@userId", userId);

        var affected = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affected == 0)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Article not found.");
        }
    }

    private async Task<long> SaveArticleAsync(
        long userId,
        IReadOnlyList<DrawnWord> words,
        GeneratedArticle article,
        string? topic,
        string levelName,
        string outputMode,
        string? genre,
        int difficultyLevel,
        string length,
        DateTimeOffset createdAt,
        CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var libraryId = words.Select(static word => word.LibraryId).Distinct().Count() == 1
                ? words[0].LibraryId
                : (long?)null;

            await using var articleCommand = new MySqlCommand(
                """
                INSERT INTO articles (
                    user_id, library_id, title, content, translation, sentence_analysis_json,
                    topic, level_name, difficulty_level, output_mode, article_length, genre,
                    dialogue_content, dialogue_translation, dialogue_sentence_analysis_json,
                    openai_response_id, raw_openai_text, created_at)
                VALUES (
                    @userId, @libraryId, @title, @content, @translation, @sentenceAnalysisJson,
                    @topic, @level, @difficultyLevel, @outputMode, @articleLength, @genre,
                    @dialogueContent, @dialogueTranslation, @dialogueSentenceAnalysisJson,
                    @openAiResponseId, @rawOpenAiText, @createdAt)
                """,
                connection,
                transaction);
            articleCommand.Parameters.AddWithValue("@userId", userId);
            articleCommand.Parameters.AddWithValue("@libraryId", libraryId ?? (object)DBNull.Value);
            articleCommand.Parameters.AddWithValue("@title", article.Title);
            articleCommand.Parameters.AddWithValue("@content", article.Article?.Content ?? string.Empty);
            articleCommand.Parameters.AddWithValue("@translation", ToDbValue(article.Article?.Translation));
            articleCommand.Parameters.AddWithValue("@sentenceAnalysisJson", ToSentenceAnalysisDbValue(article.Article?.SentenceAnalyses));
            articleCommand.Parameters.AddWithValue("@topic", ToDbValue(topic));
            articleCommand.Parameters.AddWithValue("@level", levelName);
            articleCommand.Parameters.AddWithValue("@difficultyLevel", difficultyLevel);
            articleCommand.Parameters.AddWithValue("@outputMode", outputMode);
            articleCommand.Parameters.AddWithValue("@articleLength", length);
            articleCommand.Parameters.AddWithValue("@genre", ToDbValue(genre));
            articleCommand.Parameters.AddWithValue("@dialogueContent", ToDbValue(article.Dialogue?.Content));
            articleCommand.Parameters.AddWithValue("@dialogueTranslation", ToDbValue(article.Dialogue?.Translation));
            articleCommand.Parameters.AddWithValue("@dialogueSentenceAnalysisJson", ToSentenceAnalysisDbValue(article.Dialogue?.SentenceAnalyses));
            articleCommand.Parameters.AddWithValue("@openAiResponseId", article.OpenAiResponseId ?? (object)DBNull.Value);
            articleCommand.Parameters.AddWithValue("@rawOpenAiText", article.RawText);
            articleCommand.Parameters.AddWithValue("@createdAt", createdAt.UtcDateTime);
            await articleCommand.ExecuteNonQueryAsync(cancellationToken);
            var articleId = articleCommand.LastInsertedId;

            await using var wordCommand = new MySqlCommand(
                "INSERT INTO article_words (article_id, word_id) VALUES (@articleId, @wordId)",
                connection,
                transaction);
            var articleIdParameter = wordCommand.Parameters.Add("@articleId", MySqlDbType.Int64);
            var wordIdParameter = wordCommand.Parameters.Add("@wordId", MySqlDbType.Int64);
            articleIdParameter.Value = articleId;

            foreach (var word in words)
            {
                wordIdParameter.Value = word.Id;
                await wordCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return articleId;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static async Task<IReadOnlyList<DrawnWordResponse>> GetArticleWordsAsync(MySqlConnection connection, long articleId, CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT w.id, w.library_id, w.english, w.chinese, w.order_index
            FROM article_words aw
            INNER JOIN words w ON w.id = aw.word_id
            WHERE aw.article_id = @articleId
            ORDER BY w.order_index
            """,
            connection);
        command.Parameters.AddWithValue("@articleId", articleId);

        var words = new List<DrawnWordResponse>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            words.Add(new DrawnWordResponse(
                reader.GetInt64("id"),
                reader.GetInt64("library_id"),
                reader.GetString("english"),
                reader.GetString("chinese"),
                reader.GetInt32("order_index")));
        }

        return words;
    }

    private static IReadOnlyList<SentenceAnalysisItem> DeserializeSentenceAnalyses(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<SentenceAnalysisItem>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static GeneratedContentResponse? ToGeneratedContentResponse(GeneratedContentBlock? block)
    {
        if (block is null || string.IsNullOrWhiteSpace(block.Content))
        {
            return null;
        }

        return new GeneratedContentResponse(
            block.Content,
            block.Translation,
            ToSentenceAnalysisResponses(block.SentenceAnalyses));
    }

    private static GeneratedContentBlock? ToGeneratedContentBlock(GeneratedContentResponse? response)
    {
        if (response is null || string.IsNullOrWhiteSpace(response.Content))
        {
            return null;
        }

        return new GeneratedContentBlock(
            response.Content.Trim(),
            response.Translation.Trim(),
            response.SentenceAnalyses.Select(static item => new SentenceAnalysisItem(
                item.Sentence,
                item.Translation,
                item.Pattern,
                item.Analysis)).ToArray());
    }

    private static GeneratedContentResponse? CreateGeneratedContentResponse(
        string? content,
        string translation,
        IReadOnlyList<SentenceAnalysisItem> sentenceAnalyses)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        return new GeneratedContentResponse(
            content,
            translation,
            ToSentenceAnalysisResponses(sentenceAnalyses));
    }

    private static IReadOnlyList<SentenceAnalysisResponse> ToSentenceAnalysisResponses(IReadOnlyList<SentenceAnalysisItem> items)
    {
        return items.Select(static item => new SentenceAnalysisResponse(
            item.Sentence,
            item.Translation,
            item.Pattern,
            item.Analysis)).ToArray();
    }

    private static IReadOnlyList<IReadOnlyList<DrawnWord>> SplitPreviewWords(IReadOnlyList<DrawnWord> words)
    {
        if (words.Count <= PreviewWordsPerArticle)
        {
            return [words];
        }

        var chunkCount = Math.Min(MaxPreviewArticleItems, (int)Math.Ceiling(words.Count / (double)PreviewWordsPerArticle));
        var chunkSize = (int)Math.Ceiling(words.Count / (double)chunkCount);
        return words
            .Select((word, index) => (word, index))
            .GroupBy(item => item.index / chunkSize)
            .Select(group => (IReadOnlyList<DrawnWord>)group.Select(static item => item.word).ToArray())
            .ToArray();
    }

    private static string? BuildPartTopic(string? topic, int index, int total)
    {
        if (total <= 1)
        {
            return topic;
        }

        var baseTopic = string.IsNullOrWhiteSpace(topic) ? "a connected English study story" : topic.Trim();
        return $"{baseTopic} (part {index} of {total})";
    }

    private static GeneratedArticleItemResponse ToGeneratedArticleItemResponse(
        int index,
        long articleId,
        GeneratedArticle generatedArticle,
        string outputMode,
        string? topic,
        string? genre,
        string levelName,
        int difficultyLevel,
        string length,
        IReadOnlyList<DrawnWord> words,
        DateTimeOffset createdAt)
    {
        return new GeneratedArticleItemResponse(
            index,
            articleId,
            generatedArticle.Title,
            outputMode,
            topic,
            genre,
            levelName,
            difficultyLevel,
            length,
            ToGeneratedContentResponse(generatedArticle.Article),
            ToGeneratedContentResponse(generatedArticle.Dialogue),
            words.Select(WordLibraryService.ToResponse).ToArray(),
            generatedArticle.OpenAiResponseId,
            createdAt);
    }

    private static GenerateArticleResponse ToGenerateArticleResponse(IReadOnlyList<GeneratedArticleItemResponse> items)
    {
        var first = items.First();
        return new GenerateArticleResponse(
            first.ArticleId,
            first.Title,
            first.OutputMode,
            first.Topic,
            first.Genre,
            first.Level,
            first.DifficultyLevel,
            first.Length,
            first.Article,
            first.Dialogue,
            first.Words,
            first.OpenAiResponseId,
            first.CreatedAt,
            items);
    }

    private static GeneratedArticle EnsureGeneratedArticleUsesAllTerms(GeneratedArticle article, IReadOnlyList<DrawnWord> words, string outputMode)
    {
        var repairedArticle = article.Article;
        var repairedDialogue = article.Dialogue;

        if (outputMode != StudyGenerationOptions.Dialogue && repairedArticle is not null)
        {
            repairedArticle = EnsureContentBlockUsesAllTerms(repairedArticle, words);
        }

        if (outputMode != StudyGenerationOptions.Article && repairedDialogue is not null)
        {
            repairedDialogue = EnsureContentBlockUsesAllTerms(repairedDialogue, words);
        }

        return article with
        {
            Article = repairedArticle,
            Dialogue = repairedDialogue
        };
    }

    private static GeneratedContentBlock EnsureContentBlockUsesAllTerms(GeneratedContentBlock block, IReadOnlyList<DrawnWord> words)
    {
        var missingTerms = FindMissingTerms(block.Content, words);
        if (missingTerms.Length == 0)
        {
            return block;
        }

        var vocabularyLine = $"Vocabulary check: {string.Join(", ", missingTerms)}.";
        var translationLine = $"Vocabulary check: {string.Join(", ", missingTerms)}.";

        return block with
        {
            Content = $"{block.Content.TrimEnd()}{Environment.NewLine}{Environment.NewLine}{vocabularyLine}",
            Translation = string.IsNullOrWhiteSpace(block.Translation)
                ? translationLine
                : $"{block.Translation.TrimEnd()}{Environment.NewLine}{Environment.NewLine}{translationLine}"
        };
    }

    private static string[] FindMissingTerms(string? content, IReadOnlyList<DrawnWord> words)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return [];
        }

        return words
            .Select(static word => word.English.Trim())
            .Where(static term => !string.IsNullOrWhiteSpace(term))
            .Where(term => content.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static object ToDbValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? DBNull.Value : value;
    }

    private static object ToSentenceAnalysisDbValue(IReadOnlyList<SentenceAnalysisItem>? items)
    {
        return items is not { Count: > 0 }
            ? DBNull.Value
            : JsonSerializer.Serialize(items, JsonOptions);
    }

    private static string GetRequiredString(MySqlDataReader reader, string columnName)
    {
        return reader.IsDBNull(reader.GetOrdinal(columnName))
            ? string.Empty
            : reader.GetString(columnName);
    }

    private static string? GetNullableString(MySqlDataReader reader, string columnName)
    {
        return reader.IsDBNull(reader.GetOrdinal(columnName))
            ? null
            : reader.GetString(columnName);
    }

    private static int NormalizeStoredDifficultyLevel(MySqlDataReader reader)
    {
        return reader.IsDBNull(reader.GetOrdinal("difficulty_level"))
            ? StudyGenerationOptions.NormalizeDifficultyLevel(null)
            : StudyGenerationOptions.NormalizeDifficultyLevel(reader.GetInt32("difficulty_level"));
    }

    private static string? NormalizeNullable(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
