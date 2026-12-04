using System.Collections.Concurrent;

namespace QuizApp.Api.Services;

public sealed class ActiveQuizQuestion
{
    public long QuestionId { get; init; }
    public int Stage { get; init; }
    public string Type { get; init; } = "";
    public int ShuffledCorrectIndex { get; init; }
    public string AnswerKey { get; init; } = "";
    public int Points { get; init; }
    public bool Answered { get; set; }
    public bool IsCorrect { get; set; }
    public int PointsEarned { get; set; }
}

public sealed class ActiveQuizSession
{
    public string SessionId { get; init; } = "";
    public long UserId { get; init; }
    public string PlayerName { get; init; } = "";
    public long SubjectId { get; init; }
    public string SubjectName { get; init; } = "";
    public string EssayMode { get; init; } = "standard";
    public long ChapterId { get; init; }
    public string ChapterTitle { get; init; } = "";
    public string LevelName { get; init; } = "";
    public int TimeLimitSeconds { get; init; }
    public DateTime? ExpiresAtUtc { get; init; }
    public string Difficulty { get; init; } = "menengah";
    public int RequestedQuestionCount { get; init; }
    public int StarMultiplier { get; init; } = 1;
    public bool ShowTopicsMode { get; init; }
    public bool IsFinalExam { get; init; }
    public bool DeductLifeOnWrong { get; init; } = true;
    public int PassingScorePercent { get; init; } = 50;
    public DateTime CreatedAtUtc { get; init; }
    public int TotalScore { get; set; }
    public int Streak { get; set; }
    public int MaxPossibleScore { get; init; }
    public Dictionary<long, ActiveQuizQuestion> Questions { get; init; } = new();
    public object SyncLock { get; } = new();
}

/// <summary>
/// Menyimpan sesi kuis aktif di memori server agar kunci jawaban & pemetaan opsi teracak tidak pernah bocor ke klien.
/// </summary>
public sealed class QuizSessionStore
{
    private readonly ConcurrentDictionary<string, ActiveQuizSession> _sessions = new();
    private static readonly TimeSpan SessionTtl = TimeSpan.FromHours(3);

    public void Add(ActiveQuizSession session)
    {
        PurgeExpired(session.CreatedAtUtc);
        _sessions[session.SessionId] = session;
    }

    public ActiveQuizSession? Get(string sessionId, long userId, DateTime nowUtc)
    {
        if (!_sessions.TryGetValue(sessionId, out var session)) return null;
        if (session.UserId != userId) return null;
        if (nowUtc - session.CreatedAtUtc > SessionTtl)
        {
            _sessions.TryRemove(sessionId, out _);
            return null;
        }
        return session;
    }

    public void Remove(string sessionId) => _sessions.TryRemove(sessionId, out _);

    private void PurgeExpired(DateTime nowUtc)
    {
        foreach (var kv in _sessions)
        {
            if (nowUtc - kv.Value.CreatedAtUtc > SessionTtl)
                _sessions.TryRemove(kv.Key, out _);
        }
    }
}
