using System.Data.Common;
using QuizApp.Api.Data;

namespace QuizApp.Api.Services;

/// <summary>
/// Layanan Konfigurasi Aplikasi yang tersimpan persisten di tabel SQLite app_settings.
/// </summary>
public static class AppSettingsService
{
    private static readonly (string Key, string DefaultValue, string Description)[] Defaults =
    {
        ("app_name", "QuizPelajaran — SDIT Darul Hikmah", "Nama tampilan aplikasi di halaman utama & admin"),
        ("school_name_default", "SDIT Darul Hikmah", "Nama sekolah bawaan saat siswa melengkapi profil"),
        ("max_lives", "5", "Batas maksimal nyawa global siswa (1–10)"),
        ("life_recovery_minutes", "60", "Durasi pemulihan per 1 nyawa dalam menit"),
        ("default_pg_count", "18", "Jumlah default soal Pilihan Ganda per bab"),
        ("default_essay_count", "2", "Jumlah default soal Esai per bab"),
        ("default_pg_points", "100", "Bobot poin default per soal Pilihan Ganda / Benar-Salah"),
        ("default_essay_points", "150", "Bobot poin default per soal Esai"),
        ("allow_registration", "true", "Izinkan pendaftaran akun siswa baru secara mandiri"),
        ("maintenance_mode", "false", "Mode pemeliharaan sementara (menampilkan pemberitahuan sistem)"),
        ("umum_question_count", "30", "Jumlah soal default per sesi pada mode Ilmu Umum (30, 50, atau 70)"),
        ("umum_show_topics", "false", "Tampilkan daftar topik spesifik pada Ilmu Umum (false = 1 topik umum acak seluruh kategori, true = spesifik per topik)"),
        ("umum_time_limit_seconds", "300", "Batas waktu pengerjaan kuis Ilmu Umum jenjang 30 soal dalam detik (300 = 5 menit, 0 = tanpa batas)"),
        ("umum_time_limit_50_seconds", "480", "Batas waktu pengerjaan kuis Ilmu Umum jenjang 50 soal dalam detik (480 = 8 menit, 0 = tanpa batas)"),
        ("umum_time_limit_70_seconds", "720", "Batas waktu pengerjaan kuis Ilmu Umum jenjang 70 soal dalam detik (720 = 12 menit, 0 = tanpa batas)"),
        ("umum_difficulty", "professional", "Tingkat kesulitan kuis Ilmu Umum: semua | menengah | sulit | professional"),
        ("umum_allow_essay", "false", "Izinkan soal esai pada mode Ilmu Umum (false = Pilihan Ganda semua)"),
        ("umum_points_per_question", "100", "Bobot poin per soal benar pada mode Ilmu Umum"),
        ("umum_shuffle_questions", "true", "Acak urutan soal pada setiap sesi Ilmu Umum"),
        ("umum_passing_score_percent", "60", "Persentase minimum kelulusan / 1 Bintang pada kuis Ilmu Umum"),
        ("umum_deduct_life_on_wrong", "true", "Kurangi 1 nyawa global saat jawaban salah di Ilmu Umum"),
        ("umum_advance_threshold_percent", "49", "Persentase pencapaian bintang dari total soal Ilmu Umum untuk otomatis naik ke Advance Pro"),
        ("umum_expert_threshold_percent", "98", "Persentase pencapaian bintang dari total soal Ilmu Umum untuk otomatis naik ke Expert Pro (maks 98%)"),
        ("duel_enabled", "true", "Aktifkan fitur Arena Duel Otak / Quiz Duel"),
        ("duel_allow_students", "false", "Izinkan akun siswa SD/SMP/SMA mengakses Duel Otak (false = khusus UMUM, menjaga mode siswa tetap fokus belajar)"),
        ("duel_tactical_enabled", "true", "Aktifkan Mode Taktis (kartu strategi 50:50, 2x Poin, +10 Detik, Statistik, Perisai)"),
        ("duel_rounds_count", "6", "Jumlah ronde per pertandingan Duel Otak (default 6 ronde)"),
        ("duel_questions_per_round", "3", "Jumlah soal PG per ronde Duel Otak (default 3 soal)"),
        ("duel_seconds_per_question", "20", "Batas waktu menjawab per soal Duel Otak dalam detik"),
        ("duel_bot_fallback", "true", "Pasangkan otomatis dengan Bot AI jika antrean lawan acak kosong"),
        ("duel_bot_wait_seconds", "12", "Durasi tunggu matchmaking acak sebelum Bot AI fallback aktif (detik)"),
        ("duel_turn_timeout_hours", "48", "Batas waktu giliran duel turn-based sebelum dinyatakan WO (jam)"),
        ("duel_max_active_matches", "5", "Batas maksimal pertandingan duel aktif bersamaan per pemain"),
        ("duel_friendly_ranked_daily_cap", "3", "Batas harian duel antar teman yang sama yang dihitung ke Elo Rating (anti win-trading)"),
        ("duel_bot_elo_cap", "1200", "Batas maksimal kenaikan Elo Rating dari mengalahkan Bot AI"),
        ("show_fun_fact_students", "false", "Tampilkan kotak Fakta Ajaib pada mode belajar siswa SD/SMP/SMA"),
        ("admin_username", "", "Username admin kustom (kosong = gunakan QuizApp:AdminUsername / 'admin')"),
        ("admin_password_hash", "", "Hash password admin kustom (kosong = gunakan appsettings.json)")
    };

