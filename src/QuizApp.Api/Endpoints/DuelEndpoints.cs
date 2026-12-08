using QuizApp.Api.Data;
using QuizApp.Api.Models;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

/// <summary>
/// Endpoint Mesin Duel Otak — Mode Klasik (Fase G3) & Mode Taktis (Fase G4).
/// Terisolasi ketat oleh AuthHelper.RequireDuelEligible.
/// </summary>
public static class DuelEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/quiz/api/duel/lobby", GetLobby);
        app.MapGet("/quiz/api/duel/achievements", GetAchievements);
        app.MapPost("/quiz/api/duel/challenge", CreateChallenge);
        app.MapDelete("/quiz/api/duel/matchmaking", LeaveMatchmaking);

        app.MapGet("/quiz/api/duel/{id:long}", GetMatchDetail);
        app.MapPost("/quiz/api/duel/{id:long}/accept", AcceptMatch);
        app.MapPost("/quiz/api/duel/{id:long}/decline", DeclineMatch);
        app.MapPost("/quiz/api/duel/{id:long}/forfeit", ForfeitMatch);
        app.MapPost("/quiz/api/duel/{id:long}/rematch", Rematch);

        app.MapPost("/quiz/api/duel/{id:long}/round/choose-category", ChooseCategory);
        app.MapGet("/quiz/api/duel/{id:long}/round/play", PlayRound);
        app.MapPost("/quiz/api/duel/{id:long}/round/powerup", UsePowerup);
        app.MapPost("/quiz/api/duel/{id:long}/round/answer", SubmitAnswer);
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

    private static IResult CreateChallenge(HttpRequest req, DuelChallengeRequest body, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, cErr) = DuelService.CreateChallenge(db, user!, body, clock.UtcNow);
        return cErr ?? Results.Ok(res);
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

    private static IResult AcceptMatch(HttpRequest req, long id, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, aErr) = DuelService.AcceptMatch(db, user!.L("id"), id, clock.UtcNow);
        return aErr ?? Results.Ok(res);
    }

    private static IResult DeclineMatch(HttpRequest req, long id, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, dErr) = DuelService.DeclineMatch(db, user!.L("id"), id);
        return dErr ?? Results.Ok(res);
    }

    private static IResult ForfeitMatch(HttpRequest req, long id, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, fErr) = DuelService.ForfeitMatch(db, user!.L("id"), id, clock.UtcNow);
        return fErr ?? Results.Ok(res);
    }

    private static IResult Rematch(HttpRequest req, long id, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, rErr) = DuelService.Rematch(db, user!, id, clock.UtcNow);
        return rErr ?? Results.Ok(res);
    }

    private static IResult ChooseCategory(HttpRequest req, long id, DuelChooseCategoryRequest body, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, cErr) = DuelService.ChooseRoundCategory(db, user!.L("id"), id, body);
        return cErr ?? Results.Ok(res);
    }

    private static IResult PlayRound(HttpRequest req, long id, int? round, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, pErr) = DuelService.GetRoundQuestions(db, user!.L("id"), id, round, clock.UtcNow);
        return pErr ?? Results.Ok(res);
    }

    private static IResult UsePowerup(HttpRequest req, long id, DuelPowerupRequest body, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, puErr) = DuelService.UsePowerup(db, user!.L("id"), id, body, clock.UtcNow);
        return puErr ?? Results.Ok(res);
    }

    private static IResult SubmitAnswer(HttpRequest req, long id, DuelAnswerRequest body, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;
        var (res, sErr) = DuelService.SubmitAnswer(db, user!.L("id"), id, body, clock.UtcNow);
        return sErr ?? Results.Ok(res);
    }
}
