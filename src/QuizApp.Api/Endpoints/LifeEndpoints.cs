using QuizApp.Api.Data;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

public static class LifeEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/quiz/api/lives", GetLives);
        app.MapPost("/quiz/api/lives/topup", TopUpLives);
    }

    private static IResult GetLives(HttpRequest httpReq, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var status = LifeService.Get(conn, user!.L("id"), clock.UtcNow);
        return Results.Ok(status);
    }

    private static IResult TopUpLives(HttpRequest httpReq, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens);
        if (err != null) return err;

        var userId = user!.L("id");
        var now = clock.UtcNow;

        using var conn = db.Open();
        var before = LifeService.Get(conn, userId, now);
        var after = LifeService.TopUp(conn, userId, now);
        var added = after.CurrentLives - before.CurrentLives;

        var message = added > 0
            ? (after.CurrentLives >= LifeService.MaxLives
                ? $"Nyawa berhasil di-topup penuh ({after.CurrentLives}/{LifeService.MaxLives})!"
                : $"Berhasil top-up +{added} nyawa ({after.CurrentLives}/{LifeService.MaxLives}).")
            : (after.CurrentLives >= LifeService.MaxLives
                ? "Nyawa kamu sudah penuh (5/5)."
                : "Belum cukup waktu (minimal 1 jam untuk 1 nyawa). Tunggu sebentar lagi ya!");

        return Results.Ok(new
        {
            lives = after,
            added,
            message
        });
    }
}
