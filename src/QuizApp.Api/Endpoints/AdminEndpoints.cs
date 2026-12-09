using System.Data.Common;
using System.Text;
using System.Text.Json;
using QuizApp.Api.Data;
using QuizApp.Api.Models;
using QuizApp.Api.Services;

namespace QuizApp.Api.Endpoints;

public static class AdminEndpoints
{
    public static void Map(WebApplication app)
    {
        // Auth & Overview & Database Stats
        app.MapPost("/quiz/api/admin/login", AdminLogin);
        app.MapGet("/quiz/api/admin/overview", GetOverview);
        app.MapGet("/quiz/api/admin/database/stats", GetDatabaseStats);

        // Modul 5: Master Data Quiz (Categories, Subjects, Chapters)
        app.MapGet("/quiz/api/admin/categories", GetCategories);
        app.MapPost("/quiz/api/admin/categories", CreateCategory);
        app.MapPut("/quiz/api/admin/categories/{id:long}", UpdateCategory);
        app.MapDelete("/quiz/api/admin/categories/{id:long}", DeleteCategory);

        app.MapGet("/quiz/api/admin/subjects", GetSubjects);
        app.MapPost("/quiz/api/admin/subjects", CreateSubject);
        app.MapPut("/quiz/api/admin/subjects/{id:long}", UpdateSubject);
        app.MapDelete("/quiz/api/admin/subjects/{id:long}", DeleteSubject);

        app.MapGet("/quiz/api/admin/chapters", GetChapters);
        app.MapPost("/quiz/api/admin/chapters", CreateChapter);
        app.MapPut("/quiz/api/admin/chapters/{id:long}", UpdateChapter);
        app.MapDelete("/quiz/api/admin/chapters/{id:long}", DeleteChapter);

        // Modul 6: Bank Soal Data Quiz + Galeri Gambar & Auto-Image Optimizer
        app.MapGet("/quiz/api/admin/questions", GetQuestions);
        app.MapPost("/quiz/api/admin/questions", CreateQuestion);
        app.MapPut("/quiz/api/admin/questions/{id:long}", UpdateQuestion);
        app.MapDelete("/quiz/api/admin/questions/{id:long}", DeleteQuestion);
        app.MapPost("/quiz/api/admin/upload", UploadImage).DisableAntiforgery();
        app.MapGet("/quiz/api/admin/images", GetBuiltInImages);

        // Modul 1: Pengelolaan User (+ alias /students untuk kompatibilitas mundur)
        app.MapGet("/quiz/api/admin/users", GetUsers);
        app.MapGet("/quiz/api/admin/students", GetUsers);
        app.MapPost("/quiz/api/admin/users", CreateUser);
        app.MapPut("/quiz/api/admin/users/{id:long}", UpdateUser);
        app.MapDelete("/quiz/api/admin/users/{id:long}", DeleteUser);
        app.MapPost("/quiz/api/admin/users/{id:long}/reset-password", ResetUserPassword);
        app.MapPost("/quiz/api/admin/users/{id:long}/reset-lives", ResetUserLives);
        app.MapPost("/quiz/api/admin/students/{id:long}/reset-lives", ResetUserLives);
        app.MapPost("/quiz/api/admin/users/{id:long}/reset-duel-rating", ResetUserDuelRating);
        app.MapDelete("/quiz/api/admin/scores/reset", ResetAllScores);

        // Fase G8: Monitoring Duel Otak & Moderasi Hall of Fame Duel
        app.MapGet("/quiz/api/admin/duels/stats", GetDuelStats);
        app.MapGet("/quiz/api/admin/duels", GetDuels);
        app.MapPost("/quiz/api/admin/duels/hall-of-fame/snapshot", TriggerDuelHofSnapshot);

        // Modul 2: Audit Trail
        app.MapGet("/quiz/api/admin/audit-logs", GetAuditLogs);
        app.MapGet("/quiz/api/admin/audit-logs/stats", GetAuditStats);
        app.MapGet("/quiz/api/admin/audit-logs/export", ExportAuditLogs);
        app.MapDelete("/quiz/api/admin/audit-logs", ClearAuditLogs);

        // Modul 3: Konfigurasi Aplikasi
        app.MapGet("/quiz/api/admin/settings", GetSettings);
        app.MapPut("/quiz/api/admin/settings", UpdateSettings);
        app.MapPost("/quiz/api/admin/settings/password", ChangeAdminPassword);

        // Modul 4: Import & Export Massal (CSV / Excel / ZIP)
        app.MapGet("/quiz/api/admin/import/template", DownloadTemplate);
        app.MapPost("/quiz/api/admin/import/preview", PreviewImport).DisableAntiforgery();
        app.MapPost("/quiz/api/admin/import/commit", CommitImport);
        app.MapGet("/quiz/api/admin/export", ExportData);
    }

    private static IResult AdminLogin(HttpRequest httpReq, AdminLoginRequest req, Db db, IConfiguration config, TokenService tokens, IClock clock)
    {
        var username = (req.Username ?? "").Trim();
        var password = req.Password ?? "";

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            return Results.BadRequest(new { error = "Username dan Password admin wajib diisi." });
        }

        if (!AppSettingsService.VerifyAdminCredentials(db, config, username, password))
        {
            AuditService.Log(db, httpReq, $"admin:{username}", "AUTH", "LOGIN_FAILED", "admin", "0",
                $"Percobaan login admin gagal untuk username '{username}'.", null, clock.UtcNow);
            return Results.Json(new { error = "Username atau Password admin salah." }, statusCode: 401);
        }

