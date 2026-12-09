using System.Data.Common;
using QuizApp.Api.Data;
using QuizApp.Api.Models;

namespace QuizApp.Api.Services;

/// <summary>
/// Layanan Sosial & Avatar Builder untuk Duel Otak:
/// Katalog & penyimpanan Avatar SVG Modular, Kode Teman, Pencarian Pengguna, Pertemanan & Rekor Head-to-Head.
/// </summary>
public static class SocialService
{
    public static HashSet<string> LoadAchievements(DbConnection conn, long userId)
    {
        var rows = conn.Query("SELECT achievement_code FROM user_achievements WHERE user_id=@userId", new { userId });
        return new HashSet<string>(rows.Select(r => r.S("achievement_code")), StringComparer.OrdinalIgnoreCase);
    }

    public static object BuildAvatarCatalog(DbConnection conn, Dictionary<string, object?> userRow)
    {
        var userId = userRow.L("id");
        var achievements = LoadAchievements(conn, userId);
        var (unlockedAcc, unlockedFrames) = AvatarBuilderService.ComputeUnlocks(userRow, achievements);

        var currentConfig = AvatarBuilderService.ParseOrDefault(
            userRow.SN("avatar_id"),
            userRow.SN("avatar_config_json"));

        return new
        {
            currentAvatarId = string.IsNullOrWhiteSpace(userRow.SN("avatar_id")) ? "av_01" : userRow.S("avatar_id"),
            currentConfig,
            division = AvatarBuilderService.GetDivision(userRow.I("duel_rating") > 0 ? userRow.I("duel_rating") : 1000),
            presets = AvatarBuilderService.Presets,
            layers = new
            {
                skins = AvatarBuilderService.Skins,
                hairs = AvatarBuilderService.Hairs,
                hairColors = AvatarBuilderService.HairColors,
                eyes = AvatarBuilderService.Eyes,
                mouths = AvatarBuilderService.Mouths,
                accessories = AvatarBuilderService.Accessories.Select(a => new
                {
                    a.Id,
                    a.Label,
                    a.Value,
                    unlocked = unlockedAcc.Contains(a.Id),
                    unlockRule = a.UnlockRule
                }),
                outfits = AvatarBuilderService.Outfits,
                bgColors = AvatarBuilderService.BgColors,
                frames = AvatarBuilderService.Frames.Select(f => new
                {
                    f.Id,
                    f.Label,
                    f.Value,
                    unlocked = unlockedFrames.Contains(f.Id),
                    unlockRule = f.UnlockRule
                })
            },
            unlockedAccessories = unlockedAcc.OrderBy(x => x).ToArray(),
            unlockedFrames = unlockedFrames.OrderBy(x => x).ToArray()
        };
    }

    public static (object? Result, IResult? Error) UpdateAvatar(
        Db db,
        Dictionary<string, object?> userRow,
        AvatarUpdateRequest req)
    {
        using var conn = db.Open();
        var userId = userRow.L("id");
        var achievements = LoadAchievements(conn, userId);
        var (unlockedAcc, unlockedFrames) = AvatarBuilderService.ComputeUnlocks(userRow, achievements);

        var (avatarId, config, errMsg, isLocked) = AvatarBuilderService.ValidateAndNormalize(req, unlockedAcc, unlockedFrames);
        if (errMsg != null)
        {
            return (null, Results.Json(new
            {
                error = errMsg,
                code = isLocked ? "AVATAR_ITEM_LOCKED" : "INVALID_AVATAR"
            }, statusCode: isLocked ? 403 : 400));
        }

        var json = AvatarBuilderService.SerializeConfig(config);
        conn.Exec(
            "UPDATE users SET avatar_id=@avatarId, avatar_config_json=@json WHERE id=@userId",
            new { avatarId, json, userId });

        return (new
        {
            avatarId,
            avatarConfig = config,
            message = "Avatar berhasil diperbarui!"
        }, null);
    }

