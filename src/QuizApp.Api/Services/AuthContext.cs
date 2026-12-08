using System.Text.RegularExpressions;
using System.Data.Common;
using QuizApp.Api.Data;
using QuizApp.Api.Models;

namespace QuizApp.Api.Services;

public interface IClock
{
    DateTime UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}

/// <summary>
/// Helper autentikasi token & pemetaan profil siswa dari SQLite untuk seluruh endpoint API.
/// </summary>
public static class AuthHelper
{
    private static readonly Regex PhoneDigitsRegex = new(@"[^0-9+]", RegexOptions.Compiled);

    public static string NormalizePhone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        return PhoneDigitsRegex.Replace(raw.Trim(), "");
    }

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        var s = email.Trim();
        var at = s.IndexOf('@');
        return at > 0 && at < s.Length - 2 && s.IndexOf('.', at) > at + 1 && !s.Contains(' ');
    }

    public static bool IsValidPhone(string normalizedPhone)
    {
        var digitsOnly = normalizedPhone.StartsWith('+') ? normalizedPhone[1..] : normalizedPhone;
        return digitsOnly.Length >= 8 && digitsOnly.Length <= 15 && digitsOnly.All(char.IsDigit);
    }

    public static string? ExtractToken(HttpRequest request)
    {
        if (request.Headers.TryGetValue("Authorization", out var authHeader))
        {
            var val = authHeader.ToString().Trim();
            if (val.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                return val.Substring(7).Trim();
        }
        if (request.Headers.TryGetValue("X-Auth-Token", out var customHeader))
        {
            var val = customHeader.ToString().Trim();
            if (!string.IsNullOrEmpty(val)) return val;
        }
        if (request.Query.TryGetValue("token", out var qToken))
        {
            var val = qToken.ToString().Trim();
            if (!string.IsNullOrEmpty(val)) return val;
        }
        return null;
    }

    public static (Dictionary<string, object?>? User, IResult? Error) RequireStudent(
        HttpRequest req,
        Db db,
        TokenService tokens,
        bool requireCompletedProfile = false)
    {
        var rawToken = ExtractToken(req);
        var parsed = tokens.Validate(rawToken);
        if (parsed == null || parsed.Value.Role != "student")
            return (null, Results.Json(new { error = "Silakan login terlebih dahulu." }, statusCode: 401));

        using var conn = db.Open();
        var user = conn.QueryOne("SELECT * FROM users WHERE id=@id", new { id = parsed.Value.Id });
        if (user == null)
            return (null, Results.Json(new { error = "Akun tidak ditemukan. Silakan login kembali." }, statusCode: 401));

        if (requireCompletedProfile && user.I("profile_completed") != 1)
            return (null, Results.Json(new
            {
                error = "Lengkapi dulu data sekolah, kelas, dan nama wali kelas sebelum memulai kuis.",
                code = "PROFILE_INCOMPLETE"
            }, statusCode: 403));

        return (user, null);
    }

    /// <summary>
    /// Guard isolasi ketat Duel Otak & Sosial:
    /// Wajib login, duel_enabled == true, dan hanya akun UMUM yang diizinkan selama duel_allow_students == false.
    /// </summary>
    public static (Dictionary<string, object?>? User, IResult? Error) RequireDuelEligible(
        HttpRequest req,
        Db db,
        TokenService tokens)
    {
        var (user, err) = RequireStudent(req, db, tokens, requireCompletedProfile: false);
        if (err != null) return (null, err);

        if (!AppSettingsService.GetBool(db, "duel_enabled", true))
            return (null, Results.Json(new
            {
                error = "Fitur Arena Duel Otak sedang dinonaktifkan oleh Admin.",
                code = "DUEL_DISABLED"
            }, statusCode: 403));

        var level = user!.S("education_level");
        var allowStudents = AppSettingsService.GetBool(db, "duel_allow_students", false);
        if (!LevelRules.IsGeneralLevel(level) && !allowStudents)
            return (null, Results.Json(new
            {
                error = "Fitur Duel Otak & Sosial khusus untuk pengguna terdaftar mode Ilmu Umum (UMUM). Mode belajar siswa tetap terisolasi demi fokus belajar.",
                code = "DUEL_NOT_ALLOWED"
            }, statusCode: 403));

        return (user, null);
    }

    public static IResult? RequireAdmin(HttpRequest req, TokenService tokens)
    {
        var rawToken = ExtractToken(req);
        var parsed = tokens.Validate(rawToken);
        if (parsed == null || parsed.Value.Role != "admin")
            return Results.Json(new { error = "Akses admin diperlukan." }, statusCode: 401);
        return null;
    }

    public static StudentProfileDto ToProfileDto(Dictionary<string, object?> row, DateTime nowUtc)
    {
        var lives = LifeService.Compute(row.I("lives"), LifeService.Parse(row.S("lives_updated_at")), nowUtc);
        int? grade = row.TryGetValue("grade_level", out var g) && g != null ? Convert.ToInt32(g) : null;

        var proTier = row.TryGetValue("pro_tier", out var pt) && pt != null && !string.IsNullOrWhiteSpace(pt.ToString())
            ? pt.ToString()!
            : "Beginner Pro";
        var avatarId = row.TryGetValue("avatar_id", out var av) && av != null && !string.IsNullOrWhiteSpace(av.ToString())
            ? av.ToString()!
            : "av_01";
        var avatarConfig = AvatarBuilderService.ParseOrDefault(avatarId, row.SN("avatar_config_json"));
        var duelRating = row.TryGetValue("duel_rating", out var dr) && dr != null ? Convert.ToInt32(dr) : 1000;
        var peakRating = row.TryGetValue("peak_duel_rating", out var pr) && pr != null ? Convert.ToInt32(pr) : duelRating;
        var duelLevel = Math.Max(1, row.TryGetValue("duel_level", out var dl) && dl != null ? Convert.ToInt32(dl) : 1);

        return new StudentProfileDto(
            Id: row.L("id"),
            FullName: row.S("full_name"),
            Phone: row.S("phone"),
            Email: row.S("email"),
            EducationLevel: row.S("education_level"),
            SchoolName: row.SN("school_name"),
            GradeLevel: grade,
            HomeroomTeacher: row.SN("homeroom_teacher"),
            ProfileCompleted: row.I("profile_completed") == 1,
            Lives: lives,
            ProTier: proTier,
            AvatarId: avatarId,
            AvatarConfig: avatarConfig,
            FriendCode: row.SN("friend_code"),
            DuelRating: duelRating,
            PeakDuelRating: peakRating,
            DuelDivision: AvatarBuilderService.GetDivision(duelRating),
            DuelXp: row.I("duel_xp"),
            DuelLevel: duelLevel,
            DuelWins: row.I("duel_wins"),
            DuelLosses: row.I("duel_losses"),
            DuelDraws: row.I("duel_draws"),
            DuelStreak: row.I("duel_streak"));
    }

    public static StudentProfileDto LoadProfileDto(DbConnection conn, long userId, DateTime nowUtc)
    {
        var row = conn.QueryOne("SELECT * FROM users WHERE id=@id", new { id = userId })
                  ?? throw new InvalidOperationException("User tidak ditemukan.");
        return ToProfileDto(row, nowUtc);
    }
}
