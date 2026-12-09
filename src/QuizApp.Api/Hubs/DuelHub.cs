using Microsoft.AspNetCore.SignalR;
using QuizApp.Api.Data;
using QuizApp.Api.Services;

namespace QuizApp.Api.Hubs;

/// <summary>
/// Fase G6: SignalR Hub Real-Time untuk Duel Otak (/quiz/hubs/duel).
/// Mengautentikasi token HMAC-SHA256 secara ketat, menegakkan isolasi siswa,
/// melacak presence teman online, mengelola Quick Emotes non-toksik, serta grace period 20 detik.
/// </summary>
public sealed class DuelHub : Hub
{
    public sealed record EmoteDef(string Code, string Emoji, string Label);

    public static readonly Dictionary<string, EmoteDef> AllowedEmotes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["good_luck"] = new("good_luck", "🍀", "Semangat!"),
        ["nice_answer"] = new("nice_answer", "👏", "Jawaban Keren!"),
        ["thinking"] = new("thinking", "🤔", "Hmm... Sulit!"),
        ["wow"] = new("wow", "😮", "Wah, Cepat Banget!"),
        ["gg"] = new("gg", "🤝", "Pertandingan Seru!"),
        ["fire"] = new("fire", "🔥", "On Fire!")
    };

    private readonly Db _db;
    private readonly TokenService _tokens;
    private readonly PresenceTracker _presence;
    private readonly IClock _clock;

    public DuelHub(Db db, TokenService tokens, PresenceTracker presence, IClock clock)
    {
        _db = db;
        _tokens = tokens;
        _presence = presence;
        _clock = clock;
    }

    public override async Task OnConnectedAsync()
    {
        var httpCtx = Context.GetHttpContext();
        var rawToken = ExtractHubToken(httpCtx);
        var parsed = _tokens.Validate(rawToken);
        if (parsed == null || parsed.Value.Role != "student")
        {
            Context.Abort();
            return;
        }

        if (!AppSettingsService.GetBool(_db, "duel_enabled", true))
        {
            Context.Abort();
            return;
        }

        Dictionary<string, object?>? user;
        List<long> friendIds;
        using (var conn = _db.Open())
        {
            user = conn.QueryOne("SELECT id, full_name, education_level FROM users WHERE id=@id", new { id = parsed.Value.Id });
            if (user == null)
            {
                Context.Abort();
                return;
            }

            var allowStudents = AppSettingsService.GetBool(_db, "duel_allow_students", false);
            if (!LevelRules.IsGeneralLevel(user.S("education_level")) && !allowStudents)
            {
                Context.Abort();
                return;
            }

            friendIds = LoadAcceptedFriendIds(conn, user.L("id"));
        }

        var userId = user.L("id");
        Context.Items["userId"] = userId;
        Context.Items["fullName"] = user.S("full_name");

        await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");
        var (becameOnline, reconnectedMatches) = _presence.UserConnected(userId, Context.ConnectionId, _clock.UtcNow);

        if (becameOnline && friendIds.Count > 0)
        {
            var friendConns = _presence.GetConnectionsForUsers(friendIds.ToArray());
            if (friendConns.Count > 0)
            {
                await Clients.Clients(friendConns).SendAsync("FriendPresenceChanged", new
                {
                    userId,
                    isOnline = true
                });
            }
        }

        foreach (var mId in reconnectedMatches)
        {
            var (p1, p2) = DuelService.GetMatchParticipantIds(_db, mId);
            var oppId = p1 == userId ? p2 : p1;
            if (oppId > 0)
            {
                var oppConns = _presence.GetConnectionsForUsers(oppId);
                if (oppConns.Count > 0)
                {
                    await Clients.Clients(oppConns).SendAsync("OpponentReconnected", new
                    {
                        matchId = mId,
                        userId
                    });
                }
            }
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var (userId, becameOffline, activeMatches) = _presence.UserDisconnected(Context.ConnectionId, _clock.UtcNow);
        if (userId > 0 && becameOffline)
        {
            List<long> friendIds;
            using (var conn = _db.Open())
                friendIds = LoadAcceptedFriendIds(conn, userId);

            if (friendIds.Count > 0)
            {
                var friendConns = _presence.GetConnectionsForUsers(friendIds.ToArray());
                if (friendConns.Count > 0)
                {
                    await Clients.Clients(friendConns).SendAsync("FriendPresenceChanged", new
                    {
                        userId,
                        isOnline = false
                    });
                }
            }

            foreach (var mId in activeMatches)
            {
                var (p1, p2) = DuelService.GetMatchParticipantIds(_db, mId);
                var oppId = p1 == userId ? p2 : p1;
                if (oppId > 0)
                {
                    var oppConns = _presence.GetConnectionsForUsers(oppId);
                    if (oppConns.Count > 0)
                    {
                        await Clients.Clients(oppConns).SendAsync("OpponentDisconnected", new
                        {
                            matchId = mId,
                            userId,
                            graceSeconds = PresenceTracker.DisconnectGraceSeconds
                        });
                    }
                }
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    public async Task<object?> JoinMatch(long matchId)
    {
        var userId = RequireHubUserId();
        var (p1, p2) = DuelService.GetMatchParticipantIds(_db, matchId);
        if (p1 != userId && p2 != userId)
            throw new HubException("Kamu bukan peserta pertandingan duel ini.");

        await Groups.AddToGroupAsync(Context.ConnectionId, $"match:{matchId}");
        _presence.JoinMatch(Context.ConnectionId, matchId);

        var (detail, _) = DuelService.GetMatchDetail(_db, userId, matchId);
        return detail;
    }

    public async Task LeaveMatch(long matchId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"match:{matchId}");
        _presence.LeaveMatch(Context.ConnectionId, matchId);
    }

    public async Task SendQuickEmote(long matchId, string emoteCode)
    {
        var userId = RequireHubUserId();
        var fullName = Context.Items.TryGetValue("fullName", out var fn) ? fn?.ToString() ?? "Pemain" : "Pemain";

        var code = (emoteCode ?? "").Trim().ToLowerInvariant();
        if (!AllowedEmotes.TryGetValue(code, out var emote))
            throw new HubException($"Emote '{emoteCode}' tidak diizinkan.");

        var (p1, p2) = DuelService.GetMatchParticipantIds(_db, matchId);
        if (p1 != userId && p2 != userId)
            throw new HubException("Kamu bukan peserta pertandingan duel ini.");

        var nowUtc = _clock.UtcNow;
        if (!_presence.TryConsumeEmoteSlot(userId, matchId, nowUtc, out var retryMs))
            throw new HubException($"Tunggu {Math.Ceiling(retryMs / 1000.0)} detik sebelum mengirim emote lagi.");

        var payload = new
        {
            matchId,
            fromUserId = userId,
            fromName = fullName,
            emoteCode = emote.Code,
            emoji = emote.Emoji,
            label = emote.Label,
            sentAt = LifeService.Format(nowUtc)
        };

        var targetConns = _presence.GetConnectionsForUsers(p1, p2);
        if (targetConns.Count > 0)
            await Clients.Clients(targetConns).SendAsync("QuickEmoteReceived", payload);
    }

    public Task<long[]> GetOnlineFriends()
    {
        var userId = RequireHubUserId();
        List<long> friendIds;
        using (var conn = _db.Open())
            friendIds = LoadAcceptedFriendIds(conn, userId);

        var online = _presence.GetOnlineUsers(friendIds);
        return Task.FromResult(online.OrderBy(x => x).ToArray());
    }

    private long RequireHubUserId()
    {
        if (Context.Items.TryGetValue("userId", out var val) && val is long uid && uid > 0)
            return uid;
        throw new HubException("Sesi tidak valid.");
    }

    private static string? ExtractHubToken(HttpContext? httpCtx)
    {
        if (httpCtx == null) return null;
        if (httpCtx.Request.Query.TryGetValue("access_token", out var at) && !string.IsNullOrWhiteSpace(at))
            return at.ToString().Trim();
        return AuthHelper.ExtractToken(httpCtx.Request);
    }

    private static List<long> LoadAcceptedFriendIds(System.Data.Common.DbConnection conn, long userId)
    {
        var rows = conn.Query(
            """
            SELECT requester_id, addressee_id
            FROM friendships
            WHERE status = 'accepted'
              AND (requester_id = @userId OR addressee_id = @userId)
            """,
            new { userId });

        var list = new List<long>(rows.Count);
        foreach (var r in rows)
        {
            var a = r.L("requester_id");
            var b = r.L("addressee_id");
            list.Add(a == userId ? b : a);
        }
        return list;
    }
}
