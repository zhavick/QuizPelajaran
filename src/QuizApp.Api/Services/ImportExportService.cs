using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using QuizApp.Api.Data;

namespace QuizApp.Api.Services;

public sealed class ParsedImportRow
{
    public int RowNumber { get; init; }
    public long? Id { get; init; }
    public string Level { get; set; } = "";
    public string SubjectName { get; set; } = "";
    public int Semester { get; set; } = 1;
    public string SemesterPeriod { get; set; } = "early_mid";
    public int ChapterNumber { get; set; } = 1;
    public string ChapterTitle { get; set; } = "";
    public string Type { get; set; } = "";
    public string QuestionText { get; set; } = "";
    public string[]? Options { get; set; }
    public string AnswerKey { get; set; } = "";
    public string? SampleAnswer { get; set; }
    public string? FunFact { get; set; }
    public int Points { get; set; } = 100;
    public string? ImageRef { get; set; }
    public bool IsDuplicate { get; set; }
    public List<string> Errors { get; } = new();
    public bool IsValid => Errors.Count == 0;
}

public sealed class ImportPreviewSession
{
    public string PreviewId { get; init; } = "";
    public DateTime CreatedAtUtc { get; init; }
    public long? TargetSubjectId { get; init; }
    public long? TargetChapterId { get; init; }
    public List<ParsedImportRow> Rows { get; init; } = new();
    public Dictionary<string, byte[]> ZipImages { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Layanan Import & Export Massal (CSV dengan auto-detect koma/titik koma, Excel .xlsx, dan paket ZIP bergambar)
/// lengkap dengan validasi dry-run, transaksi atomik SQLite, dan proteksi Formula Injection.
/// </summary>
public sealed class ImportExportService
{
    public static readonly string[] Columns =
    {
        "id", "jenjang", "mata_pelajaran", "semester", "periode_semester", "bab",
        "tipe_soal", "pertanyaan", "opsi_a", "opsi_b", "opsi_c", "opsi_d",
        "kunci_jawaban", "pembahasan", "poin", "gambar", "fakta_ajaib"
    };

    private static readonly Regex ChapterNumRegex = new(@"bab\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private readonly ConcurrentDictionary<string, ImportPreviewSession> _previews = new();

    public byte[] GenerateTemplateXlsx()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Soal");

        for (var c = 0; c < Columns.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = Columns[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#2563EB");
            cell.Style.Font.FontColor = XLColor.White;
        }

        var samples = GetSampleRows();
        for (var r = 0; r < samples.Length; r++)
        {
            for (var c = 0; c < samples[r].Length; c++)
                ws.Cell(r + 2, c + 1).Value = samples[r][c];
        }

        // Excel Data Validation Dropdowns untuk baris 2..500
        ws.Range("B2:B500").CreateDataValidation().List("\"SD,SMP,SMA,UMUM\"", true);
        ws.Range("D2:D500").CreateDataValidation().List("\"1,2\"", true);
        ws.Range("E2:E500").CreateDataValidation().List("\"awal_tengah,tengah_akhir\"", true);
        ws.Range("G2:G500").CreateDataValidation().List("\"PG,BS,ESAI\"", true);

        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] GenerateTemplateCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", Columns));
        foreach (var row in GetSampleRows())
            sb.AppendLine(string.Join(",", row.Select(EscapeCsvCell)));

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }

    public ImportPreviewSession BuildPreview(
        Stream fileStream,
        string fileName,
        Db db,
        long? targetSubjectId = null,
        long? targetChapterId = null)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var zipImages = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        List<Dictionary<string, string>> rawRows;

        if (ext == ".zip")
        {
            using var archive = new ZipArchive(fileStream, ZipArchiveMode.Read, leaveOpen: true);
            ZipArchiveEntry? sheetEntry = null;
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name) || entry.FullName.StartsWith("__MACOSX", StringComparison.OrdinalIgnoreCase))
                    continue;
                var entryExt = Path.GetExtension(entry.Name).ToLowerInvariant();
                if (sheetEntry == null && (entryExt is ".xlsx" or ".csv"))
                {
                    sheetEntry = entry;
                }
                else if (ImageService.IsAllowedImageExtension(entry.Name))
                {
                    using var es = entry.Open();
                    using var ms = new MemoryStream();
                    es.CopyTo(ms);
                    var bytes = ms.ToArray();
                    zipImages[entry.Name] = bytes;
                    zipImages[entry.FullName.Replace('\\', '/')] = bytes;
                }
            }

