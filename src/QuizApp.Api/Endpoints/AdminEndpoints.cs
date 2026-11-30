using System.Text.Json;
using QuizApp.Api.Data;
using QuizApp.Api.Models;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

public static class AdminEndpoints
{
    public static void Map(WebApplication app)
    {
        // Auth & Overview
        app.MapPost("/quiz/api/admin/login", AdminLogin);
        app.MapGet("/quiz/api/admin/overview", GetOverview);

        // Categories & Subjects
        app.MapGet("/quiz/api/admin/categories", GetCategories);
        app.MapGet("/quiz/api/admin/subjects", GetSubjects);
        app.MapPost("/quiz/api/admin/subjects", CreateSubject);
        app.MapPut("/quiz/api/admin/subjects/{id:long}", UpdateSubject);
        app.MapDelete("/quiz/api/admin/subjects/{id:long}", DeleteSubject);

        // Chapters (Semester 1/2 + early_mid/mid_late)
        app.MapGet("/quiz/api/admin/chapters", GetChapters);
        app.MapPost("/quiz/api/admin/chapters", CreateChapter);
        app.MapPut("/quiz/api/admin/chapters/{id:long}", UpdateChapter);
        app.MapDelete("/quiz/api/admin/chapters/{id:long}", DeleteChapter);

        // Questions
        app.MapGet("/quiz/api/admin/questions", GetQuestions);
        app.MapPost("/quiz/api/admin/questions", CreateQuestion);
        app.MapPut("/quiz/api/admin/questions/{id:long}", UpdateQuestion);
        app.MapDelete("/quiz/api/admin/questions/{id:long}", DeleteQuestion);

        // Students & Scores
        app.MapGet("/quiz/api/admin/students", GetStudents);
        app.MapPost("/quiz/api/admin/students/{id:long}/reset-lives", ResetStudentLives);
        app.MapDelete("/quiz/api/admin/scores/reset", ResetAllScores);

        // Auto-Image Optimizer
        app.MapPost("/quiz/api/admin/upload", UploadImage).DisableAntiforgery();

        // Import & Export Massal (CSV / Excel / ZIP)
        app.MapGet("/quiz/api/admin/import/template", DownloadTemplate);
        app.MapPost("/quiz/api/admin/import/preview", PreviewImport).DisableAntiforgery();
        app.MapPost("/quiz/api/admin/import/commit", CommitImport);
        app.MapGet("/quiz/api/admin/export", ExportData);
    }

    private static IResult AdminLogin(AdminLoginRequest req, IConfiguration config, TokenService tokens, IClock clock)
    {
        var expected = config["QuizApp:AdminPassword"] ?? "admin123";
        if (!string.Equals(req.Password, expected, StringComparison.Ordinal))
            return Results.Json(new { error = "Password admin salah." }, statusCode: 401);

        var token = tokens.Issue("admin", 0, clock.UtcNow);
        return Results.Ok(new { token });
    }

    private static IResult GetOverview(HttpRequest req, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        return Results.Ok(new
        {
            categories = conn.Scalar<long>("SELECT COUNT(1) FROM categories"),
            subjects = conn.Scalar<long>("SELECT COUNT(1) FROM subjects"),
            chapters = conn.Scalar<long>("SELECT COUNT(1) FROM chapters"),
            questions = conn.Scalar<long>("SELECT COUNT(1) FROM questions"),
            students = conn.Scalar<long>("SELECT COUNT(1) FROM users"),
            plays = conn.Scalar<long>("SELECT COUNT(1) FROM scores")
        });
    }

    private static IResult GetCategories(HttpRequest req, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var rows = conn.Query("SELECT id, name, sort_order FROM categories ORDER BY sort_order ASC, id ASC");
        return Results.Ok(rows.Select(r => new
        {
            id = r.L("id"),
            name = r.S("name"),
            sortOrder = r.I("sort_order")
        }));
    }

    private static IResult GetSubjects(HttpRequest req, long? categoryId, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var sql = """
            SELECT s.id, s.category_id, c.name AS category_name, s.name, s.essay_mode,
                   s.pg_count, s.essay_count, s.is_active,
                   (SELECT COUNT(1) FROM chapters ch WHERE ch.subject_id = s.id) AS chapter_count,
                   (SELECT COUNT(1) FROM questions q WHERE q.subject_id = s.id) AS question_count
            FROM subjects s
            JOIN categories c ON c.id = s.category_id
            """ + (categoryId.HasValue ? " WHERE s.category_id = @categoryId " : " ") + """
            ORDER BY c.sort_order ASC, s.id ASC
            """;

        var rows = conn.Query(sql, new { categoryId = categoryId ?? 0 });
        return Results.Ok(rows.Select(r => new
        {
            id = r.L("id"),
            categoryId = r.L("category_id"),
            categoryName = r.S("category_name"),
            name = r.S("name"),
            essayMode = r.S("essay_mode"),
            pgCount = r.I("pg_count"),
            essayCount = r.I("essay_count"),
            isActive = r.I("is_active") == 1,
            chapterCount = r.I("chapter_count"),
            questionCount = r.I("question_count")
        }));
    }

