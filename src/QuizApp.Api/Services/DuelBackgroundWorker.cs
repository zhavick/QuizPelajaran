using QuizApp.Api.Data;

namespace QuizApp.Api.Services;

/// <summary>
/// Fase G6: Background Worker Duel Otak (Matchmaking 2 dtk, Expiry/WO 60 dtk, & Arsip Musiman Hall of Fame harian).
/// Mengekspos method tick deterministik agar dapat diuji langsung tanpa menunggu timer panjang.
/// </summary>
public sealed class DuelBackgroundWorker : BackgroundService
{
    private readonly Db _db;
    private readonly IClock _clock;
    private readonly DuelRealtimeNotifier _notifier;
    private readonly ILogger<DuelBackgroundWorker> _logger;

    private DateTime _lastExpiryRunUtc = DateTime.MinValue;
    private DateTime _lastArchiveRunUtc = DateTime.MinValue;

    public DuelBackgroundWorker(
        Db db,
        IClock clock,
        DuelRealtimeNotifier notifier,
        ILogger<DuelBackgroundWorker> logger)
    {
        _db = db;
        _clock = clock;
        _notifier = notifier;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Delay awal singkat agar startup dan seeding selesai sebelum tick pertama
        try { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = _clock.UtcNow;
            try
            {
                await RunMatchmakingTickAsync(now);

                if ((now - _lastExpiryRunUtc).TotalSeconds >= 60)
                {
                    _lastExpiryRunUtc = now;
                    await RunExpiryTickAsync(now);
                }

                if ((now - _lastArchiveRunUtc).TotalHours >= 6)
                {
                    _lastArchiveRunUtc = now;
                    RunSeasonalArchiveTick(now);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "DuelBackgroundWorker tick mengalami kendala sementara.");
            }

            try { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    public async Task<int> RunMatchmakingTickAsync(DateTime? nowOverride = null)
    {
        var now = nowOverride ?? _clock.UtcNow;
        var matched = DuelService.ProcessMatchmakingQueue(_db, now);
        foreach (var item in matched)
        {
            await _notifier.NotifyMatchMatchedAsync(item.Player1Id, item.Player2Id, new
            {
                matchId = item.MatchId,
                mode = item.Mode,
                matchType = item.MatchType,
                isBot = item.IsBot,
                opponentName = item.OpponentName
            });
        }
        return matched.Count;
    }

    public async Task<int> RunExpiryTickAsync(DateTime? nowOverride = null)
    {
        var now = nowOverride ?? _clock.UtcNow;
        var expired = DuelService.ProcessExpiredMatches(_db, now);
        foreach (var item in expired)
        {
            await _notifier.NotifyMatchUpdatedAsync(item.MatchId, item.Player1Id, item.Player2Id,
                item.FinalStatus == "expired" ? "match_expired" : "match_wo_finished",
                new
                {
                    status = item.FinalStatus,
                    winnerSlot = item.WinnerSlot,
                    winnerId = item.WinnerId
                });
        }
        return expired.Count;
    }

    /// <summary>
    /// Arsipkan otomatis juara minggu sebelumnya dan bulan sebelumnya jika belum diarsipkan di duel_hall_of_fame_seasons.
    /// </summary>
    public (int WeeklyInserted, int MonthlyInserted) RunSeasonalArchiveTick(DateTime? nowOverride = null)
    {
        var now = nowOverride ?? _clock.UtcNow;
        var weeklyInserted = 0;
        var monthlyInserted = 0;

        var prevWeek = now.AddDays(-7);
        var prevWeekKey = DuelHallOfFameService.FormatSeasonKey(prevWeek, "weekly");
        if (!DuelHallOfFameService.HasSeasonSnapshot(_db, prevWeekKey, "weekly"))
        {
            var (ins, _, _, _) = DuelHallOfFameService.ArchiveSeasonSnapshot(_db, prevWeekKey, "weekly", now);
            weeklyInserted = ins;
        }

        var prevMonthDate = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-1);
        var prevMonthKey = DuelHallOfFameService.FormatSeasonKey(prevMonthDate, "monthly");
        if (!DuelHallOfFameService.HasSeasonSnapshot(_db, prevMonthKey, "monthly"))
        {
            var (ins, _, _, _) = DuelHallOfFameService.ArchiveSeasonSnapshot(_db, prevMonthKey, "monthly", now);
            monthlyInserted = ins;
        }

        return (weeklyInserted, monthlyInserted);
    }
}
