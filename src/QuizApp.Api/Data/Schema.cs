namespace QuizApp.Api.Data;

/// <summary>
/// Skema SQLite (10 tabel) termasuk Ilmu Umum, Audit Trail, Konfigurasi, dan Riwayat Kelulusan.
/// Dijalankan idempoten saat aplikasi start dengan migrasi otomatis untuk database eksisting.
/// </summary>
public static class Schema
{
    public const string Sql = """
        PRAGMA journal_mode = WAL;

        CREATE TABLE IF NOT EXISTS users (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            full_name TEXT NOT NULL,
            phone TEXT NOT NULL,
            email TEXT NOT NULL UNIQUE COLLATE NOCASE,
            password_hash TEXT NOT NULL,
            education_level TEXT NOT NULL CHECK (education_level IN ('SD','SMP','SMA','UMUM','KULIAH')),
            school_name TEXT NULL,
            grade_level INTEGER NULL CHECK (grade_level IS NULL OR (grade_level BETWEEN 0 AND 12)),
            homeroom_teacher TEXT NULL,
            profile_completed INTEGER NOT NULL DEFAULT 0,
            pro_tier TEXT NOT NULL DEFAULT 'Beginner Pro',
            lives INTEGER NOT NULL DEFAULT 5 CHECK (lives BETWEEN 0 AND 5),
            lives_updated_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now')),
            created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now'))
        );

        CREATE TABLE IF NOT EXISTS categories (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT NOT NULL UNIQUE,
            sort_order INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS subjects (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            category_id INTEGER NOT NULL,
            name TEXT NOT NULL,
            essay_mode TEXT NOT NULL DEFAULT 'standard' CHECK (essay_mode IN ('standard','math_plain')),
            pg_count INTEGER NOT NULL DEFAULT 20,
            essay_count INTEGER NOT NULL DEFAULT 5,
            is_active INTEGER NOT NULL DEFAULT 1,
            UNIQUE (category_id, name),
            FOREIGN KEY (category_id) REFERENCES categories(id) ON DELETE CASCADE
        );

        CREATE TABLE IF NOT EXISTS chapters (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            subject_id INTEGER NOT NULL,
            semester INTEGER NOT NULL DEFAULT 1 CHECK (semester IN (1,2)),
            semester_period TEXT NOT NULL CHECK (semester_period IN ('early_mid','mid_late')),
            chapter_number INTEGER NOT NULL,
            title TEXT NOT NULL,
            is_active INTEGER NOT NULL DEFAULT 1,
            UNIQUE (subject_id, semester, chapter_number),
            FOREIGN KEY (subject_id) REFERENCES subjects(id) ON DELETE CASCADE
        );

        CREATE TABLE IF NOT EXISTS questions (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            subject_id INTEGER NOT NULL,
            chapter_id INTEGER NOT NULL,
            type TEXT NOT NULL CHECK (type IN ('multiple_choice','true_false','essay')),
            question_text TEXT NOT NULL,
            image_url TEXT NULL,
            options_json TEXT NULL,
            answer_key TEXT NOT NULL,
            sample_answer TEXT NULL,
            points INTEGER NOT NULL DEFAULT 100,
            difficulty TEXT NOT NULL DEFAULT 'menengah' CHECK (difficulty IN ('dasar','menengah','sulit','professional')),
            created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now')),
            FOREIGN KEY (subject_id) REFERENCES subjects(id) ON DELETE CASCADE,
            FOREIGN KEY (chapter_id) REFERENCES chapters(id) ON DELETE CASCADE
        );
        CREATE INDEX IF NOT EXISTS ix_questions_chapter ON questions(chapter_id);

        CREATE TABLE IF NOT EXISTS user_progress (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            user_id INTEGER NOT NULL,
            subject_id INTEGER NOT NULL,
            chapter_id INTEGER NOT NULL,
            best_stars INTEGER NOT NULL DEFAULT 0,
            best_score INTEGER NOT NULL DEFAULT 0,
            is_completed INTEGER NOT NULL DEFAULT 1,
            completed_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now')),
            UNIQUE (user_id, chapter_id),
            FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
            FOREIGN KEY (subject_id) REFERENCES subjects(id) ON DELETE CASCADE,
            FOREIGN KEY (chapter_id) REFERENCES chapters(id) ON DELETE CASCADE
        );

        CREATE TABLE IF NOT EXISTS scores (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            user_id INTEGER NOT NULL,
            subject_id INTEGER NOT NULL,
            chapter_id INTEGER NOT NULL,
            player_name TEXT NOT NULL,
            total_score INTEGER NOT NULL,
            stars_earned INTEGER NOT NULL DEFAULT 0,
            correct_pg INTEGER NOT NULL DEFAULT 0,
            correct_essay INTEGER NOT NULL DEFAULT 0,
            played_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now')),
            FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
            FOREIGN KEY (subject_id) REFERENCES subjects(id) ON DELETE CASCADE,
            FOREIGN KEY (chapter_id) REFERENCES chapters(id) ON DELETE CASCADE
        );
        CREATE INDEX IF NOT EXISTS ix_scores_user ON scores(user_id);

        CREATE TABLE IF NOT EXISTS app_settings (
            key TEXT PRIMARY KEY,
            value TEXT NOT NULL,
            description TEXT NULL,
            updated_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now'))
        );

        CREATE TABLE IF NOT EXISTS audit_logs (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            actor TEXT NOT NULL,
            module TEXT NOT NULL,
            action TEXT NOT NULL,
            entity_type TEXT NULL,
            entity_id TEXT NULL,
            summary TEXT NOT NULL,
            details_json TEXT NULL,
            ip_address TEXT NULL,
            created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now'))
        );
        CREATE INDEX IF NOT EXISTS ix_audit_created ON audit_logs(created_at DESC);
        CREATE INDEX IF NOT EXISTS ix_audit_module ON audit_logs(module);

        CREATE TABLE IF NOT EXISTS user_graduations (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            user_id INTEGER NOT NULL,
            from_level TEXT NOT NULL,
            from_grade INTEGER NULL,
            to_level TEXT NOT NULL,
            to_grade INTEGER NULL,
            academic_year TEXT NULL,
            note TEXT NULL,
            graduated_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now')),
            FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
        );
        CREATE INDEX IF NOT EXISTS ix_user_graduations_user ON user_graduations(user_id);
        """;

