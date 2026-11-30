using System.Globalization;
using Microsoft.Data.Sqlite;
using QuizApp.Api.Data;

namespace QuizApp.Api.Services;

public sealed record LifeStatus(
    int CurrentLives,
    int MaxLives,
    int RecoverableLives,
    int? NextLifeInSeconds,
    int? FullInSeconds);

/// <summary>
/// Sistem 5 Nyawa Global (Master Plan 3.D.1):
/// - Penuh kembali setelah 5 jam.
/// - Di bawah 5 jam: pulih proporsional 1 nyawa per 60 menit (sisa menit tidak hangus).
/// - Semua perhitungan memakai waktu UTC server (anti manipulasi jam perangkat).
/// </summary>
public static class LifeService
{
    public const int MaxLives = 5;
    public static readonly TimeSpan PerLife = TimeSpan.FromMinutes(60);
    public static readonly TimeSpan FullRecovery = TimeSpan.FromHours(5);

    /// <summary>Perhitungan murni (mudah diuji): berapa nyawa yang bisa diklaim pada waktu <paramref name="now"/>.</summary>
    public static LifeStatus Compute(int lives, DateTime anchorUtc, DateTime nowUtc)
    {
        lives = Math.Clamp(lives, 0, MaxLives);
        if (lives >= MaxLives) return new LifeStatus(MaxLives, MaxLives, 0, null, null);

        var elapsed = nowUtc - anchorUtc;
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;

        var missing = MaxLives - lives;
        int recoverable = elapsed >= FullRecovery
            ? missing
            : Math.Min(missing, (int)Math.Floor(elapsed.TotalMinutes / PerLife.TotalMinutes));

        int? nextIn = null, fullIn = null;
        if (lives + recoverable < MaxLives)
        {
            var intoCurrent = elapsed - TimeSpan.FromTicks(PerLife.Ticks * recoverable);
            nextIn = (int)Math.Ceiling((PerLife - intoCurrent).TotalSeconds);
            var untilFullByRate = TimeSpan.FromTicks(PerLife.Ticks * missing) - elapsed;
            var untilFullByCap = FullRecovery - elapsed;
            var until = untilFullByRate < untilFullByCap ? untilFullByRate : untilFullByCap;
            fullIn = (int)Math.Ceiling(Math.Max(0, until.TotalSeconds));
        }
        return new LifeStatus(lives, MaxLives, recoverable, nextIn, fullIn);
    }

    /// <summary>Menerapkan klaim/top-up: mengembalikan (nyawa baru, anchor baru).</summary>
    public static (int Lives, DateTime Anchor) ApplyTopUp(int lives, DateTime anchorUtc, DateTime nowUtc)
    {
        var st = Compute(lives, anchorUtc, nowUtc);
        if (st.RecoverableLives == 0) return (st.CurrentLives, anchorUtc);
        var newLives = st.CurrentLives + st.RecoverableLives;
        if (newLives >= MaxLives) return (MaxLives, nowUtc);
        return (newLives, anchorUtc.Add(TimeSpan.FromTicks(PerLife.Ticks * st.RecoverableLives)));
    }

    /// <summary>Mengurangi 1 nyawa. Jika sebelumnya penuh, jam pemulihan mulai dari sekarang.</summary>
    public static (int Lives, DateTime Anchor) ApplyLoss(int lives, DateTime anchorUtc, DateTime nowUtc)
    {
        if (lives <= 0) return (0, anchorUtc);
        if (lives >= MaxLives) return (MaxLives - 1, nowUtc);
        return (lives - 1, anchorUtc);
    }

    public static string Format(DateTime utc) => utc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    public static DateTime Parse(string s)
        => DateTime.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

    // ---------- Helper basis data ----------

    public static LifeStatus Get(SqliteConnection conn, long userId, DateTime nowUtc)
    {
        var row = conn.QueryOne("SELECT lives, lives_updated_at FROM users WHERE id=@id", new { id = userId })
                  ?? throw new InvalidOperationException("User tidak ditemukan");
        return Compute(row.I("lives"), Parse(row.S("lives_updated_at")), nowUtc);
    }

    public static LifeStatus TopUp(SqliteConnection conn, long userId, DateTime nowUtc)
    {
        var row = conn.QueryOne("SELECT lives, lives_updated_at FROM users WHERE id=@id", new { id = userId })
                  ?? throw new InvalidOperationException("User tidak ditemukan");
        var (lives, anchor) = ApplyTopUp(row.I("lives"), Parse(row.S("lives_updated_at")), nowUtc);
        conn.Exec("UPDATE users SET lives=@lives, lives_updated_at=@anchor WHERE id=@id",
            new { lives, anchor = Format(anchor), id = userId });
        return Compute(lives, anchor, nowUtc);
    }

    public static LifeStatus LoseOne(SqliteConnection conn, long userId, DateTime nowUtc)
    {
        var row = conn.QueryOne("SELECT lives, lives_updated_at FROM users WHERE id=@id", new { id = userId })
                  ?? throw new InvalidOperationException("User tidak ditemukan");
        var (lives, anchor) = ApplyLoss(row.I("lives"), Parse(row.S("lives_updated_at")), nowUtc);
        conn.Exec("UPDATE users SET lives=@lives, lives_updated_at=@anchor WHERE id=@id",
            new { lives, anchor = Format(anchor), id = userId });
        return Compute(lives, anchor, nowUtc);
    }
}
