using System.IO.Compression;
using System.Text;
using QuizApp.Api.Data;
using QuizApp.Api.Services;
using SkiaSharp;

namespace QuizApp.Tests;

public class Phase4AdminImportImageTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _tempDbPath;
    private readonly Db _db;
    private readonly ImageService _imageService;
    private readonly ImportExportService _ie;

    public Phase4AdminImportImageTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"quizapp_phase4_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _tempDbPath = Path.Combine(_tempDir, "quiz.db");
        _db = new Db(_tempDbPath);
        Schema.Ensure(_db);
        DatabaseSeeder.Seed(_db);
        _imageService = new ImageService(Path.Combine(_tempDir, "uploads"));
        _ie = new ImportExportService();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void ImageService_ResizesLargePngToJpgMaxWidth600()
    {
        using var ms = new MemoryStream();
        using (var bmp = new SKBitmap(1200, 800))
        using (var img = SKImage.FromBitmap(bmp))
        using (var data = img.Encode(SKEncodedImageFormat.Png, 100))
        {
            data.SaveTo(ms);
        }
        ms.Position = 0;

        var res = _imageService.OptimizeAndSave(ms, "large.png");

        Assert.EndsWith(".jpg", res.ImageUrl);
        Assert.Equal(600, res.Width);
        Assert.Equal(400, res.Height);
        Assert.True(File.Exists(Path.Combine(_imageService.UploadsDir, res.FileName)));
    }

    [Fact]
    public void Import_SemicolonCsv_ValidatesAndCommitsAtomically()
    {
        var csv = "\uFEFFjenjang;mata_pelajaran;semester;periode_semester;bab;tipe_soal;pertanyaan;opsi_a;opsi_b;opsi_c;opsi_d;kunci_jawaban;pembahasan;poin;gambar\n" +
                  "SD;Matematika SD;1;awal_tengah;Bab 1: Penjumlahan dan Pengurangan;PG;Berapa 33 + 11?;44;43;45;42;A;33+11=44;100;\n" +
                  "SD;Matematika SD;1;awal_tengah;Bab 1: Penjumlahan dan Pengurangan;PG;Soal rusak tanpa opsi;;;;;Z;;100;\n";

        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var preview = _ie.BuildPreview(ms, "soal_indo.csv", _db);

        Assert.Equal(2, preview.Rows.Count);
        Assert.True(preview.Rows[0].IsValid);
        Assert.False(preview.Rows[1].IsValid);

        // Mode All-or-Nothing harus menolak jika ada baris error
        var blocked = _ie.CommitPreview(preview.PreviewId, "all_or_nothing", "skip", _db, _imageService);
        Assert.NotNull(blocked.FailureReason);
        Assert.Equal(0, blocked.Inserted);

        // Mode Skip Invalid harus memasukkan 1 baris valid dan melewati 1 baris error
        var committed = _ie.CommitPreview(preview.PreviewId, "skip_invalid", "skip", _db, _imageService);
        Assert.Null(committed.FailureReason);
        Assert.Equal(1, committed.Inserted);
        Assert.Equal(1, committed.Skipped);
    }

    [Fact]
    public void Import_XlsxTemplate_RoundTripsCleanly()
    {
        var xlsxBytes = _ie.GenerateTemplateXlsx();
        Assert.True(xlsxBytes.Length > 1000);

        using var ms = new MemoryStream(xlsxBytes);
        var preview = _ie.BuildPreview(ms, "template_soal.xlsx", _db);

        Assert.Equal(3, preview.Rows.Count);
        Assert.All(preview.Rows, r => Assert.True(r.IsValid, string.Join("; ", r.Errors)));

        var committed = _ie.CommitPreview(preview.PreviewId, "all_or_nothing", "insert_all", _db, _imageService);
        Assert.Null(committed.FailureReason);
        Assert.Equal(3, committed.Inserted);
    }

    [Fact]
    public void Import_ZipWithImage_OptimizesAndLinksImage()
    {
        using var zipMs = new MemoryStream();
        using (var archive = new ZipArchive(zipMs, ZipArchiveMode.Create, leaveOpen: true))
        {
            var csvEntry = archive.CreateEntry("soal.csv");
            using (var sw = new StreamWriter(csvEntry.Open(), Encoding.UTF8))
            {
                sw.WriteLine("jenjang,mata_pelajaran,semester,periode_semester,bab,tipe_soal,pertanyaan,opsi_a,opsi_b,opsi_c,opsi_d,kunci_jawaban,pembahasan,poin,gambar");
                sw.WriteLine("SD,IPA SD,1,tengah_akhir,Bab 2: Hewan dan Makanannya,PG,Gambar hewan apa ini?,Komodo,Harimau,Gajah,Elang,A,Komodo,100,komodo.png");
            }

            var imgEntry = archive.CreateEntry("images/komodo.png");
            using (var imgStream = imgEntry.Open())
            using (var bmp = new SKBitmap(900, 600))
            using (var img = SKImage.FromBitmap(bmp))
            using (var data = img.Encode(SKEncodedImageFormat.Png, 100))
            {
                data.SaveTo(imgStream);
            }
        }
        zipMs.Position = 0;

        var preview = _ie.BuildPreview(zipMs, "paket_gambar.zip", _db);
        Assert.Single(preview.Rows);
        Assert.True(preview.Rows[0].IsValid, string.Join("; ", preview.Rows[0].Errors));

        var committed = _ie.CommitPreview(preview.PreviewId, "all_or_nothing", "insert_all", _db, _imageService);
        Assert.Equal(1, committed.Inserted);

        using var conn = _db.Open();
        var savedUrl = conn.Scalar<string>("SELECT image_url FROM questions WHERE question_text='Gambar hewan apa ini?'");
        Assert.NotNull(savedUrl);
        Assert.StartsWith("/uploads/", savedUrl);
        Assert.EndsWith(".jpg", savedUrl);
    }

    [Theory]
    [InlineData("=SUM(A1:A5)", "'=SUM(A1:A5)")]
    [InlineData("+1+1", "'+1+1")]
    [InlineData("-2+3", "'-2+3")]
    [InlineData("@cmd", "'@cmd")]
    [InlineData("Teks normal", "Teks normal")]
    public void SanitizeFormula_ProtectsAgainstCsvExcelInjection(string input, string expected)
    {
        Assert.Equal(expected, ImportExportService.SanitizeFormula(input));
    }

    [Fact]
    public void SeedCsv_SdKelas1To3_AllRowsValidAndCommitCleanly()
    {
        var csvPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "QuizApp.Api", "Data", "seed_sd_kelas_1_3.csv"));
        Assert.True(File.Exists(csvPath), "File seed_sd_kelas_1_3.csv harus ada.");

        using var fs = File.OpenRead(csvPath);
        var preview = _ie.BuildPreview(fs, "seed_sd_kelas_1_3.csv", _db);

        Assert.Equal(2880, preview.Rows.Count);
        var invalid = preview.Rows.Where(r => !r.IsValid).ToList();
        Assert.True(invalid.Count == 0, string.Join(" | ", invalid.Select(r => $"Baris {r.RowNumber}: {string.Join(", ", r.Errors)}")));

        var commit1 = _ie.CommitPreview(preview.PreviewId, "all_or_nothing", "skip", _db, _imageService);
        Assert.Null(commit1.FailureReason);
        Assert.Equal(2880, commit1.Inserted);

        // Pastikan idempoten saat di-import ulang dengan mode skip
        fs.Position = 0;
        var preview2 = _ie.BuildPreview(fs, "seed_sd_kelas_1_3.csv", _db);
        var commit2 = _ie.CommitPreview(preview2.PreviewId, "all_or_nothing", "skip", _db, _imageService);
        Assert.Equal(0, commit2.Inserted);
        Assert.Equal(2880, commit2.Skipped);

        // Pastikan SEMUA mata pelajaran di database memiliki soal bergambar dan seluruh file /quiz/img/*.jpg ada di disk
        var wwwrootDir = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "QuizApp.Api", "wwwroot"));
        using var conn = _db.Open();
        var missingImgSubjects = conn.Query(
            """
            SELECT s.name
            FROM subjects s
            WHERE (SELECT COUNT(1) FROM questions q WHERE q.subject_id = s.id AND q.image_url LIKE '/quiz/img/%') < 2
            """).Select(r => r.S("name")).ToList();
        Assert.True(missingImgSubjects.Count == 0,
            "Semua mapel harus memiliki minimal 2 soal bergambar. Kurang pada: " + string.Join(", ", missingImgSubjects));

        var distinctImgs = conn.Query(
            "SELECT DISTINCT image_url FROM questions WHERE image_url LIKE '/quiz/img/%'")
            .Select(r => r.S("image_url")).ToList();
        Assert.True(distinctImgs.Count >= 15, $"Minimal 15 gambar unik, aktual: {distinctImgs.Count}");
        foreach (var relUrl in distinctImgs)
        {
            var fullPath = Path.Combine(wwwrootDir, relUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(fullPath), $"File gambar tidak ditemukan di disk: {fullPath}");
            Assert.EndsWith(".jpg", fullPath, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void BankSoal_SditDarulHikmah_All160RowsValidAndReadyForAdmin()
    {
        var csvPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "BankSoal", "bank_soal_sdit_darul_hikmah_20_soal_per_bab.csv"));
        Assert.True(File.Exists(csvPath), $"File {csvPath} harus ada.");

        using var fs = File.OpenRead(csvPath);
        var preview = _ie.BuildPreview(fs, "bank_soal_sdit_darul_hikmah_20_soal_per_bab.csv", _db);

        Assert.Equal(160, preview.Rows.Count);
        var invalid = preview.Rows.Where(r => !r.IsValid).ToList();
        Assert.True(invalid.Count == 0, string.Join(" | ", invalid.Select(r => $"Baris {r.RowNumber}: {string.Join(", ", r.Errors)}")));
    }

    [Fact]
    public void BankSoal_PancasilaDanPlbj_All480RowsValidAndReadyForAdmin()
    {
        var csvPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "BankSoal", "bank_soal_pancasila_dan_plbj_480_soal.csv"));
        Assert.True(File.Exists(csvPath), $"File {csvPath} harus ada.");

        using var fs = File.OpenRead(csvPath);
        var preview = _ie.BuildPreview(fs, "bank_soal_pancasila_dan_plbj_480_soal.csv", _db);

        Assert.Equal(480, preview.Rows.Count);
        var invalid = preview.Rows.Where(r => !r.IsValid).ToList();
        Assert.True(invalid.Count == 0, string.Join(" | ", invalid.Select(r => $"Baris {r.RowNumber}: {string.Join(", ", r.Errors)}")));
    }

    [Fact]
    public void BankSoal_Tambahan4Mapel_All80RowsValidWithExact18Pg2EsaiAndImages()
    {
        var csvPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "BankSoal", "bank_soal_tambahan_arab_senirupa_inggris_pjok_80_soal.csv"));
        Assert.True(File.Exists(csvPath), $"File {csvPath} harus ada.");

        using var fs = File.OpenRead(csvPath);
        var preview = _ie.BuildPreview(fs, "bank_soal_tambahan_arab_senirupa_inggris_pjok_80_soal.csv", _db);

        Assert.Equal(80, preview.Rows.Count);
        var invalid = preview.Rows.Where(r => !r.IsValid).ToList();
        Assert.True(invalid.Count == 0, string.Join(" | ", invalid.Select(r => $"Baris {r.RowNumber}: {string.Join(", ", r.Errors)}")));

        var bySubject = preview.Rows.GroupBy(r => r.SubjectName).ToList();
        Assert.Equal(4, bySubject.Count);
        foreach (var grp in bySubject)
        {
            Assert.Equal(20, grp.Count());
            Assert.Equal(18, grp.Count(r => r.Type == "multiple_choice"));
            Assert.Equal(2, grp.Count(r => r.Type == "essay"));
            var imgCount = grp.Count(r => !string.IsNullOrWhiteSpace(r.ImageRef));
            Assert.InRange(imgCount, 1, 3);
        }

        var commit = _ie.CommitPreview(preview.PreviewId, "all_or_nothing", "skip", _db, _imageService);
        Assert.Null(commit.FailureReason);
        Assert.Equal(80, commit.Inserted);
    }

    [Fact]
    public void BankSoal_Kelas2Lengkap_All1120RowsValidAcross14SubjectsAnd56ChaptersWithImages()
    {
        var csvPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "BankSoal", "bank_soal_sdit_darul_hikmah_kelas_2_lengkap_1120_soal.csv"));
        Assert.True(File.Exists(csvPath), $"File {csvPath} harus ada.");

        using var fs = File.OpenRead(csvPath);
        var preview = _ie.BuildPreview(fs, "bank_soal_sdit_darul_hikmah_kelas_2_lengkap_1120_soal.csv", _db);

        Assert.Equal(1120, preview.Rows.Count);
        var invalid = preview.Rows.Where(r => !r.IsValid).ToList();
        Assert.True(invalid.Count == 0, string.Join(" | ", invalid.Select(r => $"Baris {r.RowNumber}: {string.Join(", ", r.Errors)}")));

        var subjects = preview.Rows.GroupBy(r => r.SubjectName).ToList();
        Assert.Equal(14, subjects.Count);

        var chapters = preview.Rows.GroupBy(r => (r.SubjectName, r.Semester, r.ChapterNumber)).ToList();
        Assert.Equal(56, chapters.Count);
        foreach (var ch in chapters)
        {
            Assert.Equal(20, ch.Count());
            Assert.Equal(18, ch.Count(r => r.Type == "multiple_choice"));
            Assert.Equal(2, ch.Count(r => r.Type == "essay"));
            Assert.True(ch.Count(r => !string.IsNullOrWhiteSpace(r.ImageRef)) >= 1,
                $"Bab {ch.Key.SubjectName} Sem {ch.Key.Semester} Bab {ch.Key.ChapterNumber} harus memiliki minimal 1 soal bergambar.");
        }
    }
}
