using System.Data.Common;
using System.Text.Json;

namespace QuizApp.Api.Data;

/// <summary>
/// Mengisi data kurikulum awal (SD, SMP, SMA beserta Semester 1 & 2, periode early_mid & mid_late) secara idempoten.
/// </summary>
public static class DatabaseSeeder
{
    public static void Seed(Db db)
    {
        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        // 1. Pastikan kategori jenjang baku & Ilmu Umum tersedia
        var levels = new (string Name, int Order)[]
        {
            ("SD", 1),
            ("SMP", 2),
            ("SMA", 3),
            ("UMUM", 4)
        };

        var categoryIds = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, order) in levels)
        {
            conn.Exec(
                "INSERT INTO categories (name, sort_order) VALUES (@name, @order) ON CONFLICT DO NOTHING",
                new { name, order }, tx);
            var id = conn.Scalar<long>("SELECT id FROM categories WHERE name=@name", new { name }, tx);
            categoryIds[name] = id;
        }

        // 2. Parse SeedData.Curriculum secara idempoten
        long currentSubjectId = 0;
        long currentChapterId = 0;

        var lines = SeedData.Curriculum.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line)) continue;

            if (line.StartsWith("## "))
            {
                // Format: ## semester|periode|nomor_bab|Judul Bab
                var parts = line.Substring(3).Split('|');
                if (parts.Length < 4 || currentSubjectId == 0) continue;

                var semester = int.Parse(parts[0].Trim());
                var period = parts[1].Trim();
                var chapterNumber = int.Parse(parts[2].Trim());
                var title = parts[3].Trim();

                conn.Exec(
                    """
                    INSERT INTO chapters (subject_id, semester, semester_period, chapter_number, title, is_active)
                    VALUES (@subjectId, @semester, @period, @chapterNumber, @title, 1)
                    ON CONFLICT DO NOTHING
                    """,
                    new { subjectId = currentSubjectId, semester, period, chapterNumber, title }, tx);

                currentChapterId = conn.Scalar<long>(
                    "SELECT id FROM chapters WHERE subject_id=@subjectId AND semester=@semester AND chapter_number=@chapterNumber",
                    new { subjectId = currentSubjectId, semester, chapterNumber }, tx);
            }
            else if (line.StartsWith("# "))
            {
                // Format: # JENJANG|Nama Mapel|essay_mode
                var parts = line.Substring(2).Split('|');
                if (parts.Length < 3) continue;

                var level = parts[0].Trim().ToUpperInvariant();
                var subjectName = parts[1].Trim();
                var essayMode = parts[2].Trim();

                if (!categoryIds.TryGetValue(level, out var catId)) continue;

                conn.Exec(
                    """
                    INSERT INTO subjects (category_id, name, essay_mode, pg_count, essay_count, is_active)
                    VALUES (@catId, @subjectName, @essayMode, 20, 5, 1)
                    ON CONFLICT DO NOTHING
                    """,
                    new { catId, subjectName, essayMode }, tx);

                currentSubjectId = conn.Scalar<long>(
                    "SELECT id FROM subjects WHERE category_id=@catId AND name=@subjectName",
                    new { catId, subjectName }, tx);
                currentChapterId = 0;
            }
            else if (currentSubjectId > 0 && currentChapterId > 0)
            {
                InsertQuestionIfMissing(conn, tx, currentSubjectId, currentChapterId, line);
            }
        }

        tx.Commit();
    }

    private static void InsertQuestionIfMissing(
        DbConnection conn,
        DbTransaction tx,
        long subjectId,
        long chapterId,
        string line)
    {
        var parts = line.Split('|');
        if (parts.Length < 4) return;

        string? imageUrl = null;
        if (parts[^1].Trim().StartsWith("IMG:", StringComparison.OrdinalIgnoreCase))
        {
            imageUrl = parts[^1].Trim().Substring(4).Trim();
            parts = parts[..^1];
        }

        var tag = parts[0].Trim().ToUpperInvariant();
        var questionText = parts[1].Trim();

        // Cek idempotensi berdasarkan chapter_id + question_text (dan backfill image_url jika sebelumnya kosong)
        var exists = conn.Scalar<long>(
            "SELECT COUNT(1) FROM questions WHERE chapter_id=@chapterId AND question_text=@questionText",
            new { chapterId, questionText }, tx);
        if (exists > 0)
        {
            if (!string.IsNullOrWhiteSpace(imageUrl))
            {
                conn.Exec(
                    """
                    UPDATE questions
                    SET image_url=@imageUrl
                    WHERE chapter_id=@chapterId
                      AND question_text=@questionText
                      AND (image_url IS NULL OR TRIM(image_url)='')
                    """,
                    new { imageUrl, chapterId, questionText }, tx);
            }
            return;
        }

        string type;
        string? optionsJson;
        string answerKey;
        string? sampleAnswer;
        int points = 100;

        if (tag == "MC" && parts.Length >= 8)
        {
            type = "multiple_choice";
            var opts = new[] { parts[2].Trim(), parts[3].Trim(), parts[4].Trim(), parts[5].Trim() };
            optionsJson = JsonSerializer.Serialize(opts);
            answerKey = parts[6].Trim().ToUpperInvariant() switch
            {
                "A" or "0" => "0",
                "B" or "1" => "1",
                "C" or "2" => "2",
                "D" or "3" => "3",
                _ => "0"
            };
            sampleAnswer = parts[7].Trim();
        }
        else if (tag == "TF" && parts.Length >= 4)
        {
            type = "true_false";
            optionsJson = JsonSerializer.Serialize(new[] { "Benar", "Salah" });
            var ans = parts[2].Trim().ToLowerInvariant();
            answerKey = (ans is "benar" or "true" or "0" or "a") ? "0" : "1";
            sampleAnswer = parts[3].Trim();
        }
        else if (tag == "ES" && parts.Length >= 4)
        {
            type = "essay";
            optionsJson = null;
            answerKey = parts[2].Trim().Replace(';', '|');
            sampleAnswer = parts[3].Trim();
            points = 150;
        }
        else
        {
            return;
        }

        conn.Exec(
            """
            INSERT INTO questions (subject_id, chapter_id, type, question_text, image_url, options_json, answer_key, sample_answer, points)
            VALUES (@subjectId, @chapterId, @type, @questionText, @imageUrl, @optionsJson, @answerKey, @sampleAnswer, @points)
            """,
            new { subjectId, chapterId, type, questionText, imageUrl, optionsJson, answerKey, sampleAnswer, points }, tx);
    }
}
