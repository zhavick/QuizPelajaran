namespace QuizApp.Api.Services;

/// <summary>
/// Mesin Penilaian 3 Lapis Duel Otak (Fase G3 & G4):
/// 1. Skor Pertandingan (Base 100 + Speed Bonus 0-50 + efek Mode Taktis 2x/Perisai/Ronde Sempurna)
/// 2. Elo Rating Kompetitif (K=32/24, anti win-trading friendly cap, anti bot-farming cap 1200)
/// 3. XP & Level Profil (tidak pernah turun)
/// </summary>
public static class EloRatingService
{
    public const int BaseCorrectPoints = 100;
    public const int MaxSpeedBonus = 50;
    public const int ShieldFallbackPoints = 50;
    public const int TacticalPerfectRoundBonus = 50;
    public const int MinRating = 100;

    public static (int BasePoints, int SpeedBonus, int TotalPoints) ComputeQuestionScore(
        bool isCorrect,
        int elapsedMs,
        int limitMs,
        bool doublePointsActive,
        bool shieldActive)
    {
        if (!isCorrect)
        {
            if (shieldActive)
                return (ShieldFallbackPoints, 0, ShieldFallbackPoints);
            return (0, 0, 0);
        }

        var safeLimit = Math.Max(1000, limitMs);
        var remaining = Math.Max(0, safeLimit - Math.Max(0, elapsedMs));
        var speedBonus = (int)Math.Floor(MaxSpeedBonus * (remaining / (double)safeLimit));
        speedBonus = Math.Clamp(speedBonus, 0, MaxSpeedBonus);

        var basePts = BaseCorrectPoints;
        if (doublePointsActive)
        {
            basePts *= 2;
            speedBonus *= 2;
        }
        return (basePts, speedBonus, basePts + speedBonus);
    }

    public static (int Delta1, int Delta2) ComputeEloDeltas(
        int rating1,
        int totalMatches1,
        int rating2,
        int totalMatches2,
        double score1, // 1.0 = P1 win, 0.5 = draw, 0.0 = P2 win
        bool isRanked,
        bool isBotOpponent,
        int botEloCap = 1200)
    {
        if (!isRanked)
            return (0, 0);

        var expected1 = 1.0 / (1.0 + Math.Pow(10.0, (rating2 - rating1) / 400.0));
        var expected2 = 1.0 - expected1;

        var k1 = isBotOpponent ? 10 : (totalMatches1 < 20 ? 32 : 24);
        var k2 = totalMatches2 < 20 ? 32 : 24;

        var d1 = (int)Math.Round(k1 * (score1 - expected1));
        var d2 = isBotOpponent ? 0 : (int)Math.Round(k2 * ((1.0 - score1) - expected2));

        // Anti-Bot-Farming: menang lawan Bot AI tidak bisa menaikkan Elo melampaui botEloCap (default 1200)
        if (isBotOpponent && d1 > 0)
        {
            if (rating1 >= botEloCap)
                d1 = 0;
            else if (rating1 + d1 > botEloCap)
                d1 = botEloCap - rating1;
        }

        // Lantai rating minimum 100
        if (rating1 + d1 < MinRating) d1 = MinRating - rating1;
        if (!isBotOpponent && rating2 + d2 < MinRating) d2 = MinRating - rating2;

        return (d1, d2);
    }

    public static int ComputeMatchXp(int outcome, int perfectRounds)
    {
        // outcome: 1 = Win, 0 = Draw, -1 = Loss
        var baseXp = outcome switch
        {
            > 0 => 60,
            0 => 35,
            _ => 20
        };
        return baseXp + Math.Max(0, perfectRounds) * 15;
    }

    public static int ComputeLevelFromXp(int totalXp)
    {
        var xp = Math.Max(0, totalXp);
        // Level 1: 0-99, Level 2: 100-249, Level 3: 250-449, dst.
        var lvl = 1;
        var needed = 100;
        var acc = 0;
        while (xp >= acc + needed && lvl < 100)
        {
            acc += needed;
            lvl++;
            needed += 50;
        }
        return lvl;
    }
}
