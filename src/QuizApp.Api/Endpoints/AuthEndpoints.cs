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
        app.MapGet("/quiz/api/profile/stats", GetProfileStats);
        app.MapPut("/quiz/api/profile/school", UpdateSchoolProfile);
        app.MapPost("/quiz/api/profile/graduate", ReportGraduation);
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
            return Results.BadRequest(new { error = "Jenjang harus dipilih: SD, SMP, SMA, atau UMUM." });

        var isGeneral = LevelRules.IsGeneralLevel(level);
        int? gradeLevel = isGeneral ? 0 : req.GradeLevel;
        var profileCompleted = isGeneral ? 1 : 0;
        var schoolName = isGeneral ? "Ilmu Umum" : null;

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
                INSERT INTO users (full_name, phone, email, password_hash, education_level, school_name, grade_level, profile_completed, lives, lives_updated_at, created_at)
                VALUES (@fullName, @phone, @email, @hash, @level, @schoolName, @gradeLevel, @profileCompleted, 5, @nowStr, @nowStr)
                """,
                new { fullName, phone, email, hash, level, schoolName, gradeLevel, profileCompleted, nowStr });
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            return Results.Conflict(new { error = "Email sudah terdaftar." });
        }

        var token = tokens.Issue("student", userId, now);
        var profile = AuthHelper.LoadProfileDto(conn, userId, now);
        AuditService.Log(db, httpReq, $"student:{email}", "USERS", "REGISTER", "user", userId.ToString(),
            $"Pengguna baru mendaftar: {fullName} ({level})", null, now);

        return Results.Ok(new
        {
            token,
            user = profile,
            message = isGeneral
                ? "Pendaftaran akun Ilmu Umum berhasil! Selamat datang di Dashboard Ilmu Umum."
                : "Pendaftaran berhasil! Lanjutkan mengisi data sekolah, kelas, dan wali kelas."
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

    private static IResult GetProfileStats(HttpRequest httpReq, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var userId = user!.L("id");
        var level = user!.S("education_level");
        int? grade = user!.TryGetValue("grade_level", out var gv) && gv != null && gv != DBNull.Value
            ? Convert.ToInt32(gv)
            : null;

        var stats = BuildUserStats(conn, userId, level);
        var rules = BuildGameRules(db);
        var promo = LevelRules.ComputeNextPromotion(level, grade);
        var history = LoadGraduationHistory(conn, userId);

        return Results.Ok(new
        {
            user = AuthHelper.ToProfileDto(user, clock.UtcNow),
            stats,
            rules,
            nextPromotion = new
            {
                canPromote = promo.CanPromote,
                nextLevel = promo.NextLevel,
                nextGrade = promo.NextGrade,
                changedLevel = promo.ChangedLevel,
                previewMessage = promo.Message
            },
            graduationHistory = history
        });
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

    private static IResult ReportGraduation(
        HttpRequest httpReq,
        GraduationReportRequest body,
        Db db,
        TokenService tokens,
        IClock clock)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens, requireCompletedProfile: true);
        if (err != null) return err;

        var userId = user!.L("id");
        var email = user!.S("email");
        var fullName = user!.S("full_name");
        var fromLevel = user!.S("education_level");
        int? fromGrade = user!.TryGetValue("grade_level", out var gv) && gv != null && gv != DBNull.Value
            ? Convert.ToInt32(gv)
            : null;

        var promo = LevelRules.ComputeNextPromotion(fromLevel, fromGrade);
        if (!promo.CanPromote)
            return Results.BadRequest(new { error = promo.Message });

        var academicYear = (body.AcademicYear ?? "").Trim();
        var note = (body.Note ?? "").Trim();
        var newSchool = (body.NewSchoolName ?? "").Trim();
        var newTeacher = (body.NewHomeroomTeacher ?? "").Trim();
        var now = clock.UtcNow;
        var nowStr = LifeService.Format(now);

        var finalSchool = !string.IsNullOrEmpty(newSchool)
            ? newSchool
            : (LevelRules.IsGeneralLevel(promo.NextLevel) ? "Lulusan SMA (Ilmu Umum)" : user.SN("school_name"));
        var finalTeacher = !string.IsNullOrEmpty(newTeacher)
            ? newTeacher
            : (LevelRules.IsGeneralLevel(promo.NextLevel) ? null : user.SN("homeroom_teacher"));

        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        conn.Exec(
            """
            UPDATE users
            SET education_level=@nextLevel,
                grade_level=@nextGrade,
                school_name=@finalSchool,
                homeroom_teacher=@finalTeacher,
                profile_completed=1
            WHERE id=@userId
            """,
            new
            {
                nextLevel = promo.NextLevel,
                nextGrade = promo.NextGrade,
                finalSchool,
                finalTeacher,
                userId
            }, tx);

        conn.Exec(
            """
            INSERT INTO user_graduations (user_id, from_level, from_grade, to_level, to_grade, academic_year, note, graduated_at)
            VALUES (@userId, @fromLevel, @fromGrade, @toLevel, @toGrade, @academicYear, @note, @nowStr)
            """,
            new
            {
                userId,
                fromLevel,
                fromGrade,
                toLevel = promo.NextLevel,
                toGrade = promo.NextGrade,
                academicYear = string.IsNullOrEmpty(academicYear) ? null : academicYear,
                note = string.IsNullOrEmpty(note) ? null : note,
                nowStr
            }, tx);

        tx.Commit();

        AuditService.Log(db, httpReq, $"student:{email}", "USERS", "GRADUATE", "user", userId.ToString(),
            $"Kelulusan & kenaikan jenjang {fullName}: {fromLevel} Kls {fromGrade?.ToString() ?? "*"} -> {promo.NextLevel} Kls {promo.NextGrade}" +
            (string.IsNullOrEmpty(academicYear) ? "" : $" (TA {academicYear})"),
            null, now);

        var updatedProfile = AuthHelper.LoadProfileDto(conn, userId, now);
        var history = LoadGraduationHistory(conn, userId);

        return Results.Ok(new
        {
            user = updatedProfile,
            previousLevel = fromLevel,
            previousGrade = fromGrade ?? 0,
            newLevel = promo.NextLevel,
            newGrade = promo.NextGrade,
            changedLevel = promo.ChangedLevel,
            message = promo.Message,
            graduationHistory = history
        });
    }

    internal static object BuildUserStats(SqliteConnection conn, long userId, string level)
    {
        var prog = conn.QueryOne(
            """
            SELECT
                COUNT(1) AS completed_chapters,
                COALESCE(SUM(best_stars), 0) AS total_stars,
                COALESCE(SUM(best_score), 0) AS total_score
            FROM user_progress
            WHERE user_id = @userId AND is_completed = 1
            """, new { userId });

        var sc = conn.QueryOne(
            """
            SELECT
                COUNT(1) AS total_plays,
                COALESCE(AVG(total_score), 0) AS avg_score,
                COALESCE(MAX(total_score), 0) AS best_session_score,
                COALESCE(SUM(correct_pg), 0) AS total_correct_pg,
                COALESCE(SUM(correct_essay), 0) AS total_correct_essay
            FROM scores
            WHERE user_id = @userId
            """, new { userId });

        var totalCategories = conn.Scalar<long>(
            """
            SELECT COUNT(1)
            FROM subjects s
            JOIN categories c ON c.id = s.category_id
            WHERE c.name = @level AND s.is_active = 1
            """, new { level });

        var avgRaw = sc != null && sc.TryGetValue("avg_score", out var av) && av != null && av != DBNull.Value
            ? Convert.ToDouble(av)
            : 0.0;

        return new
        {
            totalPlays = sc?.L("total_plays") ?? 0,
            totalStars = prog?.L("total_stars") ?? 0,
            totalScore = prog?.L("total_score") ?? 0,
            averageScore = Math.Round(avgRaw, 1),
            bestSessionScore = sc?.L("best_session_score") ?? 0,
            completedChapters = prog?.L("completed_chapters") ?? 0,
            totalCategories,
            totalCorrectPg = sc?.L("total_correct_pg") ?? 0,
            totalCorrectEssay = sc?.L("total_correct_essay") ?? 0
        };
    }

    internal static object BuildGameRules(Db db)
    {
        var maxLives = AppSettingsService.GetInt(db, "max_lives", 5);
        var recoveryMinutes = AppSettingsService.GetInt(db, "life_recovery_minutes", 60);
        var pgPoints = AppSettingsService.GetInt(db, "default_pg_points", 100);
        var essayPoints = AppSettingsService.GetInt(db, "default_essay_points", 150);

        var umumQuestionCount = Math.Clamp(AppSettingsService.GetInt(db, "umum_question_count", 30), 5, 100);
        var umumTimeLimitSeconds = Math.Clamp(AppSettingsService.GetInt(db, "umum_time_limit_seconds", 300), 0, 7200);
        var umumDifficulty = AppSettingsService.GetString(db, "umum_difficulty", "professional").Trim().ToLowerInvariant();
        var umumAllowEssay = AppSettingsService.GetBool(db, "umum_allow_essay", false);
        var umumPoints = Math.Clamp(AppSettingsService.GetInt(db, "umum_points_per_question", 100), 10, 1000);
        var umumPassingPercent = Math.Clamp(AppSettingsService.GetInt(db, "umum_passing_score_percent", 60), 10, 95);
        var umumDeductLife = AppSettingsService.GetBool(db, "umum_deduct_life_on_wrong", true);

        var diffLabel = umumDifficulty switch
        {
            "professional" => "Profesional / Dewasa (Sangat Sulit & Analitis)",
            "sulit" => "Sulit (Menengah–Tinggi)",
            "menengah" => "Menengah",
            _ => "Semua Tingkat Kesulitan"
        };

        var timeLabel = umumTimeLimitSeconds > 0
            ? $"{umumTimeLimitSeconds / 60} menit" + (umumTimeLimitSeconds % 60 > 0 ? $" {umumTimeLimitSeconds % 60} detik" : "")
            : "Tanpa Batas Waktu";

        var questionModeLabel = umumAllowEssay
            ? "Pilihan Ganda & Esai"
            : "100% Pilihan Ganda (Tanpa Esai)";

        return new
        {
            maxLives,
            recoveryMinutesPerLife = recoveryMinutes,
            fullRecoveryMinutes = maxLives * recoveryMinutes,
            pgPoints,
            essayPoints,
            umumPolicy = new
            {
                questionCount = umumQuestionCount,
                timeLimitSeconds = umumTimeLimitSeconds,
                timeLabel,
                difficulty = umumDifficulty,
                difficultyLabel = diffLabel,
                allowEssay = umumAllowEssay,
                questionModeLabel,
                pointsPerQuestion = umumPoints,
                passingScorePercent = umumPassingPercent,
                deductLifeOnWrong = umumDeductLife
            },
            starThresholds = new[]
            {
                new { stars = 3, label = "Nilai >= 85% (Sangat Baik)" },
                new { stars = 2, label = "Nilai 75% - 84% (Baik)" },
                new { stars = 1, label = $"Nilai {umumPassingPercent}% - 74% (Lulus)" }
            },
            items = new[]
            {
                $"Format Sesi Ilmu Umum: tepat {umumQuestionCount} butir soal {questionModeLabel} dengan bobot {umumPoints} poin per soal benar.",
                $"Tingkat Kesulitan: {diffLabel} — dirancang khusus untuk kalangan dewasa & profesional.",
                $"Batas Waktu Pengerjaan: {timeLabel} per sesi (timer berjalan otomatis dan sesi berakhir ketika waktu habis).",
                umumDeductLife
                    ? $"Nyawa Global: {maxLives} nyawa tersedia (salah menjawab mengurangi 1 nyawa, pulih +1 nyawa tiap {recoveryMinutes} menit)."
                    : "Mode Ujian Berwaktu Aktif: jawaban salah tidak mengurangi nyawa, fokus pada akurasi & kecepatan waktu.",
                $"Anti-bocoran kunci & penilaian bintang: jawaban salah tidak menampilkan kunci benar; raih 1–3 Bintang (minimal {umumPassingPercent}% untuk 1 Bintang, >=75% = 2 Bintang, >=85% = 3 Bintang)."
            }
        };
    }

    internal static List<object> LoadGraduationHistory(SqliteConnection conn, long userId)
    {
        return conn.Query(
            """
            SELECT id, from_level, from_grade, to_level, to_grade, academic_year, note, graduated_at
            FROM user_graduations
            WHERE user_id = @userId
            ORDER BY id DESC
            LIMIT 20
            """, new { userId }).Select(r => (object)new
            {
                id = r.L("id"),
                fromLevel = r.S("from_level"),
                fromGrade = r.I("from_grade"),
                toLevel = r.S("to_level"),
                toGrade = r.I("to_grade"),
                academicYear = r.SN("academic_year"),
                note = r.SN("note"),
                graduatedAt = r.S("graduated_at")
            }).ToList();
    }
}