    public static void Ensure(Db db)
    {
        using var conn = db.Open();
        conn.Exec(Sql);
        MigrateUsersTableIfNeeded(conn);
        MigrateUsersProTierColumnIfNeeded(conn);
        MigrateQuestionsDifficultyColumnIfNeeded(conn);
        QuizApp.Api.Services.AppSettingsService.EnsureDefaults(conn);
    }

    private static void MigrateUsersProTierColumnIfNeeded(Microsoft.Data.Sqlite.SqliteConnection conn)
    {
        var cols = conn.Query("PRAGMA table_info(users)");
        var hasProTier = cols.Any(r => string.Equals(r.S("name"), "pro_tier", StringComparison.OrdinalIgnoreCase));
        if (!hasProTier)
        {
            conn.Exec("ALTER TABLE users ADD COLUMN pro_tier TEXT NOT NULL DEFAULT 'Beginner Pro';");
        }
    }

    private static void MigrateQuestionsDifficultyColumnIfNeeded(Microsoft.Data.Sqlite.SqliteConnection conn)
    {
        var cols = conn.Query("PRAGMA table_info(questions)");
        var hasDiff = cols.Any(r => string.Equals(r.S("name"), "difficulty", StringComparison.OrdinalIgnoreCase));
        if (!hasDiff)
        {
            conn.Exec("ALTER TABLE questions ADD COLUMN difficulty TEXT NOT NULL DEFAULT 'menengah';");
        }
    }

    /// <summary>
    /// Migrasi aman tabel users bila database eksisting masih memakai CHECK ('SD','SMP','SMA') lama.
    /// </summary>
    private static void MigrateUsersTableIfNeeded(Microsoft.Data.Sqlite.SqliteConnection conn)
    {
        var tableSql = conn.Scalar<string>("SELECT sql FROM sqlite_master WHERE type='table' AND name='users'") ?? "";
        if (tableSql.Contains("'UMUM'", StringComparison.OrdinalIgnoreCase))
            return;

        conn.Exec("PRAGMA foreign_keys = OFF;");
        using var tx = conn.BeginTransaction();
        try
        {
            conn.Exec(
                """
                CREATE TABLE users_migrated (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    full_name TEXT NOT NULL,
                    phone TEXT NOT NULL,
                    email TEXT NOT NULL UNIQUE COLLATE NOCASE,
                    password_hash TEXT NOT NULL,
                    education_level TEXT NOT NULL CHECK (education_level IN ('SD','SMP','SMA','UMUM','KULIAH')),
                    school_name TEXT NULL,
                    grade_level INTEGER NULL CHECK (grade_level IS NULL OR (grade_level BETWEEN 0 AND 12)),
                    homeroom_teacher TEXT NULL,
                    profile_completed INTEGER NOT NULL DEFAULT 0,
                    lives INTEGER NOT NULL DEFAULT 5 CHECK (lives BETWEEN 0 AND 5),
                    lives_updated_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now')),
                    created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now'))
                );
                INSERT INTO users_migrated (id, full_name, phone, email, password_hash, education_level, school_name, grade_level, homeroom_teacher, profile_completed, lives, lives_updated_at, created_at)
                SELECT id, full_name, phone, email, password_hash, education_level, school_name, grade_level, homeroom_teacher, profile_completed, lives, lives_updated_at, created_at
                FROM users;
                DROP TABLE users;
                ALTER TABLE users_migrated RENAME TO users;
                """, null, tx);
            tx.Commit();
        }
        finally
        {
            conn.Exec("PRAGMA foreign_keys = ON;");
        }
    }
}
