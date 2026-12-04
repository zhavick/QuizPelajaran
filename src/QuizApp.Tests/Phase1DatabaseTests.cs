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
            new[] { "app_settings", "audit_logs", "categories", "chapters", "questions", "scores", "subjects", "user_progress", "users" },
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

    private long CountQuestions()
    {
        using var conn = _db.Open();
        return conn.Scalar<long>("SELECT COUNT(1) FROM questions");
    }
}
