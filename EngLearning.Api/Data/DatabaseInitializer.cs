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
        await EnsureColumnAsync(connection, "articles", "article_length", "VARCHAR(20) NOT NULL DEFAULT 'medium'", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "genre", "VARCHAR(100) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "dialogue_content", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "dialogue_translation", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "articles", "dialogue_sentence_analysis_json", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "drawn_words", "example_sentence", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "drawn_words", "example_translation", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "drawn_words", "openai_response_id", "VARCHAR(100) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "word_libraries", "is_aggregate", "TINYINT(1) NOT NULL DEFAULT 0", cancellationToken);
        await EnsureColumnAsync(connection, "words", "difficulty_level", "INT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "words", "difficulty_name", "VARCHAR(40) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "user_openai_settings", "selected_provider_id", "VARCHAR(80) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "user_openai_settings", "providers_json", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "user_speech_settings", "speed", "DECIMAL(4,2) NOT NULL DEFAULT 1.00", cancellationToken);
        await EnsureColumnAsync(connection, "user_speech_settings", "male_voice", "VARCHAR(120) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "user_speech_settings", "female_voice", "VARCHAR(120) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "generated_audio", "provider_id", "VARCHAR(40) NOT NULL DEFAULT 'mimo'", cancellationToken);
        await EnsureColumnAsync(connection, "generation_jobs", "model_source_id", "VARCHAR(80) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "generation_jobs", "model_source_name", "VARCHAR(120) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "generation_jobs", "model_name", "VARCHAR(120) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "writing_practices", "sample_translation", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "writing_practices", "submitted_sample_essay", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "writing_practices", "submitted_sample_translation", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "writing_practices", "viewed_sample_essay", "TINYINT(1) NOT NULL DEFAULT 0", cancellationToken);
        await EnsureColumnAsync(connection, "writing_practices", "used_other_reference", "TINYINT(1) NOT NULL DEFAULT 0", cancellationToken);
        await EnsureColumnAsync(connection, "writing_practices", "reference_note", "LONGTEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "current_affairs_readings", "article_index", "INT NOT NULL DEFAULT 1", cancellationToken);
        await DropIndexIfExistsAsync(connection, "current_affairs_readings", "ux_current_affairs_reading_day", cancellationToken);
        await EnsureIndexAsync(connection, "current_affairs_readings", "ix_current_affairs_day_index", "KEY ix_current_affairs_day_index (reading_day, article_index)", cancellationToken);
        await EnsureIndexAsync(connection, "generation_jobs", "ix_generation_jobs_user_created", "KEY ix_generation_jobs_user_created (user_id, created_at)", cancellationToken);
        await EnsureIndexAsync(connection, "generation_jobs", "ix_generation_jobs_user_type_status_created", "KEY ix_generation_jobs_user_type_status_created (user_id, job_type, status, created_at)", cancellationToken);
        await EnsureIndexAsync(connection, "generation_jobs", "ix_generation_jobs_status_created", "KEY ix_generation_jobs_status_created (status, created_at)", cancellationToken);
        await EnsureIndexAsync(connection, "drawn_words", "ix_drawn_words_user_drawn_at", "KEY ix_drawn_words_user_drawn_at (user_id, drawn_at)", cancellationToken);
        await EnsureIndexAsync(connection, "word_test_sessions", "ix_word_test_sessions_user_created", "KEY ix_word_test_sessions_user_created (user_id, created_at)", cancellationToken);
        await EnsureIndexAsync(connection, "user_word_error_stats", "ix_user_word_error_stats_user_error", "KEY ix_user_word_error_stats_user_error (user_id, error_count)", cancellationToken);
        await EnsureIndexAsync(connection, "words", "ix_words_library_difficulty", "KEY ix_words_library_difficulty (library_id, difficulty_level)", cancellationToken);
        await EnsureIndexAsync(connection, "words", "ix_words_library_order", "KEY ix_words_library_order (library_id, order_index)", cancellationToken);
        await EnsureIndexAsync(connection, "words", "ix_words_library_english", "KEY ix_words_library_english (library_id, english)", cancellationToken);

        // Refresh token 支持：添加 refresh_token_hash 和 refresh_expires_at 列
        await EnsureColumnAsync(connection, "user_sessions", "refresh_token_hash", "CHAR(64) NULL", cancellationToken);
        await EnsureColumnAsync(connection, "user_sessions", "refresh_expires_at", "DATETIME(6) NULL", cancellationToken);
        await EnsureIndexAsync(connection, "user_sessions", "ix_user_sessions_refresh_token_hash", "UNIQUE KEY ix_user_sessions_refresh_token_hash (refresh_token_hash)", cancellationToken);
        // 用于清理过期 session 的索引
        await EnsureIndexAsync(connection, "user_sessions", "ix_user_sessions_expires_at", "KEY ix_user_sessions_expires_at (expires_at)", cancellationToken);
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
        CREATE TABLE IF NOT EXISTS generation_jobs (
            id BIGINT NOT NULL AUTO_INCREMENT,
            user_id BIGINT NOT NULL,
            job_type VARCHAR(40) NOT NULL,
            status VARCHAR(20) NOT NULL,
            title VARCHAR(200) NULL,
            model_source_id VARCHAR(80) NULL,
            model_source_name VARCHAR(120) NULL,
            model_name VARCHAR(120) NULL,
            request_payload_json LONGTEXT NOT NULL,
            result_payload_json LONGTEXT NULL,
            result_resource_type VARCHAR(40) NULL,
            result_resource_id BIGINT NULL,
            error_message TEXT NULL,
            created_at DATETIME(6) NOT NULL,
            started_at DATETIME(6) NULL,
            completed_at DATETIME(6) NULL,
            PRIMARY KEY (id),
            KEY ix_generation_jobs_user_id (user_id),
            KEY ix_generation_jobs_status (status),
            CONSTRAINT fk_generation_jobs_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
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
            male_voice VARCHAR(120) NULL,
            female_voice VARCHAR(120) NULL,
            speed DECIMAL(4,2) NOT NULL DEFAULT 1.00,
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
            is_aggregate TINYINT(1) NOT NULL DEFAULT 0,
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
            difficulty_level INT NULL,
            difficulty_name VARCHAR(40) NULL,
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
            article_length VARCHAR(20) NOT NULL DEFAULT 'medium',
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
        CREATE TABLE IF NOT EXISTS word_test_sessions (
            id BIGINT NOT NULL AUTO_INCREMENT,
            user_id BIGINT NOT NULL,
            selected_days_json LONGTEXT NOT NULL,
            timezone_offset_minutes INT NOT NULL,
            round_number INT NOT NULL,
            total_words INT NOT NULL,
            incorrect_words INT NOT NULL,
            score INT NOT NULL,
            created_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            KEY ix_word_test_sessions_user_created (user_id, created_at),
            CONSTRAINT fk_word_test_sessions_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS word_test_session_words (
            id BIGINT NOT NULL AUTO_INCREMENT,
            session_id BIGINT NOT NULL,
            word_id BIGINT NOT NULL,
            is_correct TINYINT(1) NOT NULL,
            created_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            KEY ix_word_test_session_words_session_id (session_id),
            KEY ix_word_test_session_words_word_id (word_id),
            CONSTRAINT fk_word_test_session_words_session FOREIGN KEY (session_id) REFERENCES word_test_sessions(id) ON DELETE CASCADE,
            CONSTRAINT fk_word_test_session_words_word FOREIGN KEY (word_id) REFERENCES words(id) ON DELETE CASCADE
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS user_word_error_stats (
            user_id BIGINT NOT NULL,
            word_id BIGINT NOT NULL,
            error_count INT NOT NULL DEFAULT 0,
            last_wrong_at DATETIME(6) NULL,
            updated_at DATETIME(6) NOT NULL,
            PRIMARY KEY (user_id, word_id),
            KEY ix_user_word_error_stats_user_error (user_id, error_count),
            CONSTRAINT fk_user_word_error_stats_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
            CONSTRAINT fk_user_word_error_stats_word FOREIGN KEY (word_id) REFERENCES words(id) ON DELETE CASCADE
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
        CREATE TABLE IF NOT EXISTS current_affairs_readings (
            id BIGINT NOT NULL AUTO_INCREMENT,
            reading_day DATE NOT NULL,
            title VARCHAR(200) NOT NULL,
            topic VARCHAR(200) NOT NULL,
            genre VARCHAR(100) NOT NULL,
            level_name VARCHAR(80) NOT NULL,
            difficulty_level INT NOT NULL,
            passage LONGTEXT NOT NULL,
            translation LONGTEXT NOT NULL,
            headlines_json LONGTEXT NOT NULL,
            openai_response_id VARCHAR(100) NULL,
            raw_openai_text LONGTEXT NULL,
            generated_at DATETIME(6) NOT NULL,
            article_index INT NOT NULL DEFAULT 1,
            PRIMARY KEY (id),
            KEY ix_current_affairs_day_index (reading_day, article_index),
            KEY ix_current_affairs_generated_at (generated_at)
        ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci
        """,
        """
        CREATE TABLE IF NOT EXISTS current_affairs_questions (
            id BIGINT NOT NULL AUTO_INCREMENT,
            reading_id BIGINT NOT NULL,
            order_index INT NOT NULL,
            question_type VARCHAR(32) NOT NULL,
            prompt_text TEXT NOT NULL,
            options_json LONGTEXT NOT NULL,
            correct_index INT NOT NULL,
            explanation TEXT NULL,
            created_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            KEY ix_current_affairs_questions_reading_id (reading_id),
            CONSTRAINT fk_current_affairs_questions_reading FOREIGN KEY (reading_id) REFERENCES current_affairs_readings(id) ON DELETE CASCADE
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
            sample_translation LONGTEXT NULL,
            sample_analysis LONGTEXT NOT NULL,
            status VARCHAR(20) NOT NULL,
            user_essay LONGTEXT NULL,
            submitted_sample_essay LONGTEXT NULL,
            submitted_sample_translation LONGTEXT NULL,
            viewed_sample_essay TINYINT(1) NOT NULL DEFAULT 0,
            used_other_reference TINYINT(1) NOT NULL DEFAULT 0,
            reference_note LONGTEXT NULL,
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
        """,
        """
        CREATE TABLE IF NOT EXISTS login_attempts (
            id BIGINT NOT NULL AUTO_INCREMENT,
            ip_address VARCHAR(45) NOT NULL,
            attempted_at DATETIME(6) NOT NULL,
            PRIMARY KEY (id),
            KEY ix_login_attempts_ip_time (ip_address, attempted_at)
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

    private static async Task EnsureIndexAsync(
        MySqlConnection connection,
        string tableName,
        string indexName,
        string definition,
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
        if (exists)
        {
            return;
        }

        var sql = $"ALTER TABLE `{tableName}` ADD {definition}";
        await using var addCommand = new MySqlCommand(sql, connection);
        await addCommand.ExecuteNonQueryAsync(cancellationToken);
    }
}