    private static IResult CreateSubject(HttpRequest req, SubjectUpsertRequest body, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var name = (body.Name ?? "").Trim();
        if (string.IsNullOrEmpty(name))
            return Results.BadRequest(new { error = "Nama mata pelajaran wajib diisi." });

        var essayMode = body.EssayMode == "math_plain" ? "math_plain" : "standard";
        using var conn = db.Open();
        var id = conn.Insert(
            """
            INSERT INTO subjects (category_id, name, essay_mode, pg_count, essay_count, is_active)
            VALUES (@catId, @name, @essayMode, @pg, @es, @active)
            """,
            new
            {
                catId = body.CategoryId,
                name,
                essayMode,
                pg = body.PgCount ?? 20,
                es = body.EssayCount ?? 5,
                active = (body.IsActive ?? true) ? 1 : 0
            });

        return Results.Ok(new { id });
    }

    private static IResult UpdateSubject(HttpRequest req, long id, SubjectUpsertRequest body, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var name = (body.Name ?? "").Trim();
        if (string.IsNullOrEmpty(name))
            return Results.BadRequest(new { error = "Nama mata pelajaran wajib diisi." });

        var essayMode = body.EssayMode == "math_plain" ? "math_plain" : "standard";
        using var conn = db.Open();
        conn.Exec(
            """
            UPDATE subjects
            SET category_id=@catId, name=@name, essay_mode=@essayMode,
                pg_count=@pg, essay_count=@es, is_active=@active
            WHERE id=@id
            """,
            new
            {
                id,
                catId = body.CategoryId,
                name,
                essayMode,
                pg = body.PgCount ?? 20,
                es = body.EssayCount ?? 5,
                active = (body.IsActive ?? true) ? 1 : 0
            });

        return Results.Ok(new { id });
    }

    private static IResult DeleteSubject(HttpRequest req, long id, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        conn.Exec("DELETE FROM subjects WHERE id=@id", new { id });
        return Results.Ok(new { deleted = true });
    }

    private static IResult GetChapters(HttpRequest req, long? subjectId, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var sql = """
            SELECT ch.id, ch.subject_id, s.name AS subject_name, c.name AS level_name,
                   ch.semester, ch.semester_period, ch.chapter_number, ch.title, ch.is_active,
                   (SELECT COUNT(1) FROM questions q WHERE q.chapter_id = ch.id) AS question_count
            FROM chapters ch
            JOIN subjects s ON s.id = ch.subject_id
            JOIN categories c ON c.id = s.category_id
            """ + (subjectId.HasValue ? " WHERE ch.subject_id = @subjectId " : " ") + """
            ORDER BY c.sort_order, s.id, ch.semester, ch.chapter_number
            """;

        var rows = conn.Query(sql, new { subjectId = subjectId ?? 0 });
        return Results.Ok(rows.Select(r => new
        {
            id = r.L("id"),
            subjectId = r.L("subject_id"),
            subjectName = r.S("subject_name"),
            level = r.S("level_name"),
            semester = r.I("semester"),
            semesterPeriod = r.S("semester_period"),
            chapterNumber = r.I("chapter_number"),
            title = r.S("title"),
            isActive = r.I("is_active") == 1,
            questionCount = r.I("question_count")
        }));
    }

    private static IResult CreateChapter(HttpRequest req, ChapterUpsertRequest body, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var title = (body.Title ?? "").Trim();
        if (string.IsNullOrEmpty(title))
            return Results.BadRequest(new { error = "Judul bab wajib diisi." });
        if (body.Semester is not (1 or 2))
            return Results.BadRequest(new { error = "Semester harus 1 atau 2." });
        if (body.SemesterPeriod is not ("early_mid" or "mid_late"))
            return Results.BadRequest(new { error = "Periode semester harus early_mid atau mid_late." });

        using var conn = db.Open();
        var id = conn.Insert(
            """
            INSERT INTO chapters (subject_id, semester, semester_period, chapter_number, title, is_active)
            VALUES (@subjectId, @semester, @period, @num, @title, @active)
            """,
            new
            {
                subjectId = body.SubjectId,
                semester = body.Semester,
                period = body.SemesterPeriod,
                num = body.ChapterNumber,
                title,
                active = (body.IsActive ?? true) ? 1 : 0
            });
        return Results.Ok(new { id });
    }

