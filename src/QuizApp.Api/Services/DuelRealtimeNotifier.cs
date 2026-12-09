using Microsoft.AspNetCore.SignalR;
using QuizApp.Api.Hubs;

namespace QuizApp.Api.Services;

/// <summary>
/// Layanan pengirim notifikasi real-time SignalR (/quiz/hubs/duel) dari REST Endpoints & Background Workers.
/// Mengirim ke koneksi unik masing-masing peserta melalui PresenceTracker sehingga bebas duplikasi event.
/// </summary>
public sealed class DuelRealtimeNotifier
{
    private readonly IHubContext<DuelHub> _hub;
    private readonly PresenceTracker _presence;

    public DuelRealtimeNotifier(IHubContext<DuelHub> hub, PresenceTracker presence)
    {
        _hub = hub;
        _presence = presence;
    }

    public async Task NotifyChallengeReceivedAsync(long targetUserId, object matchSummary)
    {
        if (targetUserId <= 0) return;
        var conns = _presence.GetConnectionsForUsers(targetUserId);
        if (conns.Count == 0) return;
        try
        {
            await _hub.Clients.Clients(conns).SendAsync("ChallengeReceived", matchSummary);
        }
        catch { /* mode hybrid: fallback turn-based di database tetap aman */ }
    }

    public async Task NotifyMatchMatchedAsync(long player1Id, long? player2Id, object payload)
    {
        var conns = _presence.GetConnectionsForUsers(player1Id, player2Id ?? 0);
        if (conns.Count == 0) return;
        try
        {
            await _hub.Clients.Clients(conns).SendAsync("MatchMatched", payload);
        }
        catch { /* fallback turn-based */ }
    }

    public async Task NotifyMatchUpdatedAsync(long matchId, long player1Id, long? player2Id, string reason, object? data = null)
    {
        var conns = _presence.GetConnectionsForUsers(player1Id, player2Id ?? 0);
        if (conns.Count == 0) return;
        try
        {
            await _hub.Clients.Clients(conns).SendAsync("MatchUpdated", new
            {
                matchId,
                reason,
                data
            });
        }
        catch { /* fallback turn-based */ }
    }
}
