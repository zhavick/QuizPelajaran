using System.Data.Common;
using QuizApp.Api.Data;

namespace QuizApp.Api.Services;

/// <summary>
/// Katalog & Evaluator Lencana Prestasi (Achievements) untuk Gamifikasi Duel Otak.
/// Terhubung langsung dengan item Avatar Builder yang terkunci (unlockables).
/// </summary>
public static class AchievementService
{
    public sealed record AchievementDef(string Code, string Title, string Description, string Icon);

    public static readonly AchievementDef[] Catalog =
    {
        new("FIRST_DUEL", "Langkah Pertama", "Menyelesaikan pertandingan Duel Otak pertama.", "⚔️"),
        new("FIRST_WIN", "Kemenangan Perdana", "Memenangkan pertandingan Duel Otak pertama.", "🏅"),
        new("UNSTOPPABLE_3", "Hat-Trick (3 Streak)", "Meraih 3 kemenangan Duel beruntun — membuka Visor Futuristik!", "🔥"),
        new("UNSTOPPABLE_5", "Tak Terbendung (5 Streak)", "Meraih 5 kemenangan Duel beruntun.", "⚡"),
        new("PERFECTIONIST", "Ronde Sempurna", "Menjawab benar 3/3 soal dalam satu ronde Duel.", "🎯"),
        new("TACTICIAN", "Ahli Taktik", "Memenangkan duel pada Mode Taktis menggunakan kartu strategi.", "🧠"),
        new("GOLD_DIVISION", "Divisi Gold", "Mencapai Rating Elo >= 1200 — membuka Mahkota & Bingkai Gold!", "👑"),
        new("GRANDMASTER", "Grandmaster Duel", "Mencapai Rating Elo >= 1800 — membuka Bingkai Grandmaster!", "💎"),
        new("SEASON_CHAMPION", "Juara Musiman Hall of Fame", "Masuk Top 3 pada arsip juara mingguan/bulanan Hall of Fame Duel.", "🏆")
    };

    public static List<string> EvaluateAndGrant(
        DbConnection conn,
        DbTransaction tx,
        long userId,
        string mode,
        bool won,
        int currentStreak,
        int perfectRoundsInMatch,
        int newRating,
        bool usedPowerup,
        DateTime nowUtc)
    {
        var existing = new HashSet<string>(
            conn.Query("SELECT achievement_code FROM user_achievements WHERE user_id=@userId", new { userId }, tx)
                .Select(r => r.S("achievement_code")),
            StringComparer.OrdinalIgnoreCase);

        var toGrant = new List<string>();
        void TryAdd(string code, bool condition)
        {
            if (condition && !existing.Contains(code))
            {
                existing.Add(code);
                toGrant.Add(code);
            }
        }

        TryAdd("FIRST_DUEL", true);
        TryAdd("FIRST_WIN", won);
        TryAdd("UNSTOPPABLE_3", currentStreak >= 3);
        TryAdd("UNSTOPPABLE_5", currentStreak >= 5);
        TryAdd("PERFECTIONIST", perfectRoundsInMatch >= 1);
        TryAdd("TACTICIAN", won && string.Equals(mode, "tactical", StringComparison.OrdinalIgnoreCase) && usedPowerup);
        TryAdd("GOLD_DIVISION", newRating >= 1200);
        TryAdd("GRANDMASTER", newRating >= 1800);

        if (toGrant.Count > 0)
        {
            var nowStr = LifeService.Format(nowUtc);
            foreach (var code in toGrant)
            {
                conn.Exec(
                    """
                    INSERT INTO user_achievements (user_id, achievement_code, unlocked_at)
                    VALUES (@userId, @code, @nowStr)
                    ON CONFLICT DO NOTHING
                    """,
                    new { userId, code, nowStr }, tx);
            }
        }

        return toGrant;
    }

    public static void GrantDirect(DbConnection conn, DbTransaction? tx, long userId, string code, DateTime nowUtc)
    {
        var nowStr = LifeService.Format(nowUtc);
        conn.Exec(
            """
            INSERT INTO user_achievements (user_id, achievement_code, unlocked_at)
            VALUES (@userId, @code, @nowStr)
            ON CONFLICT DO NOTHING
            """,
            new { userId, code, nowStr }, tx);
    }

    public static List<object> GetUserCatalog(DbConnection conn, long userId)
    {
        var unlocked = conn.Query(
                "SELECT achievement_code, unlocked_at FROM user_achievements WHERE user_id=@userId",
                new { userId })
            .ToDictionary(r => r.S("achievement_code"), r => r.S("unlocked_at"), StringComparer.OrdinalIgnoreCase);

        return Catalog.Select(a => (object)new
        {
            a.Code,
            a.Title,
            a.Description,
            a.Icon,
            unlocked = unlocked.ContainsKey(a.Code),
            unlockedAt = unlocked.TryGetValue(a.Code, out var dt) ? dt : null
        }).ToList();
    }
}
