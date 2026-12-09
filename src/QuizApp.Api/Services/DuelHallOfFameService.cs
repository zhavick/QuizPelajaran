using System.Data.Common;
using System.Globalization;
using QuizApp.Api.Data;

namespace QuizApp.Api.Services;

/// <summary>
/// Fase G5: Mesin Modul Hall of Fame Khusus Duel Otak / Quiz Duel.
/// Terpisah 100% dari Hall of Fame Sekolah (/quiz/api/hall-of-fame).
/// Mendukung 5 kategori (elo, classic, tactical, streak, friends) x 3 periode (all, weekly, monthly),
/// kalkulasi myStanding (posisi & jarak ke peringkat atas), serta arsip legenda musiman idempoten.
/// </summary>
public static class DuelHallOfFameService
{
    public static readonly string[] ValidCategories = { "elo", "classic", "tactical", "streak", "friends" };
    public static readonly string[] ValidPeriods = { "all", "weekly", "monthly" };
    public static readonly string[] ArchiveCategories = { "elo", "classic", "tactical", "streak" };

    public sealed record HofEntry(
        int Rank,
        long UserId,
        string FullName,
        string AvatarId,
        Models.AvatarConfig AvatarConfig,
        string ProTier,
        string Division,
        int DuelRating,
        int PeakDuelRating,
        int DuelLevel,
        int Wins,
        int Losses,
        int Draws,
        double WinRatePercent,
        int BestStreak,
        int PerfectRounds,
        int TotalScore,
        int RatingDelta,
        int PrimaryMetric,
        string PrimaryMetricLabel,
        bool IsMe);

    public static object GetLeaderboard(
        Db db,
        long currentUserId,
        string? category,
        string? period,
        int limit,
        DateTime nowUtc)
    {
        var cat = NormalizeCategory(category);
        var per = NormalizePeriod(period);
        var take = Math.Clamp(limit <= 0 ? 50 : limit, 1, 100);
        var allowStudents = AppSettingsService.GetBool(db, "duel_allow_students", false);

        DateTime? sinceUtc = per switch
        {
            "weekly" => nowUtc.AddDays(-7),
            "monthly" => nowUtc.AddDays(-30),
            _ => null
        };

        using var conn = db.Open();
        var ranked = ComputeRankedEntries(conn, currentUserId, cat, per, sinceUtc, untilUtc: null, allowStudents);

        var topEntries = ranked.Take(take).Select(ToDto).ToList();
        var myEntry = ranked.FirstOrDefault(e => e.UserId == currentUserId);
        object myStanding;
        if (myEntry != null)
        {
            var above = myEntry.Rank > 1 ? ranked[myEntry.Rank - 2] : null;
            var gap = above != null ? Math.Max(0, above.PrimaryMetric - myEntry.PrimaryMetric) : 0;
            myStanding = new
            {
                ranked = true,
                rank = myEntry.Rank,
                totalRanked = ranked.Count,
                myMetric = myEntry.PrimaryMetric,
                primaryMetricLabel = myEntry.PrimaryMetricLabel,
                gapToNextRank = gap,
                nextRankPlayerName = above?.FullName,
                isTop3 = myEntry.Rank <= 3,
                isTop10 = myEntry.Rank <= 10,
                entry = ToDto(myEntry)
            };
        }
        else
        {
            myStanding = new
            {
                ranked = false,
                rank = (int?)null,
                totalRanked = ranked.Count,
                myMetric = 0,
                primaryMetricLabel = GetMetricLabel(cat, per),
                gapToNextRank = ranked.Count > 0 ? Math.Max(1, ranked[^1].PrimaryMetric) : 0,
                nextRankPlayerName = ranked.Count > 0 ? ranked[^1].FullName : null,
                isTop3 = false,
                isTop10 = false,
                entry = (object?)null
            };
        }

        return new
        {
            category = cat,
            categoryTitle = GetCategoryTitle(cat),
            period = per,
            periodLabel = GetPeriodLabel(per),
            since = sinceUtc.HasValue ? LifeService.Format(sinceUtc.Value) : null,
            totalRanked = ranked.Count,
            podium = ranked.Take(3).Select(ToDto).ToList(),
            entries = topEntries,
            myStanding
        };
    }

    public static object GetMySummary(Db db, Dictionary<string, object?> userRow, DateTime nowUtc)
    {
        var userId = userRow.L("id");
        var allowStudents = AppSettingsService.GetBool(db, "duel_allow_students", false);

