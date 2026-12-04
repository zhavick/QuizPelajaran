using QuizApp.Api.Data;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

public static class CurriculumEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/quiz/api/subjects", GetSubjects);
        app.MapGet("/quiz/api/chapters", GetChapters);
    }

    private static IResult GetSubjects(HttpRequest httpReq, Db db, TokenService tokens, IClock clock)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens, requireCompletedProfile: true);
        if (err != null) return err;

        var userId = user!.L("id");
        var level = user!.S("education_level");

        using var conn = db.Open();
        var rows = conn.Query(
            """
            SELECT
                s.id,
                s.name,
                s.essay_mode,
                s.pg_count,
                s.essay_count,
                c.name AS level_name,
                (SELECT COUNT(1) FROM chapters ch WHERE ch.subject_id = s.id AND ch.is_active = 1) AS total_chapters,
                (SELECT COUNT(1) FROM questions q WHERE q.subject_id = s.id) AS total_questions,
                (SELECT COALESCE(SUM(sc.stars_earned), 0) FROM scores sc WHERE sc.subject_id = s.id AND sc.user_id = @userId) AS accumulated_stars,
                (SELECT COUNT(1) FROM user_progress up WHERE up.subject_id = s.id AND up.user_id = @userId AND up.is_completed = 1) AS completed_chapters,
                (SELECT COALESCE(SUM(up.best_stars), 0) FROM user_progress up WHERE up.subject_id = s.id AND up.user_id = @userId) AS earned_stars,
                (SELECT COALESCE(SUM(up.best_score), 0) FROM user_progress up WHERE up.subject_id = s.id AND up.user_id = @userId) AS total_best_score,
                (SELECT COUNT(1) FROM chapters ch WHERE ch.subject_id = s.id AND ch.semester = 1 AND ch.is_active = 1) AS sem1_chapters,
                (SELECT COUNT(1) FROM chapters ch WHERE ch.subject_id = s.id AND ch.semester = 2 AND ch.is_active = 1) AS sem2_chapters,
                (SELECT COUNT(1) FROM user_progress up JOIN chapters ch ON ch.id = up.chapter_id WHERE up.subject_id = s.id AND up.user_id = @userId AND up.is_completed = 1 AND ch.semester = 1) AS sem1_completed,
                (SELECT COUNT(1) FROM user_progress up JOIN chapters ch ON ch.id = up.chapter_id WHERE up.subject_id = s.id AND up.user_id = @userId AND up.is_completed = 1 AND ch.semester = 2) AS sem2_completed,
                (SELECT COALESCE(SUM(up.best_stars), 0) FROM user_progress up JOIN chapters ch ON ch.id = up.chapter_id WHERE up.subject_id = s.id AND up.user_id = @userId AND ch.semester = 1) AS sem1_stars,
                (SELECT COALESCE(SUM(up.best_stars), 0) FROM user_progress up JOIN chapters ch ON ch.id = up.chapter_id WHERE up.subject_id = s.id AND up.user_id = @userId AND ch.semester = 2) AS sem2_stars
            FROM subjects s
            JOIN categories c ON c.id = s.category_id
            WHERE c.name = @level AND s.is_active = 1
            ORDER BY s.id ASC
            """,
            new { level, userId });

        var userGrade = user!.ContainsKey("grade_level") && user["grade_level"] != null && user["grade_level"] != DBNull.Value
            ? Convert.ToInt32(user["grade_level"])
            : 0;

        int activeGrade = userGrade;
        if (httpReq.Query.TryGetValue("grade", out var qg))
        {
            var qgStr = qg.ToString().Trim();
            if (qgStr == "*" || qgStr == "0" || string.Equals(qgStr, "all", StringComparison.OrdinalIgnoreCase))
                activeGrade = 0;
            else if (int.TryParse(qgStr, out var parsedG))
                activeGrade = parsedG;
        }

        // Cek apakah ada mata pelajaran khusus untuk grade ini (misal "Kelas 1")
        var hasClassSpecificSubjects = activeGrade > 0 && rows.Any(r =>
            System.Text.RegularExpressions.Regex.IsMatch(r.S("name"), @"kelas\s*" + activeGrade + @"\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase));

        bool BelongsToGrade(string subjectName, int grade)
        {
            if (grade <= 0) return true; // * / Semua Kelas -> tampilkan semua
            var m = System.Text.RegularExpressions.Regex.Match(subjectName, @"kelas\s*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success && int.TryParse(m.Groups[1].Value, out var chGrade))
            {
                return chGrade == grade;
            }
            // Jika ada mapel spesifik untuk kelas ini (misal "Matematika SD Kelas 1"),
            // sembunyikan mapel umum ("Matematika SD") agar tidak muncul dua kali / duplikat.
            return !hasClassSpecificSubjects;
        }

        var subjects = rows
            .Where(r => BelongsToGrade(r.S("name"), activeGrade))
            .Select(r => new
        {
            id = r.L("id"),
            name = r.S("name"),
            level = r.S("level_name"),
            essayMode = r.S("essay_mode"),
            pgCount = r.I("pg_count"),
            essayCount = r.I("essay_count"),
            totalChapters = r.I("total_chapters"),
            totalQuestions = r.I("total_questions"),
            completedChapters = r.I("completed_chapters"),
            earnedStars = LevelRules.IsGeneralLevel(level) ? r.I("accumulated_stars") : r.I("earned_stars"),
            maxStars = r.I("total_chapters") * 3,
            totalBestScore = r.I("total_best_score"),
            sem1Chapters = r.I("sem1_chapters"),
            sem2Chapters = r.I("sem2_chapters"),
            sem1Completed = r.I("sem1_completed"),
            sem2Completed = r.I("sem2_completed"),
            sem1Stars = r.I("sem1_stars"),
            sem2Stars = r.I("sem2_stars")
        }).ToList();

        var lives = LifeService.Get(conn, userId, clock.UtcNow);
        var userStats = AuthEndpoints.BuildUserStats(db, conn, userId, level);
        var rules = AuthEndpoints.BuildGameRules(db);
        var promo = LevelRules.ComputeNextPromotion(level, userGrade);
        var graduationHistory = AuthEndpoints.LoadGraduationHistory(conn, userId);
        var proTier = LevelRules.IsGeneralLevel(level) ? ProTierService.ComputeProgress(db, conn, userId) : null;

        return Results.Ok(new
        {
            level,
            grade = activeGrade,
            subjects,
            lives,
            userStats,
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
            graduationHistory
        });
    }

    private static IResult GetChapters(HttpRequest httpReq, long subjectId, int? semester, Db db, TokenService tokens)
    {
        var (user, err) = AuthHelper.RequireStudent(httpReq, db, tokens, requireCompletedProfile: true);
        if (err != null) return err;

        var userId = user!.L("id");
        var userLevel = user!.S("education_level");

        using var conn = db.Open();
        var subject = conn.QueryOne(
            """
            SELECT s.id, s.name, s.essay_mode, c.name AS level_name
            FROM subjects s
            JOIN categories c ON c.id = s.category_id
            WHERE s.id = @subjectId AND s.is_active = 1
            """,
            new { subjectId });

        if (subject == null)
            return Results.NotFound(new { error = "Mata pelajaran tidak ditemukan." });

        // Isolasi ketat jenjang: siswa SD tidak boleh mengakses mapel SMP/SMA (misal Kimia)
        if (!string.Equals(subject.S("level_name"), userLevel, StringComparison.OrdinalIgnoreCase))
            return Results.Json(new
            {
                error = $"Mata pelajaran ini bukan untuk jenjang {userLevel}.",
                code = "LEVEL_MISMATCH"
            }, statusCode: 403);

        var sql = """
            SELECT
                ch.id,
                ch.semester,
                ch.semester_period,
                ch.chapter_number,
                ch.title,
                (SELECT COUNT(1) FROM questions q WHERE q.chapter_id = ch.id) AS question_count,
                COALESCE(up.best_stars, 0) AS best_stars,
                COALESCE(up.best_score, 0) AS best_score,
                COALESCE(up.is_completed, 0) AS is_completed
            FROM chapters ch
            LEFT JOIN user_progress up ON up.chapter_id = ch.id AND up.user_id = @userId
            WHERE ch.subject_id = @subjectId AND ch.is_active = 1
            """ + (semester.HasValue ? " AND ch.semester = @semester " : " ") + """
            ORDER BY ch.semester ASC,
                     CASE ch.semester_period WHEN 'early_mid' THEN 1 ELSE 2 END ASC,
                     ch.chapter_number ASC
            """;

        var isGeneral = LevelRules.IsGeneralLevel(subject.S("level_name"));
        var rows = conn.Query(sql, new { subjectId, userId, semester = semester ?? 1 });
        var chapters = rows.Select(r => new
        {
            id = r.L("id"),
            semester = r.I("semester"),
            semesterPeriod = r.S("semester_period"),
            periodLabel = isGeneral
                ? (r.S("semester_period") == "early_mid" ? "Tahap 1 — Dasar & Fundamental" : "Tahap 2 — Pendalaman & Lanjutan")
                : (r.S("semester_period") == "early_mid" ? "Awal – Tengah Semester (UTS)" : "Tengah – Akhir Semester (UAS)"),
            chapterNumber = r.I("chapter_number"),
            title = r.S("title"),
            questionCount = r.I("question_count"),
            bestStars = r.I("best_stars"),
            bestScore = r.I("best_score"),
            isCompleted = r.I("is_completed") == 1
        }).ToList();

        return Results.Ok(new
        {
            subject = new
            {
                id = subject.L("id"),
                name = subject.S("name"),
                level = subject.S("level_name"),
                essayMode = subject.S("essay_mode")
            },
            chapters
        });
    }
}
