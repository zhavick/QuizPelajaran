namespace QuizApp.Api.Services;

/// <summary>
/// Aturan baku jenjang ↔ kelas: SD 1–6, SMP 7–9, SMA 10–12 (Master Plan 3.A.3).
/// </summary>
public static class LevelRules
{
    public static readonly string[] Levels = { "SD", "SMP", "SMA" };

    public static bool IsValidLevel(string? level) => level != null && Levels.Contains(level);

    public static string? LevelForGrade(int grade) => grade switch
    {
        0 => null, // 0 menandakan semua kelas (*)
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
        _ => ""
    };

    /// <summary>
    /// Menyelaraskan jenjang terhadap kelas. Mengembalikan jenjang final dan apakah terjadi koreksi otomatis.
    /// </summary>
    public static (string Level, bool Adjusted, string? Message) Reconcile(string currentLevel, int grade)
    {
        if (grade == 0)
        {
            return (currentLevel, false, null);
        }
        var expected = LevelForGrade(grade) ?? throw new ArgumentOutOfRangeException(nameof(grade), "Kelas harus 1 sampai 12 atau 0 (Semua Kelas).");
        if (expected == currentLevel) return (currentLevel, false, null);
        var msg = $"Kelas {grade} adalah tingkat {expected} — jenjang kamu otomatis disesuaikan dari {currentLevel} ke {expected}.";
        return (expected, true, msg);
    }
}