        var token = tokens.Issue("admin", 0, clock.UtcNow);
        AuditService.Log(db, httpReq, $"admin:{username}", "AUTH", "LOGIN", "admin", "0",
            $"Admin '{username}' berhasil masuk ke Dashboard.", null, clock.UtcNow);
        return Results.Ok(new { token, username });
    }

    private static IResult GetOverview(HttpRequest req, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var recentAudits = conn.Query(
            """
            SELECT id, actor, module, action, summary, created_at
            FROM audit_logs
            ORDER BY id DESC
            LIMIT 50
            """).Select(r => new
            {
                id = r.L("id"),
                actor = r.S("actor"),
                module = r.S("module"),
                action = r.S("action"),
                summary = r.S("summary"),
                createdAt = r.S("created_at")
            }).ToList();

        var databaseStats = BuildDatabaseStats(db, conn);

        return Results.Ok(new
        {
            categories = conn.Scalar<long>("SELECT COUNT(1) FROM categories"),
            subjects = conn.Scalar<long>("SELECT COUNT(1) FROM subjects"),
            chapters = conn.Scalar<long>("SELECT COUNT(1) FROM chapters"),
            questions = conn.Scalar<long>("SELECT COUNT(1) FROM questions"),
            imageQuestions = conn.Scalar<long>("SELECT COUNT(1) FROM questions WHERE image_url IS NOT NULL AND TRIM(image_url) <> ''"),
            students = conn.Scalar<long>("SELECT COUNT(1) FROM users"),
            plays = conn.Scalar<long>("SELECT COUNT(1) FROM scores"),
            auditLogs = conn.Scalar<long>("SELECT COUNT(1) FROM audit_logs"),
            appName = AppSettingsService.GetString(db, "app_name", "QuizPelajaran — SDIT Darul Hikmah"),
            maintenanceMode = AppSettingsService.GetBool(db, "maintenance_mode", false),
            databaseStats,
            recentAudits
        });
    }

    private static IResult GetDatabaseStats(HttpRequest req, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        return Results.Ok(BuildDatabaseStats(db, conn));
    }

    private static object BuildDatabaseStats(Db db, DbConnection conn)
    {
        var tableSpecs = new (string Name, string Module, string Description)[]
        {
            ("questions", "Bank Soal", "Butir soal PG, Benar/Salah, Esai & referensi gambar"),
            ("chapters", "Master Data", "Bab kurikulum per mata pelajaran, semester 1/2 & UTS/UAS"),
            ("subjects", "Master Data", "Daftar mata pelajaran, kuota PG/Esai & mode esai"),
            ("categories", "Master Data", "Jenjang pendidikan (SD, SMP, SMA, UMUM)"),
            ("users", "Pengelolaan User", "Akun pengguna, profil sekolah/umum, jenjang, kelas & nyawa"),
            ("user_progress", "Gameplay", "Rekor bintang terbaik & ketuntasan per bab"),
            ("scores", "Gameplay", "Riwayat sesi bermain, skor & jawaban benar"),
            ("audit_logs", "Audit Trail", "Catatan aktivitas admin, pendaftaran & impor/ekspor"),
            ("app_settings", "Konfigurasi", "Pengaturan aplikasi, kebijakan Ilmu Umum, Duel Otak & admin"),
            ("user_graduations", "Pengelolaan User", "Riwayat laporan kelulusan & kenaikan kelas/jenjang"),
            ("friendships", "Gamifikasi & Sosial", "Daftar pertemanan & permintaan teman antar pengguna Duel"),
            ("duel_matches", "Duel Otak", "Header pertandingan Duel Otak (Klasik/Taktis, Elo & hasil)"),
            ("duel_rounds", "Duel Otak", "Ronde pertandingan, pilihan kategori & daftar soal per ronde"),
            ("duel_question_states", "Duel Otak", "State timer server & kartu taktis aktif per soal per pemain"),
            ("duel_answers", "Duel Otak", "Riwayat jawaban, skor, bonus kecepatan & power-up pemain Duel"),
            ("duel_matchmaking_queue", "Duel Otak", "Antrean matchmaking lawan acak berbasis Elo Rating"),
            ("duel_hall_of_fame_seasons", "Hall of Fame Duel", "Arsip legenda juara mingguan & bulanan Hall of Fame Duel"),
            ("user_achievements", "Gamifikasi & Sosial", "Lencana prestasi & item Avatar Builder yang telah terbuka")
        };

        var counts = tableSpecs.Select(t => new
        {
            name = t.Name,
            module = t.Module,
            description = t.Description,
            rowCount = conn.Scalar<long>($"SELECT COUNT(1) FROM {t.Name}")
        }).ToList();

        var totalRows = counts.Sum(x => x.rowCount);
        var tables = counts
            .OrderByDescending(x => x.rowCount)
            .ThenBy(x => x.name, StringComparer.Ordinal)
            .Select(x => new
            {
                x.name,
                x.module,
                x.description,
                x.rowCount,
                percentage = totalRows > 0 ? Math.Round(x.rowCount * 100.0 / totalRows, 1) : 0.0
            })
            .ToList();

        if (db.IsPostgreSql)
        {
            var pgVer = conn.Scalar<string>("SHOW server_version") ?? "16";
            var dbName = conn.Scalar<string>("SELECT current_database()") ?? "quizapp";
            var dbSizeBytes = conn.Scalar<long>("SELECT pg_database_size(current_database())");
            var activeConns = conn.Scalar<long>("SELECT COUNT(1) FROM pg_stat_activity WHERE datname = current_database()");

            return new
            {
                engine = "PostgreSQL",
                sqliteVersion = pgVer,
                engineVersion = pgVer,
                journalMode = $"MVCC / WAL ({activeConns} conn)",
                foreignKeys = true,
                pageSize = 8192L,
                pageCount = dbSizeBytes / 8192L,
                freelistCount = 0L,
                dbFileName = dbName,
                dbSizeBytes,
                walSizeBytes = 0L,
                totalSizeBytes = dbSizeBytes,
                totalTables = tables.Count,
                totalRows,
                tables
            };
        }

        var sqliteVersion = conn.Scalar<string>("SELECT sqlite_version()") ?? "3.x";
        var journalMode = (conn.Scalar<string>("PRAGMA journal_mode") ?? "wal").ToUpperInvariant();
        var foreignKeys = conn.Scalar<long>("PRAGMA foreign_keys") == 1;
        var pageSize = conn.Scalar<long>("PRAGMA page_size");
        var pageCount = conn.Scalar<long>("PRAGMA page_count");
        var freelistCount = conn.Scalar<long>("PRAGMA freelist_count");

        var dbPath = db.DatabasePath;
        long sqliteSizeBytes = File.Exists(dbPath) ? new FileInfo(dbPath).Length : pageSize * pageCount;
        var walPath = dbPath + "-wal";
        long walSizeBytes = File.Exists(walPath) ? new FileInfo(walPath).Length : 0;

        return new
        {
            engine = "SQLite",
            sqliteVersion,
            engineVersion = sqliteVersion,
            journalMode,
            foreignKeys,
            pageSize,
            pageCount,
            freelistCount,
            dbFileName = Path.GetFileName(dbPath),
            dbSizeBytes = sqliteSizeBytes,
            walSizeBytes,
            totalSizeBytes = sqliteSizeBytes + walSizeBytes,
            totalTables = tables.Count,
            totalRows,
            tables
        };
    }

    // ==================== MODUL 5: MASTER DATA QUIZ (CATEGORIES / SUBJECTS / CHAPTERS) ====================

    private static IResult GetCategories(HttpRequest req, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var rows = conn.Query(
            """
            SELECT c.id, c.name, c.sort_order,
                   (SELECT COUNT(1) FROM subjects s WHERE s.category_id = c.id) AS subject_count
            FROM categories c
            ORDER BY c.sort_order ASC, c.id ASC
            """);
        return Results.Ok(rows.Select(r => new
        {
            id = r.L("id"),
            name = r.S("name"),
            sortOrder = r.I("sort_order"),
            subjectCount = r.I("subject_count")
        }));
    }

    private static IResult CreateCategory(HttpRequest req, CategoryUpsertRequest body, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var name = (body.Name ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(name))
            return Results.BadRequest(new { error = "Nama jenjang/kategori wajib diisi." });

        using var conn = db.Open();
        try
        {
            var id = conn.Insert(
                "INSERT INTO categories (name, sort_order) VALUES (@name, @sortOrder)",
                new { name, sortOrder = body.SortOrder ?? 0 });
            AuditService.Log(db, req, "admin", "MASTER", "CREATE", "category", id.ToString(),
                $"Menambah jenjang/kategori: {name}", null, clock.UtcNow);
            return Results.Ok(new { id });
        }
        catch (Exception ex) when (Db.IsConstraintViolation(ex))
        {
            return Results.Conflict(new { error = $"Kategori '{name}' sudah ada." });
        }
    }

    private static IResult UpdateCategory(HttpRequest req, long id, CategoryUpsertRequest body, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var name = (body.Name ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(name))
            return Results.BadRequest(new { error = "Nama jenjang/kategori wajib diisi." });

        using var conn = db.Open();
        try
        {
            conn.Exec("UPDATE categories SET name=@name, sort_order=@sortOrder WHERE id=@id",
                new { id, name, sortOrder = body.SortOrder ?? 0 });
            AuditService.Log(db, req, "admin", "MASTER", "UPDATE", "category", id.ToString(),
                $"Memperbarui jenjang/kategori #{id}: {name}", null, clock.UtcNow);
            return Results.Ok(new { id });
        }
        catch (Exception ex) when (Db.IsConstraintViolation(ex))
        {
            return Results.Conflict(new { error = $"Kategori '{name}' sudah digunakan." });
        }
    }

    private static IResult DeleteCategory(HttpRequest req, long id, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var catName = conn.Scalar<string>("SELECT name FROM categories WHERE id=@id", new { id }) ?? $"#{id}";
        var subCount = conn.Scalar<long>("SELECT COUNT(1) FROM subjects WHERE category_id=@id", new { id });
        if (subCount > 0)
            return Results.BadRequest(new { error = $"Kategori '{catName}' masih memiliki {subCount} mata pelajaran. Hapus/pindahkan mapel terlebih dahulu." });

        conn.Exec("DELETE FROM categories WHERE id=@id", new { id });
        AuditService.Log(db, req, "admin", "MASTER", "DELETE", "category", id.ToString(),
            $"Menghapus jenjang/kategori: {catName}", null, clock.UtcNow);
        return Results.Ok(new { deleted = true });
    }

    private static IResult GetSubjects(HttpRequest req, long? categoryId, string? search, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var where = new List<string> { "1=1" };
        if (categoryId.HasValue) where.Add("s.category_id = @categoryId");
        if (!string.IsNullOrWhiteSpace(search)) where.Add("LOWER(s.name) LIKE LOWER(@search)");

        using var conn = db.Open();
        var sql = $"""
            SELECT s.id, s.category_id, c.name AS category_name, s.name, s.essay_mode,
                   s.pg_count, s.essay_count, s.is_active,
                   (SELECT COUNT(1) FROM chapters ch WHERE ch.subject_id = s.id) AS chapter_count,
                   (SELECT COUNT(1) FROM questions q WHERE q.subject_id = s.id) AS question_count
            FROM subjects s
            JOIN categories c ON c.id = s.category_id
            WHERE {string.Join(" AND ", where)}
            ORDER BY c.sort_order ASC, s.id ASC
            """;

        var rows = conn.Query(sql, new { categoryId = categoryId ?? 0, search = $"%{search?.Trim()}%" });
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

    private static IResult CreateSubject(HttpRequest req, SubjectUpsertRequest body, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var name = (body.Name ?? "").Trim();
        if (string.IsNullOrEmpty(name))
            return Results.BadRequest(new { error = "Nama mata pelajaran wajib diisi." });

        var essayMode = body.EssayMode == "math_plain" ? "math_plain" : "standard";
        using var conn = db.Open();
        try
        {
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
                    pg = body.PgCount ?? 18,
                    es = body.EssayCount ?? 2,
                    active = (body.IsActive ?? true) ? 1 : 0
                });
            AuditService.Log(db, req, "admin", "MASTER", "CREATE", "subject", id.ToString(),
                $"Menambah mata pelajaran: {name} (mode: {essayMode})", null, clock.UtcNow);
            return Results.Ok(new { id });
        }
        catch (Exception ex) when (Db.IsConstraintViolation(ex))
        {
            return Results.Conflict(new { error = $"Mata pelajaran '{name}' sudah ada di jenjang ini." });
        }
    }

    private static IResult UpdateSubject(HttpRequest req, long id, SubjectUpsertRequest body, Db db, TokenService tokens, IClock clock)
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
                pg = body.PgCount ?? 18,
                es = body.EssayCount ?? 2,
                active = (body.IsActive ?? true) ? 1 : 0
            });
        AuditService.Log(db, req, "admin", "MASTER", "UPDATE", "subject", id.ToString(),
            $"Memperbarui mata pelajaran #{id}: {name} (aktif: {(body.IsActive ?? true)})", null, clock.UtcNow);

        return Results.Ok(new { id });
    }

    private static IResult DeleteSubject(HttpRequest req, long id, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var subName = conn.Scalar<string>("SELECT name FROM subjects WHERE id=@id", new { id }) ?? $"#{id}";
        conn.Exec("DELETE FROM subjects WHERE id=@id", new { id });
        AuditService.Log(db, req, "admin", "MASTER", "DELETE", "subject", id.ToString(),
            $"Menghapus mata pelajaran: {subName}", null, clock.UtcNow);
        return Results.Ok(new { deleted = true });
    }

    private static IResult GetChapters(HttpRequest req, long? subjectId, int? semester, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var where = new List<string> { "1=1" };
        if (subjectId.HasValue) where.Add("ch.subject_id = @subjectId");
        if (semester.HasValue) where.Add("ch.semester = @semester");

        using var conn = db.Open();
        var sql = $"""
            SELECT ch.id, ch.subject_id, s.name AS subject_name, c.name AS level_name,
                   ch.semester, ch.semester_period, ch.chapter_number, ch.title, ch.is_active,
                   (SELECT COUNT(1) FROM questions q WHERE q.chapter_id = ch.id) AS question_count
            FROM chapters ch
            JOIN subjects s ON s.id = ch.subject_id
            JOIN categories c ON c.id = s.category_id
            WHERE {string.Join(" AND ", where)}
            ORDER BY c.sort_order, s.id, ch.semester, ch.chapter_number
            """;

        var rows = conn.Query(sql, new { subjectId = subjectId ?? 0, semester = semester ?? 0 });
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

    private static IResult CreateChapter(HttpRequest req, ChapterUpsertRequest body, Db db, TokenService tokens, IClock clock)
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
        try
        {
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
            AuditService.Log(db, req, "admin", "MASTER", "CREATE", "chapter", id.ToString(),
                $"Menambah bab: {title} (Sem {body.Semester}, Bab {body.ChapterNumber})", null, clock.UtcNow);
            return Results.Ok(new { id });
        }
        catch (Exception ex) when (Db.IsConstraintViolation(ex))
        {
            return Results.Conflict(new { error = $"Bab nomor {body.ChapterNumber} pada Semester {body.Semester} di mapel ini sudah ada." });
        }
    }

    private static IResult UpdateChapter(HttpRequest req, long id, ChapterUpsertRequest body, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var title = (body.Title ?? "").Trim();
        if (string.IsNullOrEmpty(title))
            return Results.BadRequest(new { error = "Judul bab wajib diisi." });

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
                title,
                active = (body.IsActive ?? true) ? 1 : 0
            });
        AuditService.Log(db, req, "admin", "MASTER", "UPDATE", "chapter", id.ToString(),
            $"Memperbarui bab #{id}: {title} (aktif: {(body.IsActive ?? true)})", null, clock.UtcNow);
        return Results.Ok(new { id });
    }

    private static IResult DeleteChapter(HttpRequest req, long id, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var chTitle = conn.Scalar<string>("SELECT title FROM chapters WHERE id=@id", new { id }) ?? $"#{id}";
        conn.Exec("DELETE FROM chapters WHERE id=@id", new { id });
        AuditService.Log(db, req, "admin", "MASTER", "DELETE", "chapter", id.ToString(),
            $"Menghapus bab: {chTitle}", null, clock.UtcNow);
        return Results.Ok(new { deleted = true });
    }

    // ==================== MODUL 6: BANK SOAL DATA QUIZ ====================

    private static IResult GetQuestions(
        HttpRequest req,
        long? subjectId,
        long? chapterId,
        string? type,
        string? hasImage,
        string? search,
        int? limit,
        Db db,
        TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var where = new List<string> { "1=1" };
        if (subjectId.HasValue) where.Add("q.subject_id = @subjectId");
        if (chapterId.HasValue) where.Add("q.chapter_id = @chapterId");
        if (!string.IsNullOrWhiteSpace(type)) where.Add("q.type = @type");
        if (string.Equals(hasImage, "yes", StringComparison.OrdinalIgnoreCase))
            where.Add("q.image_url IS NOT NULL AND TRIM(q.image_url) <> ''");
        else if (string.Equals(hasImage, "no", StringComparison.OrdinalIgnoreCase))
            where.Add("(q.image_url IS NULL OR TRIM(q.image_url) = '')");
        if (!string.IsNullOrWhiteSpace(search)) where.Add("LOWER(q.question_text) LIKE LOWER(@search)");

        var take = Math.Clamp(limit ?? 5000, 1, 10000);
        var sql = $"""
            SELECT q.id, q.subject_id, s.name AS subject_name, c.name AS level_name,
                   q.chapter_id, ch.semester, ch.semester_period, ch.title AS chapter_title,
                   q.type, q.question_text, q.image_url, q.options_json,
                   q.answer_key, q.sample_answer, q.fun_fact, q.points
            FROM questions q
            JOIN chapters ch ON ch.id = q.chapter_id
            JOIN subjects s ON s.id = q.subject_id
            JOIN categories c ON c.id = s.category_id
            WHERE {string.Join(" AND ", where)}
            ORDER BY q.id DESC
            LIMIT {take}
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
                funFact = r.SN("fun_fact"),
                points = r.I("points")
            };
        }));
    }

    private static IResult CreateQuestion(HttpRequest req, QuestionUpsertRequest body, Db db, TokenService tokens, IClock clock)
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
            INSERT INTO questions (subject_id, chapter_id, type, question_text, image_url, options_json, answer_key, sample_answer, fun_fact, points)
            VALUES (@subjectId, @chapterId, @type, @qText, @imageUrl, @optionsJson, @answerKey, @sampleAnswer, @funFact, @points)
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
                funFact = string.IsNullOrWhiteSpace(body.FunFact) ? null : body.FunFact.Trim(),
                points = body.Points ?? (body.Type == "essay" ? 150 : 100)
            });

        var snippet = qText.Length > 60 ? qText[..60] + "..." : qText;
        AuditService.Log(db, req, "admin", "QUESTIONS", "CREATE", "question", id.ToString(),
            $"Menambah soal #{id} ({body.Type}): {snippet}", null, clock.UtcNow);
        return Results.Ok(new { id });
    }

    private static IResult UpdateQuestion(HttpRequest req, long id, QuestionUpsertRequest body, Db db, TokenService tokens, IClock clock)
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
        conn.Exec(
            """
            UPDATE questions
            SET subject_id=@subjectId, chapter_id=@chapterId, type=@type, question_text=@qText,
                image_url=@imageUrl, options_json=@optionsJson, answer_key=@answerKey,
                sample_answer=@sampleAnswer, fun_fact=@funFact, points=@points
            WHERE id=@id
            """,
            new
            {
                id,
                subjectId = body.SubjectId,
                chapterId = body.ChapterId,
                type = body.Type,
                qText,
                imageUrl = string.IsNullOrWhiteSpace(body.ImageUrl) ? null : body.ImageUrl.Trim(),
                optionsJson,
                answerKey = (body.AnswerKey ?? "").Trim(),
                sampleAnswer = string.IsNullOrWhiteSpace(body.SampleAnswer) ? null : body.SampleAnswer.Trim(),
                funFact = string.IsNullOrWhiteSpace(body.FunFact) ? null : body.FunFact.Trim(),
                points = body.Points ?? (body.Type == "essay" ? 150 : 100)
            });

        var snippet = qText.Length > 60 ? qText[..60] + "..." : qText;
        AuditService.Log(db, req, "admin", "QUESTIONS", "UPDATE", "question", id.ToString(),
            $"Memperbarui soal #{id}: {snippet}", null, clock.UtcNow);
        return Results.Ok(new { id });
    }

    private static IResult DeleteQuestion(HttpRequest req, long id, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var qText = conn.Scalar<string>("SELECT question_text FROM questions WHERE id=@id", new { id }) ?? $"#{id}";
        conn.Exec("DELETE FROM questions WHERE id=@id", new { id });
        var snippet = qText.Length > 60 ? qText[..60] + "..." : qText;
        AuditService.Log(db, req, "admin", "QUESTIONS", "DELETE", "question", id.ToString(),
            $"Menghapus soal #{id}: {snippet}", null, clock.UtcNow);
        return Results.Ok(new { deleted = true });
    }

    private static IResult UploadImage(HttpRequest req, Db db, ImageService imageService, TokenService tokens, IClock clock)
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
            AuditService.Log(db, req, "admin", "QUESTIONS", "UPLOAD_IMAGE", "image", result.FileName,
                $"Mengunggah & optimasi gambar: {result.ImageUrl} ({result.Width}x{result.Height}px)", null, clock.UtcNow);
            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            return Results.BadRequest(new { error = $"Gagal memproses gambar: {ex.Message}" });
        }
    }

    private static IResult GetBuiltInImages(HttpRequest req, IWebHostEnvironment env, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var imgDir = Path.Combine(env.ContentRootPath, "wwwroot", "quiz", "img");
        if (!Directory.Exists(imgDir))
            return Results.Ok(Array.Empty<object>());

        var files = Directory.GetFiles(imgDir, "*.jpg")
            .Select(f => new FileInfo(f))
            .OrderBy(fi => fi.Name)
            .Select(fi => new
            {
                name = fi.Name,
                url = "/quiz/img/" + fi.Name,
                sizeKb = Math.Round(fi.Length / 1024.0, 1)
            });

        return Results.Ok(files);
    }

    // ==================== MODUL 1: PENGELOLAAN USER ====================

    private static IResult GetUsers(HttpRequest req, string? level, int? grade, string? search, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var where = new List<string> { "1=1" };
        if (!string.IsNullOrWhiteSpace(level) && LevelRules.IsValidLevel(level.ToUpperInvariant()))
            where.Add("u.education_level = @level");
        if (grade.HasValue)
            where.Add("COALESCE(u.grade_level, 0) = @grade");
        if (!string.IsNullOrWhiteSpace(search))
            where.Add("(LOWER(u.full_name) LIKE LOWER(@search) OR LOWER(u.email) LIKE LOWER(@search) OR LOWER(u.phone) LIKE LOWER(@search) OR LOWER(COALESCE(u.school_name,'')) LIKE LOWER(@search))");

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
        var rows = conn.Query(sql, new
        {
            level = level?.ToUpperInvariant() ?? "",
            grade = grade ?? 0,
            search = $"%{search?.Trim()}%"
        });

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
            duelRating = r.I("duel_rating") > 0 ? r.I("duel_rating") : 1000,
            duelWins = r.I("duel_wins"),
            duelLosses = r.I("duel_losses"),
            duelDraws = r.I("duel_draws"),
            duelStreak = r.I("duel_streak"),
            createdAt = r.S("created_at")
        }));
    }

    private static IResult CreateUser(HttpRequest req, AdminUserCreateRequest body, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var fullName = (body.FullName ?? "").Trim();
        var email = (body.Email ?? "").Trim().ToLowerInvariant();
        var phone = AuthHelper.NormalizePhone(body.Phone);
        var password = body.Password ?? "";
        var level = (body.EducationLevel ?? "SD").Trim().ToUpperInvariant();

        if (fullName.Length < 2)
            return Results.BadRequest(new { error = "Nama lengkap minimal 2 karakter." });
        if (!AuthHelper.IsValidEmail(email))
            return Results.BadRequest(new { error = "Format email tidak valid." });
        if (!AuthHelper.IsValidPhone(phone))
            return Results.BadRequest(new { error = "Nomor telepon tidak valid (8–15 digit angka)." });
        if (password.Length < 6)
            return Results.BadRequest(new { error = "Password minimal 6 karakter." });
        if (!LevelRules.IsValidLevel(level))
            return Results.BadRequest(new { error = "Jenjang harus SD, SMP, SMA, atau UMUM." });

        var isGeneral = LevelRules.IsGeneralLevel(level);
        int? gradeLevel = isGeneral ? 0 : body.GradeLevel;
        if (!isGeneral && gradeLevel.HasValue && gradeLevel.Value >= 1 && gradeLevel.Value <= 12)
        {
            level = LevelRules.LevelForGrade(gradeLevel.Value) ?? level;
        }

        var school = (body.SchoolName ?? "").Trim();
        if (isGeneral && string.IsNullOrEmpty(school)) school = "Ilmu Umum";
        var teacher = (body.HomeroomTeacher ?? "").Trim();
        var profileCompleted = (isGeneral || !string.IsNullOrEmpty(school)) ? 1 : 0;
        var nowStr = LifeService.Format(clock.UtcNow);
        var hash = PasswordHasher.Hash(password);

        using var conn = db.Open();
        try
        {
            var id = conn.Insert(
                """
                INSERT INTO users (full_name, phone, email, password_hash, education_level, school_name, grade_level, homeroom_teacher, profile_completed, lives, lives_updated_at, created_at)
                VALUES (@fullName, @phone, @email, @hash, @level, @school, @gradeLevel, @teacher, @profileCompleted, 5, @nowStr, @nowStr)
                """,
                new
                {
                    fullName,
                    phone,
                    email,
                    hash,
                    level,
                    school = string.IsNullOrEmpty(school) ? null : school,
                    gradeLevel,
                    teacher = string.IsNullOrEmpty(teacher) ? null : teacher,
                    profileCompleted,
                    nowStr
                });

            AuditService.Log(db, req, "admin", "USERS", "CREATE", "user", id.ToString(),
                $"Menambah user baru: {fullName} ({email}, {level} Kls {gradeLevel?.ToString() ?? "*"})", null, clock.UtcNow);
            return Results.Ok(new { id });
        }
        catch (Exception ex) when (Db.IsConstraintViolation(ex))
        {
            return Results.Conflict(new { error = $"Email '{email}' sudah terdaftar." });
        }
    }

    private static IResult UpdateUser(HttpRequest req, long id, AdminUserUpdateRequest body, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var fullName = (body.FullName ?? "").Trim();
        var email = (body.Email ?? "").Trim().ToLowerInvariant();
        var phone = AuthHelper.NormalizePhone(body.Phone);
        var level = (body.EducationLevel ?? "SD").Trim().ToUpperInvariant();

        if (fullName.Length < 2)
            return Results.BadRequest(new { error = "Nama lengkap minimal 2 karakter." });
        if (!AuthHelper.IsValidEmail(email))
            return Results.BadRequest(new { error = "Format email tidak valid." });
        if (!AuthHelper.IsValidPhone(phone))
            return Results.BadRequest(new { error = "Nomor telepon tidak valid." });
        if (!LevelRules.IsValidLevel(level))
            return Results.BadRequest(new { error = "Jenjang harus SD, SMP, SMA, atau UMUM." });

        var isGeneral = LevelRules.IsGeneralLevel(level);
        int? gradeLevel = isGeneral ? 0 : body.GradeLevel;
        if (!isGeneral && gradeLevel.HasValue && gradeLevel.Value >= 1 && gradeLevel.Value <= 12)
        {
            level = LevelRules.LevelForGrade(gradeLevel.Value) ?? level;
        }

        var school = (body.SchoolName ?? "").Trim();
        if (isGeneral && string.IsNullOrEmpty(school)) school = "Ilmu Umum";
        var teacher = (body.HomeroomTeacher ?? "").Trim();
        var profileCompleted = (isGeneral || (body.ProfileCompleted ?? !string.IsNullOrEmpty(school))) ? 1 : 0;

        using var conn = db.Open();
        try
        {
            conn.Exec(
                """
                UPDATE users
                SET full_name=@fullName, email=@email, phone=@phone, education_level=@level,
                    grade_level=@gradeLevel, school_name=@school, homeroom_teacher=@teacher,
                    profile_completed=@profileCompleted
                WHERE id=@id
                """,
                new
                {
                    id,
                    fullName,
                    email,
                    phone,
                    level,
                    gradeLevel,
                    school = string.IsNullOrEmpty(school) ? null : school,
                    teacher = string.IsNullOrEmpty(teacher) ? null : teacher,
                    profileCompleted
                });
            AuditService.Log(db, req, "admin", "USERS", "UPDATE", "user", id.ToString(),
                $"Memperbarui data user #{id}: {fullName} ({level} Kls {gradeLevel?.ToString() ?? "*"})", null, clock.UtcNow);
            return Results.Ok(new { id });
        }
        catch (Exception ex) when (Db.IsConstraintViolation(ex))
        {
            return Results.Conflict(new { error = $"Email '{email}' sudah digunakan user lain." });
        }
    }

    private static IResult DeleteUser(HttpRequest req, long id, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var u = conn.QueryOne("SELECT full_name, email FROM users WHERE id=@id", new { id });
        if (u == null) return Results.NotFound(new { error = "User tidak ditemukan." });

        conn.Exec("DELETE FROM users WHERE id=@id", new { id });
        AuditService.Log(db, req, "admin", "USERS", "DELETE", "user", id.ToString(),
            $"Menghapus user: {u.S("full_name")} ({u.S("email")})", null, clock.UtcNow);
        return Results.Ok(new { deleted = true });
    }

    private static IResult ResetUserPassword(HttpRequest req, long id, AdminUserResetPasswordRequest body, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var newPass = body.NewPassword ?? "";
        if (newPass.Length < 6)
            return Results.BadRequest(new { error = "Password baru minimal 6 karakter." });

        using var conn = db.Open();
        var u = conn.QueryOne("SELECT full_name, email FROM users WHERE id=@id", new { id });
        if (u == null) return Results.NotFound(new { error = "User tidak ditemukan." });

        conn.Exec("UPDATE users SET password_hash=@hash WHERE id=@id",
            new { hash = PasswordHasher.Hash(newPass), id });
        AuditService.Log(db, req, "admin", "USERS", "RESET_PASSWORD", "user", id.ToString(),
            $"Reset password user: {u.S("full_name")} ({u.S("email")})", null, clock.UtcNow);
        return Results.Ok(new { reset = true });
    }

    private static IResult ResetUserLives(HttpRequest req, long id, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var u = conn.QueryOne("SELECT full_name FROM users WHERE id=@id", new { id });
        conn.Exec("UPDATE users SET lives=5, lives_updated_at=@now WHERE id=@id",
            new { now = LifeService.Format(clock.UtcNow), id });
        AuditService.Log(db, req, "admin", "USERS", "RESET_LIVES", "user", id.ToString(),
            $"Reset nyawa user #{id} ({u?.S("full_name") ?? "-"}) menjadi 5/5", null, clock.UtcNow);
        return Results.Ok(new { reset = true, lives = 5 });
    }

    private static IResult ResetAllScores(HttpRequest req, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        using var tx = conn.BeginTransaction();
        conn.Exec("DELETE FROM scores", tx: tx);
        conn.Exec("DELETE FROM user_progress", tx: tx);
        tx.Commit();
        AuditService.Log(db, req, "admin", "USERS", "RESET_SCORES", "scores", "all",
            "Menghapus seluruh riwayat skor dan progres bintang semua siswa.", null, clock.UtcNow);
        return Results.Ok(new { reset = true });
    }

    // ==================== MODUL 2: AUDIT TRAIL ====================

    private static IResult GetAuditLogs(
        HttpRequest req,
        string? module,
        string? action,
        string? search,
        int? limit,
        Db db,
        TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var where = new List<string> { "1=1" };
        if (!string.IsNullOrWhiteSpace(module)) where.Add("UPPER(module) = UPPER(@module)");
        if (!string.IsNullOrWhiteSpace(action)) where.Add("UPPER(action) = UPPER(@action)");
        if (!string.IsNullOrWhiteSpace(search))
            where.Add("(LOWER(summary) LIKE LOWER(@search) OR LOWER(actor) LIKE LOWER(@search) OR LOWER(COALESCE(entity_type,'')) LIKE LOWER(@search))");

        var take = Math.Clamp(limit ?? 1000, 1, 2000);
        using var conn = db.Open();
        var rows = conn.Query(
            $"""
            SELECT id, actor, module, action, entity_type, entity_id, summary, details_json, ip_address, created_at
            FROM audit_logs
            WHERE {string.Join(" AND ", where)}
            ORDER BY id DESC
            LIMIT {take}
            """,
            new
            {
                module = module?.Trim() ?? "",
                action = action?.Trim() ?? "",
                search = $"%{search?.Trim()}%"
            });

        return Results.Ok(rows.Select(r => new
        {
            id = r.L("id"),
            actor = r.S("actor"),
            module = r.S("module"),
            action = r.S("action"),
            entityType = r.SN("entity_type"),
            entityId = r.SN("entity_id"),
            summary = r.S("summary"),
            detailsJson = r.SN("details_json"),
            ipAddress = r.SN("ip_address"),
            createdAt = r.S("created_at")
        }));
    }

    private static IResult GetAuditStats(
        HttpRequest req,
        string? module,
        string? action,
        string? search,
        Db db,
        TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var where = new List<string> { "1=1" };
        if (!string.IsNullOrWhiteSpace(module)) where.Add("UPPER(module) = UPPER(@module)");
        if (!string.IsNullOrWhiteSpace(action)) where.Add("UPPER(action) = UPPER(@action)");
        if (!string.IsNullOrWhiteSpace(search))
            where.Add("(LOWER(summary) LIKE LOWER(@search) OR LOWER(actor) LIKE LOWER(@search) OR LOWER(COALESCE(entity_type,'')) LIKE LOWER(@search))");

        var whereSql = string.Join(" AND ", where);
        var args = new
        {
            module = module?.Trim() ?? "",
            action = action?.Trim() ?? "",
            search = $"%{search?.Trim()}%"
        };

        using var conn = db.Open();
        var total = conn.Scalar<long>($"SELECT COUNT(1) FROM audit_logs WHERE {whereSql}", args);

        var byModule = conn.Query(
            $"""
            SELECT module AS label, COUNT(1) AS cnt
            FROM audit_logs
            WHERE {whereSql}
            GROUP BY module
            ORDER BY cnt DESC, module ASC
            """, args).Select(r => new { label = r.S("label"), count = r.L("cnt") }).ToList();

        var byAction = conn.Query(
            $"""
            SELECT action AS label, COUNT(1) AS cnt
            FROM audit_logs
            WHERE {whereSql}
            GROUP BY action
            ORDER BY cnt DESC, action ASC
            """, args).Select(r => new { label = r.S("label"), count = r.L("cnt") }).ToList();

        var byDateDesc = conn.Query(
            $"""
            SELECT substr(created_at, 1, 10) AS day_str, COUNT(1) AS cnt
            FROM audit_logs
            WHERE {whereSql}
            GROUP BY day_str
            ORDER BY day_str DESC
            LIMIT 14
            """, args).Select(r => new { date = r.S("day_str"), count = r.L("cnt") }).ToList();

        byDateDesc.Reverse();

        return Results.Ok(new
        {
            total,
            byModule,
            byAction,
            byDate = byDateDesc
        });
    }

    private static IResult ExportAuditLogs(HttpRequest req, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var rows = conn.Query(
            "SELECT id, created_at, actor, module, action, entity_type, entity_id, summary, ip_address FROM audit_logs ORDER BY id DESC LIMIT 2000");

        var sb = new StringBuilder();
        sb.AppendLine("id,waktu_utc,aktor,modul,aksi,entitas,id_entitas,ringkasan,ip");
        foreach (var r in rows)
        {
            static string CsvEsc(string s)
            {
                var safe = ImportExportService.SanitizeFormula(s);
                return safe.Contains(',') || safe.Contains('"') || safe.Contains('\n')
                    ? "\"" + safe.Replace("\"", "\"\"") + "\""
                    : safe;
            }
            sb.AppendLine(string.Join(",",
                r.L("id"),
                CsvEsc(r.S("created_at")),
                CsvEsc(r.S("actor")),
                CsvEsc(r.S("module")),
                CsvEsc(r.S("action")),
                CsvEsc(r.S("entity_type")),
                CsvEsc(r.S("entity_id")),
                CsvEsc(r.S("summary")),
                CsvEsc(r.S("ip_address"))));
        }

        AuditService.Log(db, req, "admin", "AUDIT", "EXPORT", "audit_logs", "csv",
            $"Mengekspor {rows.Count} baris log Audit Trail ke CSV.", null, clock.UtcNow);

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return Results.File(bytes, "text/csv; charset=utf-8", "audit_trail_quizapp.csv");
    }

    private static IResult ClearAuditLogs(HttpRequest req, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var deletedCount = conn.Scalar<long>("SELECT COUNT(1) FROM audit_logs");
        conn.Exec("DELETE FROM audit_logs");

        AuditService.Log(db, req, "admin", "AUDIT", "CLEAR", "audit_logs", "all",
            $"Membersihkan {deletedCount} catatan log audit lama.", null, clock.UtcNow);
        return Results.Ok(new { cleared = deletedCount });
    }

    // ==================== MODUL 3: KONFIGURASI APLIKASI ====================

    private static IResult GetSettings(HttpRequest req, Db db, IWebHostEnvironment env, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var all = AppSettingsService.GetAll(db);
        var hasCustomPassword = all.TryGetValue("admin_password_hash", out var pwdRow) && !string.IsNullOrWhiteSpace(pwdRow.Value);

        var items = all
            .Where(kv => !string.Equals(kv.Key, "admin_password_hash", StringComparison.OrdinalIgnoreCase))
            .Select(kv => new
            {
                key = kv.Key,
                value = kv.Value.Value,
                description = kv.Value.Description,
                updatedAt = kv.Value.UpdatedAt
            }).ToList();

        var imgDir = Path.Combine(env.ContentRootPath, "wwwroot", "quiz", "img");
        var builtInImages = Directory.Exists(imgDir) ? Directory.GetFiles(imgDir, "*.jpg").Length : 0;

        return Results.Ok(new
        {
            settings = items,
            hasCustomAdminPassword = hasCustomPassword,
            systemInfo = new
            {
                dotnetVersion = Environment.Version.ToString(),
                builtInImageCount = builtInImages,
                serverTimeUtc = LifeService.Format(DateTime.UtcNow)
            }
        });
    }

    private static IResult UpdateSettings(HttpRequest req, AppSettingsUpdateRequest body, Db db, TokenService tokens, IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        if (body.Settings == null || body.Settings.Count == 0)
            return Results.BadRequest(new { error = "Data konfigurasi tidak boleh kosong." });

        // Validasi nilai numerik penting
        if (body.Settings.TryGetValue("max_lives", out var ml) && (!int.TryParse(ml, out var mlv) || mlv < 1 || mlv > 10))
            return Results.BadRequest(new { error = "Maksimal nyawa harus antara 1 sampai 10." });
        if (body.Settings.TryGetValue("life_recovery_minutes", out var lrm) && (!int.TryParse(lrm, out var lrmv) || lrmv < 5 || lrmv > 1440))
            return Results.BadRequest(new { error = "Durasi pemulihan per nyawa harus antara 5 sampai 1440 menit." });

        AppSettingsService.SetMany(db, body.Settings, clock.UtcNow);
        AuditService.Log(db, req, "admin", "CONFIG", "UPDATE", "app_settings", "bulk",
            $"Memperbarui {body.Settings.Count} pengaturan konfigurasi aplikasi.", body.Settings, clock.UtcNow);
        return Results.Ok(new { saved = true, count = body.Settings.Count });
    }

    private static IResult ChangeAdminPassword(
        HttpRequest req,
        AdminPasswordChangeRequest body,
        Db db,
        IConfiguration config,
        TokenService tokens,
        IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        if (!AppSettingsService.VerifyAdminPassword(db, config, body.CurrentPassword ?? ""))
            return Results.BadRequest(new { error = "Password admin saat ini salah." });
        if (string.IsNullOrWhiteSpace(body.NewPassword) || body.NewPassword.Length < 6)
            return Results.BadRequest(new { error = "Password admin baru minimal 6 karakter." });

        AppSettingsService.SetAdminPassword(db, body.NewPassword, clock.UtcNow);
        AuditService.Log(db, req, "admin", "CONFIG", "CHANGE_PASSWORD", "admin", "0",
            "Password akses Dashboard Admin berhasil diperbarui.", null, clock.UtcNow);
        return Results.Ok(new { changed = true });
    }

    // ==================== MODUL 4: IMPORT & EXPORT MASSAL ====================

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
        TokenService tokens,
        IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var errorPolicy = (body.ErrorPolicy ?? "all_or_nothing").Trim().ToLowerInvariant();
        var duplicatePolicy = (body.DuplicatePolicy ?? "skip").Trim().ToLowerInvariant();

        var (inserted, updated, skipped, errors, failure) = ie.CommitPreview(
            body.PreviewId, errorPolicy, duplicatePolicy, db, imageService);

        if (failure != null)
            return Results.BadRequest(new { error = failure, errors });

        AuditService.Log(db, req, "admin", "IMPORT_EXPORT", "IMPORT", "questions", body.PreviewId,
            $"Commit import bank soal: +{inserted} baru, ~{updated} diperbarui, {skipped} dilewati.", null, clock.UtcNow);
        return Results.Ok(new { inserted, updated, skipped, errors });
    }

    private static IResult ExportData(
        HttpRequest req,
        string? type,
        string? format,
        long? subjectId,
        Db db,
        ImportExportService ie,
        TokenService tokens,
        IClock clock)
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
            AuditService.Log(db, req, "admin", "IMPORT_EXPORT", "EXPORT", "users", fmt,
                $"Mengekspor rekap data siswa ke format .{fmt}", null, clock.UtcNow);
            return Results.File(bytes, contentType, $"rekap_siswa.{fmt}");
        }

        var qBytes = ie.ExportQuestions(db, fmt, subjectId);
        AuditService.Log(db, req, "admin", "IMPORT_EXPORT", "EXPORT", "questions", subjectId?.ToString() ?? "all",
            $"Mengekspor bank soal (mapel: {subjectId?.ToString() ?? "semua"}) ke format .{fmt}", null, clock.UtcNow);
        return Results.File(qBytes, contentType, $"bank_soal.{fmt}");
    }

    // ==================== FASE G8: MONITORING DUEL OTAK & MODERASI HALL OF FAME DUEL ====================

    private static IResult GetDuelStats(HttpRequest req, Db db, TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        return Results.Ok(new
        {
            totalMatches = conn.Scalar<long>("SELECT COUNT(1) FROM duel_matches"),
            activeMatches = conn.Scalar<long>("SELECT COUNT(1) FROM duel_matches WHERE status IN ('waiting_accept','in_progress')"),
            finishedMatches = conn.Scalar<long>("SELECT COUNT(1) FROM duel_matches WHERE status = 'finished'"),
            classicMatches = conn.Scalar<long>("SELECT COUNT(1) FROM duel_matches WHERE mode = 'classic'"),
            tacticalMatches = conn.Scalar<long>("SELECT COUNT(1) FROM duel_matches WHERE mode = 'tactical'"),
            botMatches = conn.Scalar<long>("SELECT COUNT(1) FROM duel_matches WHERE match_type = 'bot'"),
            humanMatches = conn.Scalar<long>("SELECT COUNT(1) FROM duel_matches WHERE match_type <> 'bot'"),
            queueCount = conn.Scalar<long>("SELECT COUNT(1) FROM duel_matchmaking_queue"),
            acceptedFriendships = conn.Scalar<long>("SELECT COUNT(1) FROM friendships WHERE status = 'accepted'"),
            unlockedAchievements = conn.Scalar<long>("SELECT COUNT(1) FROM user_achievements"),
            seasonalArchiveRows = conn.Scalar<long>("SELECT COUNT(1) FROM duel_hall_of_fame_seasons"),
            questionsWithFunFact = conn.Scalar<long>("SELECT COUNT(1) FROM questions WHERE (fun_fact IS NOT NULL AND TRIM(fun_fact) <> '') OR (sample_answer IS NOT NULL AND TRIM(sample_answer) <> '')")
        });
    }

    private static IResult GetDuels(
        HttpRequest req,
        string? status,
        string? mode,
        string? search,
        int? page,
        int? pageSize,
        Db db,
        TokenService tokens)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var where = new List<string> { "1=1" };
        if (!string.IsNullOrWhiteSpace(status)) where.Add("m.status = @status");
        if (!string.IsNullOrWhiteSpace(mode)) where.Add("m.mode = @mode");
        if (!string.IsNullOrWhiteSpace(search))
            where.Add("(LOWER(u1.full_name) LIKE LOWER(@search) OR LOWER(COALESCE(u2.full_name,'')) LIKE LOWER(@search) OR LOWER(COALESCE(m.bot_profile_json,'')) LIKE LOWER(@search))");

        var curPage = Math.Max(1, page ?? 1);
        var take = Math.Clamp(pageSize ?? 20, 5, 100);
        var offset = (curPage - 1) * take;
        var args = new
        {
            status = status?.Trim() ?? "",
            mode = mode?.Trim() ?? "",
            search = $"%{search?.Trim()}%",
            take,
            offset
        };

        using var conn = db.Open();
        var whereSql = string.Join(" AND ", where);
        var total = conn.Scalar<long>(
            $"""
            SELECT COUNT(1)
            FROM duel_matches m
            JOIN users u1 ON u1.id = m.player1_id
            LEFT JOIN users u2 ON u2.id = m.player2_id
            WHERE {whereSql}
            """,
            args);

        var rows = conn.Query(
            $"""
            SELECT m.*,
                   u1.full_name AS p1_name, u1.email AS p1_email,
                   u2.full_name AS p2_name, u2.email AS p2_email
            FROM duel_matches m
            JOIN users u1 ON u1.id = m.player1_id
            LEFT JOIN users u2 ON u2.id = m.player2_id
            WHERE {whereSql}
            ORDER BY m.id DESC
            LIMIT @take OFFSET @offset
            """,
            args);

        var items = rows.Select(m =>
        {
            var bot = DuelBotService.DeserializeBot(m.SN("bot_profile_json"));
            return new
            {
                id = m.L("id"),
                mode = m.S("mode"),
                matchType = m.S("match_type"),
                isRanked = m.I("is_ranked") == 1,
                status = m.S("status"),
                currentRound = m.I("current_round"),
                totalRounds = m.I("total_rounds"),
                player1Id = m.L("player1_id"),
                player1Name = m.S("p1_name"),
                player2Id = m.TryGetValue("player2_id", out var p2v) && p2v != null ? (long?)Convert.ToInt64(p2v) : null,
                player2Name = bot != null ? $"{bot.Name} (Bot)" : m.S("p2_name"),
                isBot = bot != null,
                p1Score = m.I("p1_score"),
                p2Score = m.I("p2_score"),
                winnerSlot = m.I("winner_slot"),
                p1RatingDelta = m.I("p1_rating_delta"),
                p2RatingDelta = m.I("p2_rating_delta"),
                createdAt = m.S("created_at"),
                finishedAt = m.SN("finished_at")
            };
        }).ToList();

        return Results.Ok(new
        {
            page = curPage,
            pageSize = take,
            total,
            totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)take)),
            items
        });
    }

    private static IResult TriggerDuelHofSnapshot(
        HttpRequest req,
        AdminDuelHofSnapshotRequest? body,
        Db db,
        TokenService tokens,
        IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        var pType = string.Equals(body?.PeriodType?.Trim(), "weekly", StringComparison.OrdinalIgnoreCase) ? "weekly" : "monthly";
        var sKey = string.IsNullOrWhiteSpace(body?.SeasonKey) ? null : body!.SeasonKey!.Trim();

        var (inserted, championIds, resolvedKey, resolvedType) = DuelHallOfFameService.ArchiveSeasonSnapshot(
            db,
            sKey,
            pType,
            clock.UtcNow,
            fallbackToAllTimeIfEmpty: true);

        AuditService.Log(db, req, "admin", "DUEL", "ARCHIVE_HOF", "duel_hall_of_fame_seasons", resolvedKey,
            $"Memicu arsip Hall of Fame Duel ({resolvedType} / {resolvedKey}): +{inserted} entri podium, {championIds.Count} juara dibuka lencana SEASON_CHAMPION.",
            new { resolvedKey, resolvedType, inserted, championIds }, clock.UtcNow);

        return Results.Ok(new
        {
            seasonKey = resolvedKey,
            periodType = resolvedType,
            insertedRows = inserted,
            championUserIds = championIds,
            message = inserted > 0
                ? $"Arsip Hall of Fame Duel ({resolvedKey}) berhasil disimpan (+{inserted} entri podium)."
                : $"Arsip Hall of Fame Duel ({resolvedKey}) sudah pernah disimpan sebelumnya (idempoten)."
        });
    }

    private static IResult ResetUserDuelRating(
        HttpRequest req,
        long id,
        Db db,
        TokenService tokens,
        IClock clock)
    {
        var err = AuthHelper.RequireAdmin(req, tokens);
        if (err != null) return err;

        using var conn = db.Open();
        var user = conn.QueryOne("SELECT id, full_name, email, duel_rating, duel_wins, duel_streak FROM users WHERE id=@id", new { id });
        if (user == null) return Results.NotFound(new { error = "User tidak ditemukan." });

        conn.Exec(
            """
            UPDATE users
            SET duel_rating = 1000,
                peak_duel_rating = 1000,
                duel_wins = 0,
                duel_losses = 0,
                duel_draws = 0,
                duel_classic_wins = 0,
                duel_tactical_wins = 0,
                duel_streak = 0,
                duel_best_streak = 0,
                duel_perfect_rounds = 0
            WHERE id = @id
            """,
            new { id });

        AuditService.Log(db, req, "admin", "USERS", "RESET_DUEL_RATING", "user", id.ToString(),
            $"Mereset rating & statistik Duel milik {user.S("full_name")} ({user.S("email")}) dari Elo {user.I("duel_rating")} kembali ke 1000.",
            new { previousRating = user.I("duel_rating"), previousWins = user.I("duel_wins"), previousStreak = user.I("duel_streak") },
            clock.UtcNow);

        return Results.Ok(new
        {
            reset = true,
            userId = id,
            newRating = 1000,
            message = $"Rating & streak Duel untuk {user.S("full_name")} berhasil di-reset ke 1000."
        });
    }
}