    private static IResult UpdateChapter(HttpRequest req, long id, ChapterUpsertRequest body, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        conn.Exec(
            """
            UPDATE chapters
            SET subject_id=@subjectId, semester=@semester, semester_period=@period,
                chapter_number=@num, title=@title, is_active=@active
            WHERE id=@id
            """,
            new
            {
                id,
                subjectId = body.SubjectId,
                semester = body.Semester,
                period = body.SemesterPeriod,
                num = body.ChapterNumber,
                title = (body.Title ?? "").Trim(),
                active = (body.IsActive ?? true) ? 1 : 0
            });
        return Results.Ok(new { id });
    }

    private static IResult DeleteChapter(HttpRequest req, long id, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        conn.Exec("DELETE FROM chapters WHERE id=@id", new { id });
        return Results.Ok(new { deleted = true });
    }

    private static IResult GetQuestions(
        HttpRequest req,
        long? subjectId,
        long? chapterId,
        string? type,
        string? search,
        Db db,
        TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var where = new List<string> { "1=1" };
        if (subjectId.HasValue) where.Add("q.subject_id = @subjectId");
        if (chapterId.HasValue) where.Add("q.chapter_id = @chapterId");
        if (!string.IsNullOrWhiteSpace(type)) where.Add("q.type = @type");
        if (!string.IsNullOrWhiteSpace(search)) where.Add("LOWER(q.question_text) LIKE LOWER(@search)");

        var sql = $"""
            SELECT q.id, q.subject_id, s.name AS subject_name, c.name AS level_name,
                   q.chapter_id, ch.semester, ch.semester_period, ch.title AS chapter_title,
                   q.type, q.question_text, q.image_url, q.options_json,
                   q.answer_key, q.sample_answer, q.points
            FROM questions q
            JOIN chapters ch ON ch.id = q.chapter_id
            JOIN subjects s ON s.id = q.subject_id
            JOIN categories c ON c.id = s.category_id
            WHERE {string.Join(" AND ", where)}
            ORDER BY q.id DESC
            LIMIT 200
            """;

        using var conn = db.Open();
        var rows = conn.Query(sql, new
        {
            subjectId = subjectId ?? 0,
            chapterId = chapterId ?? 0,
            type = type ?? "",
            search = $"%{search?.Trim()}%"
        });

        return Results.Ok(rows.Select(r =>
        {
            string[]? opts = null;
            if (!string.IsNullOrWhiteSpace(r.SN("options_json")))
            {
                try { opts = JsonSerializer.Deserialize<string[]>(r.S("options_json")); }
                catch { opts = null; }
            }
            return new
            {
                id = r.L("id"),
                subjectId = r.L("subject_id"),
                subjectName = r.S("subject_name"),
                level = r.S("level_name"),
                chapterId = r.L("chapter_id"),
                semester = r.I("semester"),
                semesterPeriod = r.S("semester_period"),
                chapterTitle = r.S("chapter_title"),
                type = r.S("type"),
                questionText = r.S("question_text"),
                imageUrl = r.SN("image_url"),
                options = opts,
                answerKey = r.S("answer_key"),
                sampleAnswer = r.SN("sample_answer"),
                points = r.I("points")
            };
        }));
    }

    private static IResult CreateQuestion(HttpRequest req, QuestionUpsertRequest body, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var qText = (body.QuestionText ?? "").Trim();
        if (string.IsNullOrEmpty(qText))
            return Results.BadRequest(new { error = "Pertanyaan wajib diisi." });

        var optionsJson = body.Type == "essay"
            ? null
            : JsonSerializer.Serialize(body.Options ?? (body.Type == "true_false" ? new[] { "Benar", "Salah" } : Array.Empty<string>()));

        using var conn = db.Open();
        var id = conn.Insert(
            """
            INSERT INTO questions (subject_id, chapter_id, type, question_text, image_url, options_json, answer_key, sample_answer, points)
            VALUES (@subjectId, @chapterId, @type, @qText, @imageUrl, @optionsJson, @answerKey, @sampleAnswer, @points)
            """,
            new
            {
                subjectId = body.SubjectId,
                chapterId = body.ChapterId,
                type = body.Type,
                qText,
                imageUrl = string.IsNullOrWhiteSpace(body.ImageUrl) ? null : body.ImageUrl.Trim(),
                optionsJson,
                answerKey = (body.AnswerKey ?? "").Trim(),
                sampleAnswer = string.IsNullOrWhiteSpace(body.SampleAnswer) ? null : body.SampleAnswer.Trim(),
                points = body.Points ?? (body.Type == "essay" ? 150 : 100)
            });

        return Results.Ok(new { id });
    }

