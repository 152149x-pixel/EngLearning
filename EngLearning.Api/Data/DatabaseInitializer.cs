using MySqlConnector;

namespace EngLearning.Api.Data;

public sealed class DatabaseInitializer
{
    private readonly MySqlConnectionFactory _connectionFactory;

    public DatabaseInitializer(MySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        foreach (var statement in SchemaStatements)
        {
            await using var command = new MySqlCommand(statement, connection);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await DropIndexIfExistsAsync(connection, "words", "uq_words_library_english", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "translation", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "sentence_analysis_json", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "difficulty_level", "INT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "output_mode", "VARCHAR(20) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "genre", "VARCHAR(100) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "dialogue_content", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "dialogue_translation", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "dialogue_sentence_analysis_json", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "drawn_words", "example_sentence", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "drawn_words", "example_translation", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "drawn_words", "openai_response_id", "VARCHAR(100) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "user_openai_settings", "selected_provider_id", "VARCHAR(80) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "user_openai_settings", "providers_json", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "generated_audio", "provider_id", "VARCHAR(40) NOT NULL DEFAULT 'mimo'", cancellationToken);
    }

    private static readonly string[] SchemaStatements =
    [
        """
        CREATE TABLE IF NOT EXISTS users (
            id BIGINT NOT NULL AUTO_INCREMENT,
            username VARCHAR(64) NOT NULL,
            display_name VARCHAR(100) NULL,
            password_hash VARCHAR(255) NOT NULL,
            created_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            UNIQUE KEY uq_users_username (username)
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS user_sessions (
            id BIGINT NOT NULL AUTO_INCREMENT,
            user_id BIGINT NOT NULL,
            token_hash CHAR(64) NOT NULL,
            created_at DATETIME(6) NOT NULL,
            expires_at DATETIME(6) NOT NULL,
            revoked_at DATETIME(6) NULL,
            PRIMARY KEY (id),
            UNIQUE KEY uq_user_sessions_token_hash (token_hash),
            KEY ix_user_sessions_user_id (user_id),
            CONSTRAINT fk_user_sessions_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS user_openai_settings (
            user_id BIGINT NOT NULL,
            api_key_protected TEXT NULL,
            base_url VARCHAR(255) NULL,
            model VARCHAR(120) NULL,
            api_format VARCHAR(40) NULL,
            endpoint_path VARCHAR(255) NULL,
            max_tokens INT NULL,
            temperature DOUBLE NULL,
            use_json_response_format TINYINT(1) NULL,
            selected_provider_id VARCHAR(80) NULL,
            providers_json LONGTEXT NULL,
            created_at DATETIME(6) NOT NULL,
            updated_at DATETIME(6) NOT NULL,
            PRIMARY KEY (user_id),
            CONSTRAINT fk_user_openai_settings_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS user_speech_settings (
            user_id BIGINT NOT NULL,
            provider_id VARCHAR(40) NOT NULL,
            voice VARCHAR(120) NOT NULL,
            created_at DATETIME(6) NOT NULL,
            updated_at DATETIME(6) NOT NULL,
            PRIMARY KEY (user_id),
            CONSTRAINT fk_user_speech_settings_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS word_libraries (
            id BIGINT NOT NULL AUTO_INCREMENT,
            name VARCHAR(100) NOT NULL,
            source_file VARCHAR(255) NOT NULL,
            total_words INT NOT NULL DEFAULT 0,
            created_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            UNIQUE KEY uq_word_libraries_name (name)
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS words (
            id BIGINT NOT NULL AUTO_INCREMENT,
            library_id BIGINT NOT NULL,
            english VARCHAR(191) NOT NULL,
            chinese TEXT NOT NULL,
            part_of_speech VARCHAR(80) NULL,
            phrase_json LONGTEXT NULL,
            order_index INT NOT NULL,
            created_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            KEY ix_words_library_id (library_id),
            CONSTRAINT fk_words_library FOREIGN KEY (library_id) REFERENCES word_libraries(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS drawn_words (
            id BIGINT NOT NULL AUTO_INCREMENT,
            user_id BIGINT NOT NULL,
            word_id BIGINT NOT NULL,
            library_id BIGINT NOT NULL,
            draw_batch_id CHAR(36) NOT NULL,
            example_sentence LONGTEXT NULL,
            example_translation LONGTEXT NULL,
            openai_response_id VARCHAR(100) NULL,
            drawn_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            UNIQUE KEY uq_drawn_words_user_word (user_id, word_id),
            KEY ix_drawn_words_user_library (user_id, library_id),
            KEY ix_drawn_words_batch (draw_batch_id),
            CONSTRAINT fk_drawn_words_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
            CONSTRAINT fk_drawn_words_word FOREIGN KEY (word_id) REFERENCES words(id) ON DELETE CASCADE,
            CONSTRAINT fk_drawn_words_library FOREIGN KEY (library_id) REFERENCES word_libraries(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS articles (
            id BIGINT NOT NULL AUTO_INCREMENT,
            user_id BIGINT NOT NULL,
            library_id BIGINT NULL,
            title VARCHAR(200) NOT NULL,
            content LONGTEXT NOT NULL,
            translation LONGTEXT NULL,
            sentence_analysis_json LONGTEXT NULL,
            topic VARCHAR(200) NULL,
            level_name VARCHAR(80) NULL,
            difficulty_level INT NULL,
            output_mode VARCHAR(20) NULL,
            genre VARCHAR(100) NULL,
            dialogue_content LONGTEXT NULL,
            dialogue_translation LONGTEXT NULL,
            dialogue_sentence_analysis_json LONGTEXT NULL,
            openai_response_id VARCHAR(100) NULL,
            raw_openai_text LONGTEXT NULL,
            created_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            KEY ix_articles_user_created (user_id, created_at),
            KEY ix_articles_library_id (library_id),
            CONSTRAINT fk_articles_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
            CONSTRAINT fk_articles_library FOREIGN KEY (library_id) REFERENCES word_libraries(id) ON DELETE SET NULL
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS article_words (
            article_id BIGINT NOT NULL,
            word_id BIGINT NOT NULL,
            PRIMARY KEY (article_id, word_id),
            KEY ix_article_words_word_id (word_id),
            CONSTRAINT fk_article_words_article FOREIGN KEY (article_id) REFERENCES articles(id) ON DELETE CASCADE,
            CONSTRAINT fk_article_words_word FOREIGN KEY (word_id) REFERENCES words(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS generated_audio (
            id BIGINT NOT NULL AUTO_INCREMENT,
            user_id BIGINT NOT NULL,
            article_id BIGINT NULL,
            source_kind VARCHAR(32) NOT NULL,
            provider_id VARCHAR(40) NOT NULL,
            cache_key CHAR(64) NOT NULL,
            voice VARCHAR(80) NOT NULL,
            model_name VARCHAR(80) NOT NULL,
            response_format VARCHAR(16) NOT NULL,
            speed DECIMAL(4,2) NOT NULL,
            content_type VARCHAR(80) NOT NULL,
            text_length INT NOT NULL,
            relative_path VARCHAR(255) NOT NULL,
            created_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            UNIQUE KEY uq_generated_audio_user_cache (user_id, cache_key),
            KEY ix_generated_audio_article_id (article_id),
            CONSTRAINT fk_generated_audio_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
            CONSTRAINT fk_generated_audio_article FOREIGN KEY (article_id) REFERENCES articles(id) ON DELETE SET NULL
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS daily_exams (
            id BIGINT NOT NULL AUTO_INCREMENT,
            user_id BIGINT NOT NULL,
            exam_day DATE NOT NULL,
            timezone_offset_minutes INT NOT NULL,
            library_id BIGINT NULL,
            status VARCHAR(20) NOT NULL,
            question_count INT NOT NULL,
            score INT NULL,
            correct_count INT NULL,
            created_at DATETIME(6) NOT NULL,
            submitted_at DATETIME(6) NULL,
            PRIMARY KEY (id),
            UNIQUE KEY uq_daily_exams_user_day (user_id, exam_day),
            KEY ix_daily_exams_library_id (library_id),
            CONSTRAINT fk_daily_exams_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
            CONSTRAINT fk_daily_exams_library FOREIGN KEY (library_id) REFERENCES word_libraries(id) ON DELETE SET NULL
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS daily_exam_questions (
            id BIGINT NOT NULL AUTO_INCREMENT,
            exam_id BIGINT NOT NULL,
            word_id BIGINT NOT NULL,
            question_type VARCHAR(32) NOT NULL,
            prompt_text TEXT NOT NULL,
            options_json LONGTEXT NOT NULL,
            correct_index INT NOT NULL,
            selected_index INT NULL,
            is_correct TINYINT(1) NULL,
            explanation TEXT NULL,
            created_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            KEY ix_daily_exam_questions_exam_id (exam_id),
            KEY ix_daily_exam_questions_word_id (word_id),
            CONSTRAINT fk_daily_exam_questions_exam FOREIGN KEY (exam_id) REFERENCES daily_exams(id) ON DELETE CASCADE,
            CONSTRAINT fk_daily_exam_questions_word FOREIGN KEY (word_id) REFERENCES words(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS ai_practices (
            id BIGINT NOT NULL AUTO_INCREMENT,
            user_id BIGINT NOT NULL,
            practice_type VARCHAR(32) NOT NULL,
            title VARCHAR(200) NOT NULL,
            topic VARCHAR(200) NULL,
            genre VARCHAR(100) NULL,
            level_name VARCHAR(80) NOT NULL,
            difficulty_level INT NOT NULL,
            passage LONGTEXT NOT NULL,
            translation LONGTEXT NOT NULL,
            status VARCHAR(20) NOT NULL,
            question_count INT NOT NULL,
            score INT NULL,
            correct_count INT NULL,
            review_summary LONGTEXT NULL,
            openai_response_id VARCHAR(100) NULL,
            raw_openai_text LONGTEXT NULL,
            created_at DATETIME(6) NOT NULL,
            submitted_at DATETIME(6) NULL,
            PRIMARY KEY (id),
            KEY ix_ai_practices_user_created (user_id, created_at),
            KEY ix_ai_practices_user_submitted (user_id, submitted_at),
            CONSTRAINT fk_ai_practices_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS ai_practice_questions (
            id BIGINT NOT NULL AUTO_INCREMENT,
            practice_id BIGINT NOT NULL,
            order_index INT NOT NULL,
            question_type VARCHAR(32) NOT NULL,
            prompt_text TEXT NOT NULL,
            options_json LONGTEXT NOT NULL,
            correct_index INT NOT NULL,
            selected_index INT NULL,
            is_correct TINYINT(1) NULL,
            explanation TEXT NULL,
            created_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            KEY ix_ai_practice_questions_practice_id (practice_id),
            CONSTRAINT fk_ai_practice_questions_practice FOREIGN KEY (practice_id) REFERENCES ai_practices(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS listening_practices (
            id BIGINT NOT NULL AUTO_INCREMENT,
            user_id BIGINT NOT NULL,
            title VARCHAR(200) NOT NULL,
            content_type VARCHAR(20) NOT NULL,
            topic VARCHAR(200) NULL,
            genre VARCHAR(100) NULL,
            material_level_name VARCHAR(80) NOT NULL,
            material_difficulty_level INT NOT NULL,
            question_level_name VARCHAR(80) NOT NULL,
            question_difficulty_level INT NOT NULL,
            content LONGTEXT NOT NULL,
            translation LONGTEXT NOT NULL,
            status VARCHAR(20) NOT NULL,
            question_count INT NOT NULL,
            score INT NULL,
            correct_count INT NULL,
            audio_id BIGINT NOT NULL,
            audio_url VARCHAR(255) NOT NULL,
            audio_content_type VARCHAR(80) NOT NULL,
            audio_cached TINYINT(1) NOT NULL,
            openai_response_id VARCHAR(100) NULL,
            raw_openai_text LONGTEXT NULL,
            created_at DATETIME(6) NOT NULL,
            submitted_at DATETIME(6) NULL,
            PRIMARY KEY (id),
            KEY ix_listening_practices_user_created (user_id, created_at),
            KEY ix_listening_practices_audio_id (audio_id),
            CONSTRAINT fk_listening_practices_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
            CONSTRAINT fk_listening_practices_audio FOREIGN KEY (audio_id) REFERENCES generated_audio(id) ON DELETE RESTRICT
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS listening_practice_questions (
            id BIGINT NOT NULL AUTO_INCREMENT,
            listening_id BIGINT NOT NULL,
            order_index INT NOT NULL,
            question_type VARCHAR(32) NOT NULL,
            prompt_text TEXT NOT NULL,
            options_json LONGTEXT NOT NULL,
            correct_index INT NOT NULL,
            selected_index INT NULL,
            is_correct TINYINT(1) NULL,
            explanation TEXT NULL,
            created_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            KEY ix_listening_practice_questions_listening_id (listening_id),
            CONSTRAINT fk_listening_practice_questions_practice FOREIGN KEY (listening_id) REFERENCES listening_practices(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS writing_practices (
            id BIGINT NOT NULL AUTO_INCREMENT,
            user_id BIGINT NOT NULL,
            title VARCHAR(200) NOT NULL,
            topic VARCHAR(200) NULL,
            genre VARCHAR(100) NULL,
            level_name VARCHAR(80) NOT NULL,
            difficulty_level INT NOT NULL,
            word_count INT NOT NULL,
            prompt_text LONGTEXT NOT NULL,
            requirements LONGTEXT NOT NULL,
            sample_essay LONGTEXT NOT NULL,
            sample_analysis LONGTEXT NOT NULL,
            status VARCHAR(20) NOT NULL,
            user_essay LONGTEXT NULL,
            score INT NULL,
            overall_feedback LONGTEXT NULL,
            corrected_essay LONGTEXT NULL,
            error_json LONGTEXT NULL,
            openai_response_id VARCHAR(100) NULL,
            raw_openai_text LONGTEXT NULL,
            evaluation_openai_response_id VARCHAR(100) NULL,
            raw_evaluation_text LONGTEXT NULL,
            created_at DATETIME(6) NOT NULL,
            submitted_at DATETIME(6) NULL,
            PRIMARY KEY (id),
            KEY ix_writing_practices_user_created (user_id, created_at),
            KEY ix_writing_practices_user_submitted (user_id, submitted_at),
            CONSTRAINT fk_writing_practices_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """
    ];

    private static async Task EnsureColumnAsync(
        MySqlConnection connection,
        string tableName,
        string columnName,
        string definition,
        CancellationToken cancellationToken)
    {
        await using var existsCommand = new MySqlCommand(
            """
            SELECT COUNT(*)
            FROM information_schema.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE()
              AND TABLE_NAME = @tableName
              AND COLUMN_NAME = @columnName
            """,
            connection);
        existsCommand.Parameters.AddWithValue("@tableName", tableName);
        existsCommand.Parameters.AddWithValue("@columnName", columnName);

        var exists = Convert.ToInt32(await existsCommand.ExecuteScalarAsync(cancellationToken)) > 0;
        if (exists)
        {
            return;
        }

        var alterSql = $"ALTER TABLE `{tableName}` ADD COLUMN `{columnName}` {definition}";
        await using var alterCommand = new MySqlCommand(alterSql, connection);
        await alterCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task DropIndexIfExistsAsync(
        MySqlConnection connection,
        string tableName,
        string indexName,
        CancellationToken cancellationToken)
    {
        await using var existsCommand = new MySqlCommand(
            """
            SELECT COUNT(*)
            FROM information_schema.STATISTICS
            WHERE TABLE_SCHEMA = DATABASE()
              AND TABLE_NAME = @tableName
              AND INDEX_NAME = @indexName
            """,
            connection);
        existsCommand.Parameters.AddWithValue("@tableName", tableName);
        existsCommand.Parameters.AddWithValue("@indexName", indexName);

        var exists = Convert.ToInt32(await existsCommand.ExecuteScalarAsync(cancellationToken)) > 0;
        if (!exists)
        {
            return;
        }

        var sql = $"ALTER TABLE `{tableName}` DROP INDEX `{indexName}`";
        await using var dropCommand = new MySqlCommand(sql, connection);
        await dropCommand.ExecuteNonQueryAsync(cancellationToken);
    }
}
