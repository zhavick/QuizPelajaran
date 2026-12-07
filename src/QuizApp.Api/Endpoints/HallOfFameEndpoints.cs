using QuizApp.Api.Data;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

public static class HallOfFameEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/quiz/api/hall-of-fame", GetHallOfFame);
    }

    private static IResult GetHallOfFame(
        HttpRequest httpReq,
        string? scope,
        string? level,
        string? school,
        int? limit,
        Db db,
        TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens);
        if (err != null) return err;

        var userId = user!.L("id");
        var userLevel = user!.S("education_level");
        var effectiveScope = string.IsNullOrWhiteSpace(scope) ? "level" : scope.Trim().ToLowerInvariant();
        var filterLevel = !string.IsNullOrWhiteSpace(level) && LevelRules.IsValidLevel(level.Trim().ToUpperInvariant())
            ? level.Trim().ToUpperInvariant()
            : userLevel;
        var take = Math.Clamp(limit ?? 20, 1, 100);

        var whereClauses = new List<string> { "u.profile_completed = 1" };
        if (effectiveScope == "level")
            whereClauses.Add("u.education_level = @filterLevel");
        if (!string.IsNullOrWhiteSpace(school))
            whereClauses.Add("LOWER(COALESCE(u.school_name, '')) = LOWER(@school)");

        var sql = $"""
            SELECT
                u.id AS user_id,
                u.full_name,
                u.education_level,
                u.grade_level,
                COALESCE(u.school_name, '') AS school_name,
                COALESCE(SUM(up.best_stars), 0) AS total_stars,
                COALESCE(SUM(up.best_score), 0) AS total_score,
                COUNT(up.id) AS completed_chapters
            FROM users u
            LEFT JOIN user_progress up ON up.user_id = u.id AND up.is_completed = 1
            WHERE {string.Join(" AND ", whereClauses)}
            GROUP BY u.id
            HAVING COALESCE(SUM(up.best_stars), 0) > 0 OR COALESCE(SUM(up.best_score), 0) > 0
            ORDER BY total_stars DESC, total_score DESC, completed_chapters DESC, u.id ASC
            """;

        using var conn = db.Open();
        var allRanked = conn.Query(sql, new { filterLevel, school = school?.Trim() ?? "" });

        int? myRank = null;
        object? myStats = null;
        var entries = new List<object>();

        for (var i = 0; i < allRanked.Count; i++)
        {
            var r = allRanked[i];
            var rank = i + 1;
            var uid = r.L("user_id");
            var item = new
            {
                rank,
                userId = uid,
                fullName = r.S("full_name"),
                educationLevel = r.S("education_level"),
                gradeLevel = r.I("grade_level"),
                schoolName = r.S("school_name"),
                totalStars = r.I("total_stars"),
                totalScore = r.I("total_score"),
                completedChapters = r.I("completed_chapters"),
                isMe = uid == userId
            };

            if (uid == userId)
            {
                myRank = rank;
                myStats = item;
            }
            if (entries.Count < take)
                entries.Add(item);
        }

        return Results.Ok(new
        {
            scope = effectiveScope,
            level = effectiveScope == "level" ? filterLevel : "ALL",
            myRank,
            myStats,
            entries
        });
    }
}
