using QuizApp.Api.Data;

namespace QuizApp.Tests;

public class Phase1DatabaseTests : IDisposable
{
    private readonly string _tempDbPath;
    private readonly Db _db;

    public Phase1DatabaseTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"quizapp_phase1_{Guid.NewGuid():N}.db");
        _db = new Db(_tempDbPath);
        Schema.Ensure(_db);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_tempDbPath)) File.Delete(_tempDbPath);
        if (File.Exists(_tempDbPath + "-wal")) File.Delete(_tempDbPath + "-wal");
        if (File.Exists(_tempDbPath + "-shm")) File.Delete(_tempDbPath + "-shm");
    }

    [Fact]
    public void Schema_CreatesAll7Tables_WithForeignKeysAndWal()
    {
        using var conn = _db.Open();

        var tables = conn.Query("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'")
            .Select(r => r.S("name"))
            .OrderBy(n => n)
            .ToArray();

        Assert.Equal(
            new[] { "app_settings", "audit_logs", "categories", "chapters", "questions", "scores", "subjects", "user_graduations", "user_progress", "users" },
            tables);

        var fk = conn.Scalar<long>("PRAGMA foreign_keys;");
        Assert.Equal(1, fk);

        var journal = conn.Scalar<string>("PRAGMA journal_mode;");
        Assert.Equal("wal", journal?.ToLowerInvariant());
    }

    [Fact]
    public void Seeder_PopulatesIsolatedLevels_Semesters_Periods_AndIsIdempotent()
    {
        DatabaseSeeder.Seed(_db);
        var countAfterFirst = CountQuestions();

        // Jalankan seeder kedua kalinya -> tidak boleh ada duplikasi
        DatabaseSeeder.Seed(_db);
        var countAfterSecond = CountQuestions();

        Assert.True(countAfterFirst > 150, $"Harusnya ada >150 soal seed, aktual: {countAfterFirst}");
        Assert.Equal(countAfterFirst, countAfterSecond);

        using var conn = _db.Open();

        // Verifikasi isolasi: Kimia SMA hanya di SMA, bukan SD
        var sdSubjects = conn.Query(
            """
            SELECT s.name, s.essay_mode
            FROM subjects s
            JOIN categories c ON c.id = s.category_id
            WHERE c.name = 'SD'
            """).Select(r => r.S("name")).ToList();

        Assert.Contains("Matematika SD", sdSubjects);
        Assert.Contains("IPA SD", sdSubjects);
        Assert.Contains("Pendidikan Pancasila SD", sdSubjects);
        Assert.Contains("Pendidikan Lingkungan dan Budaya Jakarta (PLBJ) SD", sdSubjects);
        Assert.DoesNotContain("Kimia SMA", sdSubjects);

        // Verifikasi Matematika SD memiliki essay_mode = math_plain
        var mathMode = conn.Scalar<string>(
            "SELECT essay_mode FROM subjects WHERE name = 'Matematika SD'");
        Assert.Equal("math_plain", mathMode);

        // Verifikasi semua mapel punya Semester 1 & 2 dan periode early_mid & mid_late
        var periods = conn.Query("SELECT DISTINCT semester, semester_period FROM chapters")
            .Select(r => (r.I("semester"), r.S("semester_period")))
            .OrderBy(x => x.Item1).ThenBy(x => x.Item2)
            .ToArray();

        Assert.Equal(
            new[] { (1, "early_mid"), (1, "mid_late"), (2, "early_mid"), (2, "mid_late") },
            periods);

        // Verifikasi SEMUA mata pelajaran pada SeedData memiliki contoh soal bergambar (.jpg lokal /quiz/img/)
        var subjectsWithoutImages = conn.Query(
            """
            SELECT s.name
            FROM subjects s
            WHERE NOT EXISTS (
                SELECT 1 FROM questions q
                WHERE q.subject_id = s.id AND q.image_url IS NOT NULL AND TRIM(q.image_url) <> ''
            )
            """).Select(r => r.S("name")).ToList();
        Assert.True(subjectsWithoutImages.Count == 0,
            "Semua mapel seed harus memiliki contoh soal bergambar. Kosong pada: " + string.Join(", ", subjectsWithoutImages));
    }

    [Fact]
    public void LevelRules_PromotesGradesAndGraduatesAcrossLevels()
    {
        var sd1 = QuizApp.Api.Services.LevelRules.ComputeNextPromotion("SD", 1);
        Assert.True(sd1.CanPromote);
        Assert.Equal("SD", sd1.NextLevel);
        Assert.Equal(2, sd1.NextGrade);
        Assert.False(sd1.ChangedLevel);

        var sd6 = QuizApp.Api.Services.LevelRules.ComputeNextPromotion("SD", 6);
        Assert.True(sd6.CanPromote);
        Assert.Equal("SMP", sd6.NextLevel);
        Assert.Equal(7, sd6.NextGrade);
        Assert.True(sd6.ChangedLevel);

        var smp9 = QuizApp.Api.Services.LevelRules.ComputeNextPromotion("SMP", 9);
        Assert.True(smp9.CanPromote);
        Assert.Equal("SMA", smp9.NextLevel);
        Assert.Equal(10, smp9.NextGrade);
        Assert.True(smp9.ChangedLevel);

        var sma12 = QuizApp.Api.Services.LevelRules.ComputeNextPromotion("SMA", 12);
        Assert.True(sma12.CanPromote);
        Assert.Equal("UMUM", sma12.NextLevel);
        Assert.Equal(0, sma12.NextGrade);
        Assert.True(sma12.ChangedLevel);

        var umum = QuizApp.Api.Services.LevelRules.ComputeNextPromotion("UMUM", 0);
        Assert.False(umum.CanPromote);
    }

    [Fact]
    public void Schema_MigratesLegacyUsersTableToSupportUmumAndKuliah_PreservingData()
    {
        var legacyPath = Path.Combine(Path.GetTempPath(), $"quizapp_legacy_{Guid.NewGuid():N}.db");
        try
        {
            var legacyDb = new Db(legacyPath);
            using (var conn = legacyDb.Open())
            {
                conn.Exec(
                    """
                    CREATE TABLE users (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        full_name TEXT NOT NULL,
                        phone TEXT NOT NULL,
                        email TEXT NOT NULL UNIQUE COLLATE NOCASE,
                        password_hash TEXT NOT NULL,
                        education_level TEXT NOT NULL CHECK (education_level IN ('SD','SMP','SMA')),
                        school_name TEXT NULL,
                        grade_level INTEGER NULL CHECK (grade_level IS NULL OR (grade_level BETWEEN 0 AND 12)),
                        homeroom_teacher TEXT NULL,
                        profile_completed INTEGER NOT NULL DEFAULT 0,
                        lives INTEGER NOT NULL DEFAULT 5 CHECK (lives BETWEEN 0 AND 5),
                        lives_updated_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now')),
                        created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ','now'))
                    );
                    INSERT INTO users (full_name, phone, email, password_hash, education_level, grade_level, profile_completed)
                    VALUES ('Siswa Lama', '081111111111', 'lama@example.com', 'hash', 'SD', 1, 1);
                    """);
            }

            Schema.Ensure(legacyDb);

            using (var conn = legacyDb.Open())
            {
                Assert.Equal(1, conn.Scalar<long>("SELECT COUNT(1) FROM users WHERE email='lama@example.com'"));
                conn.Exec(
                    """
                    INSERT INTO users (full_name, phone, email, password_hash, education_level, grade_level, profile_completed)
                    VALUES ('User Umum Baru', '082222222222', 'umum@example.com', 'hash', 'UMUM', 0, 1);
                    """);
                Assert.Equal(2, conn.Scalar<long>("SELECT COUNT(1) FROM users"));
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(legacyPath)) File.Delete(legacyPath);
            if (File.Exists(legacyPath + "-wal")) File.Delete(legacyPath + "-wal");
            if (File.Exists(legacyPath + "-shm")) File.Delete(legacyPath + "-shm");
        }
    }

    private long CountQuestions()
    {
        using var conn = _db.Open();
        return conn.Scalar<long>("SELECT COUNT(1) FROM questions");
    }
}
