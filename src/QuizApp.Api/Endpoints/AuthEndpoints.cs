using Microsoft.Data.Sqlite;
using QuizApp.Api.Data;
using QuizApp.Api.Models;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

public static class AuthEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/quiz/api/auth/register", Register);
        app.MapPost("/quiz/api/auth/login", Login);
        app.MapGet("/quiz/api/profile", GetProfile);
        app.MapPut("/quiz/api/profile/school", UpdateSchoolProfile);
    }

    private static IResult Register(HttpRequest httpReq, RegisterRequest req, Db db, TokenService tokens, IClock clock)
    {
        if (!AppSettingsService.GetBool(db, "allow_registration", true))
            return Results.Json(new { error = "Pendaftaran akun baru sedang ditutup sementara oleh Admin." }, statusCode: 403);

        var fullName = (req.FullName ?? "").Trim();
        var email = (req.Email ?? "").Trim().ToLowerInvariant();
        var phone = AuthHelper.NormalizePhone(req.Phone);
        var password = req.Password ?? "";
        var level = (req.EducationLevel ?? "").Trim().ToUpperInvariant();

        if (fullName.Length < 2)
            return Results.BadRequest(new { error = "Nama lengkap wajib diisi (minimal 2 karakter)." });
        if (!AuthHelper.IsValidPhone(phone))
            return Results.BadRequest(new { error = "Nomor telepon tidak valid (8-15 digit angka)." });
        if (!AuthHelper.IsValidEmail(email))
            return Results.BadRequest(new { error = "Format email tidak valid." });
        if (password.Length < 6)
            return Results.BadRequest(new { error = "Password minimal 6 karakter." });
        if (!LevelRules.IsValidLevel(level))
            return Results.BadRequest(new { error = "Jenjang harus dipilih: SD, SMP, atau SMA." });

        using var conn = db.Open();
        var existingEmail = conn.Scalar<long>("SELECT COUNT(1) FROM users WHERE email=@email", new { email });
        if (existingEmail > 0)
            return Results.Conflict(new { error = "Email sudah terdaftar. Silakan masuk dengan akun kamu." });

        var now = clock.UtcNow;
        var nowStr = LifeService.Format(now);
        var hash = PasswordHasher.Hash(password);

        long userId;
        try
        {
            userId = conn.Insert(
                """
                INSERT INTO users (full_name, phone, email, password_hash, education_level, grade_level, profile_completed, lives, lives_updated_at, created_at)
                VALUES (@fullName, @phone, @email, @hash, @level, @gradeLevel, 0, 5, @nowStr, @nowStr)
                """,
                new { fullName, phone, email, hash, level, gradeLevel = req.GradeLevel, nowStr });
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            return Results.Conflict(new { error = "Email sudah terdaftar." });
        }

        var token = tokens.Issue("student", userId, now);
        var profile = AuthHelper.LoadProfileDto(conn, userId, now);
        AuditService.Log(db, httpReq, $"student:{email}", "USERS", "REGISTER", "user", userId.ToString(),
            $"Siswa baru mendaftar: {fullName} ({level})", null, now);

        return Results.Ok(new
        {
            token,
            user = profile,
            message = "Pendaftaran berhasil! Lanjutkan mengisi data sekolah, kelas, dan wali kelas."
        });
    }

    private static IResult Login(LoginRequest req, Db db, TokenService tokens, IClock clock)
    {
        var identifier = (req.Identifier ?? "").Trim();
        var password = req.Password ?? "";
        if (string.IsNullOrEmpty(identifier) || string.IsNullOrEmpty(password))
            return Results.BadRequest(new { error = "Email/No. Telepon dan Password wajib diisi." });

        using var conn = db.Open();
        Dictionary<string, object?>? user;

        if (identifier.Contains('@'))
        {
            user = conn.QueryOne("SELECT * FROM users WHERE email=@email", new { email = identifier.ToLowerInvariant() });
        }
        else
        {
            var normPhone = AuthHelper.NormalizePhone(identifier);
            user = conn.QueryOne("SELECT * FROM users WHERE phone=@phone OR email=@raw", new { phone = normPhone, raw = identifier.ToLowerInvariant() });
        }

        if (user == null || !PasswordHasher.Verify(password, user.S("password_hash")))
            return Results.Json(new { error = "Email/No. Telepon atau Password salah." }, statusCode: 401);

        var now = clock.UtcNow;
        var userId = user!.L("id");
        var token = tokens.Issue("student", userId, now);
        var profile = AuthHelper.ToProfileDto(user, now);

        return Results.Ok(new { token, user = profile });
    }

    private static IResult GetProfile(HttpRequest httpReq, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens);
        if (err != null) return err;

        return Results.Ok(new { user = AuthHelper.ToProfileDto(user!, clock.UtcNow) });
    }

    private static IResult UpdateSchoolProfile(
        HttpRequest httpReq,
        SchoolProfileRequest req,
        Db db,
        TokenService tokens,
        IClock clock)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens);
        if (err != null) return err;

        var schoolName = (req.SchoolName ?? "").Trim();
        var homeroomTeacher = (req.HomeroomTeacher ?? "").Trim();

        if (schoolName.Length < 2)
            return Results.BadRequest(new { error = "Nama sekolah wajib diisi." });
        if (req.GradeLevel < 0 || req.GradeLevel > 12)
            return Results.BadRequest(new { error = "Kelas harus antara 1 sampai 12 atau * (0 untuk semua kelas)." });
        if (homeroomTeacher.Length < 2)
            return Results.BadRequest(new { error = "Nama wali kelas wajib diisi." });

        var currentLevel = user!.S("education_level");
        var (finalLevel, adjusted, adjustMessage) = LevelRules.Reconcile(currentLevel, req.GradeLevel);

        var userId = user!.L("id");
        using var conn = db.Open();
        conn.Exec(
            """
            UPDATE users
            SET school_name=@schoolName,
                grade_level=@gradeLevel,
                homeroom_teacher=@homeroomTeacher,
                education_level=@finalLevel,
                profile_completed=1
            WHERE id=@userId
            """,
            new { schoolName, gradeLevel = req.GradeLevel, homeroomTeacher, finalLevel, userId });

        var updatedProfile = AuthHelper.LoadProfileDto(conn, userId, clock.UtcNow);
        return Results.Ok(new
        {
            user = updatedProfile,
            levelAdjusted = adjusted,
            adjustmentMessage = adjustMessage
        });
    }
}
