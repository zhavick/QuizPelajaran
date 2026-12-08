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
            new[]
            {
                "app_settings", "audit_logs", "categories", "chapters",
                "duel_answers", "duel_hall_of_fame_seasons", "duel_matches",
                "duel_matchmaking_queue", "duel_question_states", "duel_rounds",
                "friendships", "questions", "scores", "subjects",
                "user_achievements", "user_graduations", "user_progress", "users"
            },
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
    public void ProTierService_MultiplierAndAutoPromotion_Reaches98Percent()
    {
        Assert.Equal(1, QuizApp.Api.Services.ProTierService.GetStarMultiplier(30));
        Assert.Equal(2, QuizApp.Api.Services.ProTierService.GetStarMultiplier(50));
        Assert.Equal(3, QuizApp.Api.Services.ProTierService.GetStarMultiplier(70));

        DatabaseSeeder.Seed(_db);
        using var conn = _db.Open();
        var umumCatId = conn.Scalar<long>("SELECT id FROM categories WHERE name='UMUM'");
        var subId = conn.Insert("INSERT INTO subjects (category_id, name, essay_mode, pg_count, essay_count, is_active) VALUES (@c, 'Test Pro', 'standard', 30, 0, 1)", new { c = umumCatId });
        var chId = conn.Insert("INSERT INTO chapters (subject_id, semester, semester_period, chapter_number, title, is_active) VALUES (@s, 1, 'early_mid', 1, 'Bab 1', 1)", new { s = subId });

        // Isi 100 soal -> target total 100% = 10 bintang, Advance 49% = 5 bintang, Expert 98% = 10 bintang
        for (var i = 1; i <= 100; i++)
        {
            conn.Exec("INSERT INTO questions (subject_id, chapter_id, type, question_text, options_json, answer_key, points, difficulty) VALUES (@s, @ch, 'multiple_choice', @t, '[\"A\",\"B\",\"C\",\"D\"]', '0', 100, 'professional')",
                new { s = subId, ch = chId, t = $"Soal Pro {i}" });
        }

        var uid = conn.Insert(
            "INSERT INTO users (full_name, phone, email, password_hash, education_level, grade_level, profile_completed, pro_tier) VALUES ('Pro User', '0819000111', 'pro@test.local', 'h', 'UMUM', 0, 1, 'Beginner Pro')");

        var p0 = QuizApp.Api.Services.ProTierService.ComputeProgress(_db, conn, uid);
        Assert.Equal("Beginner Pro", p0.CurrentTier);
        Assert.Equal("Advance Pro", p0.NextTier);
        Assert.Equal(98, p0.ExpertThresholdPercent);
        Assert.Equal(5, p0.AdvanceStarsRequired);
        Assert.Equal(10, p0.ExpertStarsRequired);

        // Tambah 6 bintang (misal 1 sesi 50 soal 2x bintang) -> otomatis naik ke Advance Pro!
        using (var tx = conn.BeginTransaction())
        {
            conn.Exec("INSERT INTO scores (user_id, subject_id, chapter_id, player_name, total_score, stars_earned, correct_pg, correct_essay) VALUES (@u, @s, @ch, 'Pro User', 5000, 6, 48, 0)",
                new { u = uid, s = subId, ch = chId }, tx);
            var promo1 = QuizApp.Api.Services.ProTierService.EvaluateAndPromote(_db, conn, tx, uid, DateTime.UtcNow);
            tx.Commit();
            Assert.True(promo1.Promoted);
            Assert.Equal("Beginner Pro", promo1.PreviousTier);
            Assert.Equal("Advance Pro", promo1.CurrentTier);
        }

        // Tambah 9 bintang lagi (total 15 >= 10, melampaui 98%) -> otomatis naik ke Expert Pro!
        using (var tx = conn.BeginTransaction())
        {
            conn.Exec("INSERT INTO scores (user_id, subject_id, chapter_id, player_name, total_score, stars_earned, correct_pg, correct_essay) VALUES (@u, @s, @ch, 'Pro User', 7000, 9, 68, 0)",
                new { u = uid, s = subId, ch = chId }, tx);
            var promo2 = QuizApp.Api.Services.ProTierService.EvaluateAndPromote(_db, conn, tx, uid, DateTime.UtcNow);
            tx.Commit();
            Assert.True(promo2.Promoted);
            Assert.Equal("Advance Pro", promo2.PreviousTier);
            Assert.Equal("Expert Pro", promo2.CurrentTier);
            Assert.Null(promo2.Progress.NextTier);
        }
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