    public static void EnsureDefaults(DbConnection conn)
    {
        var now = LifeService.Format(DateTime.UtcNow);
        foreach (var (key, val, desc) in Defaults)
        {
            conn.Exec(
                """
                INSERT INTO app_settings (key, value, description, updated_at)
                VALUES (@key, @val, @desc, @now)
                ON CONFLICT(key) DO NOTHING
                """,
                new { key, val, desc, now });
        }
    }

    public static Dictionary<string, (string Value, string Description, string UpdatedAt)> GetAll(Db db)
    {
        using var conn = db.Open();
        EnsureDefaults(conn);
        var rows = conn.Query("SELECT key, value, COALESCE(description,'') AS description, updated_at FROM app_settings ORDER BY key ASC");
        var map = new Dictionary<string, (string, string, string)>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in rows)
        {
            map[r.S("key")] = (r.S("value"), r.S("description"), r.S("updated_at"));
        }
        return map;
    }

    public static string GetString(Db db, string key, string fallback = "")
    {
        using var conn = db.Open();
        var val = conn.Scalar<string>("SELECT value FROM app_settings WHERE key=@key", new { key });
        return string.IsNullOrEmpty(val) ? fallback : val;
    }

    public static bool GetBool(Db db, string key, bool fallback = false)
    {
        var raw = GetString(db, key, "");
        if (bool.TryParse(raw, out var b)) return b;
        return fallback;
    }

    public static int GetInt(Db db, string key, int fallback = 0)
    {
        var raw = GetString(db, key, "");
        if (int.TryParse(raw, out var n)) return n;
        return fallback;
    }

    public static void SetMany(Db db, IDictionary<string, string> updates, DateTime utcNow)
    {
        var nowStr = LifeService.Format(utcNow);
        using var conn = db.Open();
        using var tx = conn.BeginTransaction();
        foreach (var kv in updates)
        {
            if (string.Equals(kv.Key, "admin_password_hash", StringComparison.OrdinalIgnoreCase))
                continue; // Ubah password harus melalui endpoint khusus ganti password

            conn.Exec(
                """
                INSERT INTO app_settings (key, value, updated_at)
                VALUES (@key, @val, @nowStr)
                ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_at = excluded.updated_at
                """,
                new { key = kv.Key.Trim(), val = (kv.Value ?? "").Trim(), nowStr }, tx);
        }
        tx.Commit();
    }

    public static string GetExpectedAdminUsername(Db db, IConfiguration config)
    {
        var customUser = GetString(db, "admin_username", "").Trim();
        if (!string.IsNullOrWhiteSpace(customUser))
            return customUser;

        var configured = (config["QuizApp:AdminUsername"] ?? "").Trim();
        return string.IsNullOrWhiteSpace(configured) ? "admin" : configured;
    }

    public static bool VerifyAdminCredentials(Db db, IConfiguration config, string? inputUsername, string? inputPassword)
    {
        var uname = (inputUsername ?? "").Trim();
        var pass = inputPassword ?? "";
        if (string.IsNullOrWhiteSpace(uname) || string.IsNullOrWhiteSpace(pass))
            return false;

        var expectedUser = GetExpectedAdminUsername(db, config);
        if (!string.Equals(uname, expectedUser, StringComparison.OrdinalIgnoreCase))
            return false;

        return VerifyAdminPassword(db, config, pass);
    }

    public static bool VerifyAdminPassword(Db db, IConfiguration config, string inputPassword)
    {
        var customHash = GetString(db, "admin_password_hash", "");
        if (!string.IsNullOrWhiteSpace(customHash))
            return PasswordHasher.Verify(inputPassword, customHash);

        var expected = config["QuizApp:AdminPassword"] ?? "admin123";
        return string.Equals(inputPassword, expected, StringComparison.Ordinal);
    }

    public static void SetAdminPassword(Db db, string newPassword, DateTime utcNow)
    {
        var hash = PasswordHasher.Hash(newPassword);
        var nowStr = LifeService.Format(utcNow);
        using var conn = db.Open();
        conn.Exec(
            """
            INSERT INTO app_settings (key, value, description, updated_at)
            VALUES ('admin_password_hash', @hash, 'Hash password admin kustom', @nowStr)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value, updated_at = excluded.updated_at
            """,
            new { hash, nowStr });
    }
}
