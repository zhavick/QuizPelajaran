using System.Text.Json;
using QuizApp.Api.Data;
using QuizApp.Api.Models;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

/// <summary>
/// Endpoint Mesin Duel Otak — Mode Klasik (Fase G3), Mode Taktis (Fase G4), & Notifikasi Real-Time SignalR (Fase G6).
/// Terisolasi ketat oleh AuthHelper.RequireDuelEligible & dilindungi Rate Limiting.
/// </summary>
public static class DuelEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/quiz/api/duel/lobby", GetLobby);
        app.MapGet("/quiz/api/duel/achievements", GetAchievements);
        app.MapPost("/quiz/api/duel/challenge", CreateChallenge).RequireRateLimiting("duel_challenge");
        app.MapDelete("/quiz/api/duel/matchmaking", LeaveMatchmaking);

        app.MapGet("/quiz/api/duel/{id:long}", GetMatchDetail);
        app.MapPost("/quiz/api/duel/{id:long}/accept", AcceptMatch);
        app.MapPost("/quiz/api/duel/{id:long}/decline", DeclineMatch);
        app.MapPost("/quiz/api/duel/{id:long}/forfeit", ForfeitMatch);
        app.MapPost("/quiz/api/duel/{id:long}/rematch", Rematch).RequireRateLimiting("duel_challenge");

        app.MapPost("/quiz/api/duel/{id:long}/round/choose-category", ChooseCategory);
        app.MapGet("/quiz/api/duel/{id:long}/round/play", PlayRound);
        app.MapPost("/quiz/api/duel/{id:long}/round/powerup", UsePowerup).RequireRateLimiting("duel_answer");
        app.MapPost("/quiz/api/duel/{id:long}/round/answer", SubmitAnswer).RequireRateLimiting("duel_answer");
    }

    private static IResult GetLobby(HttpRequest req, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        return Results.Ok(DuelService.GetLobby(db, user!));
    }

    private static IResult GetAchievements(HttpRequest req, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        using var conn = db.Open();
        return Results.Ok(new { achievements = AchievementService.GetUserCatalog(conn, user!.L("id")) });
    }

    private static async Task<IResult> CreateChallenge(
        HttpRequest req,
        DuelChallengeRequest body,
        Db db,
        TokenService tokens,
        IClock clock,
        DuelRealtimeNotifier notifier)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, cErr) = DuelService.CreateChallenge(db, user!, body, clock.UtcNow);
        if (cErr != null) return cErr;

        await NotifyAfterChallengeCreatedAsync(db, user!, body, res!, notifier);
        return Results.Ok(res);
    }

    private static IResult LeaveMatchmaking(HttpRequest req, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        return Results.Ok(DuelService.LeaveMatchmaking(db, user!.L("id")));
    }

    private static IResult GetMatchDetail(HttpRequest req, long id, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, mErr) = DuelService.GetMatchDetail(db, user!.L("id"), id);
        return mErr ?? Results.Ok(res);
    }

    private static async Task<IResult> AcceptMatch(
        HttpRequest req,
        long id,
        Db db,
        TokenService tokens,
        IClock clock,
        DuelRealtimeNotifier notifier)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, aErr) = DuelService.AcceptMatch(db, user!.L("id"), id, clock.UtcNow);
        if (aErr != null) return aErr;

        var (p1, p2) = DuelService.GetMatchParticipantIds(db, id);
        await notifier.NotifyMatchUpdatedAsync(id, p1, p2, "match_accepted", res);
        return Results.Ok(res);
    }

    private static async Task<IResult> DeclineMatch(
        HttpRequest req,
        long id,
        Db db,
        TokenService tokens,
        DuelRealtimeNotifier notifier)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, dErr) = DuelService.DeclineMatch(db, user!.L("id"), id);
        if (dErr != null) return dErr;

        var (p1, p2) = DuelService.GetMatchParticipantIds(db, id);
        await notifier.NotifyMatchUpdatedAsync(id, p1, p2, "match_declined", res);
        return Results.Ok(res);
    }

    private static async Task<IResult> ForfeitMatch(
        HttpRequest req,
        long id,
        Db db,
        TokenService tokens,
        IClock clock,
        DuelRealtimeNotifier notifier)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, fErr) = DuelService.ForfeitMatch(db, user!.L("id"), id, clock.UtcNow);
        if (fErr != null) return fErr;

        var (p1, p2) = DuelService.GetMatchParticipantIds(db, id);
        await notifier.NotifyMatchUpdatedAsync(id, p1, p2, "match_forfeited", res);
        return Results.Ok(res);
    }

    private static async Task<IResult> Rematch(
        HttpRequest req,
        long id,
        Db db,
        TokenService tokens,
        IClock clock,
        DuelRealtimeNotifier notifier)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, rErr) = DuelService.Rematch(db, user!, id, clock.UtcNow);
        if (rErr != null) return rErr;

        if (TryExtractLong(res!, "matchId", out var newMatchId))
        {
            var (p1, p2) = DuelService.GetMatchParticipantIds(db, newMatchId);
            if (p2 > 0)
            {
                await notifier.NotifyChallengeReceivedAsync(p2, new
                {
                    matchId = newMatchId,
                    fromUserId = user!.L("id"),
                    fromName = user!.S("full_name"),
                    isRematch = true
                });
            }
        }
        return Results.Ok(res);
    }

    private static async Task<IResult> ChooseCategory(
        HttpRequest req,
        long id,
        DuelChooseCategoryRequest body,
        Db db,
        TokenService tokens,
        DuelRealtimeNotifier notifier)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, cErr) = DuelService.ChooseRoundCategory(db, user!.L("id"), id, body);
        if (cErr != null) return cErr;

        var (p1, p2) = DuelService.GetMatchParticipantIds(db, id);
        await notifier.NotifyMatchUpdatedAsync(id, p1, p2, "category_chosen", new
        {
            roundNumber = body.RoundNumber,
            subjectId = body.SubjectId,
            chosenByUserId = user!.L("id")
        });
        return Results.Ok(res);
    }

    private static IResult PlayRound(HttpRequest req, long id, int? round, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, pErr) = DuelService.GetRoundQuestions(db, user!.L("id"), id, round, clock.UtcNow);
        return pErr ?? Results.Ok(res);
    }

    private static async Task<IResult> UsePowerup(
        HttpRequest req,
        long id,
        DuelPowerupRequest body,
        Db db,
        TokenService tokens,
        IClock clock,
        DuelRealtimeNotifier notifier)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, puErr) = DuelService.UsePowerup(db, user!.L("id"), id, body, clock.UtcNow);
        if (puErr != null) return puErr;

        var (p1, p2) = DuelService.GetMatchParticipantIds(db, id);
        await notifier.NotifyMatchUpdatedAsync(id, p1, p2, "powerup_used", new
        {
            roundNumber = body.RoundNumber,
            byUserId = user!.L("id"),
            powerupType = body.PowerupType
        });
        return Results.Ok(res);
    }

    private static async Task<IResult> SubmitAnswer(
        HttpRequest req,
        long id,
        DuelAnswerRequest body,
        Db db,
        TokenService tokens,
        IClock clock,
        DuelRealtimeNotifier notifier)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, sErr) = DuelService.SubmitAnswer(db, user!.L("id"), id, body, clock.UtcNow);
        if (sErr != null) return sErr;

        var (p1, p2) = DuelService.GetMatchParticipantIds(db, id);
        var matchFinished = TryExtractBool(res!, "matchFinished");
        await notifier.NotifyMatchUpdatedAsync(id, p1, p2,
            matchFinished ? "match_finished" : "answer_submitted",
            new
            {
                roundNumber = body.RoundNumber,
                byUserId = user!.L("id"),
                matchFinished
            });
        return Results.Ok(res);
    }

    private static async Task NotifyAfterChallengeCreatedAsync(
        Db db,
        Dictionary<string, object?> caller,
        DuelChallengeRequest req,
        object res,
        DuelRealtimeNotifier notifier)
    {
        if (!TryExtractLong(res, "matchId", out var matchId) || matchId <= 0) return;

        var (p1, p2) = DuelService.GetMatchParticipantIds(db, matchId);
        var oppType = (req.OpponentType ?? "bot").Trim().ToLowerInvariant();
        if (oppType == "friend" && p2 > 0)
        {
            await notifier.NotifyChallengeReceivedAsync(p2, new
            {
                matchId,
                mode = (req.Mode ?? "classic").Trim().ToLowerInvariant(),
                fromUserId = caller.L("id"),
                fromName = caller.S("full_name"),
                fromRating = caller.I("duel_rating") > 0 ? caller.I("duel_rating") : 1000
            });
        }
        else if (oppType == "random" && p1 > 0 && p2 > 0)
        {
            await notifier.NotifyMatchMatchedAsync(p1, p2, new
            {
                matchId,
                mode = (req.Mode ?? "classic").Trim().ToLowerInvariant(),
                matchType = "realtime",
                isBot = false
            });
        }
    }

    private static bool TryExtractLong(object obj, string propName, out long val)
    {
        val = 0;
        var prop = obj.GetType().GetProperty(propName);
        if (prop == null) return false;
        var raw = prop.GetValue(obj);
        if (raw == null) return false;
        try { val = Convert.ToInt64(raw); return true; }
        catch { return false; }
    }

    private static bool TryExtractBool(object obj, string propName)
    {
        var prop = obj.GetType().GetProperty(propName);
        if (prop == null) return false;
        var raw = prop.GetValue(obj);
        return raw is bool b && b;
    }
}
