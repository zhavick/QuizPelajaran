using Microsoft.Data.Sqlite;
using QuizApp.Api.Data;

namespace QuizApp.Api.Services;

public sealed record ProTierProgress(
    string CurrentTier,
    string? NextTier,
    long EarnedStars,
    int TotalTargetStars,
    int AdvanceStarsRequired,
    int ExpertStarsRequired,
    int AdvanceThresholdPercent,
    int ExpertThresholdPercent,
    long TotalUmumQuestions,
    double ProgressPercent,
    long StarsToNextTier);

/// <summary>
/// Aturan baku tingkatan profesional Ilmu Umum (Beginner Pro -> Advance Pro -> Expert Pro),
/// pengali bintang untuk pilihan 30/50/70 soal, dan target kenaikan kelas otomatis hingga 98%.
/// </summary>
public static class ProTierService
{
    public static readonly int[] AllowedQuestionCounts = { 30, 50, 70 };

    public const string TierBeginner = "Beginner Pro";
    public const string TierAdvance = "Advance Pro";
    public const string TierExpert = "Expert Pro";

    public static int NormalizeQuestionCount(int? requested, int fallbackDefault)
    {
        if (requested.HasValue && AllowedQuestionCounts.Contains(requested.Value))
            return requested.Value;

        if (AllowedQuestionCounts.Contains(fallbackDefault))
            return fallbackDefault;

        return Math.Clamp(fallbackDefault, 5, 100);
    }

    /// <summary>
    /// Pengali pendapatan bintang berdasarkan pilihan jumlah soal:
    /// 30 soal = 1x (maks 3 bintang), 50 soal = 2x (maks 6 bintang), 70 soal = 3x (maks 9 bintang).
    /// </summary>
    public static int GetStarMultiplier(int requestedQuestionCount) => requestedQuestionCount switch
    {
        >= 70 => 3,
        >= 50 => 2,
        _ => 1
    };

    /// <summary>
    /// Mengambil batas waktu pengerjaan (detik) sesuai jenjang jumlah pertanyaan:
    /// 30 soal -> umum_time_limit_seconds (default 300 dtk / 5 menit),
    /// 50 soal -> umum_time_limit_50_seconds (default 480 dtk / 8 menit),
    /// 70 soal -> umum_time_limit_70_seconds (default 720 dtk / 12 menit).
    /// </summary>
    public static int GetTimeLimitSeconds(Db db, int requestedQuestionCount)
    {
        var (key, fallback) = requestedQuestionCount switch
        {
            >= 70 => ("umum_time_limit_70_seconds", 720),
            >= 50 => ("umum_time_limit_50_seconds", 480),
            _ => ("umum_time_limit_seconds", 300)
        };
        return Math.Clamp(AppSettingsService.GetInt(db, key, fallback), 0, 7200);
    }

    public static string FormatTimeLabel(int seconds)
    {
        if (seconds <= 0) return "Tanpa Batas Waktu";
        var m = seconds / 60;
        var s = seconds % 60;
        if (m <= 0) return $"{s} detik";
        return s > 0 ? $"{m} menit {s} detik" : $"{m} menit";
    }

    public static int TierRank(string? tier) => (tier ?? "").Trim() switch
    {
        TierExpert => 3,
        TierAdvance => 2,
        _ => 1
    };

