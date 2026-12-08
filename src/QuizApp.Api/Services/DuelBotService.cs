using System.Data.Common;
using System.Text.Json;
using QuizApp.Api.Data;
using QuizApp.Api.Models;

namespace QuizApp.Api.Services;

/// <summary>
/// Persona Bot AI adaptif untuk Duel Otak (latihan langsung maupun fallback Matchmaking acak).
/// Selalu mencatat jawaban dengan player_slot = 2 dan user_id = NULL agar 100% aman FK di PostgreSQL.
/// </summary>
public static class DuelBotService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly (string Name, string PresetId, int BaseRating, double BaseAccuracy)[] Personas =
    {
        ("Bot Nadia", "av_02", 950, 0.56),
        ("Bot Dimas", "av_01", 1000, 0.60),
        ("Bot Prof. Bima", "av_03", 1120, 0.68),
        ("Bot Rara Taktis", "av_04", 1180, 0.72),
        ("Bot Arya Penjelajah", "av_05", 1040, 0.62),
        ("Bot Kartika", "av_06", 1080, 0.65),
        ("Bot Detektif Rian", "av_07", 1220, 0.75),
        ("Bot Lala Kreatif", "av_08", 980, 0.58),
        ("Bot Bagas", "av_09", 1150, 0.70),
        ("Bot Robo-Q", "av_12", 1260, 0.78)
    };

    public static BotProfile PickForRating(int playerRating)
    {
        var rng = Random.Shared;
        var candidates = Personas
            .OrderBy(p => Math.Abs(p.BaseRating - playerRating))
            .Take(4)
            .ToArray();
        var picked = candidates[rng.Next(candidates.Length)];
        var jitter = rng.Next(-35, 36);
        var rating = Math.Max(850, picked.BaseRating + jitter);
        var acc = Math.Clamp(picked.BaseAccuracy + (playerRating - 1000) * 0.00025, 0.52, 0.82);

        return new BotProfile(
            Name: picked.Name,
            AvatarId: picked.PresetId,
            AvatarConfig: AvatarBuilderService.GetPresetConfig(picked.PresetId),
            Rating: rating,
            Accuracy: Math.Round(acc, 2));
    }

    public static string SerializeBot(BotProfile bot) => JsonSerializer.Serialize(bot, JsonOpts);

    public static BotProfile? DeserializeBot(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<BotProfile>(json, JsonOpts); }
        catch { return null; }
    }

    public static long ChooseCategory(long[] offeredSubjectIds)
    {
        if (offeredSubjectIds.Length == 0) return 0;
        return offeredSubjectIds[Random.Shared.Next(offeredSubjectIds.Length)];
    }

    /// <summary>
    /// Mengisi jawaban Bot AI untuk 1 ronde secara deterministik-realistis dalam transaksi PostgreSQL/SQLite.
    /// </summary>
    public static (int ScoreAdded, int CorrectAdded, long MsAdded, bool IsPerfect) SimulateRoundAnswers(
        DbConnection conn,
        DbTransaction tx,
        long matchId,
        int roundNumber,
        long[] questionIds,
        int secondsPerQuestion,
        string mode,
        BotProfile bot,
        DateTime nowUtc)
    {
        var rng = Random.Shared;
        var limitMs = Math.Max(5000, secondsPerQuestion * 1000);
        var nowStr = LifeService.Format(nowUtc);

        var scoreAdded = 0;
        var correctAdded = 0;
        long msAdded = 0;

        foreach (var qId in questionIds)
        {
            var existing = conn.Scalar<long>(
                "SELECT COUNT(1) FROM duel_answers WHERE match_id=@matchId AND round_number=@roundNumber AND player_slot=2 AND question_id=@qId",
                new { matchId, roundNumber, qId }, tx);
            if (existing > 0) continue;

            var qRow = conn.QueryOne("SELECT answer_key FROM questions WHERE id=@qId", new { qId }, tx);
            var origCorrect = int.TryParse(qRow?.S("answer_key"), out var parsed) ? parsed : 0;

            var isCorrect = rng.NextDouble() < bot.Accuracy;
            var elapsedMs = rng.Next(2800, Math.Max(4500, (int)(limitMs * 0.78)));
            var chosenOrig = isCorrect
                ? origCorrect
                : (origCorrect + rng.Next(1, 4)) % 4;

            var (basePts, speedBonus, totalPts) = EloRatingService.ComputeQuestionScore(
                isCorrect, elapsedMs, limitMs, doublePointsActive: false, shieldActive: false);

            conn.Exec(
                """
                INSERT INTO duel_answers
                    (match_id, round_number, player_slot, user_id, question_id, selected_option_index, original_option_index,
                     is_correct, base_points, speed_bonus, points_awarded, elapsed_ms, powerup_used, answered_at)
                VALUES
                    (@matchId, @roundNumber, 2, NULL, @qId, @chosenOrig, @chosenOrig,
                     @isCorrectInt, @basePts, @speedBonus, @totalPts, @elapsedMs, NULL, @nowStr)
                """,
                new
                {
                    matchId,
                    roundNumber,
                    qId,
                    chosenOrig,
                    isCorrectInt = isCorrect ? 1 : 0,
                    basePts,
                    speedBonus,
                    totalPts,
                    elapsedMs,
                    nowStr
                }, tx);

            scoreAdded += totalPts;
            if (isCorrect) correctAdded++;
            msAdded += elapsedMs;
        }

        var isPerfect = questionIds.Length > 0 && correctAdded == questionIds.Length;
        if (isPerfect && string.Equals(mode, "tactical", StringComparison.OrdinalIgnoreCase))
            scoreAdded += EloRatingService.TacticalPerfectRoundBonus;

        conn.Exec(
            "UPDATE duel_rounds SET p2_completed=1, p2_perfect=@isPerfectInt WHERE match_id=@matchId AND round_number=@roundNumber",
            new { isPerfectInt = isPerfect ? 1 : 0, matchId, roundNumber }, tx);

        conn.Exec(
            "UPDATE duel_matches SET p2_score = p2_score + @scoreAdded, p2_correct = p2_correct + @correctAdded, p2_total_ms = p2_total_ms + @msAdded WHERE id=@matchId",
            new { scoreAdded, correctAdded, msAdded, matchId }, tx);

        return (scoreAdded, correctAdded, msAdded, isPerfect);
    }
}
