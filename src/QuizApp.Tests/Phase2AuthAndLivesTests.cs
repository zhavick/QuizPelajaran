using QuizApp.Api.Data;
using QuizApp.Api.Services;

namespace QuizApp.Tests;

public class Phase2AuthAndLivesTests : IDisposable
{
    private readonly string _tempDbPath;
    private readonly Db _db;

    public Phase2AuthAndLivesTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"quizapp_phase2_{Guid.NewGuid():N}.db");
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
    public void PasswordHasher_HashesAndVerifiesCorrectly()
    {
        var hash = PasswordHasher.Hash("rahasia123");
        Assert.NotEqual("rahasia123", hash);
        Assert.True(PasswordHasher.Verify("rahasia123", hash));
        Assert.False(PasswordHasher.Verify("salah123", hash));
    }

    [Fact]
    public void TokenService_IssuesValidatesAndRejectsTamperedOrExpired()
    {
        var key = new byte[32];
        Random.Shared.NextBytes(key);
        var tokens = new TokenService(key);

        var t0 = new DateTimeOffset(2026, 11, 30, 1, 0, 0, TimeSpan.Zero);
        var token = tokens.Issue("student", 42, t0);

        var ok = tokens.Validate(token, t0.AddHours(1));
        Assert.NotNull(ok);
        Assert.Equal("student", ok.Value.Role);
        Assert.Equal(42, ok.Value.Id);

        // Tampered token rejected
        Assert.Null(tokens.Validate(token + "x", t0.AddHours(1)));

        // Expired token rejected (> 30 days)
        Assert.Null(tokens.Validate(token, t0.AddDays(31)));
    }

    [Theory]
    [InlineData("SMP", 1, "SD", true)]
    [InlineData("SMA", 6, "SD", true)]
    [InlineData("SD", 7, "SMP", true)]
    [InlineData("SD", 10, "SMA", true)]
    [InlineData("SMP", 12, "SMA", true)]
    [InlineData("SD", 4, "SD", false)]
    [InlineData("SMP", 8, "SMP", false)]
    [InlineData("SMA", 11, "SMA", false)]
    public void LevelRules_Reconcile_AutoAdjustsLevelByGrade(
        string initialLevel, int grade, string expectedLevel, bool expectedAdjusted)
    {
        var (level, adjusted, msg) = LevelRules.Reconcile(initialLevel, grade);
        Assert.Equal(expectedLevel, level);
        Assert.Equal(expectedAdjusted, adjusted);
        if (expectedAdjusted)
            Assert.False(string.IsNullOrWhiteSpace(msg));
        else
            Assert.Null(msg);
    }

    [Fact]
    public void LifeService_ProportionalBelow5Hours_AndFullAt5Hours()
    {
        var t0 = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
        var nowStr = LifeService.Format(t0);

        long userId;
        using (var conn = _db.Open())
        {
            userId = conn.Insert(
                """
                INSERT INTO users (full_name, phone, email, password_hash, education_level, profile_completed, lives, lives_updated_at, created_at)
                VALUES ('Budi', '08123456789', 'budi@sd.id', @h, 'SD', 1, 5, @t, @t)
                """,
                new { h = PasswordHasher.Hash("123456"), t = nowStr });

            // Habiskan 4 nyawa -> sisa 1 nyawa
            for (var i = 0; i < 4; i++)
                LifeService.LoseOne(conn, userId, t0);

            var afterLoss = LifeService.Get(conn, userId, t0);
            Assert.Equal(1, afterLoss.CurrentLives);
            Assert.Equal(0, afterLoss.RecoverableLives);

            // Simulasi 2 jam 30 menit (< 5 jam) -> pulih tepat +2 nyawa, sisa 30 menit (1800 dtk)
            var t2h30 = t0.AddHours(2).AddMinutes(30);
            var statusBeforeTopUp = LifeService.Get(conn, userId, t2h30);
            Assert.Equal(1, statusBeforeTopUp.CurrentLives);
            Assert.Equal(2, statusBeforeTopUp.RecoverableLives);
            Assert.Equal(1800, statusBeforeTopUp.NextLifeInSeconds);

            var afterPartialTopUp = LifeService.TopUp(conn, userId, t2h30);
            Assert.Equal(3, afterPartialTopUp.CurrentLives);
            Assert.Equal(0, afterPartialTopUp.RecoverableLives);
            Assert.Equal(1800, afterPartialTopUp.NextLifeInSeconds);

            // Simulasi >= 5 jam dari anchor -> langsung full 5 nyawa
            var tAfter5h = t2h30.AddHours(5);
            var afterFullTopUp = LifeService.TopUp(conn, userId, tAfter5h);
            Assert.Equal(5, afterFullTopUp.CurrentLives);
            Assert.Equal(0, afterFullTopUp.RecoverableLives);
            Assert.Null(afterFullTopUp.NextLifeInSeconds);
            Assert.Null(afterFullTopUp.FullInSeconds);
        }
    }

    [Fact]
    public void AuthHelper_ValidatesEmailAndPhone()
    {
        Assert.True(AuthHelper.IsValidEmail("siswa@sekolah.sch.id"));
        Assert.False(AuthHelper.IsValidEmail("bukan-email"));

        var norm = AuthHelper.NormalizePhone("0812-3456-7890");
        Assert.Equal("081234567890", norm);
        Assert.True(AuthHelper.IsValidPhone(norm));
        Assert.False(AuthHelper.IsValidPhone("123"));
    }
}
