using System.Globalization;
using System.Text.RegularExpressions;
using QuizApp.Api.Models;

namespace QuizApp.Api.Services;

/// <summary>
/// Engine pengacakan opsi PG (Fisher-Yates), penilaian esai 3-lapis (Exact, Keyword, Levenshtein Fuzzy),
/// normalisasi khusus Matematika tanpa notasi (math_plain), dan perhitungan bintang (1-3 ★).
/// </summary>
public static class QuizEvaluatorService
{
    private static readonly Regex MultiSpaceRegex = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex NonWordExceptMathRegex = new(@"[^\p{L}\p{N}\s\.,/\-\^]", RegexOptions.Compiled);
    private static readonly Regex ThousandSepRegex = new(@"(?<=\d)\.(?=\d{3}(?:\b|[^\d]))", RegexOptions.Compiled);
    private static readonly Regex NumberUnitGapRegex = new(@"(\d)([a-zA-Z])", RegexOptions.Compiled);
    private static readonly Regex FractionRegex = new(@"^\s*(-?\d+(?:\.\d+)?)\s*/\s*(-?\d+(?:\.\d+)?)\s*$", RegexOptions.Compiled);
    private static readonly Regex VarEqualsRegex = new(@"^[a-z]\s*=\s*", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Mengacak opsi Pilihan Ganda dengan Fisher-Yates dan memetakan ulang indeks kunci benar.</summary>
    public static (string[] ShuffledOptions, int NewCorrectIndex) ShuffleMultipleChoice(
        string[] options,
        int originalCorrectIndex,
        Random? rng = null)
    {
        rng ??= Random.Shared;
        var indices = Enumerable.Range(0, options.Length).ToArray();

        for (var i = indices.Length - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (indices[i], indices[j]) = (indices[j], indices[i]);
        }

        var shuffled = new string[options.Length];
        var newCorrect = 0;
        for (var i = 0; i < indices.Length; i++)
        {
            shuffled[i] = options[indices[i]];
            if (indices[i] == originalCorrectIndex)
                newCorrect = i;
        }

        return (shuffled, newCorrect);
    }

    /// <summary>Menghitung bintang perolehan (0–3 bintang) berdasarkan persentase akurasi/skor.</summary>
    public static int CalculateStars(int correctCount, int totalQuestions, double scoreRatio)
    {
        if (totalQuestions <= 0 || correctCount <= 0) return 0;
        var pct = Math.Max(scoreRatio, (double)correctCount / totalQuestions) * 100.0;
        if (pct >= 85.0) return 3;
        if (pct >= 65.0) return 2;
        return 1;
    }

    /// <summary>Evaluasi soal esai: mendukung Exact/Alias, Keyword, Levenshtein Near-Match, dan mode Matematika tanpa notasi.</summary>
    public static EssayEvaluationResult EvaluateEssay(string? userAnswer, string answerKey, string essayMode = "standard")
    {
        if (string.IsNullOrWhiteSpace(userAnswer))
            return new EssayEvaluationResult(false, "wrong", 0.0, "Jawaban belum diisi.");

        var isMath = string.Equals(essayMode, "math_plain", StringComparison.OrdinalIgnoreCase);
        var normUser = isMath ? NormalizeMathText(userAnswer) : NormalizeGeneralText(userAnswer);
        if (string.IsNullOrEmpty(normUser))
            return new EssayEvaluationResult(false, "wrong", 0.0, "Jawaban belum valid.");

        // Mode Keyword explicit: "kw:kata1|kata2|kata3"
        if (answerKey.StartsWith("kw:", StringComparison.OrdinalIgnoreCase))
        {
            var keywords = answerKey[3..]
                .Split(new[] { '|', ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(k => NormalizeGeneralText(k))
                .Where(k => k.Length > 0)
                .Distinct()
                .ToArray();

            if (keywords.Length > 0)
            {
                var matched = 0;
                var userWords = normUser.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                foreach (var kw in keywords)
                {
                    if (normUser.Contains(kw, StringComparison.Ordinal))
                    {
                        matched++;
                    }
                    else if (kw.Length >= 4 && userWords.Any(w => Similarity(w, kw) >= 0.80))
                    {
                        matched++;
                    }
                }

                var ratio = (double)matched / keywords.Length;
                if (ratio >= 0.75)
                    return new EssayEvaluationResult(true, "keyword", 1.0, "Hebat! Kata kunci jawaban terpenuhi.");
                if (ratio >= 0.50)
                    return new EssayEvaluationResult(true, "partial", 0.6, "Bagus! Sebagian kata kunci jawaban sudah tepat.");
                return new EssayEvaluationResult(false, "wrong", 0.0, "Jawaban belum mencakup kata kunci utama.");
            }
        }

        var aliases = answerKey
            .Split(new[] { '|', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(k => isMath ? NormalizeMathText(k) : NormalizeGeneralText(k))
            .Where(k => k.Length > 0)
            .Distinct()
            .ToArray();

        if (aliases.Length == 0)
            return new EssayEvaluationResult(false, "wrong", 0.0, "Kunci jawaban tidak tersedia.");

        // Lapis 1: Exact / Alias Match (serta kesetaraan numerik untuk Matematika)
        double? userNum = isMath ? TryParseMathNumber(normUser) : null;
        foreach (var alias in aliases)
        {
            if (normUser == alias)
                return new EssayEvaluationResult(true, "exact", 1.0, "Benar sekali!");

            if (isMath && userNum.HasValue)
            {
                var aliasNum = TryParseMathNumber(alias);
                if (aliasNum.HasValue && Math.Abs(userNum.Value - aliasNum.Value) < 0.001)
                    return new EssayEvaluationResult(true, "exact", 1.0, "Benar sekali!");
            }
        }

        // Lapis 2: Cek apakah jawaban panjang mengandung alias kunci secara utuh (misal "jawabannya fotosintesis")
        foreach (var alias in aliases)
        {
            if (alias.Length >= 4 && ContainsWholePhrase(normUser, alias))
                return new EssayEvaluationResult(true, "keyword", 1.0, "Benar!");
        }

        // Lapis 3: Approximate / Fuzzy Match (Levenshtein Similarity)
        double bestSim = 0.0;
        int bestKeyLen = 0;
        foreach (var alias in aliases)
        {
            var sim = Similarity(normUser, alias);
            if (sim > bestSim)
            {
                bestSim = sim;
                bestKeyLen = alias.Length;
            }
        }

        // Toleransi typo untuk teks >= 4 karakter (hindari salah angka pendek di matematika dianggap mirip)
        if (!isMath || !userNum.HasValue)
        {
            if (bestKeyLen >= 4 && bestSim >= 0.75)
                return new EssayEvaluationResult(true, "near_match", 0.85, "Hampir tepat! Jawaban mendekati benar.");
            if (bestKeyLen >= 5 && bestSim >= 0.62)
                return new EssayEvaluationResult(true, "partial", 0.50, "Cukup mendekati! Mendapat poin parsial.");
        }

        return new EssayEvaluationResult(false, "wrong", 0.0, "Jawaban belum tepat, tetap semangat!");
    }

    public static string NormalizeGeneralText(string raw)
    {
        var s = raw.Trim().ToLowerInvariant();
        s = NonWordExceptMathRegex.Replace(s, " ");
        s = s.Replace(".", " ").Replace(",", " ");
        return MultiSpaceRegex.Replace(s, " ").Trim();
    }

    /// <summary>
    /// Pra-normalisasi khusus esai Matematika agar siswa tidak perlu mengetik notasi simbol khusus.
    /// </summary>
    public static string NormalizeMathText(string raw)
    {
        var s = raw.Trim().ToLowerInvariant();

        // Hapus prefix variabel sederhana seperti "x = 5" -> "5"
        s = VarEqualsRegex.Replace(s, "");

        // Konversi simbol matematika ke teks biasa
        s = s.Replace("²", "2")
             .Replace("³", "3")
             .Replace("^2", "2")
             .Replace("^3", "3")
             .Replace(" persegi", "2")
             .Replace(" kuadrat", "2")
             .Replace(" kubik", "3")
             .Replace("×", "*")
             .Replace("÷", "/")
             .Replace("π", "3.14")
             .Replace("°", " derajat")
             .Replace("½", "1/2")
             .Replace("¼", "1/4")
             .Replace("¾", "3/4");

        // Kata pecahan populer bahasa Indonesia
        if (s is "setengah" or "separuh") return "0.5";
        if (s is "seperempat") return "0.25";
        if (s is "tiga perempat" or "tigaperempat") return "0.75";
        if (s is "pi") return "3.14";

        // Hapus titik pemisah ribuan: 1.000 -> 1000
        s = ThousandSepRegex.Replace(s, "");

        // Ubah koma desimal (0,5 -> 0.5)
        s = Regex.Replace(s, @"(?<=\d),(?=\d)", ".");

        // Pisahkan angka dan satuan agar "25cm2" == "25 cm2"
        s = NumberUnitGapRegex.Replace(s, "$1 $2");

        // Normalkan spasi sekitar "/" untuk pecahan seperti "1 / 2" -> "1/2"
        s = Regex.Replace(s, @"\s*/\s*", "/");
        s = MultiSpaceRegex.Replace(s, " ").Trim();

        return s;
    }

    private static double? TryParseMathNumber(string normMath)
    {
        var m = FractionRegex.Match(normMath);
        if (m.Success &&
            double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var num) &&
            double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var den) &&
            Math.Abs(den) > 1e-9)
        {
            return num / den;
        }

        if (double.TryParse(normMath, NumberStyles.Float, CultureInfo.InvariantCulture, out var plain))
            return plain;

        return null;
    }

    private static bool ContainsWholePhrase(string text, string phrase)
    {
        return Regex.IsMatch(text, $@"(^|\s){Regex.Escape(phrase)}(\s|$)");
    }

    public static double Similarity(string a, string b)
    {
        if (a == b) return 1.0;
        var maxLen = Math.Max(a.Length, b.Length);
        if (maxLen == 0) return 1.0;
        var dist = LevenshteinDistance(a, b);
        return 1.0 - ((double)dist / maxLen);
    }

    public static int LevenshteinDistance(string a, string b)
    {
        var n = a.Length;
        var m = b.Length;
        if (n == 0) return m;
        if (m == 0) return n;

        var prev = new int[m + 1];
        var curr = new int[m + 1];

        for (var j = 0; j <= m; j++) prev[j] = j;

        for (var i = 1; i <= n; i++)
        {
            curr[0] = i;
            for (var j = 1; j <= m; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                curr[j] = Math.Min(
                    Math.Min(prev[j] + 1, curr[j - 1] + 1),
                    prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }

        return prev[m];
    }
}