        using var conn = db.Open();
        var rankings = new Dictionary<string, object>();
        foreach (var cat in ValidCategories)
        {
            var list = ComputeRankedEntries(conn, userId, cat, "all", sinceUtc: null, untilUtc: null, allowStudents);
            var me = list.FirstOrDefault(e => e.UserId == userId);
            var above = me != null && me.Rank > 1 ? list[me.Rank - 2] : null;
            rankings[cat] = new
            {
                category = cat,
                title = GetCategoryTitle(cat),
                rank = me?.Rank,
                totalRanked = list.Count,
                primaryMetric = me?.PrimaryMetric ?? 0,
                primaryMetricLabel = GetMetricLabel(cat, "all"),
                gapToNextRank = (me != null && above != null) ? Math.Max(0, above.PrimaryMetric - me.PrimaryMetric) : 0,
                isTop3 = me != null && me.Rank <= 3,
                isTop10 = me != null && me.Rank <= 10
            };
        }

        var trophies = conn.Query(
            """
            SELECT season_key, period_type, category, rank_pos, metric_value, wins, losses, draws, division, archived_at
            FROM duel_hall_of_fame_seasons
            WHERE user_id = @userId
            ORDER BY archived_at DESC, id DESC
            LIMIT 30
            """,
            new { userId })
            .Select(r => (object)new
            {
                seasonKey = r.S("season_key"),
                periodType = r.S("period_type"),
                category = r.S("category"),
                categoryTitle = GetCategoryTitle(r.S("category")),
                rankPos = r.I("rank_pos"),
                metricValue = r.I("metric_value"),
                wins = r.I("wins"),
                losses = r.I("losses"),
                draws = r.I("draws"),
                division = r.S("division"),
                archivedAt = r.S("archived_at")
            })
            .ToList();

        var rating = userRow.I("duel_rating") > 0 ? userRow.I("duel_rating") : 1000;
        var peakRating = Math.Max(rating, userRow.I("peak_duel_rating"));
        var wins = userRow.I("duel_wins");
        var losses = userRow.I("duel_losses");
        var draws = userRow.I("duel_draws");
        var totalMatches = wins + losses + draws;

        return new
        {
            userId,
            fullName = userRow.S("full_name"),
            avatarId = string.IsNullOrWhiteSpace(userRow.SN("avatar_id")) ? "av_01" : userRow.S("avatar_id"),
            avatarConfig = AvatarBuilderService.ParseOrDefault(userRow.SN("avatar_id"), userRow.SN("avatar_config_json")),
            proTier = userRow.S("pro_tier"),
            duelRating = rating,
            peakDuelRating = peakRating,
            division = AvatarBuilderService.GetDivision(rating),
            duelLevel = Math.Max(1, userRow.I("duel_level")),
            duelXp = userRow.I("duel_xp"),
            wins,
            losses,
            draws,
            winRatePercent = totalMatches > 0 ? Math.Round(wins * 100.0 / totalMatches, 1) : 0.0,
            classicWins = userRow.I("duel_classic_wins"),
            tacticalWins = userRow.I("duel_tactical_wins"),
            currentStreak = userRow.I("duel_streak"),
            bestStreak = userRow.I("duel_best_streak"),
            perfectRounds = userRow.I("duel_perfect_rounds"),
            rankings,
            seasonalTrophies = trophies
        };
    }

    public static object GetSeasons(Db db, string? periodType, int limit)
    {
        var pType = string.IsNullOrWhiteSpace(periodType) ? null : periodType.Trim().ToLowerInvariant();
        if (pType != null && pType is not ("weekly" or "monthly"))
            pType = null;
        var takeSeasons = Math.Clamp(limit <= 0 ? 12 : limit, 1, 50);

        using var conn = db.Open();
        var whereSql = pType != null ? "WHERE period_type = @pType" : "";
        var seasonHeaders = conn.Query(
            $"""
            SELECT season_key, period_type, MAX(archived_at) AS archived_at
            FROM duel_hall_of_fame_seasons
            {whereSql}
            GROUP BY season_key, period_type
            ORDER BY MAX(archived_at) DESC, season_key DESC
            LIMIT @takeSeasons
            """,
            new { pType, takeSeasons });

