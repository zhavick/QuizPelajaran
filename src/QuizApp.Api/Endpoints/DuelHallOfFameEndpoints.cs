using QuizApp.Api.Data;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

/// <summary>
/// Fase G5: Endpoint Hall of Fame Khusus Duel Otak / Quiz Duel.
/// Dijaga ketat oleh AuthHelper.RequireDuelEligible sehingga 100% terpisah dari
/// Hall of Fame Sekolah (/quiz/api/hall-of-fame) untuk siswa SD/SMP/SMA.
/// </summary>
public static class DuelHallOfFameEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/quiz/api/duel/hall-of-fame", GetHallOfFame);
        app.MapGet("/quiz/api/duel/hall-of-fame/seasons", GetSeasons);
        app.MapGet("/quiz/api/duel/hall-of-fame/me", GetMyHallOfFame);
    }

    private static IResult GetHallOfFame(
        HttpRequest req,
        string? category,
        string? period,
        int? limit,
        Db db,
        TokenService tokens,
        IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;

        var res = DuelHallOfFameService.GetLeaderboard(
            db,
            user!.L("id"),
            category,
            period,
            limit ?? 50,
            clock.UtcNow);
        return Results.Ok(res);
    }

    private static IResult GetSeasons(
        HttpRequest req,
        string? periodType,
        int? limit,
        Db db,
        TokenService tokens)
    {
        var (_, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;

        var res = DuelHallOfFameService.GetSeasons(db, periodType, limit ?? 12);
        return Results.Ok(res);
    }

    private static IResult GetMyHallOfFame(
        HttpRequest req,
        Db db,
        TokenService tokens,
        IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;

        var res = DuelHallOfFameService.GetMySummary(db, user!, clock.UtcNow);
        return Results.Ok(res);
    }
}