    public static List<object> SearchUsers(Db db, long currentUserId, string query, bool allowStudents)
    {
        var q = (query ?? "").Trim();
        if (q.Length < 2) return new List<object>();

        using var conn = db.Open();
        var levelFilter = allowStudents ? "1=1" : "u.education_level = 'UMUM'";
        var rows = conn.Query(
            $"""
            SELECT u.id, u.full_name, u.education_level, u.pro_tier, u.avatar_id, u.avatar_config_json,
                   u.friend_code, u.duel_rating, u.duel_wins, u.duel_losses, u.duel_draws, u.duel_level
            FROM users u
            WHERE u.id <> @currentUserId
              AND {levelFilter}
              AND (
                  LOWER(COALESCE(u.friend_code, '')) = LOWER(@exact)
                  OR LOWER(u.full_name) LIKE LOWER(@like)
                  OR LOWER(u.email) LIKE LOWER(@like)
              )
            ORDER BY u.duel_rating DESC, u.id ASC
            LIMIT 20
            """,
            new { currentUserId, exact = q, like = $"%{q}%" });

        var relRows = conn.Query(
            """
            SELECT id, requester_id, addressee_id, status
            FROM friendships
            WHERE requester_id = @currentUserId OR addressee_id = @currentUserId
            """,
            new { currentUserId });

        var relMap = new Dictionary<long, (long FriendshipId, string Status, bool IsIncoming)>();
        foreach (var r in relRows)
        {
            var reqId = r.L("requester_id");
            var addId = r.L("addressee_id");
            var otherId = reqId == currentUserId ? addId : reqId;
            relMap[otherId] = (r.L("id"), r.S("status"), addId == currentUserId);
        }

        return rows.Select(u =>
        {
            var uid = u.L("id");
            var rating = u.I("duel_rating") > 0 ? u.I("duel_rating") : 1000;
            var hasRel = relMap.TryGetValue(uid, out var rel);
            var relation = !hasRel
                ? "none"
                : rel.Status == "accepted"
                    ? "friends"
                    : rel.Status == "blocked"
                        ? "blocked"
                        : (rel.IsIncoming ? "incoming_pending" : "outgoing_pending");

            return (object)new
            {
                id = uid,
                fullName = u.S("full_name"),
                friendCode = u.S("friend_code"),
                educationLevel = u.S("education_level"),
                proTier = u.S("pro_tier"),
                avatarId = string.IsNullOrWhiteSpace(u.SN("avatar_id")) ? "av_01" : u.S("avatar_id"),
                avatarConfig = AvatarBuilderService.ParseOrDefault(u.SN("avatar_id"), u.SN("avatar_config_json")),
                duelRating = rating,
                duelDivision = AvatarBuilderService.GetDivision(rating),
                duelLevel = Math.Max(1, u.I("duel_level")),
                duelWins = u.I("duel_wins"),
                duelLosses = u.I("duel_losses"),
                duelDraws = u.I("duel_draws"),
                relation,
                friendshipId = hasRel ? (long?)rel.FriendshipId : null
            };
        }).ToList();
    }

    public static object GetFriendsOverview(Db db, long currentUserId, PresenceTracker? presence = null)
    {
        using var conn = db.Open();
        var rows = conn.Query(
            """
            SELECT f.id AS friendship_id, f.requester_id, f.addressee_id, f.status, f.created_at, f.updated_at,
                   u.id AS other_id, u.full_name, u.friend_code, u.pro_tier,
                   u.avatar_id, u.avatar_config_json, u.duel_rating, u.duel_level,
                   u.duel_wins, u.duel_losses, u.duel_draws, u.duel_streak
            FROM friendships f
            JOIN users u ON u.id = CASE WHEN f.requester_id = @currentUserId THEN f.addressee_id ELSE f.requester_id END
            WHERE (f.requester_id = @currentUserId OR f.addressee_id = @currentUserId)
              AND f.status IN ('accepted', 'pending')
            ORDER BY f.updated_at DESC, f.id DESC
            """,
            new { currentUserId });

        // Hitung rekor Head-to-Head antar user & teman dari duel_matches yang selesai
        var h2hRows = conn.Query(
            """
            SELECT player1_id, player2_id, winner_id
            FROM duel_matches
            WHERE status = 'finished'
              AND player2_id IS NOT NULL
              AND (player1_id = @currentUserId OR player2_id = @currentUserId)
            """,
            new { currentUserId });

