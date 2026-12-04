using System.Text.Json;
using QuizApp.Api.Data;

namespace QuizApp.Api.Services;

/// <summary>
/// Layanan Audit Trail untuk mencatat seluruh aktivitas admin dan kejadian penting aplikasi ke tabel audit_logs.
/// </summary>
public static class AuditService
{
    public static void Log(
        Db db,
        HttpRequest? req,
        string actor,
        string module,
        string action,
        string? entityType,
        string? entityId,
        string summary,
        object? details = null,
        DateTime? utcNow = null)
    {
        try
        {
            var ip = req?.HttpContext?.Connection?.RemoteIpAddress?.ToString();
            var detailsJson = details == null ? null : JsonSerializer.Serialize(details);
            var nowStr = LifeService.Format(utcNow ?? DateTime.UtcNow);

            using var conn = db.Open();
            conn.Exec(
                """
                INSERT INTO audit_logs (actor, module, action, entity_type, entity_id, summary, details_json, ip_address, created_at)
                VALUES (@actor, @module, @action, @entityType, @entityId, @summary, @detailsJson, @ip, @nowStr)
                """,
                new
                {
                    actor,
                    module = module.ToUpperInvariant(),
                    action = action.ToUpperInvariant(),
                    entityType,
                    entityId,
                    summary,
                    detailsJson,
                    ip,
                    nowStr
                });
        }
        catch
        {
            // Audit tidak boleh menggagalkan proses utama apabila terjadi kendala non-fatal
        }
    }
}