        var seasons = new List<object>();
        foreach (var sh in seasonHeaders)
        {
            var sKey = sh.S("season_key");
            var pt = sh.S("period_type");
            var rows = conn.Query(
                """
                SELECT *
                FROM duel_hall_of_fame_seasons
                WHERE season_key = @sKey AND period_type = @pt
                ORDER BY category ASC, rank_pos ASC
                """,
                new { sKey, pt });

            var byCat = new Dictionary<string, List<object>>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in ArchiveCategories)
                byCat[c] = new List<object>();

            foreach (var r in rows)
            {
                var cat = r.S("category");
                if (!byCat.TryGetValue(cat, out var bucket))
                {
                    bucket = new List<object>();
                    byCat[cat] = bucket;
                }
                var avId = string.IsNullOrWhiteSpace(r.SN("avatar_id")) ? "av_01" : r.S("avatar_id");
                bucket.Add(new
                {
                    rankPos = r.I("rank_pos"),
                    userId = r.TryGetValue("user_id", out var uv) && uv != null ? (long?)Convert.ToInt64(uv) : null,
                    playerName = r.S("player_name"),
                    avatarId = avId,
                    avatarConfig = AvatarBuilderService.ParseOrDefault(avId, r.SN("avatar_config_json")),
                    proTier = r.S("pro_tier"),
                    division = r.S("division"),
                    metricValue = r.I("metric_value"),
                    wins = r.I("wins"),
                    losses = r.I("losses"),
                    draws = r.I("draws"),
                    archivedAt = r.S("archived_at")
                });
            }

            seasons.Add(new
            {
                seasonKey = sKey,
                periodType = pt,
                archivedAt = sh.S("archived_at"),
                categories = byCat
            });
        }

