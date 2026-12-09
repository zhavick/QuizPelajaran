using QuizApp.Api.Data;
using QuizApp.Api.Models;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

/// <summary>
/// Endpoint Sosial & Modul Pembentukan Avatar Khusus Duel Otak (Fase G2).
/// Terisolasi ketat oleh AuthHelper.RequireDuelEligible (wajib login & akun UMUM selama duel_allow_students = false).
/// </summary>
public static class SocialEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/quiz/api/social/avatar/catalog", GetAvatarCatalog);
        app.MapPut("/quiz/api/social/avatar", UpdateAvatar);

        app.MapGet("/quiz/api/social/users/search", SearchUsers).RequireRateLimiting("social_search");
        app.MapGet("/quiz/api/social/friends", GetFriends);
        app.MapPost("/quiz/api/social/friends/request", SendFriendRequest).RequireRateLimiting("social_search");
        app.MapPost("/quiz/api/social/friends/{id:long}/accept", AcceptFriendRequest);
        app.MapPost("/quiz/api/social/friends/{id:long}/decline", DeclineFriendRequest);
        app.MapDelete("/quiz/api/social/friends/{id:long}", RemoveFriend);
    }

    private static IResult GetAvatarCatalog(HttpRequest req, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        return Results.Ok(SocialService.BuildAvatarCatalog(conn, user!));
    }

    private static IResult UpdateAvatar(HttpRequest req, AvatarUpdateRequest body, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;

        var (res, updateErr) = SocialService.UpdateAvatar(db, user!, body);
        return updateErr ?? Results.Ok(res);
    }

    private static IResult SearchUsers(HttpRequest req, string? q, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;

        var allowStudents = AppSettingsService.GetBool(db, "duel_allow_students", false);
        var list = SocialService.SearchUsers(db, user!.L("id"), q ?? "", allowStudents);
        return Results.Ok(new { query = q ?? "", users = list });
    }

    private static IResult GetFriends(HttpRequest req, Db db, TokenService tokens, PresenceTracker presence)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;

        return Results.Ok(SocialService.GetFriendsOverview(db, user!.L("id"), presence));
    }

    private static IResult SendFriendRequest(HttpRequest req, FriendRequestCreate body, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;

        var allowStudents = AppSettingsService.GetBool(db, "duel_allow_students", false);
        var (res, sendErr) = SocialService.SendFriendRequest(db, user!.L("id"), body, allowStudents, clock.UtcNow);
        return sendErr ?? Results.Ok(res);
    }

    private static IResult AcceptFriendRequest(HttpRequest req, long id, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;

        var (res, accErr) = SocialService.AcceptFriendRequest(db, user!.L("id"), id, clock.UtcNow);
        return accErr ?? Results.Ok(res);
    }

    private static IResult DeclineFriendRequest(HttpRequest req, long id, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;

        var (res, remErr) = SocialService.DeclineOrRemoveFriendship(db, user!.L("id"), id);
        return remErr ?? Results.Ok(res);
    }

    private static IResult RemoveFriend(HttpRequest req, long id, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireDuelEligible(req, db, tokens);
        if (err != null) return err;

        var (res, remErr) = SocialService.DeclineOrRemoveFriendship(db, user!.L("id"), id);
        return remErr ?? Results.Ok(res);
    }
}