            if (sheetEntry == null)
                throw new InvalidOperationException("File ZIP tidak berisi file .xlsx atau .csv.");

            using var s = sheetEntry.Open();
            using var copy = new MemoryStream();
            s.CopyTo(copy);
            copy.Position = 0;
            rawRows = Path.GetExtension(sheetEntry.Name).Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
                ? ParseXlsx(copy)
                : ParseCsv(copy);
        }
        else if (ext == ".xlsx")
        {
            rawRows = ParseXlsx(fileStream);
        }
        else if (ext == ".csv")
        {
            rawRows = ParseCsv(fileStream);
        }
        else
        {
            throw new InvalidOperationException("Format file tidak didukung. Gunakan .xlsx, .csv, atau .zip.");
        }

        // Ambil informasi target bila admin memilih langsung Target Mapel/Bab
        string? defaultLevel = null, defaultSubject = null, defaultChapterTitle = null, defaultPeriod = null;
        int defaultSemester = 1, defaultChapterNum = 1;

        using var conn = db.Open();
        if (targetChapterId.HasValue)
        {
            var ch = conn.QueryOne(
                """
                SELECT ch.semester, ch.semester_period, ch.chapter_number, ch.title,
                       s.id AS subject_id, s.name AS subject_name, c.name AS level_name
                FROM chapters ch
                JOIN subjects s ON s.id = ch.subject_id
                JOIN categories c ON c.id = s.category_id
                WHERE ch.id = @id
                """,
                new { id = targetChapterId.Value });
            if (ch != null)
            {
                defaultLevel = ch.S("level_name");
                defaultSubject = ch.S("subject_name");
                defaultSemester = ch.I("semester");
                defaultPeriod = ch.S("semester_period");
                defaultChapterNum = ch.I("chapter_number");
                defaultChapterTitle = ch.S("title");
                targetSubjectId = ch.L("subject_id");
            }
        }
        else if (targetSubjectId.HasValue)
        {
            var sub = conn.QueryOne(
                """
                SELECT s.name AS subject_name, c.name AS level_name
                FROM subjects s
                JOIN categories c ON c.id = s.category_id
                WHERE s.id = @id
                """,
                new { id = targetSubjectId.Value });
            if (sub != null)
            {
                defaultLevel = sub.S("level_name");
                defaultSubject = sub.S("subject_name");
            }
        }

        // Muat teks soal eksisting untuk deteksi duplikat cepat
        var existingQuestions = new HashSet<string>(
            conn.Query(
                """
                SELECT LOWER(c.name) || '|' || LOWER(s.name) || '|' || CAST(ch.semester AS TEXT) || '|' || CAST(ch.chapter_number AS TEXT) || '|' || LOWER(q.question_text) AS k
                FROM questions q
                JOIN chapters ch ON ch.id = q.chapter_id
                JOIN subjects s ON s.id = q.subject_id
                JOIN categories c ON c.id = s.category_id
                """).Select(r => r.S("k")));

        var parsedList = new List<ParsedImportRow>();
        var rowIndex = 1;
        foreach (var raw in rawRows)
        {
            rowIndex++;
            var pr = ValidateAndMapRow(
                rowIndex, raw,
                defaultLevel, defaultSubject, defaultSemester, defaultPeriod, defaultChapterNum, defaultChapterTitle,
                zipImages, existingQuestions);
            parsedList.Add(pr);
        }

        var session = new ImportPreviewSession
        {
            PreviewId = Guid.NewGuid().ToString("N"),
            CreatedAtUtc = DateTime.UtcNow,
            TargetSubjectId = targetSubjectId,
            TargetChapterId = targetChapterId,
            Rows = parsedList,
            ZipImages = zipImages
        };

        PurgeOldPreviews();
        _previews[session.PreviewId] = session;
        return session;
    }

    public (int Inserted, int Updated, int Skipped, int Errors, string? FailureReason) CommitPreview(
        string previewId,
        string errorPolicy,
        string duplicatePolicy,
        Db db,
        ImageService imageService)
    {
        if (!_previews.TryGetValue(previewId, out var session))
            return (0, 0, 0, 0, "Sesi preview tidak ditemukan atau sudah kedaluwarsa. Silakan upload ulang.");

        var invalidCount = session.Rows.Count(r => !r.IsValid);
        if (errorPolicy == "all_or_nothing" && invalidCount > 0)
            return (0, 0, 0, invalidCount, $"Import dibatalkan karena terdapat {invalidCount} baris tidak valid (mode All-or-Nothing).");

        var inserted = 0;
        var updated = 0;
        var skipped = 0;

        using var conn = db.Open();
        using var tx = conn.BeginTransaction();

        var categoryCache = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var subjectCache = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var chapterCache = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in session.Rows)
        {
            if (!row.IsValid)
            {
                skipped++;
                continue;
            }

            // 1. Ensure Category (cached dalam transaksi)
            if (!categoryCache.TryGetValue(row.Level, out var categoryId))
            {
                conn.Exec("INSERT INTO categories (name, sort_order) VALUES (@name, @ord) ON CONFLICT DO NOTHING",
                    new
                    {
                        name = row.Level,
                        ord = row.Level == "SD" ? 1 : row.Level == "SMP" ? 2 : row.Level == "SMA" ? 3 : 4
                    }, tx);
                categoryId = conn.Scalar<long>("SELECT id FROM categories WHERE name=@name", new { name = row.Level }, tx);
                categoryCache[row.Level] = categoryId;
            }

            // 2. Ensure Subject (auto-set math_plain untuk Matematika, cached)
            var subKey = $"{categoryId}|{row.SubjectName}";
            if (!subjectCache.TryGetValue(subKey, out var subjectId))
            {
                var essayMode = row.SubjectName.Contains("matematika", StringComparison.OrdinalIgnoreCase)
                    ? "math_plain"
                    : "standard";
                conn.Exec(
                    """
                    INSERT INTO subjects (category_id, name, essay_mode, pg_count, essay_count, is_active)
                    VALUES (@categoryId, @name, @essayMode, 20, 5, 1)
                    ON CONFLICT DO NOTHING
                    """,
                    new { categoryId, name = row.SubjectName, essayMode }, tx);
                subjectId = conn.Scalar<long>(
                    "SELECT id FROM subjects WHERE category_id=@categoryId AND name=@name",
                    new { categoryId, name = row.SubjectName }, tx);
                subjectCache[subKey] = subjectId;
            }

            // 3. Ensure Chapter (cached)
            var chKey = $"{subjectId}|{row.Semester}|{row.ChapterNumber}";
            if (!chapterCache.TryGetValue(chKey, out var chapterId))
            {
                conn.Exec(
                    """
                    INSERT INTO chapters (subject_id, semester, semester_period, chapter_number, title, is_active)
                    VALUES (@subjectId, @semester, @period, @chapterNumber, @title, 1)
                    ON CONFLICT DO NOTHING
                    """,
                    new
                    {
                        subjectId,
                        semester = row.Semester,
                        period = row.SemesterPeriod,
                        chapterNumber = row.ChapterNumber,
                        title = row.ChapterTitle
                    }, tx);
                chapterId = conn.Scalar<long>(
                    "SELECT id FROM chapters WHERE subject_id=@subjectId AND semester=@semester AND chapter_number=@chapterNumber",
                    new { subjectId, semester = row.Semester, chapterNumber = row.ChapterNumber }, tx);
                chapterCache[chKey] = chapterId;
            }

            // 4. Proses gambar jika ada di paket ZIP atau path lokal
            string? finalImageUrl = null;
            if (!string.IsNullOrWhiteSpace(row.ImageRef))
            {
                if (session.ZipImages.TryGetValue(row.ImageRef, out var imgBytes))
                {
                    finalImageUrl = imageService.OptimizeAndSaveBytes(imgBytes, row.ImageRef).ImageUrl;
                }
                else if (row.ImageRef.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase) ||
                         row.ImageRef.StartsWith("/quiz/img/", StringComparison.OrdinalIgnoreCase) ||
                         row.ImageRef.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                         row.ImageRef.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    finalImageUrl = row.ImageRef;
                }
            }

            var optionsJson = row.Options != null ? JsonSerializer.Serialize(row.Options) : null;

            // 5. Mode Upsert berdasarkan ID
            if (duplicatePolicy == "upsert" && row.Id.HasValue)
            {
                var existsById = conn.Scalar<long>("SELECT COUNT(1) FROM questions WHERE id=@id", new { id = row.Id.Value }, tx);
                if (existsById > 0)
                {
                    conn.Exec(
                        """
                        UPDATE questions
                        SET subject_id=@subjectId, chapter_id=@chapterId, type=@type, question_text=@questionText,
                            image_url=COALESCE(@finalImageUrl, image_url), options_json=@optionsJson,
                            answer_key=@answerKey, sample_answer=@sampleAnswer, fun_fact=COALESCE(@funFact, fun_fact), points=@points
                        WHERE id=@id
                        """,
                        new
                        {
                            id = row.Id.Value,
                            subjectId,
                            chapterId,
                            type = row.Type,
                            questionText = row.QuestionText,
                            finalImageUrl,
                            optionsJson,
                            answerKey = row.AnswerKey,
                            sampleAnswer = row.SampleAnswer,
                            funFact = row.FunFact,
                            points = row.Points
                        }, tx);
                    updated++;
                    continue;
                }
            }

            if (duplicatePolicy == "skip" && row.IsDuplicate)
            {
                if (!string.IsNullOrWhiteSpace(finalImageUrl))
                {
                    conn.Exec(
                        """
                        UPDATE questions
                        SET image_url=@finalImageUrl
                        WHERE chapter_id=@chapterId
                          AND LOWER(TRIM(question_text))=LOWER(TRIM(@questionText))
                          AND (image_url IS NULL OR TRIM(image_url)='')
                        """,
                        new { finalImageUrl, chapterId, questionText = row.QuestionText }, tx);
                }
                skipped++;
                continue;
            }

            conn.Exec(
                """
                INSERT INTO questions (subject_id, chapter_id, type, question_text, image_url, options_json, answer_key, sample_answer, fun_fact, points)
                VALUES (@subjectId, @chapterId, @type, @questionText, @finalImageUrl, @optionsJson, @answerKey, @sampleAnswer, @funFact, @points)
                """,
                new
                {
                    subjectId,
                    chapterId,
                    type = row.Type,
                    questionText = row.QuestionText,
                    finalImageUrl,
                    optionsJson,
                    answerKey = row.AnswerKey,
                    sampleAnswer = row.SampleAnswer,
                    funFact = row.FunFact,
                    points = row.Points
                }, tx);
            inserted++;
        }

        tx.Commit();
        _previews.TryRemove(previewId, out _);
        return (inserted, updated, skipped, invalidCount, null);
    }

    public byte[] ExportQuestions(Db db, string format, long? subjectId = null)
    {
        using var conn = db.Open();
        var sql = """
            SELECT q.id, c.name AS jenjang, s.name AS mata_pelajaran,
                   ch.semester, ch.semester_period, ch.title AS bab,
                   q.type, q.question_text, q.options_json, q.answer_key,
                   q.sample_answer, q.fun_fact, q.points, q.image_url
            FROM questions q
            JOIN chapters ch ON ch.id = q.chapter_id
            JOIN subjects s ON s.id = q.subject_id
            JOIN categories c ON c.id = s.category_id
            """ + (subjectId.HasValue ? " WHERE q.subject_id = @subjectId " : " ") + """
            ORDER BY c.sort_order, s.id, ch.semester, ch.chapter_number, q.id
            """;

        var rows = conn.Query(sql, new { subjectId = subjectId ?? 0 });
        var table = new List<string[]>();

        foreach (var r in rows)
        {
            var type = r.S("type");
            var typeCode = type == "multiple_choice" ? "PG" : type == "true_false" ? "BS" : "ESAI";
            string[] opts = Array.Empty<string>();
            if (!string.IsNullOrWhiteSpace(r.SN("options_json")))
            {
                try { opts = JsonSerializer.Deserialize<string[]>(r.S("options_json")) ?? Array.Empty<string>(); }
                catch { opts = Array.Empty<string>(); }
            }

            var rawKey = r.S("answer_key");
            var displayKey = typeCode == "PG"
                ? (rawKey switch { "0" => "A", "1" => "B", "2" => "C", "3" => "D", _ => rawKey })
                : typeCode == "BS"
                    ? (rawKey == "0" ? "Benar" : "Salah")
                    : rawKey;

            var period = r.S("semester_period") == "early_mid" ? "awal_tengah" : "tengah_akhir";

            table.Add(new[]
            {
                r.L("id").ToString(),
                SanitizeFormula(r.S("jenjang")),
                SanitizeFormula(r.S("mata_pelajaran")),
                r.I("semester").ToString(),
                period,
                SanitizeFormula(r.S("bab")),
                typeCode,
                SanitizeFormula(r.S("question_text")),
                SanitizeFormula(opts.Length > 0 ? opts[0] : ""),
                SanitizeFormula(opts.Length > 1 ? opts[1] : ""),
                SanitizeFormula(opts.Length > 2 ? opts[2] : ""),
                SanitizeFormula(opts.Length > 3 ? opts[3] : ""),
                SanitizeFormula(displayKey),
                SanitizeFormula(r.S("sample_answer")),
                r.I("points").ToString(),
                SanitizeFormula(r.S("image_url")),
                SanitizeFormula(r.S("fun_fact"))
            });
        }

        return format.Equals("csv", StringComparison.OrdinalIgnoreCase)
            ? WriteCsv(Columns, table)
            : WriteXlsx("BankSoal", Columns, table);
    }

    public byte[] ExportStudentsReport(Db db, string format)
    {
        string[] headers =
        {
            "id", "nama_lengkap", "email", "no_telp", "jenjang", "kelas",
            "nama_sekolah", "wali_kelas", "sisa_nyawa", "total_bintang", "total_skor", "bab_tuntas"
        };

        using var conn = db.Open();
        var rows = conn.Query(
            """
            SELECT u.id, u.full_name, u.email, u.phone, u.education_level, u.grade_level,
                   COALESCE(u.school_name, '') AS school_name,
                   COALESCE(u.homeroom_teacher, '') AS homeroom_teacher,
                   u.lives,
                   COALESCE(SUM(up.best_stars), 0) AS total_stars,
                   COALESCE(SUM(up.best_score), 0) AS total_score,
                   COUNT(up.id) AS completed_chapters
            FROM users u
            LEFT JOIN user_progress up ON up.user_id = u.id AND up.is_completed = 1
            GROUP BY u.id
            ORDER BY total_stars DESC, total_score DESC, u.id ASC
            """);

        var table = rows.Select(r => new[]
        {
            r.L("id").ToString(),
            SanitizeFormula(r.S("full_name")),
            SanitizeFormula(r.S("email")),
            SanitizeFormula(r.S("phone")),
            r.S("education_level"),
            r.I("grade_level").ToString(),
            SanitizeFormula(r.S("school_name")),
            SanitizeFormula(r.S("homeroom_teacher")),
            r.I("lives").ToString(),
            r.I("total_stars").ToString(),
            r.I("total_score").ToString(),
            r.I("completed_chapters").ToString()
        }).ToList();

        return format.Equals("csv", StringComparison.OrdinalIgnoreCase)
            ? WriteCsv(headers, table)
            : WriteXlsx("RekapSiswa", headers, table);
    }

    /// <summary>Proteksi CSV/Excel Formula Injection: tambahkan tanda petik tunggal jika diawali karakter formula.</summary>
    public static string SanitizeFormula(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var first = value[0];
        if (first is '=' or '+' or '-' or '@' or '\t' or '\r')
            return "'" + value;
        return value;
    }

    public static List<Dictionary<string, string>> ParseCsv(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var content = reader.ReadToEnd();
        if (string.IsNullOrWhiteSpace(content)) return new List<Dictionary<string, string>>();

        // Auto-detect delimiter (',' vs ';') dari baris header pertama
        var firstLineEnd = content.IndexOfAny(new[] { '\r', '\n' });
        var headerSample = firstLineEnd > 0 ? content[..firstLineEnd] : content;
        var delimiter = headerSample.Count(c => c == ';') > headerSample.Count(c => c == ',') ? ';' : ',';

        var records = ParseCsvRecords(content, delimiter);
        if (records.Count < 2) return new List<Dictionary<string, string>>();

        var headers = records[0].Select(h => h.Trim().ToLowerInvariant()).ToArray();
        var list = new List<Dictionary<string, string>>();

        for (var i = 1; i < records.Count; i++)
        {
            var rec = records[i];
            if (rec.All(string.IsNullOrWhiteSpace)) continue;
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var c = 0; c < headers.Length; c++)
            {
                if (string.IsNullOrEmpty(headers[c])) continue;
                dict[headers[c]] = c < rec.Count ? rec[c].Trim() : "";
            }
            list.Add(dict);
        }

        return list;
    }

    public static List<Dictionary<string, string>> ParseXlsx(Stream stream)
    {
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.First();
        var used = ws.RangeUsed();
        if (used == null) return new List<Dictionary<string, string>>();

        var firstRow = used.FirstRowUsed().RowNumber();
        var lastRow = used.LastRowUsed().RowNumber();
        var firstCol = used.FirstColumnUsed().ColumnNumber();
        var lastCol = used.LastColumnUsed().ColumnNumber();

        var headers = new List<string>();
        for (var c = firstCol; c <= lastCol; c++)
            headers.Add(ws.Cell(firstRow, c).GetString().Trim().ToLowerInvariant());

        var list = new List<Dictionary<string, string>>();
        for (var r = firstRow + 1; r <= lastRow; r++)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var anyNonEmpty = false;
            for (var c = firstCol; c <= lastCol; c++)
            {
                var h = headers[c - firstCol];
                if (string.IsNullOrEmpty(h)) continue;
                var val = ws.Cell(r, c).GetString().Trim();
                if (!string.IsNullOrEmpty(val)) anyNonEmpty = true;
                dict[h] = val;
            }
            if (anyNonEmpty) list.Add(dict);
        }

        return list;
    }

    private static ParsedImportRow ValidateAndMapRow(
        int rowNumber,
        Dictionary<string, string> raw,
        string? defaultLevel,
        string? defaultSubject,
        int defaultSemester,
        string? defaultPeriod,
        int defaultChapterNum,
        string? defaultChapterTitle,
        Dictionary<string, byte[]> zipImages,
        HashSet<string> existingQuestions)
    {
        string Get(string k) => raw.TryGetValue(k, out var v) ? v.Trim() : "";

        long? parsedId = long.TryParse(Get("id"), out var idVal) && idVal > 0 ? idVal : null;
        var row = new ParsedImportRow { RowNumber = rowNumber, Id = parsedId };

        row.Level = (Get("jenjang") is { Length: > 0 } lv ? lv : defaultLevel ?? "").ToUpperInvariant();
        if (!LevelRules.IsValidLevel(row.Level))
            row.Errors.Add("Kolom jenjang wajib bernilai SD, SMP, SMA, atau UMUM.");

        row.SubjectName = Get("mata_pelajaran") is { Length: > 0 } sn ? sn : defaultSubject ?? "";
        if (string.IsNullOrWhiteSpace(row.SubjectName))
            row.Errors.Add("Kolom mata_pelajaran wajib diisi.");

        var semStr = Get("semester");
        if (string.IsNullOrEmpty(semStr))
            row.Semester = defaultSemester;
        else if (int.TryParse(semStr, out var sem) && sem is 1 or 2)
            row.Semester = sem;
        else
            row.Errors.Add("Kolom semester harus 1 atau 2.");

        var perRaw = Get("periode_semester").ToLowerInvariant();
        if (string.IsNullOrEmpty(perRaw))
            row.SemesterPeriod = defaultPeriod ?? "early_mid";
        else if (perRaw is "awal_tengah" or "early_mid" or "uts" or "pts")
            row.SemesterPeriod = "early_mid";
        else if (perRaw is "tengah_akhir" or "mid_late" or "uas" or "pas")
            row.SemesterPeriod = "mid_late";
        else
            row.Errors.Add("Kolom periode_semester harus awal_tengah (early_mid) atau tengah_akhir (mid_late).");

        var babRaw = Get("bab");
        row.ChapterTitle = !string.IsNullOrEmpty(babRaw) ? babRaw : (defaultChapterTitle ?? "Bab 1: Materi Utama");
        var mBab = ChapterNumRegex.Match(row.ChapterTitle);
        row.ChapterNumber = mBab.Success && int.TryParse(mBab.Groups[1].Value, out var chNum) && chNum > 0
            ? chNum
            : (!string.IsNullOrEmpty(babRaw) ? 1 : defaultChapterNum);

        row.QuestionText = Get("pertanyaan");
        if (string.IsNullOrWhiteSpace(row.QuestionText))
            row.Errors.Add("Kolom pertanyaan wajib diisi.");

        var tipeRaw = Get("tipe_soal").ToUpperInvariant();
        var a = Get("opsi_a");
        var b = Get("opsi_b");
        var c = Get("opsi_c");
        var d = Get("opsi_d");
        var kunci = Get("kunci_jawaban");

        if (tipeRaw is "PG" or "MULTIPLE_CHOICE")
        {
            row.Type = "multiple_choice";
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b) ||
                string.IsNullOrWhiteSpace(c) || string.IsNullOrWhiteSpace(d))
                row.Errors.Add("Tipe PG wajib memiliki opsi_a sampai opsi_d.");
            else
                row.Options = new[] { a, b, c, d };

            var mappedKey = kunci.ToUpperInvariant() switch
            {
                "A" or "0" => "0",
                "B" or "1" => "1",
                "C" or "2" => "2",
                "D" or "3" => "3",
                _ => null
            };
            if (mappedKey == null)
                row.Errors.Add($"Kunci jawaban '{kunci}' tidak valid untuk PG (gunakan A/B/C/D).");
            else
                row.AnswerKey = mappedKey;
        }
        else if (tipeRaw is "BS" or "TRUE_FALSE")
        {
            row.Type = "true_false";
            row.Options = new[]
            {
                string.IsNullOrWhiteSpace(a) ? "Benar" : a,
                string.IsNullOrWhiteSpace(b) ? "Salah" : b
            };
            var kLower = kunci.ToLowerInvariant();
            if (kLower is "benar" or "true" or "a" or "0")
                row.AnswerKey = "0";
            else if (kLower is "salah" or "false" or "b" or "1")
                row.AnswerKey = "1";
            else
                row.Errors.Add($"Kunci jawaban '{kunci}' tidak valid untuk BS (gunakan Benar/Salah).");
        }
        else if (tipeRaw is "ESAI" or "ESSAY")
        {
            row.Type = "essay";
            row.Options = null;
            if (string.IsNullOrWhiteSpace(kunci))
                row.Errors.Add("Tipe ESAI wajib memiliki kunci_jawaban.");
            else
                row.AnswerKey = kunci;
        }
        else
        {
            row.Errors.Add($"Tipe soal '{tipeRaw}' tidak dikenal (gunakan PG, BS, atau ESAI).");
        }

        row.SampleAnswer = Get("pembahasan") is { Length: > 0 } pb ? pb : null;
        var ff = Get("fakta_ajaib");
        if (string.IsNullOrEmpty(ff)) ff = Get("fun_fact");
        row.FunFact = string.IsNullOrWhiteSpace(ff) ? null : ff;

        var poinStr = Get("poin");
        if (string.IsNullOrEmpty(poinStr))
            row.Points = row.Type == "essay" ? 150 : 100;
        else if (int.TryParse(poinStr, out var pts) && pts > 0)
            row.Points = pts;
        else
            row.Errors.Add("Kolom poin harus bilangan bulat positif.");

        var img = Get("gambar");
        if (!string.IsNullOrEmpty(img))
        {
            row.ImageRef = img;
            var isUrlOrUpload = img.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase) ||
                                img.StartsWith("/quiz/img/", StringComparison.OrdinalIgnoreCase) ||
                                img.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                                img.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            if (!isUrlOrUpload && !zipImages.ContainsKey(img))
                row.Errors.Add($"File gambar '{img}' tidak ditemukan di dalam paket ZIP.");
        }

        if (row.IsValid)
        {
            var dupKey = $"{row.Level.ToLowerInvariant()}|{row.SubjectName.ToLowerInvariant()}|{row.Semester}|{row.ChapterNumber}|{row.QuestionText.ToLowerInvariant()}";
            row.IsDuplicate = existingQuestions.Contains(dupKey);
        }

        return row;
    }

    private static List<List<string>> ParseCsvRecords(string content, char delimiter)
    {
        var records = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < content.Length; i++)
        {
            var ch = content[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(ch);
                }
            }
            else
            {
                if (ch == '"')
                {
                    inQuotes = true;
                }
                else if (ch == delimiter)
                {
                    row.Add(field.ToString());
                    field.Clear();
                }
                else if (ch == '\r')
                {
                    if (i + 1 < content.Length && content[i + 1] == '\n') i++;
                    row.Add(field.ToString());
                    field.Clear();
                    records.Add(row);
                    row = new List<string>();
                }
                else if (ch == '\n')
                {
                    row.Add(field.ToString());
                    field.Clear();
                    records.Add(row);
                    row = new List<string>();
                }
                else
                {
                    field.Append(ch);
                }
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            records.Add(row);
        }

        return records;
    }

    private static byte[] WriteCsv(string[] headers, List<string[]> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", headers));
        foreach (var r in rows)
            sb.AppendLine(string.Join(",", r.Select(EscapeCsvCell)));

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }

    private static byte[] WriteXlsx(string sheetName, string[] headers, List<string[]> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName);
        for (var c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
        }
        for (var r = 0; r < rows.Count; r++)
        {
            for (var c = 0; c < rows[r].Length; c++)
                ws.Cell(r + 2, c + 1).Value = rows[r][c];
        }
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static string EscapeCsvCell(string? value)
    {
        var s = value ?? "";
        if (s.Contains(',') || s.Contains(';') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    private static string[][] GetSampleRows() => new[]
    {
        new[] { "", "SD", "Matematika SD", "1", "awal_tengah", "Bab 1: Penjumlahan dan Pengurangan", "PG", "Hasil dari 14 + 16 adalah...", "30", "28", "32", "26", "A", "14 + 16 = 30", "100", "", "Penjumlahan bersifat komutatif: 14 + 16 sama dengan 16 + 14." },
        new[] { "", "SD", "IPA SD", "1", "awal_tengah", "Bab 1: Bagian Tubuh Tumbuhan", "BS", "Daun adalah tempat terjadinya fotosintesis.", "Benar", "Salah", "", "", "Benar", "Fotosintesis berlangsung di daun", "100", "", "Klorofil di daun menyerap cahaya Matahari untuk menghasilkan glukosa dan oksigen." },
        new[] { "", "SD", "Matematika SD", "2", "awal_tengah", "Bab 3: Pecahan Sederhana", "ESAI", "Berapakah bentuk desimal dari 1/2?", "", "", "", "", "0,5|0.5|1/2|setengah", "1/2 = 0,5", "150", "", "1/2 merupakan pecahan paling umum dalam pengukuran sehari-hari." }
    };

    private void PurgeOldPreviews()
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-30);
        foreach (var kv in _previews)
        {
            if (kv.Value.CreatedAtUtc < cutoff)
                _previews.TryRemove(kv.Key, out _);
        }
    }
}