    public static ProTierProgress ComputeProgress(Db db, SqliteConnection conn, long userId, SqliteTransaction? tx = null)
    {
        var totalUmumQuestions = conn.Scalar<long>(
            """
            SELECT COUNT(1)
            FROM questions q
            JOIN subjects s ON s.id = q.subject_id
            JOIN categories c ON c.id = s.category_id
            WHERE c.name = 'UMUM' AND s.is_active = 1
            """, null, tx);

        // Standar: 10 soal = 1 bintang penuh (1.200 soal = 120 bintang untuk 100%)
        var totalTargetStars = Math.Max(10, (int)Math.Ceiling(totalUmumQuestions / 10.0));
        var advancePct = Math.Clamp(AppSettingsService.GetInt(db, "umum_advance_threshold_percent", 49), 10, 90);
        var expertPct = Math.Clamp(AppSettingsService.GetInt(db, "umum_expert_threshold_percent", 98), Math.Min(advancePct + 1, 98), 98);

        var advanceReq = Math.Max(1, (int)Math.Ceiling(totalTargetStars * (advancePct / 100.0)));
        var expertReq = Math.Max(advanceReq + 1, (int)Math.Ceiling(totalTargetStars * (expertPct / 100.0)));

        var earnedStars = conn.Scalar<long>(
            """
            SELECT COALESCE(SUM(sc.stars_earned), 0)
            FROM scores sc
            JOIN subjects s ON s.id = sc.subject_id
            JOIN categories c ON c.id = s.category_id
            WHERE sc.user_id = @userId AND c.name = 'UMUM'
            """, new { userId }, tx);

        var savedTier = conn.Scalar<string>("SELECT COALESCE(pro_tier, 'Beginner Pro') FROM users WHERE id=@userId", new { userId }, tx) ?? TierBeginner;

        var computedTier = earnedStars >= expertReq
            ? TierExpert
            : (earnedStars >= advanceReq ? TierAdvance : TierBeginner);

        // Tingkat profesional tidak pernah turun jika user sudah pernah mencapainya
        var effectiveTier = TierRank(computedTier) >= TierRank(savedTier) ? computedTier : savedTier;

        string? nextTier = effectiveTier switch
        {
            TierBeginner => TierAdvance,
            TierAdvance => TierExpert,
            _ => null
        };

        long starsToNext = effectiveTier switch
        {
            TierBeginner => Math.Max(0, advanceReq - earnedStars),
            TierAdvance => Math.Max(0, expertReq - earnedStars),
            _ => 0
        };

        var pct = totalTargetStars > 0
            ? Math.Min(100.0, Math.Round(earnedStars * 100.0 / totalTargetStars, 1))
            : 0.0;

        return new ProTierProgress(
            CurrentTier: effectiveTier,
            NextTier: nextTier,
            EarnedStars: earnedStars,
            TotalTargetStars: totalTargetStars,
            AdvanceStarsRequired: advanceReq,
            ExpertStarsRequired: expertReq,
            AdvanceThresholdPercent: advancePct,
            ExpertThresholdPercent: expertPct,
            TotalUmumQuestions: totalUmumQuestions,
            ProgressPercent: pct,
            StarsToNextTier: starsToNext);
    }

    public static (bool Promoted, string PreviousTier, string CurrentTier, string? Message, ProTierProgress Progress) EvaluateAndPromote(
        Db db,
        SqliteConnection conn,
        SqliteTransaction tx,
        long userId,
        DateTime nowUtc)
    {
        var previousTier = conn.Scalar<string>("SELECT COALESCE(pro_tier, 'Beginner Pro') FROM users WHERE id=@userId", new { userId }, tx) ?? TierBeginner;
        var progress = ComputeProgress(db, conn, userId, tx);

        if (TierRank(progress.CurrentTier) > TierRank(previousTier))
        {
            var nowStr = LifeService.Format(nowUtc);
            conn.Exec("UPDATE users SET pro_tier=@tier WHERE id=@userId", new { tier = progress.CurrentTier, userId }, tx);
            conn.Exec(
                """
                INSERT INTO user_graduations (user_id, from_level, from_grade, to_level, to_grade, academic_year, note, graduated_at)
                VALUES (@userId, @fromTier, 0, @toTier, 0, 'PRO', @note, @nowStr)
                """,
                new
                {
                    userId,
                    fromTier = previousTier,
                    toTier = progress.CurrentTier,
                    note = $"Naik kelas otomatis Ilmu Umum ({progress.EarnedStars}/{progress.ExpertStarsRequired} bintang, {progress.ProgressPercent}%).",
                    nowStr
                }, tx);

            var msg = $"Selamat! Bintang kamu mencapai {progress.EarnedStars} ({progress.ProgressPercent}%) — kamu otomatis naik kelas dari {previousTier} ke {progress.CurrentTier}!";
            return (true, previousTier, progress.CurrentTier, msg, progress);
        }

        return (false, previousTier, progress.CurrentTier, null, progress);
    }
}