    private static IResult UpdateQuestion(HttpRequest req, long id, QuestionUpsertRequest body, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var optionsJson = body.Type == "essay"
            ? null
            : JsonSerializer.Serialize(body.Options ?? Array.Empty<string>());

        using var conn = db.Open();
        conn.Exec(
            """
            UPDATE questions
            SET subject_id=@subjectId, chapter_id=@chapterId, type=@type, question_text=@qText,
                image_url=@imageUrl, options_json=@optionsJson, answer_key=@answerKey,
                sample_answer=@sampleAnswer, points=@points
            WHERE id=@id
            """,
            new
            {
                id,
                subjectId = body.SubjectId,
                chapterId = body.ChapterId,
                type = body.Type,
                qText = (body.QuestionText ?? "").Trim(),
                imageUrl = string.IsNullOrWhiteSpace(body.ImageUrl) ? null : body.ImageUrl.Trim(),
                optionsJson,
                answerKey = (body.AnswerKey ?? "").Trim(),
                sampleAnswer = string.IsNullOrWhiteSpace(body.SampleAnswer) ? null : body.SampleAnswer.Trim(),
                points = body.Points ?? 100
            });

        return Results.Ok(new { id });
    }

    private static IResult DeleteQuestion(HttpRequest req, long id, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        conn.Exec("DELETE FROM questions WHERE id=@id", new { id });
        return Results.Ok(new { deleted = true });
    }

    private static IResult GetStudents(HttpRequest req, string? level, string? search, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var where = new List<string> { "1=1" };
        if (!string.IsNullOrWhiteSpace(level) && LevelRules.IsValidLevel(level.ToUpperInvariant()))
            where.Add("u.education_level = @level");
        if (!string.IsNullOrWhiteSpace(search))
            where.Add("(LOWER(u.full_name) LIKE LOWER(@search) OR LOWER(u.email) LIKE LOWER(@search) OR LOWER(COALESCE(u.school_name,'')) LIKE LOWER(@search))");

        var sql = $"""
            SELECT u.*,
                   COALESCE(SUM(up.best_stars), 0) AS total_stars,
                   COALESCE(SUM(up.best_score), 0) AS total_score,
                   COUNT(up.id) AS completed_chapters
            FROM users u
            LEFT JOIN user_progress up ON up.user_id = u.id AND up.is_completed = 1
            WHERE {string.Join(" AND ", where)}
            GROUP BY u.id
            ORDER BY total_stars DESC, total_score DESC, u.id DESC
            """;

        using var conn = db.Open();
        var now = clock.UtcNow;
        var rows = conn.Query(sql, new { level = level?.ToUpperInvariant() ?? "", search = $"%{search?.Trim()}%" });

        return Results.Ok(rows.Select(r => new
        {
            id = r.L("id"),
            fullName = r.S("full_name"),
            email = r.S("email"),
            phone = r.S("phone"),
            educationLevel = r.S("education_level"),
            gradeLevel = r.TryGetValue("grade_level", out var g) && g != null ? Convert.ToInt32(g) : (int?)null,
            schoolName = r.SN("school_name"),
            homeroomTeacher = r.SN("homeroom_teacher"),
            profileCompleted = r.I("profile_completed") == 1,
            lives = LifeService.Compute(r.I("lives"), LifeService.Parse(r.S("lives_updated_at")), now),
            totalStars = r.I("total_stars"),
            totalScore = r.I("total_score"),
            completedChapters = r.I("completed_chapters"),
            createdAt = r.S("created_at")
        }));
    }

    private static IResult ResetStudentLives(HttpRequest req, long id, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        conn.Exec("UPDATE users SET lives=5, lives_updated_at=@now WHERE id=@id",
            new { now = LifeService.Format(clock.UtcNow), id });
        return Results.Ok(new { reset = true, lives = 5 });
    }

    private static IResult ResetAllScores(HttpRequest req, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        using var tx = conn.BeginTransaction();
        conn.Exec("DELETE FROM scores", tx: tx);
        conn.Exec("DELETE FROM user_progress", tx: tx);
        tx.Commit();
        return Results.Ok(new { reset = true });
    }

