using System.Collections.Concurrent;

namespace QuizApp.Api.Services;

/// <summary>
/// Pelacak status online real-time, keanggotaan ruang duel (match room),
/// masa tenggang disconnect (20 detik), dan pembatasan throttle Quick Emotes untuk SignalR DuelHub.
/// </summary>
public sealed class PresenceTracker
{
    public const int DisconnectGraceSeconds = 20;
    public const int EmoteCooldownMs = 1500;

    private readonly object _lock = new();
    private readonly Dictionary<long, HashSet<string>> _userConnections = new();
    private readonly Dictionary<string, long> _connectionToUser = new();
    private readonly Dictionary<string, HashSet<long>> _connectionMatches = new();
    private readonly Dictionary<(long MatchId, long UserId), DateTime> _graceDisconnects = new();
    private readonly ConcurrentDictionary<(long UserId, long MatchId), DateTime> _lastEmoteUtc = new();

    public (bool BecameOnline, List<long> ReconnectedMatchIds) UserConnected(long userId, string connectionId, DateTime nowUtc)
    {
        lock (_lock)
        {
            var becameOnline = false;
            if (!_userConnections.TryGetValue(userId, out var set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                _userConnections[userId] = set;
                becameOnline = true;
            }
            set.Add(connectionId);
            _connectionToUser[connectionId] = userId;

            // Cek apakah user baru saja reconnect dalam grace period 20 detik
            var reconnectedMatches = new List<long>();
            var expiredKeys = new List<(long, long)>();
            foreach (var kv in _graceDisconnects)
            {
                if (kv.Key.UserId == userId)
                {
                    if ((nowUtc - kv.Value).TotalSeconds <= DisconnectGraceSeconds)
                        reconnectedMatches.Add(kv.Key.MatchId);
                    expiredKeys.Add(kv.Key);
                }
                else if ((nowUtc - kv.Value).TotalSeconds > DisconnectGraceSeconds * 3)
                {
                    expiredKeys.Add(kv.Key);
                }
            }
            foreach (var k in expiredKeys)
                _graceDisconnects.Remove(k);

            return (becameOnline, reconnectedMatches);
        }
    }

    public (long UserId, bool BecameOffline, List<long> ActiveMatchIds) UserDisconnected(string connectionId, DateTime nowUtc)
    {
        lock (_lock)
        {
            if (!_connectionToUser.Remove(connectionId, out var userId))
                return (0, false, new List<long>());

            var joinedMatches = new List<long>();
            if (_connectionMatches.Remove(connectionId, out var mSet))
                joinedMatches.AddRange(mSet);

            var becameOffline = false;
            if (_userConnections.TryGetValue(userId, out var set))
            {
                set.Remove(connectionId);
                if (set.Count == 0)
                {
                    _userConnections.Remove(userId);
                    becameOffline = true;
                    foreach (var mId in joinedMatches)
                        _graceDisconnects[(mId, userId)] = nowUtc;
                }
            }

            return (userId, becameOffline, joinedMatches);
        }
    }

    public void JoinMatch(string connectionId, long matchId)
    {
        lock (_lock)
        {
            if (!_connectionMatches.TryGetValue(connectionId, out var set))
            {
                set = new HashSet<long>();
                _connectionMatches[connectionId] = set;
            }
            set.Add(matchId);
        }
    }

    public void LeaveMatch(string connectionId, long matchId)
    {
        lock (_lock)
        {
            if (_connectionMatches.TryGetValue(connectionId, out var set))
            {
                set.Remove(matchId);
                if (set.Count == 0) _connectionMatches.Remove(connectionId);
            }
        }
    }

    public bool IsOnline(long userId)
    {
        lock (_lock)
        {
            return _userConnections.TryGetValue(userId, out var set) && set.Count > 0;
        }
    }

    public HashSet<long> GetOnlineUsers(IEnumerable<long> candidateIds)
    {
        lock (_lock)
        {
            var res = new HashSet<long>();
            foreach (var id in candidateIds)
            {
                if (_userConnections.TryGetValue(id, out var set) && set.Count > 0)
                    res.Add(id);
            }
            return res;
        }
    }

    public List<string> GetConnectionsForUsers(params long[] userIds)
    {
        lock (_lock)
        {
            var res = new HashSet<string>(StringComparer.Ordinal);
            foreach (var uid in userIds)
            {
                if (uid <= 0) continue;
                if (_userConnections.TryGetValue(uid, out var set))
                {
                    foreach (var cid in set) res.Add(cid);
                }
            }
            return res.ToList();
        }
    }

    public bool TryConsumeEmoteSlot(long userId, long matchId, DateTime nowUtc, out int retryAfterMs)
    {
        var key = (userId, matchId);
        if (_lastEmoteUtc.TryGetValue(key, out var last))
        {
            var elapsed = (nowUtc - last).TotalMilliseconds;
            if (elapsed < EmoteCooldownMs)
            {
                retryAfterMs = Math.Max(100, (int)Math.Ceiling(EmoteCooldownMs - elapsed));
                return false;
            }
        }
        _lastEmoteUtc[key] = nowUtc;
        retryAfterMs = 0;
        return true;
    }
}
