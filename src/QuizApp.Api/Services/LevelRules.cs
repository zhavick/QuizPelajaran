namespace QuizApp.Api.Services;

/// <summary>
/// Aturan baku jenjang ↔ kelas: SD 1–6, SMP 7–9, SMA 10–12, serta UMUM (Ilmu Umum lintas kelas)
/// dan aturan promosi kenaikan kelas/kelulusan ke jenjang berikutnya.
/// </summary>
public static class LevelRules
{
    public static readonly string[] SchoolLevels = { "SD", "SMP", "SMA" };
    public static readonly string[] Levels = { "SD", "SMP", "SMA", "UMUM" };

    public static bool IsValidLevel(string? level) => level != null && Levels.Contains(level);

    public static bool IsSchoolLevel(string? level) => level != null && SchoolLevels.Contains(level);

    public static bool IsGeneralLevel(string? level) => string.Equals(level, "UMUM", StringComparison.OrdinalIgnoreCase);

    public static string? LevelForGrade(int grade) => grade switch
    {
        0 => null, // 0 menandakan semua kelas (*) atau UMUM
        >= 1 and <= 6 => "SD",
        >= 7 and <= 9 => "SMP",
        >= 10 and <= 12 => "SMA",
        _ => null
    };

    public static string GradeRangeLabel(string level) => level switch
    {
        "SD" => "Kelas 1-6",
        "SMP" => "Kelas 7-9",
        "SMA" => "Kelas 10-12",
        "UMUM" => "Ilmu Umum (Lintas Usia)",
        _ => ""
    };

    /// <summary>
    /// Menyelaraskan jenjang terhadap kelas. Mengembalikan jenjang final dan apakah terjadi koreksi otomatis.
    /// </summary>
    public static (string Level, bool Adjusted, string? Message) Reconcile(string currentLevel, int grade)
    {
        if (IsGeneralLevel(currentLevel) || grade == 0)
        {
            return (currentLevel, false, null);
        }
        var expected = LevelForGrade(grade) ?? throw new ArgumentOutOfRangeException(nameof(grade), "Kelas harus 1 sampai 12 atau 0 (Semua Kelas).");
        if (expected == currentLevel) return (currentLevel, false, null);
        var msg = $"Kelas {grade} adalah tingkat {expected} — jenjang kamu otomatis disesuaikan dari {currentLevel} ke {expected}.";
        return (expected, true, msg);
    }

    /// <summary>
    /// Menghitung kenaikan kelas / kelulusan jenjang selanjutnya bagi siswa sekolah (SD 1-6 -> SMP 7-9 -> SMA 10-12 -> UMUM).
    /// </summary>
    public static (bool CanPromote, string NextLevel, int NextGrade, bool ChangedLevel, string Message) ComputeNextPromotion(
        string currentLevel,
        int? currentGrade)
    {
        var lvl = (currentLevel ?? "").Trim().ToUpperInvariant();
        if (!IsSchoolLevel(lvl))
        {
            return (false, lvl, 0, false, "Akun Ilmu Umum sudah berada pada akses terbuka dan tidak memerlukan kenaikan kelas sekolah.");
        }

        // Bila siswa sebelumnya memakai * (0/null), anggap lulus dari kelas akhir jenjang tersebut
        var effectiveGrade = (currentGrade.HasValue && currentGrade.Value >= 1 && currentGrade.Value <= 12)
            ? currentGrade.Value
            : lvl switch
            {
                "SD" => 6,
                "SMP" => 9,
                "SMA" => 12,
                _ => 6
            };

        return effectiveGrade switch
        {
            >= 1 and <= 5 => (true, "SD", effectiveGrade + 1, false, $"Selamat! Kamu berhasil naik dari SD Kelas {effectiveGrade} ke SD Kelas {effectiveGrade + 1}."),
            6 => (true, "SMP", 7, true, "Selamat atas kelulusan SD! Akun kamu otomatis naik ke jenjang SMP Kelas 7."),
            >= 7 and <= 8 => (true, "SMP", effectiveGrade + 1, false, $"Selamat! Kamu berhasil naik dari SMP Kelas {effectiveGrade} ke SMP Kelas {effectiveGrade + 1}."),
            9 => (true, "SMA", 10, true, "Selamat atas kelulusan SMP! Akun kamu otomatis naik ke jenjang SMA Kelas 10."),
            >= 10 and <= 11 => (true, "SMA", effectiveGrade + 1, false, $"Selamat! Kamu berhasil naik dari SMA Kelas {effectiveGrade} ke SMA Kelas {effectiveGrade + 1}."),
            12 => (true, "UMUM", 0, true, "Selamat atas kelulusan SMA! Akun kamu kini naik ke akses Ilmu Umum (siap untuk jenjang Perguruan Tinggi)."),
            _ => (false, lvl, effectiveGrade, false, "Kelas saat ini tidak valid untuk kenaikan kelas.")
        };
    }
}