    private static IResult UploadImage(HttpRequest req, ImageService imageService, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        if (!req.HasFormContentType || req.Form.Files.Count == 0)
            return Results.BadRequest(new { error = "File gambar wajib diunggah." });

        var file = req.Form.Files[0];
        if (file.Length <= 0 || file.Length > ImageService.MaxUploadBytes)
            return Results.BadRequest(new { error = "Ukuran gambar maksimal 10 MB." });

        try
        {
            using var stream = file.OpenReadStream();
            var result = imageService.OptimizeAndSave(stream, file.FileName);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new { error = $"Gagal memproses gambar: {ex.Message}" });
        }
    }

    private static IResult DownloadTemplate(HttpRequest req, string? format, ImportExportService ie, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
            return Results.File(ie.GenerateTemplateCsv(), "text/csv; charset=utf-8", "template_soal.csv");

        return Results.File(
            ie.GenerateTemplateXlsx(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "template_soal.xlsx");
    }

    private static IResult PreviewImport(HttpRequest req, Db db, ImportExportService ie, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        if (!req.HasFormContentType || req.Form.Files.Count == 0)
            return Results.BadRequest(new { error = "File (.xlsx, .csv, atau .zip) wajib diunggah." });

        var file = req.Form.Files[0];
        var maxBytes = file.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
            ? 50L * 1024 * 1024
            : 10L * 1024 * 1024;
        if (file.Length <= 0 || file.Length > maxBytes)
            return Results.BadRequest(new { error = "Ukuran file melebihi batas yang diizinkan." });

        long? targetSubjectId = long.TryParse(req.Form["targetSubjectId"], out var sid) && sid > 0 ? sid : null;
        long? targetChapterId = long.TryParse(req.Form["targetChapterId"], out var cid) && cid > 0 ? cid : null;

        try
        {
            using var stream = file.OpenReadStream();
            var session = ie.BuildPreview(stream, file.FileName, db, targetSubjectId, targetChapterId);

            return Results.Ok(new
            {
                previewId = session.PreviewId,
                totalRows = session.Rows.Count,
                validRows = session.Rows.Count(r => r.IsValid),
                invalidRows = session.Rows.Count(r => !r.IsValid),
                duplicateRows = session.Rows.Count(r => r.IsDuplicate),
                zipImageCount = session.ZipImages.Count / 2,
                rows = session.Rows.Select(r => new
                {
                    rowNumber = r.RowNumber,
                    id = r.Id,
                    level = r.Level,
                    subjectName = r.SubjectName,
                    semester = r.Semester,
                    semesterPeriod = r.SemesterPeriod,
                    chapterNumber = r.ChapterNumber,
                    chapterTitle = r.ChapterTitle,
                    type = r.Type,
                    questionText = r.QuestionText,
                    options = r.Options,
                    answerKey = r.AnswerKey,
                    points = r.Points,
                    imageRef = r.ImageRef,
                    isDuplicate = r.IsDuplicate,
                    isValid = r.IsValid,
                    errors = r.Errors
                })
            });
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new { error = $"Gagal membaca file import: {ex.Message}" });
        }
    }

    private static IResult CommitImport(
        HttpRequest req,
        ImportCommitRequest body,
        Db db,
        ImportExportService ie,
        ImageService imageService,
        TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var errorPolicy = (body.ErrorPolicy ?? "all_or_nothing").Trim().ToLowerInvariant();
        var duplicatePolicy = (body.DuplicatePolicy ?? "skip").Trim().ToLowerInvariant();

        var (inserted, updated, skipped, errors, failure) = ie.CommitPreview(
            body.PreviewId, errorPolicy, duplicatePolicy, db, imageService);

        if (failure != null)
            return Results.BadRequest(new { error = failure, errors });

        return Results.Ok(new { inserted, updated, skipped, errors });
    }

    private static IResult ExportData(
        HttpRequest req,
        string? type,
        string? format,
        long? subjectId,
        Db db,
        ImportExportService ie,
        TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var fmt = string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase) ? "csv" : "xlsx";
        var contentType = fmt == "csv"
            ? "text/csv; charset=utf-8"
            : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        if (string.Equals(type, "students", StringComparison.OrdinalIgnoreCase))
        {
            var bytes = ie.ExportStudentsReport(db, fmt);
            return Results.File(bytes, contentType, $"rekap_siswa.{fmt}");
        }

        var qBytes = ie.ExportQuestions(db, fmt, subjectId);
        return Results.File(qBytes, contentType, $"bank_soal.{fmt}");
    }
}
