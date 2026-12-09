using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using QuizApp.Api.Data;
using QuizApp.Api.Endpoints;
using QuizApp.Api.Hubs;
using QuizApp.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Konfigurasi database (PostgreSQL jika ConnectionString / DATABASE_URL diatur; fallback SQLite lokal) & kunci token
var contentRoot = builder.Environment.ContentRootPath;
var pgConnStr =
    builder.Configuration["QuizApp:ConnectionString"]
    ?? builder.Configuration.GetConnectionString("DefaultConnection")
    ?? Environment.GetEnvironmentVariable("DATABASE_URL");

Db db;
if (!string.IsNullOrWhiteSpace(pgConnStr))
{
    db = Db.UsePostgreSql(pgConnStr);
}
else
{
    var dbRelPath = builder.Configuration["QuizApp:DatabasePath"] ?? "Data/quiz.db";
    var dbFullPath = Path.IsPathRooted(dbRelPath) ? dbRelPath : Path.Combine(contentRoot, dbRelPath);
    Directory.CreateDirectory(Path.GetDirectoryName(dbFullPath)!);
    db = new Db(dbFullPath);
}

var keyRelPath = builder.Configuration["QuizApp:TokenKeyPath"] ?? "Data/token.key";
var keyFullPath = Path.IsPathRooted(keyRelPath) ? keyRelPath : Path.Combine(contentRoot, keyRelPath);
Directory.CreateDirectory(Path.GetDirectoryName(keyFullPath)!);

var uploadsDir = Path.Combine(contentRoot, "wwwroot", "uploads");
Directory.CreateDirectory(uploadsDir);

// Registrasi layanan inti
Schema.Ensure(db);
DatabaseSeeder.Seed(db);

var imageService = new ImageService(uploadsDir);
var importExportService = new ImportExportService();

// Auto-seed kurikulum SD Kelas 1–3, paket tambahan, & Ilmu Umum (1.200 + 277 Cerdas Cermat + 500 Kontemporer = 1.977 soal PG UMUM siap Duel) secara idempoten
foreach (var seedFile in new[] { "seed_sd_kelas_1_3.csv", "seed_sd_tambahan.csv", "seed_ilmu_umum.csv", "seed_ilmu_umum_cerdas_cermat.csv", "seed_kontemporer_500.csv" })
{
    var csvPath = Path.Combine(contentRoot, "Data", seedFile);
    if (File.Exists(csvPath))
    {
        using var fs = File.OpenRead(csvPath);
        var preview = importExportService.BuildPreview(fs, seedFile, db);
        importExportService.CommitPreview(preview.PreviewId, "skip_invalid", "skip", db, imageService);
    }
}

// Sinkronisasi kebijakan Ilmu Umum profesional (100% PG tanpa esai, kuota default 30 soal, difficulty = professional)
using (var syncConn = db.Open())
{
    syncConn.Exec(
        """
        DELETE FROM questions
        WHERE type = 'essay'
          AND subject_id IN (SELECT s.id FROM subjects s JOIN categories c ON c.id = s.category_id WHERE c.name = 'UMUM');

        UPDATE subjects
        SET pg_count = 30, essay_count = 0
        WHERE category_id IN (SELECT id FROM categories WHERE name = 'UMUM');

        UPDATE questions
        SET difficulty = 'professional'
        WHERE subject_id IN (SELECT s.id FROM subjects s JOIN categories c ON c.id = s.category_id WHERE c.name = 'UMUM');
        """);
}

var tokenService = new TokenService(TokenService.LoadOrCreateKey(keyFullPath));

builder.Services.AddSingleton(db);
builder.Services.AddSingleton(tokenService);
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<QuizSessionStore>();
builder.Services.AddSingleton(imageService);
builder.Services.AddSingleton(importExportService);

