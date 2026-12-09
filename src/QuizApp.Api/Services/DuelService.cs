using System.Data.Common;
using System.Text.Json;
using QuizApp.Api.Data;
using QuizApp.Api.Models;

namespace QuizApp.Api.Services;

/// <summary>
/// Mesin Inti Duel Otak (Fase G3 Mode Klasik + Fase G4 Mode Taktis Server-Authoritative):
/// 6 Ronde x 3 Soal PG, persistensi penuh di PostgreSQL/SQLite, duel_question_states anti-cheat,
/// Bot AI adaptif, Penilaian 3 Lapis (Skor + Speed Bonus, Elo Anti-Exploit, XP/Achievements), & Fakta Ajaib.
/// </summary>
public static class DuelService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] ValidPowerups =
    {
        "fifty_fifty", "double_points", "extra_time", "crowd_stats", "shield"
    };

    // ==================== 1. LOBBY, CATEGORY MASTERY & MATCHMAKING ====================

    public static object GetLobby(Db db, Dictionary<string, object?> userRow)
    {
        var userId = userRow.L("id");
        using var conn = db.Open();

        var matches = conn.Query(
            """
            SELECT m.*,
                   u1.full_name AS p1_name, u1.avatar_id AS p1_avatar_id, u1.avatar_config_json AS p1_avatar_cfg, u1.duel_rating AS p1_rating,
                   u2.full_name AS p2_name, u2.avatar_id AS p2_avatar_id, u2.avatar_config_json AS p2_avatar_cfg, u2.duel_rating AS p2_rating
            FROM duel_matches m
            JOIN users u1 ON u1.id = m.player1_id
            LEFT JOIN users u2 ON u2.id = m.player2_id
            WHERE m.player1_id = @userId OR m.player2_id = @userId
            ORDER BY m.id DESC
            LIMIT 60
            """,
            new { userId });

        var incomingInvites = new List<object>();
        var activeMatches = new List<object>();
        var recentHistory = new List<object>();

        foreach (var m in matches)
        {
            var matchId = m.L("id");
            var status = m.S("status");
            var mySlot = m.L("player1_id") == userId ? 1 : 2;
            var bot = DuelBotService.DeserializeBot(m.SN("bot_profile_json"));

            var oppName = mySlot == 1
                ? (bot != null ? bot.Name : m.S("p2_name"))
                : m.S("p1_name");
            var oppAvatarId = mySlot == 1
                ? (bot != null ? bot.AvatarId : m.S("p2_avatar_id"))
                : m.S("p1_avatar_id");
            var oppAvatarCfg = mySlot == 1
                ? (bot != null ? bot.AvatarConfig : AvatarBuilderService.ParseOrDefault(m.SN("p2_avatar_id"), m.SN("p2_avatar_cfg")))
                : AvatarBuilderService.ParseOrDefault(m.SN("p1_avatar_id"), m.SN("p1_avatar_cfg"));
            var oppRating = mySlot == 1
                ? (bot != null ? bot.Rating : (m.I("p2_rating") > 0 ? m.I("p2_rating") : 1000))
                : (m.I("p1_rating") > 0 ? m.I("p1_rating") : 1000);

            var myScore = mySlot == 1 ? m.I("p1_score") : m.I("p2_score");
            var oppScore = mySlot == 1 ? m.I("p2_score") : m.I("p1_score");
            var myDelta = mySlot == 1 ? m.I("p1_rating_delta") : m.I("p2_rating_delta");
            var winnerSlot = m.I("winner_slot");

            bool isMyTurn = false;
            string turnHint = "";
            if (status == "in_progress")
            {
                var curRound = m.I("current_round");
                var rRow = conn.QueryOne(
                    "SELECT chooser_slot, chosen_subject_id, p1_completed, p2_completed FROM duel_rounds WHERE match_id=@matchId AND round_number=@curRound",
                    new { matchId, curRound });
                if (rRow != null)
                {
                    var hasSubject = rRow.TryGetValue("chosen_subject_id", out var cs) && cs != null;
                    var myDone = mySlot == 1 ? rRow.I("p1_completed") == 1 : rRow.I("p2_completed") == 1;
                    if (!hasSubject)
                    {
                        isMyTurn = rRow.I("chooser_slot") == mySlot;
                        turnHint = isMyTurn ? "Pilih kategori ronde ini!" : "Menunggu lawan memilih kategori";
                    }
                    else
                    {
                        isMyTurn = !myDone;
                        turnHint = isMyTurn ? "Giliran kamu menjawab!" : "Menunggu lawan menyelesaikan ronde";
                    }
                }
            }
            else if (status == "waiting_accept")
            {
                isMyTurn = mySlot == 2;
                turnHint = mySlot == 2 ? "Undangan duel masuk!" : "Menunggu lawan menerima tantangan";
            }

            var summary = new
            {
                matchId,
                mode = m.S("mode"),
                matchType = m.S("match_type"),
                isRanked = m.I("is_ranked") == 1,
                status,
                mySlot,
                currentRound = m.I("current_round"),
                totalRounds = m.I("total_rounds"),
                myScore,
                opponentScore = oppScore,
                myRatingDelta = myDelta,
                outcome = status != "finished" ? "pending" : (winnerSlot == 0 ? "draw" : (winnerSlot == mySlot ? "win" : "loss")),
                isMyTurn,
                turnHint,
                opponent = new
                {
                    isBot = bot != null,
                    userId = mySlot == 1 ? (bot != null ? (long?)null : m.L("player2_id")) : m.L("player1_id"),
                    fullName = oppName,
                    avatarId = string.IsNullOrWhiteSpace(oppAvatarId) ? "av_01" : oppAvatarId,
                    avatarConfig = oppAvatarCfg,
                    duelRating = oppRating,
                    duelDivision = AvatarBuilderService.GetDivision(oppRating)
                },
                expiresAt = m.S("expires_at"),
                createdAt = m.S("created_at"),
                finishedAt = m.SN("finished_at")
            };

            if (status == "waiting_accept" && mySlot == 2)
                incomingInvites.Add(summary);
            else if (status is "waiting_accept" or "in_progress")
                activeMatches.Add(summary);
            else if (recentHistory.Count < 20)
                recentHistory.Add(summary);
        }

        var queueRow = conn.QueryOne("SELECT mode, enqueued_at FROM duel_matchmaking_queue WHERE user_id=@userId", new { userId });
        var categoryMastery = BuildCategoryMastery(conn, userId);
        var achievements = AchievementService.GetUserCatalog(conn, userId);

        var rating = userRow.I("duel_rating") > 0 ? userRow.I("duel_rating") : 1000;
        return new
        {
            me = new
            {
                id = userId,
                fullName = userRow.S("full_name"),
                friendCode = userRow.S("friend_code"),
                avatarId = string.IsNullOrWhiteSpace(userRow.SN("avatar_id")) ? "av_01" : userRow.S("avatar_id"),
                avatarConfig = AvatarBuilderService.ParseOrDefault(userRow.SN("avatar_id"), userRow.SN("avatar_config_json")),
                proTier = userRow.S("pro_tier"),
                duelRating = rating,
                peakDuelRating = Math.Max(rating, userRow.I("peak_duel_rating")),
                duelDivision = AvatarBuilderService.GetDivision(rating),
                duelXp = userRow.I("duel_xp"),
                duelLevel = Math.Max(1, userRow.I("duel_level")),
                duelWins = userRow.I("duel_wins"),
                duelLosses = userRow.I("duel_losses"),
                duelDraws = userRow.I("duel_draws"),
                duelStreak = userRow.I("duel_streak"),
                duelBestStreak = userRow.I("duel_best_streak"),
                duelPerfectRounds = userRow.I("duel_perfect_rounds")
            },
            tacticalEnabled = AppSettingsService.GetBool(db, "duel_tactical_enabled", true),
            incomingInvites,
            activeMatches,
            recentHistory,
            matchmaking = queueRow == null
                ? (object)new { inQueue = false, mode = (string?)null, enqueuedAt = (string?)null }
                : new { inQueue = true, mode = queueRow.S("mode"), enqueuedAt = queueRow.S("enqueued_at") },
            categoryMastery,
            achievements
        };
    }

    public static List<object> BuildCategoryMastery(DbConnection conn, long userId)
    {
        var subjects = conn.Query(
            """
            SELECT s.id, s.name
            FROM subjects s
            JOIN categories c ON c.id = s.category_id
            WHERE c.name = 'UMUM' AND s.is_active = 1
            ORDER BY s.id ASC
            """);

        var stats = conn.Query(
            """
            SELECT q.subject_id,
                   COUNT(1) AS total_answered,
                   SUM(da.is_correct) AS total_correct
            FROM duel_answers da
            JOIN questions q ON q.id = da.question_id
            WHERE da.user_id = @userId
            GROUP BY q.subject_id
            """,
            new { userId }).ToDictionary(r => r.L("subject_id"));

        return subjects.Select(s =>
        {
            var sid = s.L("id");
            var has = stats.TryGetValue(sid, out var st);
            var answered = has ? st!.L("total_answered") : 0;
            var correct = has ? st!.L("total_correct") : 0;
            var acc = answered > 0 ? Math.Round(correct * 100.0 / answered, 1) : 0.0;
            return (object)new
            {
                subjectId = sid,
                subjectName = s.S("name"),
                answered,
                correct,
                accuracyPercent = acc
            };
        }).ToList();
    }

    // ==================== 2. CREATE CHALLENGE / MATCHMAKING / ACCEPT / FORFEIT / REMATCH ====================

    public static (object? Result, IResult? Error) CreateChallenge(
        Db db,
        Dictionary<string, object?> userRow,
        DuelChallengeRequest req,
        DateTime nowUtc)
    {
        var userId = userRow.L("id");
        var level = userRow.S("education_level");
        var mode = (req.Mode ?? "classic").Trim().ToLowerInvariant();
        if (mode is not ("classic" or "tactical"))
            return (null, Results.BadRequest(new { error = "Mode duel harus 'classic' atau 'tactical'." }));

        if (mode == "tactical" && !AppSettingsService.GetBool(db, "duel_tactical_enabled", true))
            return (null, Results.BadRequest(new { error = "Mode Taktis sedang dinonaktifkan oleh Admin." }));

        var oppType = (req.OpponentType ?? "bot").Trim().ToLowerInvariant();
        if (oppType is not ("bot" or "friend" or "random"))
            return (null, Results.BadRequest(new { error = "opponentType harus 'bot', 'friend', atau 'random'." }));

        var maxActive = Math.Clamp(AppSettingsService.GetInt(db, "duel_max_active_matches", 5), 1, 30);
        var roundsCount = Math.Clamp(AppSettingsService.GetInt(db, "duel_rounds_count", 6), 2, 12);
        var qPerRound = Math.Clamp(AppSettingsService.GetInt(db, "duel_questions_per_round", 3), 1, 5);
        var secPerQ = Math.Clamp(AppSettingsService.GetInt(db, "duel_seconds_per_question", 20), 10, 120);
        var timeoutHours = Math.Clamp(AppSettingsService.GetInt(db, "duel_turn_timeout_hours", 48), 1, 168);
        var allowStudents = AppSettingsService.GetBool(db, "duel_allow_students", false);

        using var conn = db.Open();
        var activeCount = conn.Scalar<long>(
            """
            SELECT COUNT(1) FROM duel_matches
            WHERE status IN ('waiting_accept', 'in_progress')
              AND (player1_id = @userId OR player2_id = @userId)
            """,
            new { userId });

        if (activeCount >= maxActive)
            return (null, Results.BadRequest(new
            {
                error = $"Batas maksimal {maxActive} duel aktif bersamaan telah tercapai. Selesaikan salah satu duel berjalan terlebih dahulu.",
                code = "MAX_ACTIVE_DUELS"
            }));

        var myRating = userRow.I("duel_rating") > 0 ? userRow.I("duel_rating") : 1000;
        var nowStr = LifeService.Format(nowUtc);
        var expiresStr = LifeService.Format(nowUtc.AddHours(timeoutHours));
        var powerupsJson = mode == "tactical"
            ? JsonSerializer.Serialize(PowerupInventory.CreateTacticalDefault(), JsonOpts)
            : JsonSerializer.Serialize(PowerupInventory.CreateEmpty(), JsonOpts);

        if (oppType == "bot")
        {
            using var tx = conn.BeginTransaction();
            var bot = DuelBotService.PickForRating(myRating);
            var botJson = DuelBotService.SerializeBot(bot);

            var offered = PickOfferedSubjects(conn, tx, level, qPerRound, excludeSubjectId: null);
            if (offered.Length == 0)
                return (null, Results.BadRequest(new { error = "Belum ada kategori soal PG yang cukup untuk memulai Duel." }));

            var matchId = conn.Insert(
                """
                INSERT INTO duel_matches
                    (mode, match_type, is_ranked, education_level, player1_id, player2_id, bot_profile_json,
                     status, total_rounds, questions_per_round, seconds_per_question, current_round, current_turn_slot,
                     p1_powerups_json, p2_powerups_json, expires_at, created_at)
                VALUES
                    (@mode, 'bot', 1, @level, @userId, NULL, @botJson,
                     'in_progress', @roundsCount, @qPerRound, @secPerQ, 1, 1,
                     @powerupsJson, @powerupsJson, @expiresStr, @nowStr)
                """,
                new { mode, level, userId, botJson, roundsCount, qPerRound, secPerQ, powerupsJson, expiresStr, nowStr }, tx);

            conn.Exec(
                """
                INSERT INTO duel_rounds (match_id, round_number, chooser_slot, offered_subject_ids_json, started_at)
                VALUES (@matchId, 1, 1, @offeredJson, @nowStr)
                """,
                new { matchId, offeredJson = JsonSerializer.Serialize(offered), nowStr }, tx);

            tx.Commit();
            return (new
            {
                matched = true,
                queued = false,
                matchId,
                mode,
                matchType = "bot",
                isRanked = true,
                bot,
                message = $"Duel melawan {bot.Name} siap dimulai! Pilih kategori untuk Ronde 1."
            }, null);
        }

        if (oppType == "friend")
        {
            Dictionary<string, object?>? target = null;
            if (req.TargetUserId.HasValue && req.TargetUserId.Value > 0)
                target = conn.QueryOne("SELECT id, full_name, education_level FROM users WHERE id=@id", new { id = req.TargetUserId.Value });
            else if (!string.IsNullOrWhiteSpace(req.FriendCode))
                target = conn.QueryOne("SELECT id, full_name, education_level FROM users WHERE LOWER(friend_code)=LOWER(@code)", new { code = req.FriendCode.Trim() });
            else
                return (null, Results.BadRequest(new { error = "Pilih targetUserId atau friendCode lawan yang ingin ditantang." }));

            if (target == null)
                return (null, Results.NotFound(new { error = "Lawan tidak ditemukan." }));

            var targetId = target.L("id");
            if (targetId == userId)
                return (null, Results.BadRequest(new { error = "Kamu tidak bisa menantang dirimu sendiri." }));

            if (!allowStudents && !LevelRules.IsGeneralLevel(target.S("education_level")))
                return (null, Results.Json(new
                {
                    error = "Lawan berada pada mode belajar siswa dan tidak dapat ditantang Duel.",
                    code = "TARGET_NOT_ELIGIBLE"
                }, statusCode: 403));

            // Anti win-trading: cek berapa kali pasangan ini sudah bermain ranked hari ini
            var dailyCap = Math.Clamp(AppSettingsService.GetInt(db, "duel_friendly_ranked_daily_cap", 3), 0, 20);
            var dayPrefix = nowUtc.ToString("yyyy-MM-dd") + "%";
            var todayPairCount = conn.Scalar<long>(
                """
                SELECT COUNT(1) FROM duel_matches
                WHERE is_ranked = 1
                  AND status IN ('in_progress', 'finished')
                  AND created_at LIKE @dayPrefix
                  AND ((player1_id=@u1 AND player2_id=@u2) OR (player1_id=@u2 AND player2_id=@u1))
                """,
                new { dayPrefix, u1 = userId, u2 = targetId });
            var isRanked = todayPairCount < dailyCap ? 1 : 0;

            using var tx = conn.BeginTransaction();
            var offered = PickOfferedSubjects(conn, tx, level, qPerRound, excludeSubjectId: null);
            if (offered.Length == 0)
                return (null, Results.BadRequest(new { error = "Belum ada kategori soal PG yang cukup untuk memulai Duel." }));

            var matchId = conn.Insert(
                """
                INSERT INTO duel_matches
                    (mode, match_type, is_ranked, education_level, player1_id, player2_id, bot_profile_json,
                     status, total_rounds, questions_per_round, seconds_per_question, current_round, current_turn_slot,
                     p1_powerups_json, p2_powerups_json, expires_at, created_at)
                VALUES
                    (@mode, 'turn_based', @isRanked, @level, @userId, @targetId, NULL,
                     'waiting_accept', @roundsCount, @qPerRound, @secPerQ, 1, 1,
                     @powerupsJson, @powerupsJson, @expiresStr, @nowStr)
                """,
                new { mode, isRanked, level, userId, targetId, roundsCount, qPerRound, secPerQ, powerupsJson, expiresStr, nowStr }, tx);

            conn.Exec(
                """
                INSERT INTO duel_rounds (match_id, round_number, chooser_slot, offered_subject_ids_json, started_at)
                VALUES (@matchId, 1, 1, @offeredJson, @nowStr)
                """,
                new { matchId, offeredJson = JsonSerializer.Serialize(offered), nowStr }, tx);

            tx.Commit();
            return (new
            {
                matched = true,
                queued = false,
                matchId,
                mode,
                matchType = "turn_based",
                status = "waiting_accept",
                isRanked = isRanked == 1,
                targetName = target.S("full_name"),
                message = isRanked == 1
                    ? $"Tantangan Duel ({mode}) dikirim ke {target.S("full_name")}!"
                    : $"Tantangan Duel Persahabatan (Unranked — batas harian {dailyCap}x ranked tercapai) dikirim ke {target.S("full_name")}."
            }, null);
        }

        // oppType == "random" -> Matchmaking acak berdasarkan mode & rentang rating terdekat
        using (var tx = conn.BeginTransaction())
        {
            var waiting = conn.QueryOne(
                """
                SELECT q.id, q.user_id, q.rating, u.full_name
                FROM duel_matchmaking_queue q
                JOIN users u ON u.id = q.user_id
                WHERE q.user_id <> @userId
                  AND q.education_level = @level
                  AND q.mode = @mode
                ORDER BY ABS(q.rating - @myRating) ASC, q.enqueued_at ASC
                LIMIT 1
                """,
                new { userId, level, mode, myRating }, tx);

            if (waiting != null)
            {
                var oppId = waiting.L("user_id");
                conn.Exec("DELETE FROM duel_matchmaking_queue WHERE user_id IN (@userId, @oppId)", new { userId, oppId }, tx);

                var offered = PickOfferedSubjects(conn, tx, level, qPerRound, excludeSubjectId: null);
                var matchId = conn.Insert(
                    """
                    INSERT INTO duel_matches
                        (mode, match_type, is_ranked, education_level, player1_id, player2_id, bot_profile_json,
                         status, total_rounds, questions_per_round, seconds_per_question, current_round, current_turn_slot,
                         p1_powerups_json, p2_powerups_json, expires_at, created_at)
                    VALUES
                        (@mode, 'realtime', 1, @level, @oppId, @userId, NULL,
                         'in_progress', @roundsCount, @qPerRound, @secPerQ, 1, 1,
                         @powerupsJson, @powerupsJson, @expiresStr, @nowStr)
                    """,
                    new { mode, level, oppId, userId, roundsCount, qPerRound, secPerQ, powerupsJson, expiresStr, nowStr }, tx);

                conn.Exec(
                    """
                    INSERT INTO duel_rounds (match_id, round_number, chooser_slot, offered_subject_ids_json, started_at)
                    VALUES (@matchId, 1, 1, @offeredJson, @nowStr)
                    """,
                    new { matchId, offeredJson = JsonSerializer.Serialize(offered), nowStr }, tx);

                tx.Commit();
                return (new
                {
                    matched = true,
                    queued = false,
                    matchId,
                    mode,
                    matchType = "realtime",
                    isRanked = true,
                    opponentName = waiting.S("full_name"),
                    message = $"Lawan ditemukan: {waiting.S("full_name")}! Pertandingan dimulai."
                }, null);
            }

            conn.Exec(
                """
                INSERT INTO duel_matchmaking_queue (user_id, education_level, mode, rating, enqueued_at)
                VALUES (@userId, @level, @mode, @myRating, @nowStr)
                ON CONFLICT(user_id) DO UPDATE SET mode = excluded.mode, rating = excluded.rating, enqueued_at = excluded.enqueued_at
                """,
                new { userId, level, mode, myRating, nowStr }, tx);
            tx.Commit();

            return (new
            {
                matched = false,
                queued = true,
                mode,
                botFallbackSeconds = AppSettingsService.GetInt(db, "duel_bot_wait_seconds", 12),
                message = "Mencari lawan acak dengan rating setara..."
            }, null);
        }
    }

    public static object LeaveMatchmaking(Db db, long userId)
    {
        using var conn = db.Open();
        conn.Exec("DELETE FROM duel_matchmaking_queue WHERE user_id=@userId", new { userId });
        return new { left = true, message = "Keluar dari antrean pencarian lawan." };
    }

    public static (object? Result, IResult? Error) AcceptMatch(Db db, long userId, long matchId, DateTime nowUtc)
    {
        using var conn = db.Open();
        var m = conn.QueryOne("SELECT * FROM duel_matches WHERE id=@matchId", new { matchId });
        if (m == null) return (null, Results.NotFound(new { error = "Pertandingan duel tidak ditemukan." }));
        if (m.L("player2_id") != userId)
            return (null, Results.Json(new { error = "Hanya pemain yang ditantang yang dapat menerima duel ini." }, statusCode: 403));
        if (m.S("status") != "waiting_accept")
            return (null, Results.BadRequest(new { error = "Pertandingan ini tidak lagi menunggu persetujuan." }));

        var timeoutHours = Math.Clamp(AppSettingsService.GetInt(db, "duel_turn_timeout_hours", 48), 1, 168);
        var expiresStr = LifeService.Format(nowUtc.AddHours(timeoutHours));
        conn.Exec("UPDATE duel_matches SET status='in_progress', expires_at=@expiresStr WHERE id=@matchId", new { expiresStr, matchId });
        return (new { matchId, status = "in_progress", message = "Tantangan duel diterima! Pertandingan dimulai." }, null);
    }

    public static (object? Result, IResult? Error) DeclineMatch(Db db, long userId, long matchId)
    {
        using var conn = db.Open();
        var m = conn.QueryOne("SELECT * FROM duel_matches WHERE id=@matchId", new { matchId });
        if (m == null) return (null, Results.NotFound(new { error = "Pertandingan duel tidak ditemukan." }));
        if (m.L("player1_id") != userId && m.L("player2_id") != userId)
            return (null, Results.Json(new { error = "Kamu bukan peserta pertandingan ini." }, statusCode: 403));
        if (m.S("status") != "waiting_accept")
            return (null, Results.BadRequest(new { error = "Hanya tantangan yang belum dimulai yang dapat ditolak/dibatalkan." }));

        conn.Exec("UPDATE duel_matches SET status='declined' WHERE id=@matchId", new { matchId });
        return (new { matchId, status = "declined", message = "Tantangan duel ditolak." }, null);
    }

    public static (object? Result, IResult? Error) ForfeitMatch(Db db, long userId, long matchId, DateTime nowUtc)
    {
        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        var m = conn.QueryOne("SELECT * FROM duel_matches WHERE id=@matchId", new { matchId }, tx);
        if (m == null) return (null, Results.NotFound(new { error = "Pertandingan duel tidak ditemukan." }));
        var p1 = m.L("player1_id");
        var p2 = m.TryGetValue("player2_id", out var p2v) && p2v != null ? Convert.ToInt64(p2v) : 0L;
        if (userId != p1 && userId != p2)
            return (null, Results.Json(new { error = "Kamu bukan peserta pertandingan ini." }, statusCode: 403));
        if (m.S("status") != "in_progress")
            return (null, Results.BadRequest(new { error = "Hanya duel yang sedang berlangsung yang dapat di-forfeit." }));

        var mySlot = userId == p1 ? 1 : 2;
        var winnerSlot = mySlot == 1 ? 2 : 1;

        var finalized = FinalizeMatchInternal(db, conn, tx, m, forcedWinnerSlot: winnerSlot, nowUtc);
        tx.Commit();
        return (finalized, null);
    }

    public static (object? Result, IResult? Error) Rematch(Db db, Dictionary<string, object?> userRow, long matchId, DateTime nowUtc)
    {
        using var conn = db.Open();
        var m = conn.QueryOne("SELECT * FROM duel_matches WHERE id=@matchId", new { matchId });
        if (m == null) return (null, Results.NotFound(new { error = "Pertandingan asal tidak ditemukan." }));

        var userId = userRow.L("id");
        var p1 = m.L("player1_id");
        var p2 = m.TryGetValue("player2_id", out var p2v) && p2v != null ? Convert.ToInt64(p2v) : 0L;
        if (userId != p1 && userId != p2)
            return (null, Results.Json(new { error = "Kamu bukan peserta pertandingan ini." }, statusCode: 403));

        var mode = m.S("mode");
        if (m.S("match_type") == "bot" || p2 == 0)
            return CreateChallenge(db, userRow, new DuelChallengeRequest("bot", null, null, mode), nowUtc);

        var otherId = userId == p1 ? p2 : p1;
        return CreateChallenge(db, userRow, new DuelChallengeRequest("friend", otherId, null, mode), nowUtc);
    }

    // ==================== 3. DETAIL MATCH (HEAD-TO-HEAD 6 RONDE) ====================

    public static (object? Result, IResult? Error) GetMatchDetail(Db db, long userId, long matchId)
    {
        using var conn = db.Open();
        var m = conn.QueryOne(
            """
            SELECT m.*,
                   u1.full_name AS p1_name, u1.avatar_id AS p1_avatar_id, u1.avatar_config_json AS p1_avatar_cfg, u1.duel_rating AS p1_rating, u1.pro_tier AS p1_tier,
                   u2.full_name AS p2_name, u2.avatar_id AS p2_avatar_id, u2.avatar_config_json AS p2_avatar_cfg, u2.duel_rating AS p2_rating, u2.pro_tier AS p2_tier
            FROM duel_matches m
            JOIN users u1 ON u1.id = m.player1_id
            LEFT JOIN users u2 ON u2.id = m.player2_id
            WHERE m.id = @matchId
            """,
            new { matchId });

        if (m == null) return (null, Results.NotFound(new { error = "Pertandingan duel tidak ditemukan." }));
        var p1Id = m.L("player1_id");
        var p2Id = m.TryGetValue("player2_id", out var p2v) && p2v != null ? Convert.ToInt64(p2v) : 0L;
        if (userId != p1Id && userId != p2Id)
            return (null, Results.Json(new { error = "Kamu tidak berhak melihat pertandingan ini." }, statusCode: 403));

        var mySlot = userId == p1Id ? 1 : 2;
        var bot = DuelBotService.DeserializeBot(m.SN("bot_profile_json"));

        var subjectMap = conn.Query("SELECT id, name FROM subjects")
            .ToDictionary(r => r.L("id"), r => r.S("name"));

        var rounds = conn.Query("SELECT * FROM duel_rounds WHERE match_id=@matchId ORDER BY round_number ASC", new { matchId });
        var answers = conn.Query("SELECT * FROM duel_answers WHERE match_id=@matchId ORDER BY round_number ASC, id ASC", new { matchId });

        var roundDtos = rounds.Select(r =>
        {
            var rNum = r.I("round_number");
            var offeredIds = ParseLongArray(r.SN("offered_subject_ids_json"));
            long? chosenId = r.TryGetValue("chosen_subject_id", out var cs) && cs != null ? Convert.ToInt64(cs) : null;
            var qIds = ParseLongArray(r.SN("question_ids_json"));

            var p1Ans = answers.Where(a => a.I("round_number") == rNum && a.I("player_slot") == 1).ToList();
            var p2Ans = answers.Where(a => a.I("round_number") == rNum && a.I("player_slot") == 2).ToList();

            // Sembunyikan detail benar/salah lawan untuk ronde yang belum diselesaikan pemain sendiri (anti-intip)
            var myCompleted = mySlot == 1 ? r.I("p1_completed") == 1 : r.I("p2_completed") == 1;
            var hideP1 = mySlot == 2 && !myCompleted && m.S("status") != "finished";
            var hideP2 = mySlot == 1 && !myCompleted && m.S("status") != "finished";

            return new
            {
                roundNumber = rNum,
                chooserSlot = r.I("chooser_slot"),
                offeredSubjects = offeredIds.Select(sid => new
                {
                    id = sid,
                    name = subjectMap.TryGetValue(sid, out var sn) ? sn : $"Kategori #{sid}"
                }).ToArray(),
                chosenSubjectId = chosenId,
                chosenSubjectName = chosenId.HasValue && subjectMap.TryGetValue(chosenId.Value, out var csn) ? csn : null,
                questionCount = qIds.Length,
                p1Completed = r.I("p1_completed") == 1,
                p2Completed = r.I("p2_completed") == 1,
                p1Perfect = r.I("p1_perfect") == 1,
                p2Perfect = r.I("p2_perfect") == 1,
                p1Results = hideP1
                    ? p1Ans.Select(_ => new { status = "hidden", points = 0, powerupUsed = (string?)null }).ToArray()
                    : p1Ans.Select(a => new { status = a.I("is_correct") == 1 ? "correct" : "wrong", points = a.I("points_awarded"), powerupUsed = a.SN("powerup_used") }).ToArray(),
                p2Results = hideP2
                    ? p2Ans.Select(_ => new { status = "hidden", points = 0, powerupUsed = (string?)null }).ToArray()
                    : p2Ans.Select(a => new { status = a.I("is_correct") == 1 ? "correct" : "wrong", points = a.I("points_awarded"), powerupUsed = a.SN("powerup_used") }).ToArray()
            };
        }).ToList();

        var myPowerups = ParsePowerups(mySlot == 1 ? m.SN("p1_powerups_json") : m.SN("p2_powerups_json"));
        var p1Rating = m.I("p1_rating") > 0 ? m.I("p1_rating") : 1000;
        var p2Rating = bot != null ? bot.Rating : (m.I("p2_rating") > 0 ? m.I("p2_rating") : 1000);

        return (new
        {
            matchId,
            mode = m.S("mode"),
            matchType = m.S("match_type"),
            isRanked = m.I("is_ranked") == 1,
            status = m.S("status"),
            mySlot,
            totalRounds = m.I("total_rounds"),
            questionsPerRound = m.I("questions_per_round"),
            secondsPerQuestion = m.I("seconds_per_question"),
            currentRound = m.I("current_round"),
            winnerSlot = m.I("winner_slot"),
            player1 = new
            {
                slot = 1,
                userId = p1Id,
                fullName = m.S("p1_name"),
                avatarId = m.S("p1_avatar_id"),
                avatarConfig = AvatarBuilderService.ParseOrDefault(m.SN("p1_avatar_id"), m.SN("p1_avatar_cfg")),
                proTier = m.S("p1_tier"),
                duelRating = p1Rating,
                duelDivision = AvatarBuilderService.GetDivision(p1Rating),
                score = m.I("p1_score"),
                correct = m.I("p1_correct"),
                totalMs = m.L("p1_total_ms"),
                ratingDelta = m.I("p1_rating_delta")
            },
            player2 = new
            {
                slot = 2,
                isBot = bot != null,
                userId = bot != null ? (long?)null : p2Id,
                fullName = bot != null ? bot.Name : m.S("p2_name"),
                avatarId = bot != null ? bot.AvatarId : m.S("p2_avatar_id"),
                avatarConfig = bot != null ? bot.AvatarConfig : AvatarBuilderService.ParseOrDefault(m.SN("p2_avatar_id"), m.SN("p2_avatar_cfg")),
                proTier = bot != null ? "AI Bot" : m.S("p2_tier"),
                duelRating = p2Rating,
                duelDivision = AvatarBuilderService.GetDivision(p2Rating),
                score = m.I("p2_score"),
                correct = m.I("p2_correct"),
                totalMs = m.L("p2_total_ms"),
                ratingDelta = m.I("p2_rating_delta")
            },
            myPowerups,
            rounds = roundDtos,
            expiresAt = m.S("expires_at"),
            createdAt = m.S("created_at"),
            finishedAt = m.SN("finished_at")
        }, null);
    }

    // ==================== 4. CHOOSE CATEGORY & PLAY ROUND ====================

    public static (object? Result, IResult? Error) ChooseRoundCategory(
        Db db,
        long userId,
        long matchId,
        DuelChooseCategoryRequest req)
    {
        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        var m = conn.QueryOne("SELECT * FROM duel_matches WHERE id=@matchId", new { matchId }, tx);
        if (m == null) return (null, Results.NotFound(new { error = "Pertandingan duel tidak ditemukan." }));
        if (m.S("status") != "in_progress")
            return (null, Results.BadRequest(new { error = "Pertandingan belum aktif atau sudah selesai." }));

        var mySlot = GetParticipantSlot(m, userId);
        if (mySlot == 0) return (null, Results.Json(new { error = "Kamu bukan peserta pertandingan ini." }, statusCode: 403));

        var curRound = m.I("current_round");
        if (req.RoundNumber != curRound)
            return (null, Results.BadRequest(new { error = $"Saat ini sedang berjalan Ronde {curRound}." }));

        var rRow = conn.QueryOne("SELECT * FROM duel_rounds WHERE match_id=@matchId AND round_number=@curRound",
            new { matchId, curRound }, tx);
        if (rRow == null) return (null, Results.NotFound(new { error = "Data ronde tidak ditemukan." }));

        if (rRow.TryGetValue("chosen_subject_id", out var existingSub) && existingSub != null)
            return (null, Results.Conflict(new { error = "Kategori untuk ronde ini sudah dipilih." }));

        if (rRow.I("chooser_slot") != mySlot)
            return (null, Results.Json(new { error = "Bukan giliran kamu memilih kategori pada ronde ini." }, statusCode: 403));

        var offered = ParseLongArray(rRow.SN("offered_subject_ids_json"));
        if (!offered.Contains(req.SubjectId))
            return (null, Results.BadRequest(new { error = "Kategori yang dipilih tidak termasuk dalam 3 opsi ronde ini." }));

        var qPerRound = m.I("questions_per_round");
        var qIds = PickUniqueRoundQuestions(conn, tx, matchId, req.SubjectId, qPerRound);
        if (qIds.Length == 0)
            return (null, Results.BadRequest(new { error = "Soal PG tidak tersedia pada kategori terpilih." }));

        conn.Exec(
            "UPDATE duel_rounds SET chosen_subject_id=@subId, question_ids_json=@qJson WHERE match_id=@matchId AND round_number=@curRound",
            new { subId = req.SubjectId, qJson = JsonSerializer.Serialize(qIds), matchId, curRound }, tx);

        var subjectName = conn.Scalar<string>("SELECT name FROM subjects WHERE id=@subId", new { subId = req.SubjectId }, tx) ?? "";
        tx.Commit();

        return (new
        {
            matchId,
            roundNumber = curRound,
            chosenSubjectId = req.SubjectId,
            chosenSubjectName = subjectName,
            questionCount = qIds.Length,
            message = $"Kategori '{subjectName}' terpilih! Siap menjawab {qIds.Length} soal."
        }, null);
    }

    public static (object? Result, IResult? Error) GetRoundQuestions(
        Db db,
        long userId,
        long matchId,
        int? roundNumber,
        DateTime nowUtc)
    {
        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        var m = conn.QueryOne("SELECT * FROM duel_matches WHERE id=@matchId", new { matchId }, tx);
        if (m == null) return (null, Results.NotFound(new { error = "Pertandingan duel tidak ditemukan." }));
        if (m.S("status") != "in_progress")
            return (null, Results.BadRequest(new { error = "Pertandingan belum aktif atau sudah selesai." }));

        var mySlot = GetParticipantSlot(m, userId);
        if (mySlot == 0) return (null, Results.Json(new { error = "Kamu bukan peserta pertandingan ini." }, statusCode: 403));

        var targetRound = roundNumber ?? m.I("current_round");
        var rRow = conn.QueryOne("SELECT * FROM duel_rounds WHERE match_id=@matchId AND round_number=@targetRound",
            new { matchId, targetRound }, tx);
        if (rRow == null) return (null, Results.NotFound(new { error = "Data ronde tidak ditemukan." }));

        if (!rRow.TryGetValue("chosen_subject_id", out var subVal) || subVal == null)
            return (null, Results.BadRequest(new { error = "Kategori ronde ini belum dipilih.", code = "CATEGORY_NOT_CHOSEN" }));

        var subId = Convert.ToInt64(subVal);
        var subjectName = conn.Scalar<string>("SELECT name FROM subjects WHERE id=@subId", new { subId }, tx) ?? "";
        var qIds = ParseLongArray(rRow.SN("question_ids_json"));
        var secPerQ = m.I("seconds_per_question");
        var nowStr = LifeService.Format(nowUtc);

        var answeredRows = conn.Query(
                "SELECT question_id, selected_option_index, is_correct, points_awarded, powerup_used FROM duel_answers WHERE match_id=@matchId AND round_number=@targetRound AND player_slot=@mySlot",
                new { matchId, targetRound, mySlot }, tx)
            .ToDictionary(r => r.L("question_id"));

        var items = new List<object>();
        for (var i = 0; i < qIds.Length; i++)
        {
            var qId = qIds[i];
            var qRow = conn.QueryOne("SELECT id, question_text, image_url, options_json, fun_fact, sample_answer FROM questions WHERE id=@qId",
                new { qId }, tx);
            if (qRow == null) continue;

            // Cek atau buat duel_question_states persisten untuk soal ini (tahan refresh & anti-cheat timer!)
            var st = conn.QueryOne(
                "SELECT * FROM duel_question_states WHERE match_id=@matchId AND round_number=@targetRound AND player_slot=@mySlot AND question_id=@qId",
                new { matchId, targetRound, mySlot, qId }, tx);

            string[] shuffledOpts;
            int[] optionMap;
            DateTime openedAt;
            DateTime deadlineAt;
            List<string> activePowerups;
            int[] eliminated;

            if (st == null)
            {
                var origOpts = ParseStringArray(qRow.SN("options_json"));
                var indices = Enumerable.Range(0, origOpts.Length).ToArray();
                // Fisher-Yates shuffle
                for (var k = indices.Length - 1; k > 0; k--)
                {
                    var j = Random.Shared.Next(k + 1);
                    (indices[k], indices[j]) = (indices[j], indices[k]);
                }
                shuffledOpts = indices.Select(idx => origOpts[idx]).ToArray();
                optionMap = indices;
                // Beri waktu berjenjang per indeks agar membuka seluruh ronde tetap memberi waktu penuh untuk tiap soal
                openedAt = nowUtc;
                deadlineAt = nowUtc.AddSeconds(secPerQ * (i + 1));
                activePowerups = new List<string>();
                eliminated = Array.Empty<int>();

                conn.Exec(
                    """
                    INSERT INTO duel_question_states
                        (match_id, round_number, player_slot, question_id, shuffled_options_json, option_map_json, opened_at, deadline_at, active_powerups_json, eliminated_options_json)
                    VALUES
                        (@matchId, @targetRound, @mySlot, @qId, @shufJson, @mapJson, @openStr, @deadStr, '[]', '[]')
                    """,
                    new
                    {
                        matchId,
                        targetRound,
                        mySlot,
                        qId,
                        shufJson = JsonSerializer.Serialize(shuffledOpts),
                        mapJson = JsonSerializer.Serialize(optionMap),
                        openStr = nowStr,
                        deadStr = LifeService.Format(deadlineAt)
                    }, tx);
            }
            else
            {
                shuffledOpts = ParseStringArray(st.SN("shuffled_options_json"));
                optionMap = ParseIntArray(st.SN("option_map_json"));
                openedAt = LifeService.Parse(st.S("opened_at"));
                deadlineAt = LifeService.Parse(st.S("deadline_at"));
                activePowerups = ParseStringArray(st.SN("active_powerups_json")).ToList();
                eliminated = ParseIntArray(st.SN("eliminated_options_json"));
            }

            var isAnswered = answeredRows.TryGetValue(qId, out var ansRow);
            var remainingSeconds = Math.Max(0, (int)Math.Ceiling((deadlineAt - nowUtc).TotalSeconds));

            // JANGAN kirim answer_key atau fun_fact sebelum soal dijawab!
            var funFact = isAnswered ? ResolveFunFact(qRow) : null;

            items.Add(new
            {
                order = i + 1,
                questionId = qId,
                questionText = qRow.S("question_text"),
                imageUrl = qRow.SN("image_url"),
                options = shuffledOpts,
                alreadyAnswered = isAnswered,
                selectedOptionIndex = isAnswered ? (int?)ansRow!.I("selected_option_index") : null,
                isCorrect = isAnswered ? (bool?)(ansRow!.I("is_correct") == 1) : null,
                pointsAwarded = isAnswered ? (int?)ansRow!.I("points_awarded") : null,
                funFact,
                activePowerups,
                eliminatedOptions = eliminated,
                openedAt = LifeService.Format(openedAt),
                deadlineAt = LifeService.Format(deadlineAt),
                remainingSeconds
            });
        }

        tx.Commit();

        var myPowerups = ParsePowerups(mySlot == 1 ? m.SN("p1_powerups_json") : m.SN("p2_powerups_json"));
        return (new
        {
            matchId,
            mode = m.S("mode"),
            roundNumber = targetRound,
            subjectId = subId,
            subjectName,
            secondsPerQuestion = secPerQ,
            myPowerups,
            questions = items
        }, null);
    }

    // ==================== 5. FASE G4: TACTICAL POWER-UPS (SERVER-AUTHORITATIVE) ====================

    public static (object? Result, IResult? Error) UsePowerup(
        Db db,
        long userId,
        long matchId,
        DuelPowerupRequest req,
        DateTime nowUtc)
    {
        var pType = (req.PowerupType ?? "").Trim().ToLowerInvariant();
        if (!ValidPowerups.Contains(pType))
            return (null, Results.BadRequest(new { error = $"Jenis kartu taktis '{req.PowerupType}' tidak dikenal." }));

        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        var m = conn.QueryOne("SELECT * FROM duel_matches WHERE id=@matchId", new { matchId }, tx);
        if (m == null) return (null, Results.NotFound(new { error = "Pertandingan duel tidak ditemukan." }));
        if (m.S("status") != "in_progress")
            return (null, Results.BadRequest(new { error = "Pertandingan tidak sedang berlangsung." }));
        if (m.S("mode") != "tactical")
            return (null, Results.BadRequest(new { error = "Kartu taktis hanya dapat digunakan pada Mode Taktis!", code = "CLASSIC_MODE_NO_POWERUP" }));

        var mySlot = GetParticipantSlot(m, userId);
        if (mySlot == 0) return (null, Results.Json(new { error = "Kamu bukan peserta pertandingan ini." }, statusCode: 403));

        var alreadyAns = conn.Scalar<long>(
            "SELECT COUNT(1) FROM duel_answers WHERE match_id=@matchId AND round_number=@r AND player_slot=@mySlot AND question_id=@qId",
            new { matchId, r = req.RoundNumber, mySlot, qId = req.QuestionId }, tx);
        if (alreadyAns > 0)
            return (null, Results.BadRequest(new { error = "Soal ini sudah dijawab; tidak bisa memakai kartu taktis lagi." }));

        var st = conn.QueryOne(
            "SELECT * FROM duel_question_states WHERE match_id=@matchId AND round_number=@r AND player_slot=@mySlot AND question_id=@qId",
            new { matchId, r = req.RoundNumber, mySlot, qId = req.QuestionId }, tx);
        if (st == null)
            return (null, Results.BadRequest(new { error = "Buka soal ronde terlebih dahulu sebelum mengaktifkan kartu taktis." }));

        var activePowerups = ParseStringArray(st.SN("active_powerups_json")).ToList();
        if (activePowerups.Contains(pType, StringComparer.OrdinalIgnoreCase))
            return (null, Results.BadRequest(new { error = $"Kartu taktis '{pType}' sudah diaktifkan pada soal ini." }));

        var invCol = mySlot == 1 ? "p1_powerups_json" : "p2_powerups_json";
        var inv = ParsePowerups(m.SN(invCol));

        if (!TryConsumeQuota(inv, pType))
            return (null, Results.BadRequest(new { error = $"Kuota kartu taktis '{pType}' kamu sudah habis pada duel ini.", code = "POWERUP_DEPLETED" }));

        var qRow = conn.QueryOne("SELECT answer_key, options_json, times_answered, times_correct, option_stats_json FROM questions WHERE id=@qId",
            new { qId = req.QuestionId }, tx);
        if (qRow == null) return (null, Results.NotFound(new { error = "Soal tidak ditemukan." }));

        var origCorrect = int.TryParse(qRow.S("answer_key"), out var parsedKey) ? parsedKey : 0;
        var optionMap = ParseIntArray(st.SN("option_map_json"));
        var correctClientIdx = Array.IndexOf(optionMap, origCorrect);
        if (correctClientIdx < 0) correctClientIdx = 0;

        activePowerups.Add(pType);
        var eliminated = ParseIntArray(st.SN("eliminated_options_json")).ToList();
        var deadlineAt = LifeService.Parse(st.S("deadline_at"));
        int[]? crowdPercentages = null;
        int addedSeconds = 0;

        switch (pType)
        {
            case "fifty_fifty":
                var wrongIndices = Enumerable.Range(0, optionMap.Length)
                    .Where(idx => idx != correctClientIdx && !eliminated.Contains(idx))
                    .OrderBy(_ => Random.Shared.Next())
                    .Take(2)
                    .ToList();
                eliminated.AddRange(wrongIndices);
                break;

            case "extra_time":
                addedSeconds = 10;
                var baseTime = deadlineAt > nowUtc ? deadlineAt : nowUtc;
                deadlineAt = baseTime.AddSeconds(addedSeconds);
                break;

            case "crowd_stats":
                crowdPercentages = BuildCrowdPercentages(qRow, optionMap, correctClientIdx);
                break;

            case "double_points":
            case "shield":
                // Tercatat di activePowerups -> dievaluasi otomatis pada SubmitAnswer
                break;
        }

        conn.Exec(
            """
            UPDATE duel_question_states
            SET active_powerups_json=@apJson, eliminated_options_json=@elJson, deadline_at=@deadStr
            WHERE id=@stId
            """,
            new
            {
                apJson = JsonSerializer.Serialize(activePowerups),
                elJson = JsonSerializer.Serialize(eliminated),
                deadStr = LifeService.Format(deadlineAt),
                stId = st.L("id")
            }, tx);

        conn.Exec(
            $"UPDATE duel_matches SET {invCol}=@invJson WHERE id=@matchId",
            new { invJson = JsonSerializer.Serialize(inv, JsonOpts), matchId }, tx);

        tx.Commit();

        return (new
        {
            matchId,
            roundNumber = req.RoundNumber,
            questionId = req.QuestionId,
            powerupType = pType,
            activePowerups,
            eliminatedOptions = eliminated.ToArray(),
            addedSeconds,
            deadlineAt = LifeService.Format(deadlineAt),
            crowdPercentages,
            remainingPowerups = inv
        }, null);
    }

    // ==================== 6. SUBMIT ANSWER & PROGRESSION 6 RONDE ====================

    public static (object? Result, IResult? Error) SubmitAnswer(
        Db db,
        long userId,
        long matchId,
        DuelAnswerRequest req,
        DateTime nowUtc)
    {
        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        var m = conn.QueryOne("SELECT * FROM duel_matches WHERE id=@matchId", new { matchId }, tx);
        if (m == null) return (null, Results.NotFound(new { error = "Pertandingan duel tidak ditemukan." }));
        if (m.S("status") != "in_progress")
            return (null, Results.BadRequest(new { error = "Pertandingan tidak sedang berlangsung." }));

        var mySlot = GetParticipantSlot(m, userId);
        if (mySlot == 0) return (null, Results.Json(new { error = "Kamu bukan peserta pertandingan ini." }, statusCode: 403));

        var rRow = conn.QueryOne("SELECT * FROM duel_rounds WHERE match_id=@matchId AND round_number=@r",
            new { matchId, r = req.RoundNumber }, tx);
        if (rRow == null) return (null, Results.NotFound(new { error = "Ronde tidak ditemukan." }));

        var qIds = ParseLongArray(rRow.SN("question_ids_json"));
        if (!qIds.Contains(req.QuestionId))
            return (null, Results.BadRequest(new { error = "Soal ini tidak termasuk dalam ronde tersebut." }));

        var dup = conn.Scalar<long>(
            "SELECT COUNT(1) FROM duel_answers WHERE match_id=@matchId AND round_number=@r AND player_slot=@mySlot AND question_id=@qId",
            new { matchId, r = req.RoundNumber, mySlot, qId = req.QuestionId }, tx);
        if (dup > 0)
            return (null, Results.Conflict(new { error = "Soal ini sudah kamu jawab sebelumnya." }));

        var st = conn.QueryOne(
            "SELECT * FROM duel_question_states WHERE match_id=@matchId AND round_number=@r AND player_slot=@mySlot AND question_id=@qId",
            new { matchId, r = req.RoundNumber, mySlot, qId = req.QuestionId }, tx);
        if (st == null)
            return (null, Results.BadRequest(new { error = "Buka soal ronde terlebih dahulu melalui /round/play." }));

        var qRow = conn.QueryOne("SELECT id, answer_key, fun_fact, sample_answer, options_json, option_stats_json FROM questions WHERE id=@qId",
            new { qId = req.QuestionId }, tx);
        if (qRow == null) return (null, Results.NotFound(new { error = "Soal tidak ditemukan." }));

        var optionMap = ParseIntArray(st.SN("option_map_json"));
        var origCorrect = int.TryParse(qRow.S("answer_key"), out var parsedKey) ? parsedKey : 0;
        var correctClientIdx = Array.IndexOf(optionMap, origCorrect);
        if (correctClientIdx < 0) correctClientIdx = 0;

        var openedAt = LifeService.Parse(st.S("opened_at"));
        var deadlineAt = LifeService.Parse(st.S("deadline_at"));
        var secPerQ = m.I("seconds_per_question");
        var activePowerups = ParseStringArray(st.SN("active_powerups_json"));
        var hasDouble = activePowerups.Contains("double_points", StringComparer.OrdinalIgnoreCase);
        var hasShield = activePowerups.Contains("shield", StringComparer.OrdinalIgnoreCase);

        // Hitung durasi di server + cek batas waktu (toleransi 1.5 detik untuk latensi jaringan)
        var elapsedMs = (int)Math.Clamp((nowUtc - openedAt).TotalMilliseconds, 0, Math.Max(60000, secPerQ * 4000));
        var timedOut = nowUtc > deadlineAt.AddMilliseconds(1500) || req.SelectedOptionIndex < 0;

        var selectedIdx = timedOut ? -1 : req.SelectedOptionIndex;
        var origSelected = (selectedIdx >= 0 && selectedIdx < optionMap.Length) ? optionMap[selectedIdx] : -1;
        var isCorrect = !timedOut && origSelected == origCorrect;

        // Perisai menyelamatkan salah pilih jawaban (bukan timeout tanpa jawab)
        var effectiveShield = hasShield && !timedOut && !isCorrect;
        var limitMs = Math.Max(5000, (int)(deadlineAt - openedAt).TotalMilliseconds);
        var (basePts, speedBonus, totalPts) = EloRatingService.ComputeQuestionScore(
            isCorrect, elapsedMs, limitMs, hasDouble, effectiveShield);

        var powerupSummary = activePowerups.Length > 0 ? string.Join(",", activePowerups) : null;
        var nowStr = LifeService.Format(nowUtc);

        conn.Exec(
            """
            INSERT INTO duel_answers
                (match_id, round_number, player_slot, user_id, question_id, selected_option_index, original_option_index,
                 is_correct, base_points, speed_bonus, points_awarded, elapsed_ms, powerup_used, answered_at)
            VALUES
                (@matchId, @r, @mySlot, @userId, @qId, @selectedIdx, @origSelected,
                 @isCorrectInt, @basePts, @speedBonus, @totalPts, @elapsedMs, @powerupSummary, @nowStr)
            """,
            new
            {
                matchId,
                r = req.RoundNumber,
                mySlot,
                userId,
                qId = req.QuestionId,
                selectedIdx,
                origSelected,
                isCorrectInt = isCorrect ? 1 : 0,
                basePts,
                speedBonus,
                totalPts,
                elapsedMs,
                powerupSummary,
                nowStr
            }, tx);

        // Update statistik global soal (times_answered, times_correct, option_stats_json untuk crowd_stats!)
        UpdateQuestionStats(conn, tx, qRow, origSelected, isCorrect);

        // Update skor kumulatif pemain pada duel_matches
        var scoreCol = mySlot == 1 ? "p1_score" : "p2_score";
        var corrCol = mySlot == 1 ? "p1_correct" : "p2_correct";
        var msCol = mySlot == 1 ? "p1_total_ms" : "p2_total_ms";
        var corrAdd = isCorrect ? 1 : 0;

        conn.Exec(
            $"UPDATE duel_matches SET {scoreCol} = {scoreCol} + @totalPts, {corrCol} = {corrCol} + @corrAdd, {msCol} = {msCol} + @elapsedMs WHERE id=@matchId",
            new { totalPts, corrAdd, elapsedMs, matchId }, tx);

        // Cek apakah pemain sudah menyelesaikan seluruh soal pada ronde ini
        var myRoundAns = conn.Query(
            "SELECT is_correct, powerup_used, selected_option_index FROM duel_answers WHERE match_id=@matchId AND round_number=@r AND player_slot=@mySlot",
            new { matchId, r = req.RoundNumber, mySlot }, tx);

        var roundCompletedByMe = myRoundAns.Count >= qIds.Length;
        var perfectRoundBonus = 0;
        var matchFinished = false;
        object? finalOutcome = null;

        if (roundCompletedByMe)
        {
            var perfectCount = myRoundAns.Count(a =>
                a.I("is_correct") == 1 ||
                (a.I("selected_option_index") >= 0 && (a.SN("powerup_used") ?? "").Contains("shield", StringComparison.OrdinalIgnoreCase)));
            var isPerfect = qIds.Length > 0 && perfectCount == qIds.Length;

            if (isPerfect && m.S("mode") == "tactical")
            {
                perfectRoundBonus = EloRatingService.TacticalPerfectRoundBonus;
                conn.Exec($"UPDATE duel_matches SET {scoreCol} = {scoreCol} + @perfectRoundBonus WHERE id=@matchId",
                    new { perfectRoundBonus, matchId }, tx);
            }

            var compCol = mySlot == 1 ? "p1_completed" : "p2_completed";
            var perfCol = mySlot == 1 ? "p1_perfect" : "p2_perfect";
            conn.Exec(
                $"UPDATE duel_rounds SET {compCol}=1, {perfCol}=@isPerfectInt WHERE match_id=@matchId AND round_number=@r",
                new { isPerfectInt = isPerfect ? 1 : 0, matchId, r = req.RoundNumber }, tx);

            // Jika lawan adalah Bot AI dan P1 baru selesai ronde -> Bot langsung menyelesaikan ronde ini
            var bot = DuelBotService.DeserializeBot(m.SN("bot_profile_json"));
            if (m.S("match_type") == "bot" && bot != null && mySlot == 1)
            {
                DuelBotService.SimulateRoundAnswers(
                    conn, tx, matchId, req.RoundNumber, qIds, secPerQ, m.S("mode"), bot, nowUtc);
            }

            // Cek apakah KEDUA pemain sudah selesai pada ronde ini
            var refreshedRound = conn.QueryOne("SELECT p1_completed, p2_completed, chosen_subject_id FROM duel_rounds WHERE match_id=@matchId AND round_number=@r",
                new { matchId, r = req.RoundNumber }, tx)!;
            if (refreshedRound.I("p1_completed") == 1 && refreshedRound.I("p2_completed") == 1)
            {
                conn.Exec("UPDATE duel_rounds SET completed_at=@nowStr WHERE match_id=@matchId AND round_number=@r",
                    new { nowStr, matchId, r = req.RoundNumber }, tx);

                var totalRounds = m.I("total_rounds");
                if (req.RoundNumber < totalRounds)
                {
                    var nextRound = req.RoundNumber + 1;
                    var nextChooser = (nextRound % 2 == 1) ? 1 : 2;
                    var timeoutHours = Math.Clamp(AppSettingsService.GetInt(db, "duel_turn_timeout_hours", 48), 1, 168);
                    var nextExp = LifeService.Format(nowUtc.AddHours(timeoutHours));

                    long? lastSubId = refreshedRound.TryGetValue("chosen_subject_id", out var ls) && ls != null ? Convert.ToInt64(ls) : null;
                    var offered = PickOfferedSubjects(conn, tx, m.S("education_level"), m.I("questions_per_round"), lastSubId);

                    conn.Exec(
                        """
                        INSERT INTO duel_rounds (match_id, round_number, chooser_slot, offered_subject_ids_json, started_at)
                        VALUES (@matchId, @nextRound, @nextChooser, @offeredJson, @nowStr)
                        ON CONFLICT DO NOTHING
                        """,
                        new { matchId, nextRound, nextChooser, offeredJson = JsonSerializer.Serialize(offered), nowStr }, tx);

                    // Jika giliran memilih kategori berikutnya adalah Bot AI -> Bot langsung pilih kategori & kunci soal!
                    if (m.S("match_type") == "bot" && nextChooser == 2 && offered.Length > 0)
                    {
                        var botSub = DuelBotService.ChooseCategory(offered);
                        var botQIds = PickUniqueRoundQuestions(conn, tx, matchId, botSub, m.I("questions_per_round"));
                        conn.Exec(
                            "UPDATE duel_rounds SET chosen_subject_id=@botSub, question_ids_json=@qJson WHERE match_id=@matchId AND round_number=@nextRound",
                            new { botSub, qJson = JsonSerializer.Serialize(botQIds), matchId, nextRound }, tx);
                    }

                    conn.Exec(
                        "UPDATE duel_matches SET current_round=@nextRound, current_turn_slot=@nextChooser, expires_at=@nextExp WHERE id=@matchId",
                        new { nextRound, nextChooser, nextExp, matchId }, tx);
                }
                else
                {
                    // Ronde terakhir selesai -> finalisasi duel, Elo Rating, XP & Achievements!
                    var latestMatch = conn.QueryOne("SELECT * FROM duel_matches WHERE id=@matchId", new { matchId }, tx)!;
                    finalOutcome = FinalizeMatchInternal(db, conn, tx, latestMatch, forcedWinnerSlot: null, nowUtc);
                    matchFinished = true;
                }
            }
        }

        tx.Commit();

        return (new
        {
            matchId,
            roundNumber = req.RoundNumber,
            questionId = req.QuestionId,
            isCorrect,
            timedOut,
            shieldSaved = effectiveShield,
            correctOptionIndex = correctClientIdx,
            funFact = ResolveFunFact(qRow),
            basePoints = basePts,
            speedBonus,
            pointsAwarded = totalPts,
            elapsedMs,
            roundCompleted = roundCompletedByMe,
            perfectRoundBonus,
            matchFinished,
            finalOutcome
        }, null);
    }

    // ==================== 7. FINALISASI MATCH (ELO, XP, STREAK & ACHIEVEMENTS) ====================

    internal static object FinalizeMatchInternal(
        Db db,
        DbConnection conn,
        DbTransaction tx,
        Dictionary<string, object?> m,
        int? forcedWinnerSlot,
        DateTime nowUtc)
    {
        var matchId = m.L("id");
        var mode = m.S("mode");
        var isBot = m.S("match_type") == "bot";
        var isRanked = m.I("is_ranked") == 1;
        var p1Id = m.L("player1_id");
        var p2Id = m.TryGetValue("player2_id", out var p2v) && p2v != null ? Convert.ToInt64(p2v) : 0L;
        var bot = DuelBotService.DeserializeBot(m.SN("bot_profile_json"));

        var p1Score = m.I("p1_score");
        var p2Score = m.I("p2_score");
        var p1Correct = m.I("p1_correct");
        var p2Correct = m.I("p2_correct");
        var p1Ms = m.L("p1_total_ms");
        var p2Ms = m.L("p2_total_ms");

        int winnerSlot;
        if (forcedWinnerSlot.HasValue)
        {
            winnerSlot = forcedWinnerSlot.Value;
        }
        else if (p1Score != p2Score)
        {
            winnerSlot = p1Score > p2Score ? 1 : 2;
        }
        else if (p1Correct != p2Correct)
        {
            winnerSlot = p1Correct > p2Correct ? 1 : 2;
        }
        else if (p1Ms != p2Ms)
        {
            winnerSlot = p1Ms < p2Ms ? 1 : 2;
        }
        else
        {
            winnerSlot = 0; // Seri mutlak
        }

        long? winnerId = winnerSlot switch
        {
            1 => p1Id,
            2 => isBot ? null : p2Id,
            _ => null
        };

        var u1 = conn.QueryOne("SELECT * FROM users WHERE id=@id", new { id = p1Id }, tx)!;
        var u2 = !isBot && p2Id > 0 ? conn.QueryOne("SELECT * FROM users WHERE id=@id", new { id = p2Id }, tx) : null;

        var r1 = u1.I("duel_rating") > 0 ? u1.I("duel_rating") : 1000;
        var m1Total = u1.I("duel_wins") + u1.I("duel_losses") + u1.I("duel_draws");

        var r2 = isBot ? (bot?.Rating ?? 1000) : (u2 != null && u2.I("duel_rating") > 0 ? u2.I("duel_rating") : 1000);
        var m2Total = u2 != null ? (u2.I("duel_wins") + u2.I("duel_losses") + u2.I("duel_draws")) : 10;

        var score1Elo = winnerSlot == 1 ? 1.0 : (winnerSlot == 0 ? 0.5 : 0.0);
        var botCap = Math.Clamp(AppSettingsService.GetInt(db, "duel_bot_elo_cap", 1200), 1000, 3000);
        var (d1, d2) = EloRatingService.ComputeEloDeltas(r1, m1Total, r2, m2Total, score1Elo, isRanked, isBot, botCap);

        var p1PerfRounds = (int)conn.Scalar<long>("SELECT COUNT(1) FROM duel_rounds WHERE match_id=@matchId AND p1_perfect=1", new { matchId }, tx);
        var p2PerfRounds = (int)conn.Scalar<long>("SELECT COUNT(1) FROM duel_rounds WHERE match_id=@matchId AND p2_perfect=1", new { matchId }, tx);
        var p1UsedPu = conn.Scalar<long>("SELECT COUNT(1) FROM duel_answers WHERE match_id=@matchId AND player_slot=1 AND powerup_used IS NOT NULL", new { matchId }, tx) > 0;
        var p2UsedPu = conn.Scalar<long>("SELECT COUNT(1) FROM duel_answers WHERE match_id=@matchId AND player_slot=2 AND powerup_used IS NOT NULL", new { matchId }, tx) > 0;

        var p1NewAchievements = ApplyPlayerPostMatchStats(conn, tx, u1, mode, winnerSlot == 1 ? 1 : (winnerSlot == 0 ? 0 : -1), d1, p1PerfRounds, p1UsedPu, nowUtc);
        var p2NewAchievements = u2 != null
            ? ApplyPlayerPostMatchStats(conn, tx, u2, mode, winnerSlot == 2 ? 1 : (winnerSlot == 0 ? 0 : -1), d2, p2PerfRounds, p2UsedPu, nowUtc)
            : new List<string>();

        var nowStr = LifeService.Format(nowUtc);
        conn.Exec(
            """
            UPDATE duel_matches
            SET status='finished', winner_slot=@winnerSlot, winner_id=@winnerId,
                p1_rating_delta=@d1, p2_rating_delta=@d2, finished_at=@nowStr
            WHERE id=@matchId
            """,
            new { winnerSlot, winnerId, d1, d2, nowStr, matchId }, tx);

        return new
        {
            matchId,
            status = "finished",
            winnerSlot,
            winnerId,
            p1Score,
            p2Score,
            p1RatingDelta = d1,
            p2RatingDelta = d2,
            p1NewRating = r1 + d1,
            p2NewRating = isBot ? r2 : r2 + d2,
            p1NewAchievements,
            p2NewAchievements
        };
    }

    private static List<string> ApplyPlayerPostMatchStats(
        DbConnection conn,
        DbTransaction tx,
        Dictionary<string, object?> u,
        string mode,
        int outcome, // 1=win, 0=draw, -1=loss
        int ratingDelta,
        int perfectRounds,
        bool usedPowerup,
        DateTime nowUtc)
    {
        var uid = u.L("id");
        var oldRating = u.I("duel_rating") > 0 ? u.I("duel_rating") : 1000;
        var newRating = Math.Max(EloRatingService.MinRating, oldRating + ratingDelta);
        var newPeak = Math.Max(Math.Max(oldRating, u.I("peak_duel_rating")), newRating);

        var wins = u.I("duel_wins") + (outcome > 0 ? 1 : 0);
        var losses = u.I("duel_losses") + (outcome < 0 ? 1 : 0);
        var draws = u.I("duel_draws") + (outcome == 0 ? 1 : 0);
        var classicWins = u.I("duel_classic_wins") + (outcome > 0 && mode == "classic" ? 1 : 0);
        var tacticalWins = u.I("duel_tactical_wins") + (outcome > 0 && mode == "tactical" ? 1 : 0);

        var streak = outcome > 0 ? u.I("duel_streak") + 1 : 0;
        var bestStreak = Math.Max(u.I("duel_best_streak"), streak);
        var totalPerf = u.I("duel_perfect_rounds") + perfectRounds;

        var xpGained = EloRatingService.ComputeMatchXp(outcome, perfectRounds);
        var newXp = u.I("duel_xp") + xpGained;
        var newLevel = EloRatingService.ComputeLevelFromXp(newXp);

        conn.Exec(
            """
            UPDATE users
            SET duel_rating=@newRating, peak_duel_rating=@newPeak,
                duel_xp=@newXp, duel_level=@newLevel,
                duel_wins=@wins, duel_losses=@losses, duel_draws=@draws,
                duel_classic_wins=@classicWins, duel_tactical_wins=@tacticalWins,
                duel_streak=@streak, duel_best_streak=@bestStreak,
                duel_perfect_rounds=@totalPerf
            WHERE id=@uid
            """,
            new
            {
                newRating,
                newPeak,
                newXp,
                newLevel,
                wins,
                losses,
                draws,
                classicWins,
                tacticalWins,
                streak,
                bestStreak,
                totalPerf,
                uid
            }, tx);

        return AchievementService.EvaluateAndGrant(
            conn, tx, uid, mode, outcome > 0, streak, perfectRounds, newRating, usedPowerup, nowUtc);
    }

    // ==================== 8. HELPER SIGNALR HUB & BACKGROUND WORKER (FASE G6) ====================

    public sealed record QueueMatchResult(
        long MatchId,
        long Player1Id,
        long? Player2Id,
        string Mode,
        string MatchType,
        string OpponentName,
        bool IsBot);

    public sealed record ExpiredMatchResult(
        long MatchId,
        long Player1Id,
        long? Player2Id,
        string FinalStatus,
        int WinnerSlot,
        long? WinnerId);

    public static (long Player1Id, long Player2Id) GetMatchParticipantIds(Db db, long matchId)
    {
        using var conn = db.Open();
        var m = conn.QueryOne("SELECT player1_id, player2_id FROM duel_matches WHERE id=@matchId", new { matchId });
        if (m == null) return (0, 0);
        var p1 = m.L("player1_id");
        var p2 = m.TryGetValue("player2_id", out var p2v) && p2v != null ? Convert.ToInt64(p2v) : 0L;
        return (p1, p2);
    }

    /// <summary>
    /// Loop Matchmaking Worker (Fase G6):
    /// Pasangkan 2 pemain pada antrean dengan jendela Elo ±150 melebar +100 setiap 5 detik,
    /// atau fallback otomatis ke Bot AI setelah menunggu >= duel_bot_wait_seconds (default 12 detik).
    /// </summary>
    public static List<QueueMatchResult> ProcessMatchmakingQueue(Db db, DateTime nowUtc)
    {
        var results = new List<QueueMatchResult>();
        var roundsCount = Math.Clamp(AppSettingsService.GetInt(db, "duel_rounds_count", 6), 2, 12);
        var qPerRound = Math.Clamp(AppSettingsService.GetInt(db, "duel_questions_per_round", 3), 1, 5);
        var secPerQ = Math.Clamp(AppSettingsService.GetInt(db, "duel_seconds_per_question", 20), 10, 120);
        var timeoutHours = Math.Clamp(AppSettingsService.GetInt(db, "duel_turn_timeout_hours", 48), 1, 168);
        var botWaitSec = Math.Clamp(AppSettingsService.GetInt(db, "duel_bot_wait_seconds", 12), 3, 120);

        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        var queued = conn.Query(
            """
            SELECT q.user_id, q.education_level, q.mode, q.rating, q.enqueued_at, u.full_name
            FROM duel_matchmaking_queue q
            JOIN users u ON u.id = q.user_id
            ORDER BY q.enqueued_at ASC, q.id ASC
            """,
            tx: tx);

        if (queued.Count == 0)
        {
            tx.Commit();
            return results;
        }

        var consumed = new HashSet<long>();
        var nowStr = LifeService.Format(nowUtc);
        var expiresStr = LifeService.Format(nowUtc.AddHours(timeoutHours));

        // 1) Pasangkan pasangan manusia yang kompatibel dengan jendela Elo yang melebar seiring waktu tunggu
        for (var i = 0; i < queued.Count; i++)
        {
            var a = queued[i];
            var uidA = a.L("user_id");
            if (consumed.Contains(uidA)) continue;

            var modeA = a.S("mode");
            var lvlA = a.S("education_level");
            var ratingA = a.I("rating");
            var waitA = Math.Max(0, (nowUtc - LifeService.Parse(a.S("enqueued_at"))).TotalSeconds);
            var windowA = 150 + ((int)(waitA / 5.0) * 100);

            int bestIdx = -1;
            int bestDiff = int.MaxValue;

            for (var j = i + 1; j < queued.Count; j++)
            {
                var b = queued[j];
                var uidB = b.L("user_id");
                if (consumed.Contains(uidB)) continue;
                if (b.S("mode") != modeA || b.S("education_level") != lvlA) continue;

                var ratingB = b.I("rating");
                var waitB = Math.Max(0, (nowUtc - LifeService.Parse(b.S("enqueued_at"))).TotalSeconds);
                var windowB = 150 + ((int)(waitB / 5.0) * 100);
                var maxWindow = Math.Max(windowA, windowB);
                var diff = Math.Abs(ratingA - ratingB);

                if (diff <= maxWindow && diff < bestDiff)
                {
                    bestDiff = diff;
                    bestIdx = j;
                }
            }

            if (bestIdx >= 0)
            {
                var b = queued[bestIdx];
                var uidB = b.L("user_id");
                var offered = PickOfferedSubjects(conn, tx, lvlA, qPerRound, excludeSubjectId: null);
                if (offered.Length == 0) continue;

                var powerupsJson = modeA == "tactical"
                    ? JsonSerializer.Serialize(PowerupInventory.CreateTacticalDefault(), JsonOpts)
                    : JsonSerializer.Serialize(PowerupInventory.CreateEmpty(), JsonOpts);

                var matchId = conn.Insert(
                    """
                    INSERT INTO duel_matches
                        (mode, match_type, is_ranked, education_level, player1_id, player2_id, bot_profile_json,
                         status, total_rounds, questions_per_round, seconds_per_question, current_round, current_turn_slot,
                         p1_powerups_json, p2_powerups_json, expires_at, created_at)
                    VALUES
                        (@modeA, 'realtime', 1, @lvlA, @uidA, @uidB, NULL,
                         'in_progress', @roundsCount, @qPerRound, @secPerQ, 1, 1,
                         @powerupsJson, @powerupsJson, @expiresStr, @nowStr)
                    """,
                    new { modeA, lvlA, uidA, uidB, roundsCount, qPerRound, secPerQ, powerupsJson, expiresStr, nowStr }, tx);

                conn.Exec(
                    """
                    INSERT INTO duel_rounds (match_id, round_number, chooser_slot, offered_subject_ids_json, started_at)
                    VALUES (@matchId, 1, 1, @offeredJson, @nowStr)
                    """,
                    new { matchId, offeredJson = JsonSerializer.Serialize(offered), nowStr }, tx);

                conn.Exec("DELETE FROM duel_matchmaking_queue WHERE user_id IN (@uidA, @uidB)", new { uidA, uidB }, tx);
                consumed.Add(uidA);
                consumed.Add(uidB);

                results.Add(new QueueMatchResult(matchId, uidA, uidB, modeA, "realtime", b.S("full_name"), false));
            }
        }

        // 2) Fallback ke Bot AI untuk pemain yang menunggu >= duel_bot_wait_seconds
        foreach (var q in queued)
        {
            var uid = q.L("user_id");
            if (consumed.Contains(uid)) continue;

            var waited = (nowUtc - LifeService.Parse(q.S("enqueued_at"))).TotalSeconds;
            if (waited < botWaitSec) continue;

            var mode = q.S("mode");
            var lvl = q.S("education_level");
            var rating = q.I("rating") > 0 ? q.I("rating") : 1000;
            var offered = PickOfferedSubjects(conn, tx, lvl, qPerRound, excludeSubjectId: null);
            if (offered.Length == 0) continue;

            var bot = DuelBotService.PickForRating(rating);
            var botJson = DuelBotService.SerializeBot(bot);
            var powerupsJson = mode == "tactical"
                ? JsonSerializer.Serialize(PowerupInventory.CreateTacticalDefault(), JsonOpts)
                : JsonSerializer.Serialize(PowerupInventory.CreateEmpty(), JsonOpts);

            var matchId = conn.Insert(
                """
                INSERT INTO duel_matches
                    (mode, match_type, is_ranked, education_level, player1_id, player2_id, bot_profile_json,
                     status, total_rounds, questions_per_round, seconds_per_question, current_round, current_turn_slot,
                     p1_powerups_json, p2_powerups_json, expires_at, created_at)
                VALUES
                    (@mode, 'bot', 1, @lvl, @uid, NULL, @botJson,
                     'in_progress', @roundsCount, @qPerRound, @secPerQ, 1, 1,
                     @powerupsJson, @powerupsJson, @expiresStr, @nowStr)
                """,
                new { mode, lvl, uid, botJson, roundsCount, qPerRound, secPerQ, powerupsJson, expiresStr, nowStr }, tx);

            conn.Exec(
                """
                INSERT INTO duel_rounds (match_id, round_number, chooser_slot, offered_subject_ids_json, started_at)
                VALUES (@matchId, 1, 1, @offeredJson, @nowStr)
                """,
                new { matchId, offeredJson = JsonSerializer.Serialize(offered), nowStr }, tx);

            conn.Exec("DELETE FROM duel_matchmaking_queue WHERE user_id=@uid", new { uid }, tx);
            consumed.Add(uid);

            results.Add(new QueueMatchResult(matchId, uid, null, mode, "bot", bot.Name, true));
        }

        tx.Commit();
        return results;
    }

    /// <summary>
    /// Loop Expiry & WO Worker (Fase G6):
    /// - Tantangan waiting_accept yang kadaluarsa -> status='expired'.
    /// - Duel in_progress yang kadaluarsa -> diselesaikan otomatis sebagai WO (Walkover) dan update Elo/XP.
    /// </summary>
    public static List<ExpiredMatchResult> ProcessExpiredMatches(Db db, DateTime nowUtc)
    {
        var results = new List<ExpiredMatchResult>();
        var nowStr = LifeService.Format(nowUtc);

        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        var expiredInvites = conn.Query(
            """
            SELECT id, player1_id, player2_id
            FROM duel_matches
            WHERE status = 'waiting_accept' AND expires_at <= @nowStr
            """,
            new { nowStr }, tx);

        foreach (var inv in expiredInvites)
        {
            var mId = inv.L("id");
            var p1 = inv.L("player1_id");
            var p2 = inv.TryGetValue("player2_id", out var p2v) && p2v != null ? (long?)Convert.ToInt64(p2v) : null;
            conn.Exec(
                "UPDATE duel_matches SET status='expired', finished_at=@nowStr WHERE id=@mId",
                new { nowStr, mId }, tx);
            results.Add(new ExpiredMatchResult(mId, p1, p2, "expired", 0, null));
        }

        var expiredActive = conn.Query(
            """
            SELECT *
            FROM duel_matches
            WHERE status = 'in_progress' AND expires_at <= @nowStr
            """,
            new { nowStr }, tx);

        foreach (var m in expiredActive)
        {
            var mId = m.L("id");
            var p1 = m.L("player1_id");
            var p2 = m.TryGetValue("player2_id", out var p2v) && p2v != null ? (long?)Convert.ToInt64(p2v) : null;
            var curRound = m.I("current_round");
            var rRow = conn.QueryOne(
                "SELECT chooser_slot, chosen_subject_id, p1_completed, p2_completed FROM duel_rounds WHERE match_id=@mId AND round_number=@curRound",
                new { mId, curRound }, tx);

            int winnerSlot;
            if (m.S("match_type") == "bot")
            {
                // Jika duel melawan Bot timeout, pemain manusia (slot 1) tidak menyelesaikan giliran -> Bot (slot 2) menang WO
                winnerSlot = 2;
            }
            else if (rRow != null)
            {
                var hasSubject = rRow.TryGetValue("chosen_subject_id", out var cs) && cs != null;
                var p1Done = rRow.I("p1_completed") == 1;
                var p2Done = rRow.I("p2_completed") == 1;
                if (!hasSubject)
                {
                    winnerSlot = rRow.I("chooser_slot") == 1 ? 2 : 1;
                }
                else if (p1Done && !p2Done)
                {
                    winnerSlot = 1;
                }
                else if (p2Done && !p1Done)
                {
                    winnerSlot = 2;
                }
                else
                {
                    winnerSlot = m.I("current_turn_slot") == 1 ? 2 : 1;
                }
            }
            else
            {
                winnerSlot = m.I("current_turn_slot") == 1 ? 2 : 1;
            }

            FinalizeMatchInternal(db, conn, tx, m, forcedWinnerSlot: winnerSlot, nowUtc);
            long? winnerId = winnerSlot == 1 ? p1 : (winnerSlot == 2 ? p2 : null);
            results.Add(new ExpiredMatchResult(mId, p1, p2, "finished", winnerSlot, winnerId));
        }

        tx.Commit();
        return results;
    }

    // ==================== HELPER INTERNAL ====================

    private static int GetParticipantSlot(Dictionary<string, object?> m, long userId)
    {
        if (m.L("player1_id") == userId) return 1;
        if (m.TryGetValue("player2_id", out var p2v) && p2v != null && Convert.ToInt64(p2v) == userId) return 2;
        return 0;
    }

    private static long[] PickOfferedSubjects(
        DbConnection conn,
        DbTransaction tx,
        string level,
        int minQuestions,
        long? excludeSubjectId)
    {
        var effectiveLevel = LevelRules.IsGeneralLevel(level) ? "UMUM" : level;
        var rows = conn.Query(
            """
            SELECT s.id
            FROM subjects s
            JOIN categories c ON c.id = s.category_id
            WHERE c.name = @effectiveLevel
              AND s.is_active = 1
              AND (SELECT COUNT(1) FROM questions q WHERE q.subject_id = s.id AND q.type = 'multiple_choice') >= @minQuestions
            """,
            new { effectiveLevel, minQuestions }, tx);

        var ids = rows.Select(r => r.L("id")).ToList();
        if (excludeSubjectId.HasValue && ids.Count > 3)
            ids.Remove(excludeSubjectId.Value);

        return ids.OrderBy(_ => Random.Shared.Next()).Take(3).ToArray();
    }

    private static long[] PickUniqueRoundQuestions(
        DbConnection conn,
        DbTransaction tx,
        long matchId,
        long subjectId,
        int count)
    {
        // Kumpulkan semua question_id yang sudah dipakai di ronde-ronde sebelumnya pada match ini
        var prevRounds = conn.Query("SELECT question_ids_json FROM duel_rounds WHERE match_id=@matchId AND question_ids_json IS NOT NULL",
            new { matchId }, tx);
        var used = new HashSet<long>();
        foreach (var pr in prevRounds)
        {
            foreach (var qid in ParseLongArray(pr.SN("question_ids_json")))
                used.Add(qid);
        }

        var pool = conn.Query(
            "SELECT id FROM questions WHERE subject_id=@subjectId AND type='multiple_choice'",
            new { subjectId }, tx)
            .Select(r => r.L("id"))
            .Where(id => !used.Contains(id))
            .OrderBy(_ => Random.Shared.Next())
            .Take(count)
            .ToArray();

        return pool;
    }

    private static void UpdateQuestionStats(
        DbConnection conn,
        DbTransaction tx,
        Dictionary<string, object?> qRow,
        int origSelected,
        bool isCorrect)
    {
        var qId = qRow.L("id");
        var counts = ParseIntArray(qRow.SN("option_stats_json"));
        if (counts.Length != 4) counts = new int[4];
        if (origSelected >= 0 && origSelected < 4)
            counts[origSelected]++;

        var statsJson = JsonSerializer.Serialize(counts);
        var corrInc = isCorrect ? 1 : 0;
        conn.Exec(
            """
            UPDATE questions
            SET times_answered = times_answered + 1,
                times_correct = times_correct + @corrInc,
                option_stats_json = @statsJson
            WHERE id = @qId
            """,
            new { corrInc, statsJson, qId }, tx);
    }

    private static int[] BuildCrowdPercentages(Dictionary<string, object?> qRow, int[] optionMap, int correctClientIdx)
    {
        var optCount = Math.Max(2, optionMap.Length);
        var origCounts = ParseIntArray(qRow.SN("option_stats_json"));
        var totalSamples = origCounts.Length == 4 ? origCounts.Sum() : 0;

        var pct = new int[optCount];
        if (totalSamples >= 10)
        {
            var raw = new double[optCount];
            for (var i = 0; i < optCount; i++)
            {
                var origIdx = optionMap[i];
                var c = (origIdx >= 0 && origIdx < origCounts.Length) ? origCounts[origIdx] : 0;
                raw[i] = c * 100.0 / totalSamples;
            }
            var sum = 0;
            for (var i = 0; i < optCount - 1; i++)
            {
                pct[i] = (int)Math.Round(raw[i]);
                sum += pct[i];
            }
            pct[optCount - 1] = Math.Max(0, 100 - sum);
            return pct;
        }

        // Distribusi realistis alami bila sampel historis masih < 10 (jawaban benar unggul 52%-68%)
        var correctPct = Random.Shared.Next(52, 69);
        pct[correctClientIdx] = correctPct;
        var rem = 100 - correctPct;
        var otherIndices = Enumerable.Range(0, optCount).Where(i => i != correctClientIdx).ToArray();
        for (var i = 0; i < otherIndices.Length; i++)
        {
            if (i == otherIndices.Length - 1)
            {
                pct[otherIndices[i]] = rem;
            }
            else
            {
                var share = Random.Shared.Next(3, Math.Max(4, rem - (otherIndices.Length - 1 - i) * 3));
                pct[otherIndices[i]] = share;
                rem -= share;
            }
        }
        return pct;
    }

    private static bool TryConsumeQuota(PowerupInventory inv, string pType)
    {
        switch (pType)
        {
            case "fifty_fifty":
                if (inv.FiftyFifty <= 0) return false;
                inv.FiftyFifty--;
                return true;
            case "double_points":
                if (inv.DoublePoints <= 0) return false;
                inv.DoublePoints--;
                return true;
            case "extra_time":
                if (inv.ExtraTime <= 0) return false;
                inv.ExtraTime--;
                return true;
            case "crowd_stats":
                if (inv.CrowdStats <= 0) return false;
                inv.CrowdStats--;
                return true;
            case "shield":
                if (inv.Shield <= 0) return false;
                inv.Shield--;
                return true;
            default:
                return false;
        }
    }

    private static string? ResolveFunFact(Dictionary<string, object?> qRow)
    {
        var ff = qRow.SN("fun_fact");
        if (!string.IsNullOrWhiteSpace(ff)) return ff.Trim();
        var sa = qRow.SN("sample_answer");
        return string.IsNullOrWhiteSpace(sa) ? null : sa.Trim();
    }

    private static PowerupInventory ParsePowerups(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return PowerupInventory.CreateEmpty();
        try { return JsonSerializer.Deserialize<PowerupInventory>(json, JsonOpts) ?? PowerupInventory.CreateEmpty(); }
        catch { return PowerupInventory.CreateEmpty(); }
    }

    private static long[] ParseLongArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<long>();
        try { return JsonSerializer.Deserialize<long[]>(json) ?? Array.Empty<long>(); }
        catch { return Array.Empty<long>(); }
    }

    private static int[] ParseIntArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<int>();
        try { return JsonSerializer.Deserialize<int[]>(json) ?? Array.Empty<int>(); }
        catch { return Array.Empty<int>(); }
    }

    private static string[] ParseStringArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
        try { return JsonSerializer.Deserialize<string[]>(json) ?? Array.Empty<string>(); }
        catch { return Array.Empty<string>(); }
    }
}
