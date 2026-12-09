using System.Data.Common;
using QuizApp.Api.Data;
using QuizApp.Api.Models;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

public static class AuthEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/quiz/api/config/public", GetPublicConfig);
        app.MapPost("/quiz/api/auth/register", Register).RequireRateLimiting("auth");
        app.MapPost("/quiz/api/auth/login", Login).RequireRateLimiting("auth");
        app.MapGet("/quiz/api/profile", GetProfile);
        app.MapGet("/quiz/api/profile/stats", GetProfileStats);
        app.MapPut("/quiz/api/profile/school", UpdateSchoolProfile);
        app.MapPost("/quiz/api/profile/graduate", ReportGraduation);
    }

    private static IResult GetPublicConfig(Db db)
    {
        return Results.Ok(new
        {
            appName = AppSettingsService.GetString(db, "app_name", "QuizPelajaran — SDIT Darul Hikmah"),
            schoolNameDefault = AppSettingsService.GetString(db, "school_name_default", "SDIT Darul Hikmah"),
            allowRegistration = AppSettingsService.GetBool(db, "allow_registration", true),
            maintenanceMode = AppSettingsService.GetBool(db, "maintenance_mode", false)
        });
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
        if (req.ConfirmPassword != null && !string.Equals(password, req.ConfirmPassword, StringComparison.Ordinal))
            return Results.BadRequest(new { error = "Konfirmasi password tidak cocok dengan password." });
        if (!LevelRules.IsValidLevel(level))
            return Results.BadRequest(new { error = "Jenjang harus dipilih: SD, SMP, SMA, atau UMUM." });

        var isGeneral = LevelRules.IsGeneralLevel(level);
        int? gradeLevel = isGeneral ? 0 : req.GradeLevel;
        var profileCompleted = isGeneral ? 1 : 0;
        var schoolName = isGeneral ? "Ilmu Umum" : null;

        using var conn = db.Open();
        var existingEmail = conn.Scalar<long>("SELECT COUNT(1) FROM users WHERE LOWER(email)=LOWER(@email)", new { email });
        if (existingEmail > 0)
            return Results.Conflict(new { error = "Email sudah terdaftar. Silakan masuk dengan akun kamu." });

        var now = clock.UtcNow;
        var nowStr = LifeService.Format(now);
        var hash = PasswordHasher.Hash(password);
        var friendCode = AvatarBuilderService.GenerateUniqueFriendCode(conn);
        var defaultAvatarCfg = AvatarBuilderService.SerializeConfig(AvatarBuilderService.GetPresetConfig("av_01"));

        long userId;
        try
        {
            userId = conn.Insert(
                """
                INSERT INTO users (full_name, phone, email, password_hash, education_level, school_name, grade_level, profile_completed, avatar_id, avatar_config_json, friend_code, lives, lives_updated_at, created_at)
                VALUES (@fullName, @phone, @email, @hash, @level, @schoolName, @gradeLevel, @profileCompleted, 'av_01', @defaultAvatarCfg, @friendCode, 5, @nowStr, @nowStr)
                """,
                new { fullName, phone, email, hash, level, schoolName, gradeLevel, profileCompleted, defaultAvatarCfg, friendCode, nowStr });
        }
        catch (Exception ex) when (Db.IsConstraintViolation(ex))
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
            user = conn.QueryOne("SELECT * FROM users WHERE LOWER(email)=LOWER(@email)", new { email = identifier.ToLowerInvariant() });
        }
        else
        {
            var normPhone = AuthHelper.NormalizePhone(identifier);
            user = conn.QueryOne("SELECT * FROM users WHERE phone=@phone OR LOWER(email)=LOWER(@raw)", new { phone = normPhone, raw = identifier.ToLowerInvariant() });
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

        var stats = BuildUserStats(db, conn, userId, level);
        var rules = BuildGameRules(db);
        var promo = LevelRules.ComputeNextPromotion(level, grade);
        var history = LoadGraduationHistory(conn, userId);
        var proTier = LevelRules.IsGeneralLevel(level) ? ProTierService.ComputeProgress(db, conn, userId) : null;

        return Results.Ok(new
        {
            user = AuthHelper.ToProfileDto(user, clock.UtcNow),
            stats,
            rules,
            proTier,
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

    internal static object BuildUserStats(Db db, DbConnection conn, long userId, string level)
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
                COALESCE(SUM(stars_earned), 0) AS accumulated_stars,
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

        var isGeneral = LevelRules.IsGeneralLevel(level);
        var displayStars = isGeneral
            ? (sc?.L("accumulated_stars") ?? 0)
            : (prog?.L("total_stars") ?? 0);

        return new
        {
            totalPlays = sc?.L("total_plays") ?? 0,
            totalStars = displayStars,
            accumulatedStars = sc?.L("accumulated_stars") ?? 0,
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

        var umumQuestionCount = ProTierService.NormalizeQuestionCount(null, AppSettingsService.GetInt(db, "umum_question_count", 30));
        var umumShowTopics = AppSettingsService.GetBool(db, "umum_show_topics", false);
        var timeLimit30 = ProTierService.GetTimeLimitSeconds(db, 30);
        var timeLimit50 = ProTierService.GetTimeLimitSeconds(db, 50);
        var timeLimit70 = ProTierService.GetTimeLimitSeconds(db, 70);
        var umumTimeLimitSeconds = ProTierService.GetTimeLimitSeconds(db, umumQuestionCount);
        var umumDifficulty = AppSettingsService.GetString(db, "umum_difficulty", "professional").Trim().ToLowerInvariant();
        var umumAllowEssay = AppSettingsService.GetBool(db, "umum_allow_essay", false);
        var umumPoints = Math.Clamp(AppSettingsService.GetInt(db, "umum_points_per_question", 100), 10, 1000);
        var umumPassingPercent = Math.Clamp(AppSettingsService.GetInt(db, "umum_passing_score_percent", 60), 10, 95);
        var umumDeductLife = AppSettingsService.GetBool(db, "umum_deduct_life_on_wrong", true);
        var advancePct = Math.Clamp(AppSettingsService.GetInt(db, "umum_advance_threshold_percent", 49), 10, 90);
        var expertPct = Math.Clamp(AppSettingsService.GetInt(db, "umum_expert_threshold_percent", 98), Math.Min(advancePct + 1, 98), 98);

        var diffLabel = umumDifficulty switch
        {
            "professional" => "Profesional / Dewasa (Sangat Sulit & Analitis)",
            "sulit" => "Sulit (Menengah–Tinggi)",
            "menengah" => "Menengah",
            _ => "Semua Tingkat Kesulitan"
        };

        var timeLabel30 = ProTierService.FormatTimeLabel(timeLimit30);
        var timeLabel50 = ProTierService.FormatTimeLabel(timeLimit50);
        var timeLabel70 = ProTierService.FormatTimeLabel(timeLimit70);
        var timeLabel = ProTierService.FormatTimeLabel(umumTimeLimitSeconds);

        var questionModeLabel = umumAllowEssay
            ? "Pilihan Ganda & Esai"
            : "100% Pilihan Ganda (Tanpa Esai)";

        var topicModeLabel = umumShowTopics
            ? "Spesifik per Topik (Topik Ditampilkan)"
            : "1 Topik Umum (Acak Penuh Seluruh Kategori)";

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
                questionChoices = ProTierService.AllowedQuestionCounts,
                starMultipliers = new[]
                {
                    new { count = 30, multiplier = 1, maxStars = 3, timeLimitSeconds = timeLimit30, timeLabel = timeLabel30, label = $"30 Soal ({timeLabel30}, 1x Bintang, maks 3 ★)" },
                    new { count = 50, multiplier = 2, maxStars = 6, timeLimitSeconds = timeLimit50, timeLabel = timeLabel50, label = $"50 Soal ({timeLabel50}, 2x Bintang, maks 6 ★)" },
                    new { count = 70, multiplier = 3, maxStars = 9, timeLimitSeconds = timeLimit70, timeLabel = timeLabel70, label = $"70 Soal ({timeLabel70}, 3x Bintang, maks 9 ★)" }
                },
                showTopics = umumShowTopics,
                topicModeLabel,
                timeLimitSeconds = umumTimeLimitSeconds,
                timeLabel,
                timeLimit30Seconds = timeLimit30,
                timeLabel30,
                timeLimit50Seconds = timeLimit50,
                timeLabel50,
                timeLimit70Seconds = timeLimit70,
                timeLabel70,
                difficulty = umumDifficulty,
                difficultyLabel = diffLabel,
                allowEssay = umumAllowEssay,
                questionModeLabel,
                pointsPerQuestion = umumPoints,
                passingScorePercent = umumPassingPercent,
                deductLifeOnWrong = umumDeductLife,
                advanceThresholdPercent = advancePct,
                expertThresholdPercent = expertPct
            },
            starThresholds = new[]
            {
                new { stars = 3, label = "Nilai >= 85% (3 Bintang Dasar)" },
                new { stars = 2, label = "Nilai 75% - 84% (2 Bintang Dasar)" },
                new { stars = 1, label = $"Nilai {umumPassingPercent}% - 74% (1 Bintang Dasar)" }
            },
            items = new[]
            {
                $"Mode Topik Saat Ini: {topicModeLabel} — {questionModeLabel} ({umumPoints} poin/soal benar).",
                $"Pilihan Jumlah Soal, Batas Waktu & Percepatan Bintang: 30 Soal ({timeLabel30}, 1x Bintang maks 3★), 50 Soal ({timeLabel50}, 2x Bintang maks 6★), atau 70 Soal ({timeLabel70}, 3x Bintang maks 9★) — semakin besar jumlah soal, semakin cepat mengumpulkan bintang!",
                $"Sistem Kenaikan Tingkat Otomatis (tidak dapat dipilih manual): mulai dari Beginner Pro -> naik otomatis ke Advance Pro ({advancePct}%) -> naik otomatis ke Expert Pro ({expertPct}% dari total seluruh pertanyaan Ilmu Umum).",
                $"Tingkat Kesulitan & Batas Waktu: {diffLabel} | 30 Soal: {timeLabel30} • 50 Soal: {timeLabel50} • 70 Soal: {timeLabel70} (otomatis selesai saat waktu habis).",
                umumDeductLife
                    ? $"Nyawa Global: {maxLives} nyawa tersedia (salah menjawab mengurangi 1 nyawa, pulih +1 nyawa tiap {recoveryMinutes} menit). Jawaban salah tidak membocorkan kunci benar."
                    : "Mode Ujian Berwaktu Aktif: jawaban salah tidak mengurangi nyawa, fokus pada akurasi & kecepatan waktu."
            }
        };
    }

    internal static List<object> LoadGraduationHistory(DbConnection conn, long userId)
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