// Fase G6: SignalR Real-Time, Presence Tracker, Notifier, Background Worker & Rate Limiter
builder.Services.AddSignalR();
builder.Services.AddSingleton<PresenceTracker>();
builder.Services.AddSingleton<DuelRealtimeNotifier>();
builder.Services.AddSingleton<DuelBackgroundWorker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<DuelBackgroundWorker>());

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (ctx, ct) =>
    {
        ctx.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        await ctx.HttpContext.Response.WriteAsJsonAsync(new
        {
            error = "Terlalu banyak permintaan dalam waktu singkat. Coba lagi beberapa detik.",
            code = "RATE_LIMITED"
        }, ct);
    };

    static string PartitionKey(HttpContext httpCtx)
    {
        var tok = AuthHelper.ExtractToken(httpCtx.Request);
        if (!string.IsNullOrWhiteSpace(tok)) return "tok:" + tok;
        return "ip:" + (httpCtx.Connection.RemoteIpAddress?.ToString() ?? "local");
    }

    options.AddPolicy("auth", httpCtx =>
        RateLimitPartition.GetFixedWindowLimiter(
            "auth:" + (httpCtx.Connection.RemoteIpAddress?.ToString() ?? "local"),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("duel_challenge", httpCtx =>
        RateLimitPartition.GetFixedWindowLimiter(
            "chal:" + PartitionKey(httpCtx),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("social_search", httpCtx =>
        RateLimitPartition.GetFixedWindowLimiter(
            "soc:" + PartitionKey(httpCtx),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 45,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("duel_answer", httpCtx =>
        RateLimitPartition.GetFixedWindowLimiter(
            "ans:" + PartitionKey(httpCtx),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();

// Redirect eksplisit tanpa trailing slash agar tidak bentrok dengan UseDefaultFiles() pada /quiz/ dan /quiz/admin/
app.Use(async (ctx, next) =>
{
    var p = ctx.Request.Path.Value;
    if (string.Equals(p, "/quiz", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.Redirect("/quiz/");
        return;
    }
    if (string.Equals(p, "/quiz/admin", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.Redirect("/quiz/admin/");
        return;
    }
    if (string.Equals(p, "/duel", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.Redirect("/duel/");
        return;
    }
    await next();
});

app.UseRateLimiter();

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var ext = Path.GetExtension(ctx.File.Name).ToLowerInvariant();
        if (ext is ".html" or ".js" or ".css")
        {
            // Pastikan browser (termasuk Safari iPad 1) selalu memeriksa versi terbaru HTML/JS/CSS
            ctx.Context.Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
            ctx.Context.Response.Headers["Pragma"] = "no-cache";
            ctx.Context.Response.Headers["Expires"] = "0";
        }
    }
});

AuthEndpoints.Map(app);
LifeEndpoints.Map(app);
CurriculumEndpoints.Map(app);
PlayEndpoints.Map(app);
HallOfFameEndpoints.Map(app);
SocialEndpoints.Map(app);
DuelEndpoints.Map(app);
DuelHallOfFameEndpoints.Map(app);
AdminEndpoints.Map(app);

// Fase G6: SignalR Hub Real-Time Duel Otak
app.MapHub<DuelHub>("/quiz/hubs/duel");

// Health check & status fondasi database
app.MapGet("/quiz/api/health", (Db database) =>
{
    using var conn = database.Open();
    var categories = conn.Scalar<long>("SELECT COUNT(1) FROM categories");
    var subjects = conn.Scalar<long>("SELECT COUNT(1) FROM subjects");
    var chapters = conn.Scalar<long>("SELECT COUNT(1) FROM chapters");
    var questions = conn.Scalar<long>("SELECT COUNT(1) FROM questions");
    return Results.Ok(new
    {
        status = "ok",
        databaseEngine = database.IsPostgreSql ? "PostgreSQL" : "SQLite",
        categories,
        subjects,
        chapters,
        questions
    });
});

app.MapGet("/", () => Results.Redirect("/quiz/"));

app.Run();

public partial class Program { }