        return new
        {
            periodType = pType ?? "all",
            seasons
        };
    }

    /// <summary>
    /// Mengarsipkan Top 3 per kategori (elo, classic, tactical, streak) secara idempoten ke duel_hall_of_fame_seasons
    /// dan otomatis membuka lencana SEASON_CHAMPION (beserta bingkai Grandmaster/Legend) bagi para juara.
    /// </summary>
    public static (int InsertedRows, List<long> ChampionUserIds, string SeasonKey, string PeriodType) ArchiveSeasonSnapshot(
        Db db,
        string? seasonKey,
        string? periodType,
        DateTime nowUtc,
        DateTime? explicitSinceUtc = null,
        DateTime? explicitUntilUtc = null,
        bool fallbackToAllTimeIfEmpty = false)
    {
        var pType = string.Equals(periodType?.Trim(), "weekly", StringComparison.OrdinalIgnoreCase) ? "weekly" : "monthly";
        var sKey = string.IsNullOrWhiteSpace(seasonKey)
            ? FormatSeasonKey(nowUtc, pType)
            : seasonKey.Trim();

        var (sinceUtc, untilUtc) = ResolveSeasonWindow(sKey, pType, nowUtc, explicitSinceUtc, explicitUntilUtc);
        var allowStudents = AppSettingsService.GetBool(db, "duel_allow_students", false);
        var nowStr = LifeService.Format(nowUtc);

        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        var inserted = 0;
        var championIds = new HashSet<long>();

        foreach (var cat in ArchiveCategories)
        {
            var top3 = ComputeRankedEntries(conn, 0, cat, pType, sinceUtc, untilUtc, allowStudents, tx)
                .Take(3)
                .ToList();

            // Opsi fallback all-time bila dipicu manual oleh Admin pada periode yang belum memiliki riwayat
            if (top3.Count == 0 && fallbackToAllTimeIfEmpty)
            {
                top3 = ComputeRankedEntries(conn, 0, cat, "all", sinceUtc: null, untilUtc: null, allowStudents, tx)
                    .Take(3)
                    .ToList();
            }

            for (var i = 0; i < top3.Count; i++)
            {
                var e = top3[i];
                var rankPos = i + 1;
                var avatarCfgJson = AvatarBuilderService.SerializeConfig(e.AvatarConfig);
                var metricVal = cat == "elo" ? e.DuelRating : e.PrimaryMetric;

                var existing = conn.Scalar<long>(
                    """
                    SELECT COUNT(1) FROM duel_hall_of_fame_seasons
                    WHERE season_key=@sKey AND period_type=@pType AND category=@cat AND rank_pos=@rankPos
                    """,
                    new { sKey, pType, cat, rankPos }, tx);

                if (existing > 0) continue;

                conn.Exec(
                    """
                    INSERT INTO duel_hall_of_fame_seasons
                        (season_key, period_type, category, rank_pos, user_id, player_name, avatar_id, avatar_config_json,
                         pro_tier, division, metric_value, wins, losses, draws, archived_at)
                    VALUES
                        (@sKey, @pType, @cat, @rankPos, @uid, @name, @avId, @avCfg,
                         @proTier, @div, @metricVal, @wins, @losses, @draws, @nowStr)
                    ON CONFLICT (season_key, period_type, category, rank_pos) DO NOTHING
                    """,
                    new
                    {
                        sKey,
                        pType,
                        cat,
                        rankPos,
                        uid = e.UserId,
                        name = e.FullName,
                        avId = e.AvatarId,
                        avCfg = avatarCfgJson,
                        proTier = e.ProTier,
                        div = e.Division,
                        metricVal,
                        wins = e.Wins,
                        losses = e.Losses,
                        draws = e.Draws,
                        nowStr
                    }, tx);

                inserted++;
                championIds.Add(e.UserId);
            }
        }

        // Buka lencana SEASON_CHAMPION bagi seluruh juara Top 3 yang baru diarsipkan
        foreach (var champId in championIds)
        {
            AchievementService.GrantDirect(conn, tx, champId, "SEASON_CHAMPION", nowUtc);
        }

        tx.Commit();
        return (inserted, championIds.OrderBy(x => x).ToList(), sKey, pType);
    }

    public static bool HasSeasonSnapshot(Db db, string seasonKey, string periodType)
    {
        using var conn = db.Open();
        return conn.Scalar<long>(
            "SELECT COUNT(1) FROM duel_hall_of_fame_seasons WHERE season_key=@seasonKey AND period_type=@periodType",
            new { seasonKey, periodType }) > 0;
    }

    public static string FormatSeasonKey(DateTime utc, string periodType)
    {
        if (string.Equals(periodType, "weekly", StringComparison.OrdinalIgnoreCase))
        {
            var isoYear = ISOWeek.GetYear(utc);
            var isoWeek = ISOWeek.GetWeekOfYear(utc);
            return $"{isoYear:0000}-W{isoWeek:00}";
        }
        return $"{utc.Year:0000}-{utc.Month:00}";
    }

    // ==================== CORE RANKING ENGINE ====================

    private sealed class PeriodAgg
    {
        public int Wins;
        public int Losses;
        public int Draws;
        public int TotalScore;
        public int RatingDelta;
        public int CurrentStreak;
        public int BestStreak;
        public int PerfectRounds;
    }

    private static List<HofEntry> ComputeRankedEntries(
        DbConnection conn,
        long currentUserId,
        string category,
        string period,
        DateTime? sinceUtc,
        DateTime? untilUtc,
        bool allowStudents,
        DbTransaction? tx = null)
    {
        var levelFilter = allowStudents ? "1=1" : "u.education_level = 'UMUM'";

        HashSet<long>? friendIds = null;
        if (category == "friends")
        {
            friendIds = new HashSet<long> { currentUserId };
            var fRows = conn.Query(
                """
                SELECT requester_id, addressee_id
                FROM friendships
                WHERE status = 'accepted'
                  AND (requester_id = @currentUserId OR addressee_id = @currentUserId)
                """,
                new { currentUserId }, tx);
            foreach (var fr in fRows)
            {
                var r1 = fr.L("requester_id");
                var r2 = fr.L("addressee_id");
                friendIds.Add(r1 == currentUserId ? r2 : r1);
            }
        }

        var users = conn.Query(
            $"""
            SELECT u.id, u.full_name, u.education_level, u.pro_tier, u.avatar_id, u.avatar_config_json,
                   u.duel_rating, u.peak_duel_rating, u.duel_level,
                   u.duel_wins, u.duel_losses, u.duel_draws,
                   u.duel_classic_wins, u.duel_tactical_wins,
                   u.duel_streak, u.duel_best_streak, u.duel_perfect_rounds
            FROM users u
            WHERE {levelFilter}
            """,
            tx: tx);

        var userMap = new Dictionary<long, Dictionary<string, object?>>();
        foreach (var u in users)
        {
            var uid = u.L("id");
            if (friendIds != null && !friendIds.Contains(uid)) continue;
            userMap[uid] = u;
        }

        if (userMap.Count == 0)
            return new List<HofEntry>();

        // Agregasi dari duel_matches untuk mode spesifik (classic/tactical) atau periode weekly/monthly
        var needMatchAgg = category is "classic" or "tactical" || sinceUtc.HasValue;
        var aggByUser = new Dictionary<long, PeriodAgg>();

        if (needMatchAgg)
        {
            var where = new List<string> { "status = 'finished'" };
            if (category == "classic") where.Add("mode = 'classic'");
            else if (category == "tactical") where.Add("mode = 'tactical'");
            if (sinceUtc.HasValue) where.Add("finished_at >= @sinceStr");
            if (untilUtc.HasValue) where.Add("finished_at < @untilStr");

            var sinceStr = sinceUtc.HasValue ? LifeService.Format(sinceUtc.Value) : "";
            var untilStr = untilUtc.HasValue ? LifeService.Format(untilUtc.Value) : "";

            var matches = conn.Query(
                $"""
                SELECT id, player1_id, player2_id, p1_score, p2_score, winner_slot, p1_rating_delta, p2_rating_delta
                FROM duel_matches
                WHERE {string.Join(" AND ", where)}
                ORDER BY finished_at ASC, id ASC
                """,
                new { sinceStr, untilStr }, tx);

            // Hitung perfect rounds dalam periode jika diperlukan
            var perfByMatch = new Dictionary<long, (int P1Perf, int P2Perf)>();
            if (sinceUtc.HasValue || category == "streak")
            {
                var pRows = conn.Query(
                    $"""
                    SELECT r.match_id,
                           COALESCE(SUM(r.p1_perfect), 0) AS p1_perf,
                           COALESCE(SUM(r.p2_perfect), 0) AS p2_perf
                    FROM duel_rounds r
                    JOIN duel_matches m ON m.id = r.match_id
                    WHERE {string.Join(" AND ", where.Select(w => "m." + w))}
                    GROUP BY r.match_id
                    """,
                    new { sinceStr, untilStr }, tx);
                foreach (var pr in pRows)
                    perfByMatch[pr.L("match_id")] = (pr.I("p1_perf"), pr.I("p2_perf"));
            }

            foreach (var m in matches)
            {
                var mId = m.L("id");
                var p1Id = m.L("player1_id");
                var p2Id = m.TryGetValue("player2_id", out var p2v) && p2v != null ? Convert.ToInt64(p2v) : 0L;
                var wSlot = m.I("winner_slot");
                (int P1Perf, int P2Perf) perf = perfByMatch.TryGetValue(mId, out var pf) ? pf : (0, 0);

                if (userMap.ContainsKey(p1Id))
                {
                    if (!aggByUser.TryGetValue(p1Id, out var a1)) aggByUser[p1Id] = a1 = new PeriodAgg();
                    a1.TotalScore += m.I("p1_score");
                    a1.RatingDelta += m.I("p1_rating_delta");
                    a1.PerfectRounds += perf.P1Perf;
                    if (wSlot == 1) { a1.Wins++; a1.CurrentStreak++; a1.BestStreak = Math.Max(a1.BestStreak, a1.CurrentStreak); }
                    else if (wSlot == 2) { a1.Losses++; a1.CurrentStreak = 0; }
                    else { a1.Draws++; a1.CurrentStreak = 0; }
                }

                if (p2Id > 0 && userMap.ContainsKey(p2Id))
                {
                    if (!aggByUser.TryGetValue(p2Id, out var a2)) aggByUser[p2Id] = a2 = new PeriodAgg();
                    a2.TotalScore += m.I("p2_score");
                    a2.RatingDelta += m.I("p2_rating_delta");
                    a2.PerfectRounds += perf.P2Perf;
                    if (wSlot == 2) { a2.Wins++; a2.CurrentStreak++; a2.BestStreak = Math.Max(a2.BestStreak, a2.CurrentStreak); }
                    else if (wSlot == 1) { a2.Losses++; a2.CurrentStreak = 0; }
                    else { a2.Draws++; a2.CurrentStreak = 0; }
                }
            }
        }

        var metricLabel = GetMetricLabel(category, period);
        var raw = new List<HofEntry>();

        foreach (var (uid, u) in userMap)
        {
            var rating = u.I("duel_rating") > 0 ? u.I("duel_rating") : 1000;
            var peakRating = Math.Max(rating, u.I("peak_duel_rating"));
            var level = Math.Max(1, u.I("duel_level"));
            var avId = string.IsNullOrWhiteSpace(u.SN("avatar_id")) ? "av_01" : u.S("avatar_id");
            var avCfg = AvatarBuilderService.ParseOrDefault(avId, u.SN("avatar_config_json"));
            var hasAgg = aggByUser.TryGetValue(uid, out var agg);

            int wins, losses, draws, bestStreak, perfectRounds, totalScore, ratingDelta;
            if (needMatchAgg)
            {
                wins = hasAgg ? agg!.Wins : 0;
                losses = hasAgg ? agg!.Losses : 0;
                draws = hasAgg ? agg!.Draws : 0;
                totalScore = hasAgg ? agg!.TotalScore : 0;
                ratingDelta = hasAgg ? agg!.RatingDelta : 0;
                bestStreak = sinceUtc.HasValue ? (hasAgg ? agg!.BestStreak : 0) : u.I("duel_best_streak");
                perfectRounds = sinceUtc.HasValue ? (hasAgg ? agg!.PerfectRounds : 0) : u.I("duel_perfect_rounds");
            }
            else
            {
                wins = u.I("duel_wins");
                losses = u.I("duel_losses");
                draws = u.I("duel_draws");
                totalScore = 0;
                ratingDelta = 0;
                bestStreak = u.I("duel_best_streak");
                perfectRounds = u.I("duel_perfect_rounds");
            }

            var totalMatches = wins + losses + draws;

            // Filter pemain yang belum memiliki aktivitas pada kategori ini (kecuali kategori 'friends' agar teman selalu muncul)
            if (category != "friends")
            {
                if (category is "classic" or "tactical")
                {
                    if (totalMatches == 0) continue;
                }
                else if (sinceUtc.HasValue)
                {
                    if (totalMatches == 0) continue;
                }
                else if (category == "streak")
                {
                    if (bestStreak <= 0 && perfectRounds <= 0 && wins <= 0) continue;
                }
                else // elo all-time
                {
                    if (totalMatches == 0 && rating == 1000) continue;
                }
            }

            var winRate = totalMatches > 0 ? Math.Round(wins * 100.0 / totalMatches, 1) : 0.0;
            var primaryMetric = category switch
            {
                "elo" => sinceUtc.HasValue ? ratingDelta : rating,
                "classic" => wins,
                "tactical" => wins,
                "streak" => bestStreak,
                "friends" => sinceUtc.HasValue ? ratingDelta : rating,
                _ => rating
            };

            raw.Add(new HofEntry(
                Rank: 0,
                UserId: uid,
                FullName: u.S("full_name"),
                AvatarId: avId,
                AvatarConfig: avCfg,
                ProTier: u.S("pro_tier"),
                Division: AvatarBuilderService.GetDivision(rating),
                DuelRating: rating,
                PeakDuelRating: peakRating,
                DuelLevel: level,
                Wins: wins,
                Losses: losses,
                Draws: draws,
                WinRatePercent: winRate,
                BestStreak: bestStreak,
                PerfectRounds: perfectRounds,
                TotalScore: totalScore,
                RatingDelta: ratingDelta,
                PrimaryMetric: primaryMetric,
                PrimaryMetricLabel: metricLabel,
                IsMe: uid == currentUserId));
        }

        // Pengurutan deterministik sesuai masing-masing kategori
        IOrderedEnumerable<HofEntry> ordered = category switch
        {
            "classic" or "tactical" => raw
                .OrderByDescending(e => e.Wins)
                .ThenByDescending(e => e.TotalScore)
                .ThenByDescending(e => e.DuelRating)
                .ThenBy(e => e.UserId),

            "streak" => raw
                .OrderByDescending(e => e.BestStreak)
                .ThenByDescending(e => e.PerfectRounds)
                .ThenByDescending(e => e.Wins)
                .ThenByDescending(e => e.DuelRating)
                .ThenBy(e => e.UserId),

            "friends" when sinceUtc.HasValue => raw
                .OrderByDescending(e => e.RatingDelta)
                .ThenByDescending(e => e.Wins)
                .ThenByDescending(e => e.TotalScore)
                .ThenByDescending(e => e.DuelRating)
                .ThenBy(e => e.UserId),

            "elo" when sinceUtc.HasValue => raw
                .OrderByDescending(e => e.RatingDelta)
                .ThenByDescending(e => e.Wins)
                .ThenByDescending(e => e.TotalScore)
                .ThenByDescending(e => e.DuelRating)
                .ThenBy(e => e.UserId),

            _ => raw // elo all-time & friends all-time
                .OrderByDescending(e => e.DuelRating)
                .ThenByDescending(e => e.PeakDuelRating)
                .ThenByDescending(e => e.Wins)
                .ThenBy(e => e.UserId)
        };

        var result = new List<HofEntry>(raw.Count);
        var rank = 1;
        foreach (var e in ordered)
        {
            result.Add(e with { Rank = rank++ });
        }
        return result;
    }

    private static (DateTime? Since, DateTime? Until) ResolveSeasonWindow(
        string seasonKey,
        string periodType,
        DateTime nowUtc,
        DateTime? explicitSince,
        DateTime? explicitUntil)
    {
        if (explicitSince.HasValue || explicitUntil.HasValue)
            return (explicitSince, explicitUntil);

        if (periodType == "monthly" && seasonKey.Length == 7 && seasonKey[4] == '-'
            && int.TryParse(seasonKey[..4], out var yr) && int.TryParse(seasonKey[5..7], out var mo)
            && mo is >= 1 and <= 12)
        {
            var start = new DateTime(yr, mo, 1, 0, 0, 0, DateTimeKind.Utc);
            return (start, start.AddMonths(1));
        }

        if (periodType == "weekly" && seasonKey.Contains("-W", StringComparison.OrdinalIgnoreCase))
        {
            var parts = seasonKey.Split("-W", StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && int.TryParse(parts[0], out var isoYr) && int.TryParse(parts[1], out var isoWk)
                && isoWk is >= 1 and <= 53)
            {
                var start = ISOWeek.ToDateTime(isoYr, isoWk, DayOfWeek.Monday);
                var startUtc = DateTime.SpecifyKind(start, DateTimeKind.Utc);
                return (startUtc, startUtc.AddDays(7));
            }
        }

        return periodType == "weekly"
            ? (nowUtc.AddDays(-7), nowUtc)
            : (nowUtc.AddDays(-30), nowUtc);
    }

    private static object ToDto(HofEntry e) => new
    {
        rank = e.Rank,
        userId = e.UserId,
        fullName = e.FullName,
        avatarId = e.AvatarId,
        avatarConfig = e.AvatarConfig,
        proTier = e.ProTier,
        division = e.Division,
        duelRating = e.DuelRating,
        peakDuelRating = e.PeakDuelRating,
        duelLevel = e.DuelLevel,
        wins = e.Wins,
        losses = e.Losses,
        draws = e.Draws,
        winRatePercent = e.WinRatePercent,
        bestStreak = e.BestStreak,
        perfectRounds = e.PerfectRounds,
        totalScore = e.TotalScore,
        ratingDelta = e.RatingDelta,
        primaryMetric = e.PrimaryMetric,
        primaryMetricLabel = e.PrimaryMetricLabel,
        isMe = e.IsMe
    };

    private static string NormalizeCategory(string? raw)
    {
        var c = (raw ?? "elo").Trim().ToLowerInvariant();
        return ValidCategories.Contains(c) ? c : "elo";
    }

    private static string NormalizePeriod(string? raw)
    {
        var p = (raw ?? "all").Trim().ToLowerInvariant();
        return ValidPeriods.Contains(p) ? p : "all";
    }

    private static string GetCategoryTitle(string cat) => cat switch
    {
        "elo" => "Grandmaster Elo",
        "classic" => "Raja Mode Klasik",
        "tactical" => "Raja Mode Taktis",
        "streak" => "Unstoppable & Perfectionist",
        "friends" => "Lingkaran Teman",
        _ => "Grandmaster Elo"
    };

    private static string GetPeriodLabel(string period) => period switch
    {
        "weekly" => "7 Hari Terakhir",
        "monthly" => "30 Hari Terakhir",
        _ => "Sepanjang Masa"
    };

    private static string GetMetricLabel(string cat, string period) => cat switch
    {
        "elo" => period == "all" ? "Elo Rating" : "Kenaikan Elo",
        "classic" => "Menang Klasik",
        "tactical" => "Menang Taktis",
        "streak" => "Win Streak Terbaik",
        "friends" => period == "all" ? "Elo Rating" : "Kenaikan Elo",
        _ => "Elo Rating"
    };
}
