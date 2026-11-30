using QuizApp.Api.Data;
using QuizApp.Api.Services;

namespace QuizApp.Tests;

public class Phase3QuizEngineTests : IDisposable
{
    private readonly string _tempDbPath;
    private readonly Db _db;

    public Phase3QuizEngineTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"quizapp_phase3_{Guid.NewGuid():N}.db");
        _db = new Db(_tempDbPath);
        Schema.Ensure(_db);
        DatabaseSeeder.Seed(_db);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_tempDbPath)) File.Delete(_tempDbPath);
        if (File.Exists(_tempDbPath + "-wal")) File.Delete(_tempDbPath + "-wal");
        if (File.Exists(_tempDbPath + "-shm")) File.Delete(_tempDbPath + "-shm");
    }

    [Fact]
    public void ShuffleMultipleChoice_PreservesAllOptions_RemapsCorrectIndex_AndRandomizes()
    {
        var original = new[] { "Akar", "Batang", "Daun", "Bunga" };
        var positionsSeen = new HashSet<int>();

        for (var seed = 1; seed <= 30; seed++)
        {
            var (shuffled, newIdx) = QuizEvaluatorService.ShuffleMultipleChoice(original, 0, new Random(seed));
            Assert.Equal(4, shuffled.Length);
            Assert.Equal("Akar", shuffled[newIdx]);
            Assert.Equal(original.OrderBy(x => x), shuffled.OrderBy(x => x));
            positionsSeen.Add(newIdx);
        }

        // Harus berpindah posisi lebih dari 1 indeks across 30 seeds
        Assert.True(positionsSeen.Count >= 3, "Opsi PG harus teracak posisinya.");
    }

    [Theory]
    [InlineData("Soekarno", "soekarno|ir soekarno", "standard", true, "exact")]
    [InlineData("Ir. Soekarno", "soekarno|ir soekarno", "standard", true, "exact")]
    [InlineData("fotosintessis", "fotosintesis", "standard", true, "near_match")]
    [InlineData("sukarno", "soekarno", "standard", true, "near_match")]
    [InlineData("jawaban ngawur", "fotosintesis", "standard", false, "wrong")]
    public void EvaluateEssay_Standard_SupportsExactAliasAndNearMatch(
        string answer, string key, string mode, bool expectedCorrect, string expectedMatchType)
    {
        var res = QuizEvaluatorService.EvaluateEssay(answer, key, mode);
        Assert.Equal(expectedCorrect, res.IsCorrect);
        Assert.Equal(expectedMatchType, res.MatchType);
    }

    [Fact]
    public void EvaluateEssay_KeywordMode_ScoresByKeywords()
    {
        var resFull = QuizEvaluatorService.EvaluateEssay(
            "Tumbuhan memerlukan cahaya matahari, air, dan klorofil di daun",
            "kw:cahaya|air|klorofil",
            "standard");
        Assert.True(resFull.IsCorrect);
        Assert.Equal("keyword", resFull.MatchType);
        Assert.Equal(1.0, resFull.ScoreRatio);

        var resWrong = QuizEvaluatorService.EvaluateEssay(
            "Hanya tanah saja",
            "kw:cahaya|air|klorofil",
            "standard");
        Assert.False(resWrong.IsCorrect);
    }

    [Theory]
    [InlineData("1/2", "1/2|0,5|setengah")]
    [InlineData("0,5", "1/2|0,5|setengah")]
    [InlineData("0.5", "1/2|0,5|setengah")]
    [InlineData("setengah", "1/2|0,5|setengah")]
    [InlineData("2/4", "1/2")]
    [InlineData("25cm2", "25 cm2")]
    [InlineData("25 cm^2", "25 cm2")]
    [InlineData("25 cm persegi", "25 cm2")]
    [InlineData("25 cm²", "25 cm2")]
    [InlineData("1.000", "1000")]
    [InlineData("x = 5", "5")]
    public void EvaluateEssay_MathPlainMode_AcceptsPlainTextWithoutMathNotation(string answer, string key)
    {
        var res = QuizEvaluatorService.EvaluateEssay(answer, key, "math_plain");
        Assert.True(res.IsCorrect, $"Jawaban '{answer}' seharusnya diterima untuk kunci '{key}' (actual: {res.MatchType})");
    }

    [Theory]
    [InlineData(10, 10, 1.0, 3)]
    [InlineData(9, 10, 0.9, 3)]
    [InlineData(7, 10, 0.7, 2)]
    [InlineData(4, 10, 0.4, 1)]
    [InlineData(0, 10, 0.0, 0)]
    public void CalculateStars_ReturnsExpectedStarRating(int correct, int total, double ratio, int expectedStars)
    {
        Assert.Equal(expectedStars, QuizEvaluatorService.CalculateStars(correct, total, ratio));
    }

    [Fact]
    public void HallOfFame_OrdersByTotalStarsDescThenTotalScoreDesc()
    {
        using var conn = _db.Open();
        var hash = PasswordHasher.Hash("123456");

        var u1 = conn.Insert(
            "INSERT INTO users (full_name, phone, email, password_hash, education_level, school_name, grade_level, homeroom_teacher, profile_completed) VALUES ('Andi', '08111111111', 'andi@sd.id', @h, 'SD', 'SDN 1', 4, 'Bu Ani', 1)",
            new { h = hash });
        var u2 = conn.Insert(
            "INSERT INTO users (full_name, phone, email, password_hash, education_level, school_name, grade_level, homeroom_teacher, profile_completed) VALUES ('Siti', '08222222222', 'siti@sd.id', @h, 'SD', 'SDN 1', 5, 'Bu Ani', 1)",
            new { h = hash });
        var u3 = conn.Insert(
            "INSERT INTO users (full_name, phone, email, password_hash, education_level, school_name, grade_level, homeroom_teacher, profile_completed) VALUES ('Budi', '08333333333', 'budi@sd.id', @h, 'SD', 'SDN 2', 4, 'Pak Ali', 1)",
            new { h = hash });

        var sdChapters = conn.Query(
            """
            SELECT ch.id, ch.subject_id
            FROM chapters ch
            JOIN subjects s ON s.id = ch.subject_id
            JOIN categories c ON c.id = s.category_id
            WHERE c.name = 'SD'
            LIMIT 2
            """);
        var ch1 = sdChapters[0].L("id");
        var sub1 = sdChapters[0].L("subject_id");
        var ch2 = sdChapters[1].L("id");
        var sub2 = sdChapters[1].L("subject_id");

        // Andi: 5 bintang total, skor 1500
        conn.Exec("INSERT INTO user_progress (user_id, subject_id, chapter_id, best_stars, best_score) VALUES (@u, @s, @c, 3, 900)", new { u = u1, s = sub1, c = ch1 });
        conn.Exec("INSERT INTO user_progress (user_id, subject_id, chapter_id, best_stars, best_score) VALUES (@u, @s, @c, 2, 600)", new { u = u1, s = sub2, c = ch2 });

        // Siti: 6 bintang total, skor 1400 -> harus rank #1 (bintang terbanyak menang)
        conn.Exec("INSERT INTO user_progress (user_id, subject_id, chapter_id, best_stars, best_score) VALUES (@u, @s, @c, 3, 700)", new { u = u2, s = sub1, c = ch1 });
        conn.Exec("INSERT INTO user_progress (user_id, subject_id, chapter_id, best_stars, best_score) VALUES (@u, @s, @c, 3, 700)", new { u = u2, s = sub2, c = ch2 });

        // Budi: 5 bintang total, skor 1800 -> harus rank #2 (sama bintang dengan Andi, tapi skor lebih tinggi)
        conn.Exec("INSERT INTO user_progress (user_id, subject_id, chapter_id, best_stars, best_score) VALUES (@u, @s, @c, 3, 1000)", new { u = u3, s = sub1, c = ch1 });
        conn.Exec("INSERT INTO user_progress (user_id, subject_id, chapter_id, best_stars, best_score) VALUES (@u, @s, @c, 2, 800)", new { u = u3, s = sub2, c = ch2 });

        var ranked = conn.Query(
            """
            SELECT u.full_name, SUM(up.best_stars) AS total_stars, SUM(up.best_score) AS total_score
            FROM users u
            JOIN user_progress up ON up.user_id = u.id
            WHERE u.education_level = 'SD'
            GROUP BY u.id
            ORDER BY total_stars DESC, total_score DESC
            """).Select(r => r.S("full_name")).ToArray();

        Assert.Equal(new[] { "Siti", "Budi", "Andi" }, ranked);
    }
}
