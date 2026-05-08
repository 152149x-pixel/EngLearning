using System.Text.Json;
using EngLearning.Api.Contracts;
using EngLearning.Api.Data;
using EngLearning.Api.Models;
using Microsoft.Extensions.Options;
using MySqlConnector;

namespace EngLearning.Api.Services;

public sealed class WordLibraryService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] PhraseTextFileKeywords = ["词组", "短语", "搭配", "phrase", "phrases", "collocation"];

    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly ILogger<WordLibraryService> _logger;
    private readonly IWebHostEnvironment _environment;
    private readonly OpenAiArticleService _openAiArticleService;
    private readonly WordSpeechGenerationQueue _wordSpeechGenerationQueue;
    private readonly WordBankImportOptions _importOptions;

    public WordLibraryService(
        MySqlConnectionFactory connectionFactory,
        ILogger<WordLibraryService> logger,
        IWebHostEnvironment environment,
        OpenAiArticleService openAiArticleService,
        WordSpeechGenerationQueue wordSpeechGenerationQueue,
        IOptions<WordBankImportOptions> importOptions)
    {
        _connectionFactory = connectionFactory;
        _logger = logger;
        _environment = environment;
        _openAiArticleService = openAiArticleService;
        _wordSpeechGenerationQueue = wordSpeechGenerationQueue;
        _importOptions = importOptions.Value;
    }

    public async Task<DrawnWordsResponse> SearchWordsAsync(string query, int limit, CancellationToken cancellationToken)
    {
        query = query.Trim();
        limit = Math.Clamp(limit, 1, 100);

        if (string.IsNullOrWhiteSpace(query))
        {
            return new DrawnWordsResponse([]);
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT id, library_id, english, chinese, order_index
            FROM words
            WHERE english LIKE @query OR chinese LIKE @query
            LIMIT @limit
            """,
            connection);
        command.Parameters.AddWithValue("@query", $"%{query}%");
        command.Parameters.AddWithValue("@limit", limit);

        var words = new List<DrawnWordResponse>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            words.Add(new DrawnWordResponse(
                reader.GetInt64("id"),
                reader.GetInt64("library_id"),
                reader.GetString("english"),
                reader.GetString("chinese"),
                reader.GetInt32("order_index"),
                null,
                null,
                null));
        }

        return new DrawnWordsResponse(words);
    }

    public async Task<IReadOnlyList<WordLibraryResponse>> GetLibrariesAsync(long userId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var command = new MySqlCommand(
            """
            SELECT l.id, l.name, l.source_file, l.total_words, l.created_at,
                   COUNT(dw.id) AS learned_words
            FROM word_libraries l
            LEFT JOIN drawn_words dw ON dw.library_id = l.id AND dw.user_id = @userId
            GROUP BY l.id, l.name, l.source_file, l.total_words, l.created_at
            ORDER BY l.id
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);

        var libraries = new List<WordLibraryResponse>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var totalWords = reader.GetInt32("total_words");
            var learnedWords = Convert.ToInt32(reader.GetInt64("learned_words"));
            libraries.Add(new WordLibraryResponse(
                reader.GetInt64("id"),
                reader.GetString("name"),
                reader.GetString("source_file"),
                totalWords,
                learnedWords,
                Math.Max(0, totalWords - learnedWords),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("created_at"), DateTimeKind.Utc))));
        }

        return libraries;
    }

    public async Task<ImportWordLibrariesResponse> ImportFolderAsync(string? directoryPath, bool replaceExisting, CancellationToken cancellationToken)
    {
        var folder = ResolveImportFolder(directoryPath);
        if (!Directory.Exists(folder))
        {
            throw new AppException(StatusCodes.Status400BadRequest, $"Word library directory does not exist: {folder}");
        }

        var searchOption = _importOptions.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        var skippedFiles = new List<string>();
        var files = Directory.GetFiles(folder, "*.*", searchOption)
            .Where(path =>
            {
                if (ShouldImportWordBankFile(path))
                {
                    return true;
                }

                skippedFiles.Add(Path.GetFileName(path));
                return false;
            })
            .OrderBy(static path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var importedLibraries = 0;
        var importedWords = 0;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await CleanupAlternativeTextDuplicatesAsync(connection, cancellationToken);

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var importedCount = await ImportFileAsync(connection, folder, file, replaceExisting, cancellationToken);
                if (importedCount > 0)
                {
                    importedLibraries++;
                    importedWords += importedCount;
                }
                else
                {
                    skippedFiles.Add(Path.GetFileName(file));
                }
            }
            catch (Exception exception) when (exception is not AppException)
            {
                _logger.LogWarning(exception, "Failed to import word library {File}", file);
                skippedFiles.Add(Path.GetFileName(file));
            }
        }

        return new ImportWordLibrariesResponse(importedLibraries, importedWords, skippedFiles);
    }

    public async Task<DrawWordsResponse> DrawWordsAsync(long userId, long libraryId, int count, CancellationToken cancellationToken)
    {
        if (count is < 1 or > 200)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Count must be between 1 and 200.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var library = await GetLibraryAsync(connection, libraryId, transaction, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "Word library not found.");

        var selectedWords = await GetAvailableWordsAsync(connection, userId, libraryId, count, transaction, cancellationToken);
        if (selectedWords.Count == 0)
        {
            throw new AppException(StatusCodes.Status409Conflict, "No new words are available in this library.");
        }

        await InsertDrawnWordsAsync(connection, transaction, userId, libraryId, selectedWords, null, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        EnqueueWordSpeechGeneration(userId, selectedWords);

        var remainingWords = await CountRemainingWordsAsync(connection, userId, libraryId, cancellationToken);
        return new DrawWordsResponse(
            library.Id,
            library.Name,
            selectedWords.Select(ToResponse).ToArray(),
            remainingWords);
    }

    public async Task<AiSelectWordsResponse> PreviewAiSelectWordsAsync(long userId, long libraryId, AiSelectWordsRequest request, CancellationToken cancellationToken)
    {
        if (request.Count is < 1 or > 100)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "AI word selection count must be between 1 and 100.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var library = await GetLibraryAsync(connection, libraryId, transaction: null, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "Word library not found.");

        var candidatePoolSize = StudyGenerationOptions.NormalizeCandidatePoolSize(request.CandidatePoolSize, request.Count);
        var candidateWords = await GetAvailableWordsAsync(connection, userId, libraryId, candidatePoolSize, transaction: null, cancellationToken);
        if (candidateWords.Count == 0)
        {
            throw new AppException(StatusCodes.Status409Conflict, "No new words are available in this library.");
        }

        var alreadyGeneratedWords = await GetRecentDrawnWordsAsync(connection, userId, libraryId, 120, cancellationToken);
        var difficultyLevel = StudyGenerationOptions.NormalizeDifficultyLevel(request.DifficultyLevel);
        var effectiveCount = Math.Min(request.Count, candidateWords.Count);
        var selection = await _openAiArticleService.SelectWordsAsync(
            userId,
            library.Name,
            candidateWords,
            alreadyGeneratedWords,
            request.Topic,
            request.Genre,
            request.OutputMode,
            difficultyLevel,
            effectiveCount,
            cancellationToken);

        var selectedWords = BuildSelectedWords(candidateWords, selection.WordIds, effectiveCount);
        if (selectedWords.Count == 0)
        {
            throw new AppException(StatusCodes.Status502BadGateway, "AI did not select any valid words.");
        }

        IReadOnlyList<GeneratedPhraseExample> generatedExamples;
        string? examplesOpenAiResponseId;
        try
        {
            var examples = await _openAiArticleService.GeneratePhraseExamplesAsync(userId, selectedWords, cancellationToken);
            generatedExamples = examples.Examples;
            examplesOpenAiResponseId = examples.OpenAiResponseId;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Phrase example generation failed after AI word selection; returning fallback examples.");
            generatedExamples = selectedWords.Select(CreateFallbackPhraseExample).ToArray();
            examplesOpenAiResponseId = null;
        }

        var wordsWithExamples = ApplyGeneratedExamples(selectedWords, generatedExamples);

        var remainingWords = await CountRemainingWordsAsync(connection, userId, libraryId, cancellationToken);
        return new AiSelectWordsResponse(
            library.Id,
            library.Name,
            StudyGenerationOptions.NormalizeOutputMode(request.OutputMode),
            NormalizeNullable(request.Topic),
            NormalizeNullable(request.Genre),
            StudyGenerationOptions.GetDifficultyLabel(difficultyLevel),
            difficultyLevel,
            wordsWithExamples.Select(ToResponse).ToArray(),
            remainingWords,
            selection.Reason,
            examplesOpenAiResponseId ?? selection.OpenAiResponseId);
    }

    public async Task<AiSelectWordsResponse> SaveAiSelectedWordsAsync(long userId, long libraryId, SaveAiSelectedWordsRequest request, CancellationToken cancellationToken)
    {
        if (request.Words.Count is < 1 or > 100)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Selected word count must be between 1 and 100.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var library = await GetLibraryAsync(connection, libraryId, transaction: null, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "Word library not found.");

        var wordIds = request.Words.Select(static word => word.Id).Distinct().ToArray();
        var words = await GetWordsByIdsAsync(connection, libraryId, wordIds, cancellationToken);
        var responseMap = request.Words.ToDictionary(static word => word.Id);
        var wordsToSave = words.Select(word =>
        {
            responseMap.TryGetValue(word.Id, out var responseWord);
            return word with
            {
                ExampleSentence = NormalizeNullable(responseWord?.ExampleSentence),
                ExampleTranslation = NormalizeNullable(responseWord?.ExampleTranslation)
            };
        }).ToArray();

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await InsertDrawnWordsAsync(connection, transaction, userId, libraryId, wordsToSave, NormalizeNullable(request.OpenAiResponseId), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        EnqueueWordSpeechGeneration(userId, wordsToSave);

        var difficultyLevel = StudyGenerationOptions.NormalizeDifficultyLevel(request.DifficultyLevel);
        var remainingWords = await CountRemainingWordsAsync(connection, userId, libraryId, cancellationToken);
        return new AiSelectWordsResponse(
            library.Id,
            library.Name,
            StudyGenerationOptions.NormalizeOutputMode(request.OutputMode),
            NormalizeNullable(request.Topic),
            NormalizeNullable(request.Genre),
            StudyGenerationOptions.GetDifficultyLabel(difficultyLevel),
            difficultyLevel,
            wordsToSave.Select(ToResponse).ToArray(),
            remainingWords,
            NormalizeNullable(request.SelectionReason),
            NormalizeNullable(request.OpenAiResponseId));
    }

    public async Task<IReadOnlyList<DrawnWord>> GetWordsByIdsAsync(IReadOnlyList<long> wordIds, CancellationToken cancellationToken)
    {
        if (wordIds.Count == 0) return [];
        
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var parameterNames = wordIds.Distinct().Select((_, index) => $"@wordId{index}").ToArray();
        var distinctWordIds = wordIds.Distinct().ToArray();

        await using var command = new MySqlCommand(
            $$"""
            SELECT id, library_id, english, chinese, order_index
            FROM words
            WHERE id IN ({{string.Join(", ", parameterNames)}})
            ORDER BY FIELD(id, {{string.Join(", ", parameterNames)}})
            """,
            connection);
        
        for (var index = 0; index < distinctWordIds.Length; index++)
        {
            command.Parameters.AddWithValue(parameterNames[index], distinctWordIds[index]);
        }

        var words = new List<DrawnWord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            words.Add(new DrawnWord(
                reader.GetInt64("id"),
                reader.GetInt64("library_id"),
                reader.GetString("english"),
                reader.GetString("chinese"),
                reader.GetInt32("order_index")));
        }

        return words;
    }

    public async Task<IReadOnlyList<DrawnWord>> GetUserWordsByIdsAsync(long userId, IReadOnlyList<long> wordIds, CancellationToken cancellationToken)
    {
        if (wordIds.Count == 0)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Word id list is required.");
        }

        if (wordIds.Count > 100)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "A single article can use at most 100 words or phrases.");
        }

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var distinctWordIds = wordIds.Distinct().ToArray();
        var parameterNames = distinctWordIds.Select((_, index) => $"@wordId{index}").ToArray();

        await using var command = new MySqlCommand(
            $$"""
            SELECT w.id, w.library_id, w.english, w.chinese, w.order_index,
                   dw.drawn_at, dw.example_sentence, dw.example_translation
            FROM words w
            INNER JOIN drawn_words dw ON dw.word_id = w.id AND dw.user_id = @userId
            WHERE w.id IN ({{string.Join(", ", parameterNames)}})
            ORDER BY FIELD(w.id, {{string.Join(", ", parameterNames)}})
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        for (var index = 0; index < distinctWordIds.Length; index++)
        {
            command.Parameters.AddWithValue(parameterNames[index], distinctWordIds[index]);
        }

        var words = new List<DrawnWord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            words.Add(new DrawnWord(
                reader.GetInt64("id"),
                reader.GetInt64("library_id"),
                reader.GetString("english"),
                reader.GetString("chinese"),
                reader.GetInt32("order_index"),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("drawn_at"), DateTimeKind.Utc)),
                GetNullableString(reader, "example_sentence"),
                GetNullableString(reader, "example_translation")));
        }

        if (words.Count != distinctWordIds.Length)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "Only previously drawn words can be used to generate an article.");
        }

        return words;
    }

    public async Task<DrawnWordsResponse> GetDrawnWordsAsync(long userId, long? libraryId, int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 500);

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var sql = """
                  SELECT w.id, w.library_id, w.english, w.chinese, w.order_index,
                         dw.drawn_at, dw.example_sentence, dw.example_translation
                  FROM drawn_words dw
                  INNER JOIN words w ON w.id = dw.word_id
                  WHERE dw.user_id = @userId
                  """;
        if (libraryId.HasValue)
        {
            sql += " AND w.library_id = @libraryId";
        }

        sql += " ORDER BY dw.drawn_at DESC LIMIT @limit";

        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@limit", limit);
        if (libraryId.HasValue)
        {
            command.Parameters.AddWithValue("@libraryId", libraryId.Value);
        }

        var words = new List<DrawnWordResponse>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            words.Add(new DrawnWordResponse(
                reader.GetInt64("id"),
                reader.GetInt64("library_id"),
                reader.GetString("english"),
                reader.GetString("chinese"),
                reader.GetInt32("order_index"),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("drawn_at"), DateTimeKind.Utc)),
                GetNullableString(reader, "example_sentence"),
                GetNullableString(reader, "example_translation")));
        }

        return new DrawnWordsResponse(words);
    }

    public static DrawnWordResponse ToResponse(DrawnWord word)
    {
        return new DrawnWordResponse(word.Id, word.LibraryId, word.English, word.Chinese, word.Position, word.DrawnAt, word.ExampleSentence, word.ExampleTranslation);
    }

    private static DrawnWord[] ApplyGeneratedExamples(
        IReadOnlyList<DrawnWord> words,
        IReadOnlyList<GeneratedPhraseExample> examples)
    {
        var exampleMap = examples.ToDictionary(static item => item.Phrase, StringComparer.OrdinalIgnoreCase);
        return words.Select(word =>
        {
            var example = exampleMap.GetValueOrDefault(word.English) ?? CreateFallbackPhraseExample(word);
            return word with
            {
                ExampleSentence = NormalizeNullable(example.Sentence),
                ExampleTranslation = NormalizeNullable(example.Translation)
            };
        }).ToArray();
    }

    private static GeneratedPhraseExample CreateFallbackPhraseExample(DrawnWord word)
    {
        var phrase = word.English.Trim();
        return new GeneratedPhraseExample(
            phrase,
            $"I want to use {phrase} correctly in a sentence.",
            $"我想在句子中正确使用 {phrase}。");
    }

    private async Task<int> ImportFileAsync(
        MySqlConnection connection,
        string rootFolder,
        string file,
        bool replaceExisting,
        CancellationToken cancellationToken)
    {
        var sourceFile = NormalizePath(Path.GetRelativePath(rootFolder, file));
        var libraryName = GetLibraryName(rootFolder, file);

        await using var existingCommand = new MySqlCommand(
            "SELECT id FROM word_libraries WHERE source_file = @sourceFile LIMIT 1",
            connection);
        existingCommand.Parameters.AddWithValue("@sourceFile", sourceFile);
        var existingLibraryId = await existingCommand.ExecuteScalarAsync(cancellationToken);
        if (existingLibraryId is not null && existingLibraryId is not DBNull && !replaceExisting)
        {
            return 0;
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            if (existingLibraryId is not null && existingLibraryId is not DBNull)
            {
                await using var deleteCommand = new MySqlCommand("DELETE FROM word_libraries WHERE id = @id", connection, transaction);
                deleteCommand.Parameters.AddWithValue("@id", Convert.ToInt64(existingLibraryId));
                await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            var words = await ReadWordsAsync(file, cancellationToken);
            if (words.Count == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                return 0;
            }

            await using var libraryCommand = new MySqlCommand(
                """
                INSERT INTO word_libraries (name, source_file, total_words, created_at)
                VALUES (@name, @sourceFile, @totalWords, @createdAt)
                """,
                connection,
                transaction);
            libraryCommand.Parameters.AddWithValue("@name", libraryName);
            libraryCommand.Parameters.AddWithValue("@sourceFile", sourceFile);
            libraryCommand.Parameters.AddWithValue("@totalWords", words.Count);
            libraryCommand.Parameters.AddWithValue("@createdAt", DateTimeOffset.UtcNow.UtcDateTime);
            await libraryCommand.ExecuteNonQueryAsync(cancellationToken);
            var libraryId = libraryCommand.LastInsertedId;

            await InsertWordsAsync(connection, transaction, libraryId, words, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return words.Count;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static async Task<IReadOnlyList<WordBankJson>> ReadWordsAsync(string file, CancellationToken cancellationToken)
    {
        if (string.Equals(Path.GetExtension(file), ".txt", StringComparison.OrdinalIgnoreCase))
        {
            return await ReadPhraseTextFileAsync(file, cancellationToken);
        }

        await using var stream = File.OpenRead(file);
        var items = await JsonSerializer.DeserializeAsync<List<WordBankJson>>(stream, JsonOptions, cancellationToken)
            ?? [];

        return items
            .Where(static item => !string.IsNullOrWhiteSpace(item.Word))
            .ToArray();
    }

    private static async Task<IReadOnlyList<WordBankJson>> ReadPhraseTextFileAsync(string file, CancellationToken cancellationToken)
    {
        var lines = await File.ReadAllLinesAsync(file, cancellationToken);
        var words = new List<WordBankJson>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var dotIndex = line.IndexOf('.');
            if (dotIndex > 0 && line[..dotIndex].All(char.IsDigit))
            {
                line = line[(dotIndex + 1)..].Trim();
            }

            var splitIndex = FindFirstCjkIndex(line);
            if (splitIndex <= 0)
            {
                continue;
            }

            var phrase = line[..splitIndex].Trim();
            var translation = line[splitIndex..].Trim();
            if (string.IsNullOrWhiteSpace(phrase)
                || string.IsNullOrWhiteSpace(translation)
                || !seen.Add(phrase))
            {
                continue;
            }

            words.Add(new WordBankJson
            {
                Word = phrase,
                Translations =
                [
                    new WordTranslationJson
                    {
                        Type = "phr.",
                        Translation = translation
                    }
                ]
            });
        }

        return words;
    }

    private static async Task InsertWordsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long libraryId,
        IReadOnlyList<WordBankJson> words,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            INSERT INTO words (library_id, english, chinese, part_of_speech, phrase_json, order_index, created_at)
            VALUES (@libraryId, @english, @chinese, @partOfSpeech, @phraseJson, @orderIndex, @createdAt)
            """,
            connection,
            transaction);

        var libraryIdParameter = command.Parameters.Add("@libraryId", MySqlDbType.Int64);
        var englishParameter = command.Parameters.Add("@english", MySqlDbType.VarChar);
        var chineseParameter = command.Parameters.Add("@chinese", MySqlDbType.Text);
        var partOfSpeechParameter = command.Parameters.Add("@partOfSpeech", MySqlDbType.VarChar);
        var phraseJsonParameter = command.Parameters.Add("@phraseJson", MySqlDbType.LongText);
        var orderIndexParameter = command.Parameters.Add("@orderIndex", MySqlDbType.Int32);
        var createdAtParameter = command.Parameters.Add("@createdAt", MySqlDbType.DateTime);

        libraryIdParameter.Value = libraryId;
        createdAtParameter.Value = DateTimeOffset.UtcNow.UtcDateTime;

        for (var index = 0; index < words.Count; index++)
        {
            var word = words[index];
            englishParameter.Value = word.Word!.Trim();
            chineseParameter.Value = BuildChineseText(word);
            partOfSpeechParameter.Value = BuildPartOfSpeechText(word) ?? (object)DBNull.Value;
            phraseJsonParameter.Value = word.Phrases is { Count: > 0 }
                ? JsonSerializer.Serialize(word.Phrases, JsonOptions)
                : DBNull.Value;
            orderIndexParameter.Value = index + 1;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task<(long Id, string Name)?> GetLibraryAsync(
        MySqlConnection connection,
        long libraryId,
        MySqlTransaction? transaction,
        CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            "SELECT id, name FROM word_libraries WHERE id = @libraryId LIMIT 1",
            connection,
            transaction);
        command.Parameters.AddWithValue("@libraryId", libraryId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return (reader.GetInt64("id"), reader.GetString("name"));
    }

    private static async Task<IReadOnlyList<DrawnWord>> GetAvailableWordsAsync(
        MySqlConnection connection,
        long userId,
        long libraryId,
        int limit,
        MySqlTransaction? transaction,
        CancellationToken cancellationToken)
    {
        var words = new List<DrawnWord>();
        await using var command = new MySqlCommand(
            """
            SELECT w.id, w.english, w.chinese, w.order_index
            FROM words w
            LEFT JOIN drawn_words dw ON dw.user_id = @userId AND dw.word_id = w.id
            WHERE w.library_id = @libraryId AND dw.id IS NULL
            ORDER BY RAND()
            LIMIT @limit
            """,
            connection,
            transaction);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@libraryId", libraryId);
        command.Parameters.AddWithValue("@limit", limit);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            words.Add(new DrawnWord(
                reader.GetInt64("id"),
                libraryId,
                reader.GetString("english"),
                reader.GetString("chinese"),
                reader.GetInt32("order_index")));
        }

        return words;
    }

    private static async Task<IReadOnlyList<DrawnWord>> GetRecentDrawnWordsAsync(
        MySqlConnection connection,
        long userId,
        long libraryId,
        int limit,
        CancellationToken cancellationToken)
    {
        var words = new List<DrawnWord>();
        await using var command = new MySqlCommand(
            """
            SELECT w.id, w.library_id, w.english, w.chinese, w.order_index, dw.drawn_at
            FROM drawn_words dw
            INNER JOIN words w ON w.id = dw.word_id
            WHERE dw.user_id = @userId AND w.library_id = @libraryId
            ORDER BY dw.drawn_at DESC
            LIMIT @limit
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@libraryId", libraryId);
        command.Parameters.AddWithValue("@limit", limit);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            words.Add(new DrawnWord(
                reader.GetInt64("id"),
                reader.GetInt64("library_id"),
                reader.GetString("english"),
                reader.GetString("chinese"),
                reader.GetInt32("order_index"),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime("drawn_at"), DateTimeKind.Utc))));
        }

        return words;
    }

    private static async Task<IReadOnlyList<DrawnWord>> GetWordsByIdsAsync(
        MySqlConnection connection,
        long libraryId,
        IReadOnlyList<long> wordIds,
        CancellationToken cancellationToken)
    {
        if (wordIds.Count == 0)
        {
            return [];
        }

        var parameterNames = wordIds.Select((_, index) => $"@wordId{index}").ToArray();
        await using var command = new MySqlCommand(
            $$"""
            SELECT id, library_id, english, chinese, order_index
            FROM words
            WHERE library_id = @libraryId
              AND id IN ({{string.Join(", ", parameterNames)}})
            ORDER BY FIELD(id, {{string.Join(", ", parameterNames)}})
            """,
            connection);
        command.Parameters.AddWithValue("@libraryId", libraryId);
        for (var index = 0; index < wordIds.Count; index++)
        {
            command.Parameters.AddWithValue(parameterNames[index], wordIds[index]);
        }

        var words = new List<DrawnWord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            words.Add(new DrawnWord(
                reader.GetInt64("id"),
                reader.GetInt64("library_id"),
                reader.GetString("english"),
                reader.GetString("chinese"),
                reader.GetInt32("order_index")));
        }

        if (words.Count != wordIds.Count)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "One or more selected words are not available in this library.");
        }

        return words;
    }

    private static IReadOnlyList<DrawnWord> BuildSelectedWords(
        IReadOnlyList<DrawnWord> candidateWords,
        IReadOnlyList<long> selectedWordIds,
        int count)
    {
        var candidateMap = candidateWords.ToDictionary(static word => word.Id);
        var selectedWords = new List<DrawnWord>();
        var selectedIds = new HashSet<long>();

        foreach (var wordId in selectedWordIds)
        {
            if (selectedWords.Count >= count)
            {
                break;
            }

            if (selectedIds.Add(wordId) && candidateMap.TryGetValue(wordId, out var word))
            {
                selectedWords.Add(word);
            }
        }

        foreach (var candidateWord in candidateWords)
        {
            if (selectedWords.Count >= count)
            {
                break;
            }

            if (selectedIds.Add(candidateWord.Id))
            {
                selectedWords.Add(candidateWord);
            }
        }

        return selectedWords;
    }

    private static async Task InsertDrawnWordsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long userId,
        long libraryId,
        IReadOnlyList<DrawnWord> words,
        string? openAiResponseId,
        CancellationToken cancellationToken)
    {
        await using var insertCommand = new MySqlCommand(
            """
            INSERT IGNORE INTO drawn_words (
                user_id, word_id, library_id, draw_batch_id,
                example_sentence, example_translation, openai_response_id, drawn_at)
            VALUES (
                @userId, @wordId, @libraryId, @batchId,
                @exampleSentence, @exampleTranslation, @openAiResponseId, @drawnAt)
            """,
            connection,
            transaction);
        var userIdParameter = insertCommand.Parameters.Add("@userId", MySqlDbType.Int64);
        var wordIdParameter = insertCommand.Parameters.Add("@wordId", MySqlDbType.Int64);
        var libraryIdParameter = insertCommand.Parameters.Add("@libraryId", MySqlDbType.Int64);
        var batchIdParameter = insertCommand.Parameters.Add("@batchId", MySqlDbType.VarChar);
        var exampleSentenceParameter = insertCommand.Parameters.Add("@exampleSentence", MySqlDbType.LongText);
        var exampleTranslationParameter = insertCommand.Parameters.Add("@exampleTranslation", MySqlDbType.LongText);
        var openAiResponseIdParameter = insertCommand.Parameters.Add("@openAiResponseId", MySqlDbType.VarChar);
        var drawnAtParameter = insertCommand.Parameters.Add("@drawnAt", MySqlDbType.DateTime);

        userIdParameter.Value = userId;
        libraryIdParameter.Value = libraryId;
        batchIdParameter.Value = Guid.NewGuid().ToString();
        openAiResponseIdParameter.Value = string.IsNullOrWhiteSpace(openAiResponseId) ? DBNull.Value : openAiResponseId;
        drawnAtParameter.Value = DateTimeOffset.UtcNow.UtcDateTime;

        foreach (var word in words)
        {
            wordIdParameter.Value = word.Id;
            exampleSentenceParameter.Value = string.IsNullOrWhiteSpace(word.ExampleSentence) ? DBNull.Value : word.ExampleSentence;
            exampleTranslationParameter.Value = string.IsNullOrWhiteSpace(word.ExampleTranslation) ? DBNull.Value : word.ExampleTranslation;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task<int> CountRemainingWordsAsync(MySqlConnection connection, long userId, long libraryId, CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            """
            SELECT COUNT(*)
            FROM words w
            LEFT JOIN drawn_words dw ON dw.user_id = @userId AND dw.word_id = w.id
            WHERE w.library_id = @libraryId AND dw.id IS NULL
            """,
            connection);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@libraryId", libraryId);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }

    private void EnqueueWordSpeechGeneration(long userId, IReadOnlyList<DrawnWord> words)
    {
        var speechWords = words
            .Select(static word => word.English.Trim())
            .Where(static word => !string.IsNullOrWhiteSpace(word))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (!_wordSpeechGenerationQueue.TryEnqueue(new WordSpeechGenerationBatch(userId, speechWords)))
        {
            _logger.LogWarning("Failed to enqueue word TTS generation for user {UserId}.", userId);
        }
    }

    private string ResolveImportFolder(string? directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            directoryPath = _importOptions.DirectoryPath;
        }

        return Path.GetFullPath(Path.IsPathRooted(directoryPath)
            ? directoryPath
            : Path.Combine(_environment.ContentRootPath, directoryPath));
    }

    private async Task CleanupAlternativeTextDuplicatesAsync(MySqlConnection connection, CancellationToken cancellationToken)
    {
        var libraries = new List<(long Id, string Name, string SourceFile)>();

        await using (var command = new MySqlCommand("SELECT id, name, source_file FROM word_libraries ORDER BY id", connection))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                libraries.Add((reader.GetInt64("id"), reader.GetString("name"), reader.GetString("source_file")));
            }
        }

        var duplicateIds = new List<long>();
        foreach (var library in libraries)
        {
            if (!TryGetAlternativeTextLibraryKey(library.SourceFile, library.Name, out var key))
            {
                continue;
            }

            var hasCanonicalLibrary = libraries.Any(other =>
                other.Id != library.Id
                && TryGetComparableLibraryKey(other.SourceFile, other.Name, out var otherKey)
                && string.Equals(otherKey, key, StringComparison.OrdinalIgnoreCase)
                && !IsAlternativeTextLibrarySource(other.SourceFile));

            if (hasCanonicalLibrary)
            {
                duplicateIds.Add(library.Id);
            }
        }

        foreach (var libraryId in duplicateIds.Distinct())
        {
            await using var deleteCommand = new MySqlCommand("DELETE FROM word_libraries WHERE id = @id", connection);
            deleteCommand.Parameters.AddWithValue("@id", libraryId);
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static string GetLibraryName(string rootFolder, string file)
    {
        var relativePath = NormalizePath(Path.GetRelativePath(rootFolder, file));
        var relativeDirectory = Path.GetDirectoryName(relativePath)?
            .Replace('\\', '/')
            .Trim('/');
        var name = Path.GetFileNameWithoutExtension(file);
        var parts = name.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var baseName = name.Trim();

        if (parts.Length >= 3)
        {
            baseName = string.Join('-', parts.Skip(1).Take(parts.Length - 2));
        }
        else if (parts.Length == 2 && long.TryParse(parts[0], out _))
        {
            baseName = parts[1];
        }

        if (string.IsNullOrWhiteSpace(relativeDirectory))
        {
            return baseName;
        }

        return $"{relativeDirectory} - {baseName}";
    }

    private static string BuildChineseText(WordBankJson word)
    {
        var translations = word.Translations?
            .Where(static translation => !string.IsNullOrWhiteSpace(translation.Translation))
            .Select(static translation => string.IsNullOrWhiteSpace(translation.Type)
                ? translation.Translation!.Trim()
                : $"{translation.Type!.Trim()}. {translation.Translation!.Trim()}")
            .ToArray();

        return translations is { Length: > 0 } ? string.Join("; ", translations) : "No definition available";
    }

    private static string? BuildPartOfSpeechText(WordBankJson word)
    {
        var parts = word.Translations?
            .Where(static translation => !string.IsNullOrWhiteSpace(translation.Type))
            .Select(static translation => translation.Type!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return parts is { Length: > 0 } ? string.Join(',', parts) : null;
    }

    private static string? NormalizeNullable(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static int FindFirstCjkIndex(string value)
    {
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (character >= '\u3400' && character <= '\u9fff')
            {
                return index;
            }
        }

        return -1;
    }

    private static string? GetNullableString(MySqlDataReader reader, string columnName)
    {
        return reader.IsDBNull(reader.GetOrdinal(columnName))
            ? null
            : reader.GetString(columnName);
    }

    private static string NormalizePath(string value)
    {
        return value.Replace('\\', '/').Trim();
    }

    private static bool ShouldImportWordBankFile(string path)
    {
        var extension = Path.GetExtension(path);
        if (string.Equals(extension, ".json", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase)
            && IsPhraseTextFileSource(path);
    }

    private static bool TryGetAlternativeTextLibraryKey(string sourceFile, string libraryName, out string key)
    {
        key = string.Empty;
        if (!IsAlternativeTextLibrarySource(sourceFile))
        {
            return false;
        }

        return TryGetComparableLibraryKey(sourceFile, libraryName, out key);
    }

    private static bool TryGetComparableLibraryKey(string sourceFile, string libraryName, out string key)
    {
        key = NormalizeLibraryKey(Path.GetFileNameWithoutExtension(sourceFile));
        if (!string.IsNullOrWhiteSpace(key))
        {
            return true;
        }

        key = NormalizeLibraryKey(libraryName);
        return !string.IsNullOrWhiteSpace(key);
    }

    private static bool IsAlternativeTextLibrarySource(string path)
    {
        return string.Equals(Path.GetExtension(path), ".txt", StringComparison.OrdinalIgnoreCase)
            && !IsPhraseTextFileSource(path);
    }

    private static bool IsPhraseTextFileSource(string path)
    {
        var fileName = Path.GetFileNameWithoutExtension(path);
        return PhraseTextFileKeywords.Any(keyword => fileName.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeLibraryKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim().Replace('_', ' ');

        var index = 0;
        while (index < normalized.Length && char.IsDigit(normalized[index]))
        {
            index++;
        }

        while (index < normalized.Length
            && (char.IsWhiteSpace(normalized[index]) || normalized[index] is '-' or '_' or '.'))
        {
            index++;
        }

        normalized = normalized[index..].Trim();

        foreach (var suffix in new[] { "-乱序", " 乱序", "_乱序", "-顺序", " 顺序", "_顺序" })
        {
            if (normalized.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized[..^suffix.Length].Trim();
                break;
            }
        }

        return normalized switch
        {
            "四级" => "CET4",
            "六级" => "CET6",
            _ => normalized
        };
    }
}