        var h2h = new Dictionary<long, (int MyWins, int FriendWins, int Draws)>();
        foreach (var m in h2hRows)
        {
            var p1 = m.L("player1_id");
            var p2 = m.L("player2_id");
            var other = p1 == currentUserId ? p2 : p1;
            (int MyWins, int FriendWins, int Draws) cur = h2h.TryGetValue(other, out var prev) ? prev : (0, 0, 0);
            var winId = m.TryGetValue("winner_id", out var wv) && wv != null ? Convert.ToInt64(wv) : 0;
            if (winId == currentUserId) cur.MyWins++;
            else if (winId == other) cur.FriendWins++;
            else cur.Draws++;
            h2h[other] = cur;
        }

        var friends = new List<object>();
        var incoming = new List<object>();
        var outgoing = new List<object>();

        foreach (var r in rows)
        {
            var otherId = r.L("other_id");
            var rating = r.I("duel_rating") > 0 ? r.I("duel_rating") : 1000;
            (int MyWins, int FriendWins, int Draws) rec = h2h.TryGetValue(otherId, out var h) ? h : (0, 0, 0);

            var item = new
            {
                friendshipId = r.L("friendship_id"),
                userId = otherId,
                fullName = r.S("full_name"),
                friendCode = r.S("friend_code"),
                proTier = r.S("pro_tier"),
                avatarId = string.IsNullOrWhiteSpace(r.SN("avatar_id")) ? "av_01" : r.S("avatar_id"),
                avatarConfig = AvatarBuilderService.ParseOrDefault(r.SN("avatar_id"), r.SN("avatar_config_json")),
                duelRating = rating,
                duelDivision = AvatarBuilderService.GetDivision(rating),
                duelLevel = Math.Max(1, r.I("duel_level")),
                duelWins = r.I("duel_wins"),
                duelLosses = r.I("duel_losses"),
                duelDraws = r.I("duel_draws"),
                duelStreak = r.I("duel_streak"),
                isOnline = presence?.IsOnline(otherId) ?? false,
                headToHead = new
                {
                    myWins = rec.MyWins,
                    friendWins = rec.FriendWins,
                    draws = rec.Draws
                },
                createdAt = r.S("created_at")
            };

            var st = r.S("status");
            if (st == "accepted")
                friends.Add(item);
            else if (r.L("addressee_id") == currentUserId)
                incoming.Add(item);
            else
                outgoing.Add(item);
        }

        return new
        {
            friends,
            incoming,
            outgoing,
            totalFriends = friends.Count,
            pendingIncomingCount = incoming.Count
        };
    }

    public static (object? Result, IResult? Error) SendFriendRequest(
        Db db,
        long currentUserId,
        FriendRequestCreate req,
        bool allowStudents,
        DateTime nowUtc)
    {
        using var conn = db.Open();
        Dictionary<string, object?>? target = null;

        if (req.TargetUserId.HasValue && req.TargetUserId.Value > 0)
        {
            target = conn.QueryOne("SELECT id, full_name, education_level, friend_code FROM users WHERE id=@id",
                new { id = req.TargetUserId.Value });
        }
        else if (!string.IsNullOrWhiteSpace(req.FriendCode))
        {
            target = conn.QueryOne("SELECT id, full_name, education_level, friend_code FROM users WHERE LOWER(friend_code)=LOWER(@code)",
                new { code = req.FriendCode.Trim() });
        }
        else
        {
            return (null, Results.BadRequest(new { error = "Isi targetUserId atau friendCode tujuan." }));
        }

        if (target == null)
            return (null, Results.NotFound(new { error = "Pengguna tujuan tidak ditemukan." }));

        var targetId = target.L("id");
        if (targetId == currentUserId)
            return (null, Results.BadRequest(new { error = "Kamu tidak bisa menambahkan dirimu sendiri sebagai teman." }));

        if (!allowStudents && !LevelRules.IsGeneralLevel(target.S("education_level")))
            return (null, Results.Json(new
            {
                error = "Pengguna tujuan berada pada mode belajar siswa dan tidak menerima pertemanan Duel.",
                code = "TARGET_NOT_ELIGIBLE"
            }, statusCode: 403));

        var existing = conn.QueryOne(
            """
            SELECT id, requester_id, addressee_id, status
            FROM friendships
            WHERE (requester_id=@me AND addressee_id=@other)
               OR (requester_id=@other AND addressee_id=@me)
            """,
            new { me = currentUserId, other = targetId });

        var nowStr = LifeService.Format(nowUtc);

        if (existing != null)
        {
            var st = existing.S("status");
            if (st == "accepted")
                return (null, Results.Conflict(new { error = "Kalian sudah berteman." }));
            if (st == "blocked")
                return (null, Results.Json(new { error = "Tidak dapat mengirim permintaan pertemanan." }, statusCode: 403));

            // Jika pihak lawan sudah mengirim permintaan sebelumnya, langsung terima otomatis!
            if (existing.L("requester_id") == targetId && st == "pending")
            {
                var fid = existing.L("id");
                conn.Exec("UPDATE friendships SET status='accepted', updated_at=@nowStr WHERE id=@fid", new { nowStr, fid });
                return (new
                {
                    friendshipId = fid,
                    status = "accepted",
                    autoAccepted = true,
                    message = $"Kamu dan {target.S("full_name")} sekarang resmi berteman!"
                }, null);
            }

            return (null, Results.Conflict(new { error = "Permintaan pertemanan sudah dikirim dan menunggu persetujuan." }));
        }

        var newId = conn.Insert(
            """
            INSERT INTO friendships (requester_id, addressee_id, status, created_at, updated_at)
            VALUES (@me, @other, 'pending', @nowStr, @nowStr)
            """,
            new { me = currentUserId, other = targetId, nowStr });

        return (new
        {
            friendshipId = newId,
            status = "pending",
            autoAccepted = false,
            targetName = target.S("full_name"),
            message = $"Permintaan pertemanan dikirim ke {target.S("full_name")}."
        }, null);
    }

    public static (object? Result, IResult? Error) AcceptFriendRequest(Db db, long currentUserId, long friendshipId, DateTime nowUtc)
    {
        using var conn = db.Open();
        var row = conn.QueryOne("SELECT id, requester_id, addressee_id, status FROM friendships WHERE id=@id", new { id = friendshipId });
        if (row == null)
            return (null, Results.NotFound(new { error = "Permintaan pertemanan tidak ditemukan." }));

        if (row.L("addressee_id") != currentUserId)
            return (null, Results.Json(new { error = "Hanya penerima permintaan yang dapat menyetujui pertemanan ini." }, statusCode: 403));

        if (row.S("status") == "accepted")
            return (new { friendshipId, status = "accepted", message = "Sudah berteman." }, null);

        var nowStr = LifeService.Format(nowUtc);
        conn.Exec("UPDATE friendships SET status='accepted', updated_at=@nowStr WHERE id=@id", new { nowStr, id = friendshipId });
        return (new { friendshipId, status = "accepted", message = "Permintaan pertemanan disetujui!" }, null);
    }

    public static (object? Result, IResult? Error) DeclineOrRemoveFriendship(Db db, long currentUserId, long friendshipId)
    {
        using var conn = db.Open();
        var row = conn.QueryOne("SELECT id, requester_id, addressee_id, status FROM friendships WHERE id=@id", new { id = friendshipId });
        if (row == null)
            return (null, Results.NotFound(new { error = "Data pertemanan tidak ditemukan." }));

        if (row.L("requester_id") != currentUserId && row.L("addressee_id") != currentUserId)
            return (null, Results.Json(new { error = "Kamu tidak berhak mengubah data pertemanan ini." }, statusCode: 403));

        conn.Exec("DELETE FROM friendships WHERE id=@id", new { id = friendshipId });
        return (new { friendshipId, removed = true, message = "Data pertemanan dihapus." }, null);
    }
}
