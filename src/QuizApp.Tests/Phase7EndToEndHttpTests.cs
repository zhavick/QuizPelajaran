using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;

namespace QuizApp.Tests;

/// <summary>
/// Pengujian End-to-End HTTP nyata terhadap server QuizApp.Api yang sedang berjalan:
/// Memverifikasi onboarding + auto-revert SMP->SD, isolasi mapel Kimia SMA dari SD,
/// pengacakan PG tanpa bocoran kunci, esai Matematika tanpa notasi, bintang, Hall of Fame,
/// serta panel admin & template import/export.
/// </summary>
public class Phase7EndToEndHttpTests : IAsyncLifetime
{
    private readonly string _tempDir;
    private readonly int _port;
    private Process? _server;
    private readonly HttpClient _http;

    public Phase7EndToEndHttpTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"quizapp_e2e_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _port = GetFreePort();
        _http = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri($"http://127.0.0.1:{_port}") };
    }

    public async Task InitializeAsync()
    {
        var apiDll = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..",
            "QuizApp.Api", "bin", "Debug", "net8.0", "QuizApp.Api.dll"));
        var contentRoot = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "QuizApp.Api"));

        var psi = new ProcessStartInfo("dotnet", $"\"{apiDll}\"")
        {
            WorkingDirectory = contentRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{_port}";
        psi.Environment["QuizApp__DatabasePath"] = Path.Combine(_tempDir, "e2e.db");
        psi.Environment["QuizApp__TokenKeyPath"] = Path.Combine(_tempDir, "token.key");

        _server = Process.Start(psi) ?? throw new InvalidOperationException("Gagal menjalankan server QuizApp.Api");

        // Tunggu server siap menerima request (maks 20 detik untuk cold start + auto-seed 2.720 soal)
        for (var i = 0; i < 100; i++)
        {
            try
            {
                var res = await _http.GetAsync("/quiz/api/health");
                if (res.IsSuccessStatusCode) return;
            }
            catch { /* tunggu server boot */ }
            await Task.Delay(200);
        }
        throw new TimeoutException("Server QuizApp.Api tidak merespons dalam 20 detik.");
    }

    public Task DisposeAsync()
    {
        _http.Dispose();
        if (_server != null && !_server.HasExited)
        {
            try { _server.Kill(entireProcessTree: true); } catch { }
            _server.Dispose();
        }
        if (Directory.Exists(_tempDir))
        {
            try { Directory.Delete(_tempDir, recursive: true); } catch { }
        }
        return Task.CompletedTask;
    }

    [Fact]
    public async Task FullUserAndAdminFlow_EndToEnd_PassesAllRequirements()
    {
        // 1. Halaman Game Client (/quiz/) & Admin (/quiz/admin/) dapat diakses HTTP 200
        var quizHtml = await _http.GetStringAsync("/quiz/");
        Assert.Contains("Petualangan Kuis Pintar", quizHtml);

        var adminHtml = await _http.GetStringAsync("/quiz/admin/");
        Assert.Contains("QuizApp Admin", adminHtml);

        // 2. Registrasi wajib dengan dropdown awal "SMP", email, no telp, password
        var regRes = await _http.PostAsJsonAsync("/quiz/api/auth/register", new
        {
            fullName = "Budi E2E",
            phone = "081299988877",
            email = "budi.e2e@sd.sch.id",
            password = "password123",
            educationLevel = "SMP"
        });
        Assert.Equal(HttpStatusCode.OK, regRes.StatusCode);
        var regJson = await regRes.Content.ReadFromJsonAsync<JsonElement>();
        var token = regJson.GetProperty("token").GetString()!;
        Assert.False(regJson.GetProperty("user").GetProperty("profileCompleted").GetBoolean());

        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // 3. Sebelum lengkapi profil sekolah, akses mapel ditolak 403 PROFILE_INCOMPLETE
        var blockedSub = await _http.GetAsync("/quiz/api/subjects");
        Assert.Equal(HttpStatusCode.Forbidden, blockedSub.StatusCode);

        // 4. Lengkapi profil sekolah dengan Kelas 1 -> harus AUTO-REVERT dari SMP kembali ke SD!
        var profRes = await _http.PutAsJsonAsync("/quiz/api/profile/school", new
        {
            schoolName = "SDN 01 Nusantara",
            gradeLevel = 1,
            homeroomTeacher = "Ibu Sari, S.Pd."
        });
        Assert.Equal(HttpStatusCode.OK, profRes.StatusCode);
        var profJson = await profRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(profJson.GetProperty("levelAdjusted").GetBoolean());
        Assert.Equal("SD", profJson.GetProperty("user").GetProperty("educationLevel").GetString());
        Assert.Equal(5, profJson.GetProperty("user").GetProperty("lives").GetProperty("currentLives").GetInt32());

        // 5. Isolasi ketat mapel: akun SD hanya melihat mapel SD, Kimia SMA TIDAK muncul
        var subRes = await _http.GetFromJsonAsync<JsonElement>("/quiz/api/subjects");
        Assert.Equal("SD", subRes.GetProperty("level").GetString());
        var subjectNames = subRes.GetProperty("subjects").EnumerateArray()
            .Select(s => s.GetProperty("name").GetString()!).ToList();
        // Kelas 1 melihat Matematika, Pendidikan Pancasila, PLBJ, Bahasa Arab, Seni Rupa, Bahasa Inggris, PJOK SD Kelas 1
        Assert.Contains("Matematika SD Kelas 1", subjectNames);
        Assert.Contains("Pendidikan Pancasila SD Kelas 1", subjectNames);
        Assert.Contains("Pendidikan Lingkungan dan Budaya Jakarta (PLBJ) SD Kelas 1", subjectNames);
        Assert.Contains("Bahasa Arab SD Kelas 1", subjectNames);
        Assert.Contains("Seni Rupa SD Kelas 1", subjectNames);
        Assert.Contains("Bahasa Inggris SD Kelas 1", subjectNames);
        Assert.Contains("PJOK SD Kelas 1", subjectNames);
        Assert.DoesNotContain("Kimia SMA", subjectNames);
        // Siswa Kelas 1 tidak melihat mapel spesifik Kelas 2 & Kelas 3
        Assert.DoesNotContain(subjectNames, s => s.Contains("Kelas 2") || s.Contains("Kelas 3"));

        // Cek filter Kelas 2: harus menampilkan seluruh 14 mapel Kelas 2 (11 mapel inti + Aqidah Akhlak, Al-Qur'an Hadits, Informatika)
        var k2SubRes = await _http.GetFromJsonAsync<JsonElement>("/quiz/api/subjects?grade=2");
        var k2SubjectNames = k2SubRes.GetProperty("subjects").EnumerateArray()
            .Select(s => s.GetProperty("name").GetString()!).ToList();
        Assert.Equal(14, k2SubjectNames.Count);
        Assert.Contains("Matematika SD Kelas 2", k2SubjectNames);
        Assert.Contains("Bahasa Arab SD Kelas 2", k2SubjectNames);
        Assert.Contains("Seni Rupa SD Kelas 2", k2SubjectNames);
        Assert.Contains("Aqidah Akhlak SD Kelas 2", k2SubjectNames);
        Assert.Contains("Al-Qur'an Hadits SD Kelas 2", k2SubjectNames);
        Assert.Contains("Informatika (TIK) SD Kelas 2", k2SubjectNames);
        Assert.DoesNotContain(k2SubjectNames, s => s.Contains("Kelas 1") || s.Contains("Kelas 3"));

        // Namun jika meminta grade=* (Semua Kelas), mapel kelas lainnya tampil termasuk mapel generik SD
        var allSubRes = await _http.GetFromJsonAsync<JsonElement>("/quiz/api/subjects?grade=*");
        var allSubjectNames = allSubRes.GetProperty("subjects").EnumerateArray()
            .Select(s => s.GetProperty("name").GetString()!).ToList();
        Assert.Contains(allSubjectNames, s => s.Contains("Kelas 2"));
        Assert.Contains("Matematika SD", allSubjectNames);
        Assert.Contains("Pendidikan Pancasila SD", allSubjectNames);
        Assert.Contains("Pendidikan Lingkungan dan Budaya Jakarta (PLBJ) SD", allSubjectNames);
        Assert.Contains("Bahasa Arab SD", allSubjectNames);
        Assert.Contains("Seni Rupa SD", allSubjectNames);
        Assert.Contains("Bahasa Inggris SD", allSubjectNames);
        Assert.Contains("PJOK SD", allSubjectNames);

        var mathSdId = allSubRes.GetProperty("subjects").EnumerateArray()
            .First(s => s.GetProperty("name").GetString() == "Matematika SD")
            .GetProperty("id").GetInt64();

        // 6. Login Admin wajib mengisi username dan password (tidak boleh otomatis / password-only)
        using var adminHttp = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = _http.BaseAddress };
        var adminLoginHtml = await adminHttp.GetStringAsync("/quiz/admin/");
        Assert.Contains("id=\"admin-username\"", adminLoginHtml);
        Assert.Contains("id=\"admin-password\"", adminLoginHtml);
        Assert.DoesNotContain("id=\"admin-username\" value=\"admin\"", adminLoginHtml);

        var adminMissingUser = await adminHttp.PostAsJsonAsync("/quiz/api/admin/login", new { password = "admin123" });
        Assert.Equal(HttpStatusCode.BadRequest, adminMissingUser.StatusCode);

        var adminWrongUser = await adminHttp.PostAsJsonAsync("/quiz/api/admin/login", new { username = "bukanadmin", password = "admin123" });
        Assert.Equal(HttpStatusCode.Unauthorized, adminWrongUser.StatusCode);

        var adminLogin = await adminHttp.PostAsJsonAsync("/quiz/api/admin/login", new { username = "admin", password = "admin123" });
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
        var adminToken = (await adminLogin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        adminHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var allAdminSubs = await adminHttp.GetFromJsonAsync<JsonElement>("/quiz/api/admin/subjects");
        var kimiaId = allAdminSubs.EnumerateArray()
            .First(s => s.GetProperty("name").GetString() == "Kimia SMA")
            .GetProperty("id").GetInt64();

        var forbiddenKimia = await _http.GetAsync($"/quiz/api/chapters?subjectId={kimiaId}");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenKimia.StatusCode);

        // 7. Ambil Bab Semester 2 Matematika SD -> Bab 3 (early_mid: Pecahan Sederhana)
        var chRes = await _http.GetFromJsonAsync<JsonElement>($"/quiz/api/chapters?subjectId={mathSdId}&semester=2");
        var bab3 = chRes.GetProperty("chapters").EnumerateArray()
            .First(c => c.GetProperty("semesterPeriod").GetString() == "early_mid");
        var bab3Id = bab3.GetProperty("id").GetInt64();

        // 8. Mulai Kuis -> pastikan TIDAK ADA answerKey/correctIndex dikirim ke klien
        var playRes = await _http.GetAsync($"/quiz/api/play?subjectId={mathSdId}&chapterId={bab3Id}");
        Assert.Equal(HttpStatusCode.OK, playRes.StatusCode);
        var playRaw = await playRes.Content.ReadAsStringAsync();
        Assert.DoesNotContain("answerKey", playRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("correctIndex", playRaw, StringComparison.OrdinalIgnoreCase);

        var playJson = JsonSerializer.Deserialize<JsonElement>(playRaw);
        var sessionId = playJson.GetProperty("sessionId").GetString()!;
        var questions = playJson.GetProperty("questions").EnumerateArray().ToList();
        Assert.NotEmpty(questions);

        // Pastikan soal bergambar mengembalikan imageUrl dan dapat diakses HTTP 200 image/jpeg (kompatibel iPad 1)
        var imgQuestion = questions.FirstOrDefault(q =>
            q.TryGetProperty("imageUrl", out var iu) && iu.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(iu.GetString()));
        Assert.Equal(JsonValueKind.Object, imgQuestion.ValueKind);
        var imgUrl = imgQuestion.GetProperty("imageUrl").GetString()!;
        Assert.StartsWith("/quiz/img/", imgUrl);
        var imgHttpRes = await _http.GetAsync(imgUrl);
        Assert.Equal(HttpStatusCode.OK, imgHttpRes.StatusCode);
        Assert.Equal("image/jpeg", imgHttpRes.Content.Headers.ContentType?.MediaType);

        // 9. Jawab soal Esai Matematika tanpa notasi ("0,5") -> harus diterima benar!
        var essayQ = questions.First(q => q.GetProperty("type").GetString() == "essay");
        var essayAnsRes = await _http.PostAsJsonAsync("/quiz/api/play/answer", new
        {
            sessionId,
            questionId = essayQ.GetProperty("id").GetInt64(),
            essayAnswer = "0,5"
        });
        Assert.Equal(HttpStatusCode.OK, essayAnsRes.StatusCode);
        var essayAnsJson = await essayAnsRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(essayAnsJson.GetProperty("isCorrect").GetBoolean());
        Assert.True(essayAnsJson.GetProperty("pointsEarned").GetInt32() > 0);

        // 10. Selesaikan Kuis -> peroleh Bintang & Skor, lalu cek Hall of Fame & tombol lanjut sesi berikutnya
        var finRes = await _http.PostAsJsonAsync("/quiz/api/play/finish", new { sessionId });
        Assert.Equal(HttpStatusCode.OK, finRes.StatusCode);
        var finJson = await finRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(finJson.GetProperty("starsEarned").GetInt32() >= 1);
        Assert.True(finJson.GetProperty("totalScore").GetInt32() > 0);

        // Karena Bab 4 pada Matematika SD belum ditempuh, nextChapter harus menunjuk ke Bab 4 pada mapel yang sama
        var next1 = finJson.GetProperty("nextChapter");
        Assert.Equal(JsonValueKind.Object, next1.ValueKind);
        Assert.Equal(mathSdId, next1.GetProperty("subjectId").GetInt64());
        Assert.Equal(4, next1.GetProperty("chapterNumber").GetInt32());

        // Lanjutkan menuntaskan seluruh bab tersisa di Matematika SD (Bab 4, Bab 1, Bab 2) melalui nextChapter
        var currentNext = next1;
        var safetySteps = 0;
        while (currentNext.ValueKind == JsonValueKind.Object && safetySteps < 10)
        {
            safetySteps++;
            var nextSubId = currentNext.GetProperty("subjectId").GetInt64();
            var nextChId = currentNext.GetProperty("chapterId").GetInt64();
            Assert.Equal(mathSdId, nextSubId);

            var nextPlayRes = await _http.GetAsync($"/quiz/api/play?subjectId={nextSubId}&chapterId={nextChId}");
            Assert.Equal(HttpStatusCode.OK, nextPlayRes.StatusCode);
            var nextPlayJson = await nextPlayRes.Content.ReadFromJsonAsync<JsonElement>();
            var nextSessionId = nextPlayJson.GetProperty("sessionId").GetString()!;

            var nextFinRes = await _http.PostAsJsonAsync("/quiz/api/play/finish", new { sessionId = nextSessionId });
            Assert.Equal(HttpStatusCode.OK, nextFinRes.StatusCode);
            var nextFinJson = await nextFinRes.Content.ReadFromJsonAsync<JsonElement>();
            currentNext = nextFinJson.GetProperty("nextChapter");
        }

        // Total 5 bab tersisa (Bab 4, Bab 6, Bab 1, Bab 2, Bab 5) berhasil ditempuh, dan setelah semua tuntas nextChapter harus null
        Assert.Equal(5, safetySteps);
        Assert.Equal(JsonValueKind.Null, currentNext.ValueKind);

        // Jika siswa mengulang Bab 3 saat seluruh bab Matematika SD sudah selesai, nextChapter tetap null (tombol tidak tampil)
        var replayRes = await _http.GetAsync($"/quiz/api/play?subjectId={mathSdId}&chapterId={bab3Id}");
        Assert.Equal(HttpStatusCode.OK, replayRes.StatusCode);
        var replaySessionId = (await replayRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetString()!;
        var replayFinRes = await _http.PostAsJsonAsync("/quiz/api/play/finish", new { sessionId = replaySessionId });
        Assert.Equal(HttpStatusCode.OK, replayFinRes.StatusCode);
        var replayFinJson = await replayFinRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, replayFinJson.GetProperty("nextChapter").ValueKind);

        var hofJson = await _http.GetFromJsonAsync<JsonElement>("/quiz/api/hall-of-fame?scope=level");
        Assert.Equal(1, hofJson.GetProperty("myRank").GetInt32());
        Assert.Contains(
            hofJson.GetProperty("entries").EnumerateArray(),
            e => e.GetProperty("fullName").GetString() == "Budi E2E");

        // 11. Admin unduh template .xlsx & export siswa .csv (Modul 4: Import & Export)
        var tplRes = await adminHttp.GetAsync("/quiz/api/admin/import/template?format=xlsx");
        Assert.Equal(HttpStatusCode.OK, tplRes.StatusCode);
        var expRes = await adminHttp.GetAsync("/quiz/api/admin/export?type=students&format=csv");
        Assert.Equal(HttpStatusCode.OK, expRes.StatusCode);
        var expCsv = await expRes.Content.ReadAsStringAsync();
        Assert.Contains("Budi E2E", expCsv);

        // 12. Verifikasi 6 Modul Admin End-to-End
        // 12a. Modul 1: Pengelolaan User (Create -> Update -> Reset Password -> Delete)
        var createUserRes = await adminHttp.PostAsJsonAsync("/quiz/api/admin/users", new
        {
            fullName = "Aisyah AdminTest",
            email = "aisyah.admintest@example.com",
            phone = "081299988877",
            password = "password123",
            educationLevel = "SD",
            gradeLevel = 2,
            schoolName = "SDIT Darul Hikmah",
            homeroomTeacher = "Ustadzah Hana"
        });
        Assert.Equal(HttpStatusCode.OK, createUserRes.StatusCode);
        var newUserId = (await createUserRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();

        var updUserRes = await adminHttp.PutAsJsonAsync($"/quiz/api/admin/users/{newUserId}", new
        {
            fullName = "Aisyah AdminTest Updated",
            email = "aisyah.admintest@example.com",
            phone = "081299988877",
            educationLevel = "SD",
            gradeLevel = 2,
            schoolName = "SDIT Darul Hikmah",
            homeroomTeacher = "Ustadzah Hana",
            profileCompleted = true
        });
        Assert.Equal(HttpStatusCode.OK, updUserRes.StatusCode);

        var resetPwdRes = await adminHttp.PostAsJsonAsync($"/quiz/api/admin/users/{newUserId}/reset-password", new { newPassword = "newpass123" });
        Assert.Equal(HttpStatusCode.OK, resetPwdRes.StatusCode);

        var delUserRes = await adminHttp.DeleteAsync($"/quiz/api/admin/users/{newUserId}");
        Assert.Equal(HttpStatusCode.OK, delUserRes.StatusCode);

        // 12b. Modul 5: Master Data Quiz (Category CRUD + Subject/Chapter Update)
        var createCatRes = await adminHttp.PostAsJsonAsync("/quiz/api/admin/categories", new { name = "TK", sortOrder = 0 });
        Assert.Equal(HttpStatusCode.OK, createCatRes.StatusCode);
        var catId = (await createCatRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        var updCatRes = await adminHttp.PutAsJsonAsync($"/quiz/api/admin/categories/{catId}", new { name = "PAUD", sortOrder = 0 });
        Assert.Equal(HttpStatusCode.OK, updCatRes.StatusCode);
        var delCatRes = await adminHttp.DeleteAsync($"/quiz/api/admin/categories/{catId}");
        Assert.Equal(HttpStatusCode.OK, delCatRes.StatusCode);

        // 12c. Modul 6: Bank Soal Data Quiz (Create -> Edit -> Gallery -> Delete)
        var galleryRes = await adminHttp.GetFromJsonAsync<JsonElement>("/quiz/api/admin/images");
        Assert.True(galleryRes.GetArrayLength() >= 35);

        var createQRes = await adminHttp.PostAsJsonAsync("/quiz/api/admin/questions", new
        {
            subjectId = mathSdId,
            chapterId = bab3Id,
            type = "multiple_choice",
            questionText = "Soal Admin CRUD E2E: 1 + 1 = ?",
            imageUrl = "/quiz/img/math_bangun_datar.jpg",
            options = new[] { "2", "3", "4", "5" },
            answerKey = "0",
            sampleAnswer = "1 + 1 = 2",
            points = 100
        });
        Assert.Equal(HttpStatusCode.OK, createQRes.StatusCode);
        var createdQId = (await createQRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        var updQRes = await adminHttp.PutAsJsonAsync($"/quiz/api/admin/questions/{createdQId}", new
        {
            subjectId = mathSdId,
            chapterId = bab3Id,
            type = "multiple_choice",
            questionText = "Soal Admin CRUD E2E Edited: 2 + 2 = ?",
            imageUrl = "/quiz/img/math_bangun_datar.jpg",
            options = new[] { "4", "3", "5", "6" },
            answerKey = "0",
            sampleAnswer = "2 + 2 = 4",
            points = 100
        });
        Assert.Equal(HttpStatusCode.OK, updQRes.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminHttp.DeleteAsync($"/quiz/api/admin/questions/{createdQId}")).StatusCode);

        // 12d. Modul 3: Konfigurasi Aplikasi (tutup pendaftaran -> cek ditolak 403 -> buka lagi -> ubah password admin)
        var settingsJson = await adminHttp.GetFromJsonAsync<JsonElement>("/quiz/api/admin/settings");
        Assert.True(settingsJson.GetProperty("settings").GetArrayLength() >= 8);

        var closeRegRes = await adminHttp.PutAsJsonAsync("/quiz/api/admin/settings", new
        {
            settings = new Dictionary<string, string> { ["allow_registration"] = "false" }
        });
        Assert.Equal(HttpStatusCode.OK, closeRegRes.StatusCode);

        var blockedRegRes = await _http.PostAsJsonAsync("/quiz/api/auth/register", new
        {
            fullName = "Siswa Tertolak",
            phone = "081200001111",
            email = "tertolak@example.com",
            password = "password123",
            educationLevel = "SD"
        });
        Assert.Equal(HttpStatusCode.Forbidden, blockedRegRes.StatusCode);

        await adminHttp.PutAsJsonAsync("/quiz/api/admin/settings", new
        {
            settings = new Dictionary<string, string> { ["allow_registration"] = "true" }
        });

        // 12e. Modul 2: Audit Trail (daftar log tercatat, statistik chart & export CSV berhasil)
        var auditList = await adminHttp.GetFromJsonAsync<JsonElement>("/quiz/api/admin/audit-logs?limit=50");
        Assert.True(auditList.GetArrayLength() >= 5);
        var auditStats = await adminHttp.GetFromJsonAsync<JsonElement>("/quiz/api/admin/audit-logs/stats");
        Assert.True(auditStats.GetProperty("total").GetInt64() >= 5);
        Assert.True(auditStats.GetProperty("byModule").GetArrayLength() >= 2);
        Assert.True(auditStats.GetProperty("byAction").GetArrayLength() >= 2);
        Assert.True(auditStats.GetProperty("byDate").GetArrayLength() >= 1);

        var auditExportRes = await adminHttp.GetAsync("/quiz/api/admin/audit-logs/export");
        Assert.Equal(HttpStatusCode.OK, auditExportRes.StatusCode);
        var auditCsv = await auditExportRes.Content.ReadAsStringAsync();
        Assert.Contains("waktu_utc,aktor,modul,aksi", auditCsv);

        // 12f. Statistik Modul Database pada Overview & Endpoint Khusus
        var ovAdmin = await adminHttp.GetFromJsonAsync<JsonElement>("/quiz/api/admin/overview");
        var dbStats = ovAdmin.GetProperty("databaseStats");
        Assert.Equal("SQLite", dbStats.GetProperty("engine").GetString());
        Assert.Equal(10, dbStats.GetProperty("totalTables").GetInt32());
        Assert.Equal(10, dbStats.GetProperty("tables").GetArrayLength());
        Assert.True(dbStats.GetProperty("totalRows").GetInt64() > 0);
        var dbStatsStandalone = await adminHttp.GetFromJsonAsync<JsonElement>("/quiz/api/admin/database/stats");
        Assert.Equal(10, dbStatsStandalone.GetProperty("totalTables").GetInt32());

        // 12g. Halaman HTML Admin memiliki ke-6 modul navigasi, chart audit, DB stats, TabPage Master Data & pagination universal
        var adminPageHtml = await _http.GetStringAsync("/quiz/admin/");
        Assert.Contains("data-tab=\"users\"", adminPageHtml);
        Assert.Contains("data-tab=\"audit\"", adminPageHtml);
        Assert.Contains("data-tab=\"settings\"", adminPageHtml);
        Assert.Contains("data-tab=\"import\"", adminPageHtml);
        Assert.Contains("data-tab=\"master\"", adminPageHtml);
        Assert.Contains("data-tab=\"questions\"", adminPageHtml);

        Assert.Contains("id=\"chart-audit-module\"", adminPageHtml);
        Assert.Contains("id=\"chart-audit-action\"", adminPageHtml);
        Assert.Contains("id=\"chart-audit-daily\"", adminPageHtml);
        Assert.Contains("id=\"tbody-db-tables\"", adminPageHtml);
        Assert.Contains("data-master-tab=\"subjects\"", adminPageHtml);
        Assert.Contains("data-master-tab=\"chapters\"", adminPageHtml);
        Assert.Contains("data-master-tab=\"categories\"", adminPageHtml);
        Assert.Contains("id=\"cfg-umum_show_topics\"", adminPageHtml);
        Assert.Contains("id=\"cfg-umum_question_count\"", adminPageHtml);
        Assert.Contains("id=\"cfg-umum_time_limit_seconds\"", adminPageHtml);
        Assert.Contains("id=\"cfg-umum_time_limit_50_seconds\"", adminPageHtml);
        Assert.Contains("id=\"cfg-umum_time_limit_70_seconds\"", adminPageHtml);
        Assert.Contains("id=\"cfg-umum_difficulty\"", adminPageHtml);
        Assert.Contains("id=\"cfg-umum_allow_essay\"", adminPageHtml);
        Assert.Contains("id=\"cfg-umum_advance_threshold_percent\"", adminPageHtml);
        Assert.Contains("id=\"cfg-umum_expert_threshold_percent\"", adminPageHtml);
        foreach (var pgId in new[] { "pg-db-tables", "pg-ov-audits", "pg-users", "pg-audit", "pg-import-preview", "pg-subjects", "pg-chapters", "pg-categories", "pg-questions" })
        {
            Assert.Contains($"id=\"{pgId}\"", adminPageHtml);
        }

        // 13. Alur Ilmu Umum (UMUM): daftar langsung aktif -> Dashboard Aturan, Statistik & 6 Kategori (240 soal)
        var regUmumRes = await _http.PostAsJsonAsync("/quiz/api/auth/register", new
        {
            fullName = "Peserta Ilmu Umum",
            phone = "081900001234",
            email = "umum.e2e@example.com",
            password = "password123",
            educationLevel = "UMUM",
            gradeLevel = 0
        });
        Assert.Equal(HttpStatusCode.OK, regUmumRes.StatusCode);
        var regUmumJson = await regUmumRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(regUmumJson.GetProperty("user").GetProperty("profileCompleted").GetBoolean());
        var umumToken = regUmumJson.GetProperty("token").GetString()!;

        using var umumHttp = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = _http.BaseAddress };
        umumHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", umumToken);

        var umumDash = await umumHttp.GetFromJsonAsync<JsonElement>("/quiz/api/subjects?grade=0");
        Assert.Equal("UMUM", umumDash.GetProperty("level").GetString());
        var umumSubjects = umumDash.GetProperty("subjects");
        Assert.Equal(7, umumSubjects.GetArrayLength());
        foreach (var us in umumSubjects.EnumerateArray())
        {
            var isCerdasCermat = us.GetProperty("name").GetString() == "Cerdas Cermat Pengetahuan Umum";
            Assert.Equal(isCerdasCermat ? 14 : 11, us.GetProperty("totalChapters").GetInt32());
        }
        // Verifikasi total soal Ilmu Umum (1.200 + 277 Cerdas Cermat + 160 Kontemporer = 1.637) serta peningkatan SMP & SMA (+120 masing-masing)
        var adminUmumSubjects = await adminHttp.GetFromJsonAsync<JsonElement>("/quiz/api/admin/subjects");
        var expectedUmumCounts = new Dictionary<string, int>
        {
            ["Literasi Digital, AI & Teknologi"] = 230,
            ["Pengetahuan Umum Nusantara & Dunia"] = 225,
            ["Sains Populer & Antariksa"] = 225,
            ["Sejarah & Geografi Dunia"] = 225,
            ["Logika, Numerasi & Penalaran (TPA)"] = 225,
            ["Wawasan Kebangsaan & Kewarganegaraan (TWK)"] = 215,
            ["Cerdas Cermat Pengetahuan Umum"] = 292
        };
        var umumCountCheck = adminUmumSubjects.EnumerateArray()
            .Where(s => s.GetProperty("categoryName").GetString() == "UMUM")
            .ToList();
        Assert.Equal(7, umumCountCheck.Count);
        foreach (var s in umumCountCheck)
        {
            var subName = s.GetProperty("name").GetString()!;
            Assert.Equal(expectedUmumCounts[subName], s.GetProperty("questionCount").GetInt32());
        }
        var smpTotalQ = adminUmumSubjects.EnumerateArray()
            .Where(s => s.GetProperty("categoryName").GetString() == "SMP")
            .Sum(s => s.GetProperty("questionCount").GetInt32());
        var smaTotalQ = adminUmumSubjects.EnumerateArray()
            .Where(s => s.GetProperty("categoryName").GetString() == "SMA")
            .Sum(s => s.GetProperty("questionCount").GetInt32());
        Assert.True(smpTotalQ >= 192, $"Total soal SMP harus >= 192 (72 + 120), aktual: {smpTotalQ}");
        Assert.True(smaTotalQ >= 192, $"Total soal SMA harus >= 192 (72 + 120), aktual: {smaTotalQ}");

        Assert.True(umumDash.GetProperty("rules").GetProperty("items").GetArrayLength() >= 3);
        Assert.Equal(30, umumDash.GetProperty("rules").GetProperty("umumPolicy").GetProperty("questionCount").GetInt32());
        Assert.False(umumDash.GetProperty("rules").GetProperty("umumPolicy").GetProperty("showTopics").GetBoolean());
        Assert.Equal(300, umumDash.GetProperty("rules").GetProperty("umumPolicy").GetProperty("timeLimitSeconds").GetInt32());
        Assert.Equal(300, umumDash.GetProperty("rules").GetProperty("umumPolicy").GetProperty("timeLimit30Seconds").GetInt32());
        Assert.Equal(480, umumDash.GetProperty("rules").GetProperty("umumPolicy").GetProperty("timeLimit50Seconds").GetInt32());
        Assert.Equal(720, umumDash.GetProperty("rules").GetProperty("umumPolicy").GetProperty("timeLimit70Seconds").GetInt32());
        Assert.Equal("professional", umumDash.GetProperty("rules").GetProperty("umumPolicy").GetProperty("difficulty").GetString());
        Assert.False(umumDash.GetProperty("rules").GetProperty("umumPolicy").GetProperty("allowEssay").GetBoolean());
        Assert.Equal(98, umumDash.GetProperty("rules").GetProperty("umumPolicy").GetProperty("expertThresholdPercent").GetInt32());
        Assert.Equal("Beginner Pro", umumDash.GetProperty("proTier").GetProperty("currentTier").GetString());
        Assert.Equal("Advance Pro", umumDash.GetProperty("proTier").GetProperty("nextTier").GetString());
        Assert.Equal(1637, umumDash.GetProperty("proTier").GetProperty("totalUmumQuestions").GetInt64());
        Assert.Equal(0, umumDash.GetProperty("userStats").GetProperty("totalPlays").GetInt64());

        // 13b. Mode 1 Topik Umum (showTopics = false): user pilih 30 (1x), 50 (2x), dan 70 (3x) soal PG acak penuh dari kategori!
        var firstUmumSubId = umumSubjects[0].GetProperty("id").GetInt64();
        var umumPlay30 = await umumHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/play?subjectId={firstUmumSubId}&chapterId=0&questionCount=30");
        Assert.Equal(30, umumPlay30.GetProperty("questions").GetArrayLength());
        Assert.Equal(1, umumPlay30.GetProperty("starMultiplier").GetInt32());
        Assert.Equal(3, umumPlay30.GetProperty("maxStars").GetInt32());
        Assert.Equal(300, umumPlay30.GetProperty("timeLimitSeconds").GetInt32());
        Assert.Equal("professional", umumPlay30.GetProperty("difficulty").GetString());
        Assert.False(umumPlay30.GetProperty("showTopics").GetBoolean());
        Assert.All(umumPlay30.GetProperty("questions").EnumerateArray(), q => Assert.Equal("multiple_choice", q.GetProperty("type").GetString()));

        var umumPlay50 = await umumHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/play?subjectId={firstUmumSubId}&chapterId=0&questionCount=50");
        Assert.Equal(50, umumPlay50.GetProperty("questions").GetArrayLength());
        Assert.Equal(2, umumPlay50.GetProperty("starMultiplier").GetInt32());
        Assert.Equal(6, umumPlay50.GetProperty("maxStars").GetInt32());
        Assert.Equal(480, umumPlay50.GetProperty("timeLimitSeconds").GetInt32());

        var umumPlay70 = await umumHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/play?subjectId={firstUmumSubId}&chapterId=0&questionCount=70");
        Assert.Equal(70, umumPlay70.GetProperty("questions").GetArrayLength());
        Assert.Equal(3, umumPlay70.GetProperty("starMultiplier").GetInt32());
        Assert.Equal(9, umumPlay70.GetProperty("maxStars").GetInt32());
        Assert.Equal(720, umumPlay70.GetProperty("timeLimitSeconds").GetInt32());

        // 13c. Aktifkan showTopics = true & ubah kebijakan Admin (7 menit, sulit, tanpa potong nyawa) -> bahasan kuis spesifik pada topik terpilih!
        var updUmumPolicy = await adminHttp.PutAsJsonAsync("/quiz/api/admin/settings", new
        {
            settings = new Dictionary<string, string>
            {
                ["umum_show_topics"] = "true",
                ["umum_question_count"] = "50",
                ["umum_time_limit_seconds"] = "420",
                ["umum_time_limit_50_seconds"] = "540",
                ["umum_time_limit_70_seconds"] = "900",
                ["umum_difficulty"] = "sulit",
                ["umum_deduct_life_on_wrong"] = "false"
            }
        });
        Assert.Equal(HttpStatusCode.OK, updUmumPolicy.StatusCode);

        var umumChapters = await umumHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/chapters?subjectId={firstUmumSubId}");
        var specificChapterId = umumChapters.GetProperty("chapters")[0].GetProperty("id").GetInt64();
        var umumPlaySpecific = await umumHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/play?subjectId={firstUmumSubId}&chapterId={specificChapterId}&questionCount=30");
        Assert.True(umumPlaySpecific.GetProperty("showTopics").GetBoolean());
        Assert.Equal(20, umumPlaySpecific.GetProperty("questions").GetArrayLength()); // Spesifik 20 PG dari topik terpilih (tidak dicampur topik lain)
        Assert.Equal(420, umumPlaySpecific.GetProperty("timeLimitSeconds").GetInt32());
        Assert.Equal("sulit", umumPlaySpecific.GetProperty("difficulty").GetString());
        Assert.False(umumPlaySpecific.GetProperty("deductLifeOnWrong").GetBoolean());

        var umumPlay50Custom = await umumHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/play?subjectId={firstUmumSubId}&chapterId={specificChapterId}&questionCount=50");
        Assert.Equal(540, umumPlay50Custom.GetProperty("timeLimitSeconds").GetInt32());

        var umumPlay70Custom = await umumHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/play?subjectId={firstUmumSubId}&chapterId={specificChapterId}&questionCount=70");
        Assert.Equal(900, umumPlay70Custom.GetProperty("timeLimitSeconds").GetInt32());

        // Kembalikan kebijakan default
        await adminHttp.PutAsJsonAsync("/quiz/api/admin/settings", new
        {
            settings = new Dictionary<string, string>
            {
                ["umum_show_topics"] = "false",
                ["umum_question_count"] = "30",
                ["umum_time_limit_seconds"] = "300",
                ["umum_time_limit_50_seconds"] = "480",
                ["umum_time_limit_70_seconds"] = "720",
                ["umum_difficulty"] = "professional",
                ["umum_deduct_life_on_wrong"] = "true"
            }
        });

        // Halaman klien game memiliki 2 pilihan awal (UMUM vs Sekolah), Dashboard Ilmu Umum, Pro Tier, Pilihan 30/50/70, Timer HUD, dan Form Kelulusan
        var gameHtml = await _http.GetStringAsync("/quiz/");
        Assert.Contains("id=\"mode-choice-panel\"", gameHtml);
        Assert.Contains("id=\"view-umum-dashboard\"", gameHtml);
        Assert.Contains("id=\"umum-policy-strip\"", gameHtml);
        Assert.Contains("id=\"umum-tier-box\"", gameHtml);
        Assert.Contains("id=\"btn-qc-30\"", gameHtml);
        Assert.Contains("id=\"btn-qc-50\"", gameHtml);
        Assert.Contains("id=\"btn-qc-70\"", gameHtml);
        Assert.Contains("id=\"hud-timer\"", gameHtml);
        Assert.Contains("id=\"result-tier-promo\"", gameHtml);
        Assert.Contains("id=\"view-graduate\"", gameHtml);
        Assert.Contains("id=\"reg-password-confirm\"", gameHtml);
        Assert.Contains("id=\"brand-app-badge\"", gameHtml);
        Assert.Contains("id=\"welcome-app-title\"", gameHtml);
        Assert.Contains("id=\"menu-grade-filter-wrap\" class=\"hidden\"", gameHtml);
        Assert.Contains("id=\"tab-sem-final\"", gameHtml);
        Assert.Contains("id=\"sem-btn-final\"", gameHtml);

        // 14. Informasi Kelulusan & Kenaikan Jenjang Otomatis (SD Kelas 6 -> SMP Kelas 7 -> ... -> SMA Kelas 12 -> UMUM)
        // 14a. Uji validasi Confirm Password (ketidakcocokan harus ditolak 400 BadRequest)
        var regMismatchRes = await _http.PostAsJsonAsync("/quiz/api/auth/register", new
        {
            fullName = "Raka Salah Konfirmasi",
            phone = "081900009999",
            email = "raka.mismatch@example.com",
            password = "password123",
            confirmPassword = "password999",
            educationLevel = "SD",
            gradeLevel = 6
        });
        Assert.Equal(HttpStatusCode.BadRequest, regMismatchRes.StatusCode);

        var regGradRes = await _http.PostAsJsonAsync("/quiz/api/auth/register", new
        {
            fullName = "Raka Lulus SD",
            phone = "081900009876",
            email = "raka.lulus@example.com",
            password = "password123",
            confirmPassword = "password123",
            educationLevel = "SD",
            gradeLevel = 6
        });
        Assert.Equal(HttpStatusCode.OK, regGradRes.StatusCode);
        var gradToken = (await regGradRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

        using var gradHttp = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = _http.BaseAddress };
        gradHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", gradToken);

        var profGradRes = await gradHttp.PutAsJsonAsync("/quiz/api/profile/school", new
        {
            schoolName = "SDIT Darul Hikmah",
            gradeLevel = 6,
            homeroomTeacher = "Pak Ahmad"
        });
        Assert.Equal(HttpStatusCode.OK, profGradRes.StatusCode);

        // Laporkan kelulusan SD Kelas 6 -> otomatis naik ke SMP Kelas 7!
        var promoteRes = await gradHttp.PostAsJsonAsync("/quiz/api/profile/graduate", new
        {
            academicYear = "2025/2026",
            note = "Lulus Ujian Akhir SDIT Darul Hikmah",
            newSchoolName = "SMPIT Darul Hikmah",
            newHomeroomTeacher = "Ibu Sari"
        });
        Assert.Equal(HttpStatusCode.OK, promoteRes.StatusCode);
        var promoteJson = await promoteRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("SD", promoteJson.GetProperty("previousLevel").GetString());
        Assert.Equal(6, promoteJson.GetProperty("previousGrade").GetInt32());
        Assert.Equal("SMP", promoteJson.GetProperty("newLevel").GetString());
        Assert.Equal(7, promoteJson.GetProperty("newGrade").GetInt32());
        Assert.True(promoteJson.GetProperty("changedLevel").GetBoolean());
        Assert.Equal("SMP", promoteJson.GetProperty("user").GetProperty("educationLevel").GetString());
        Assert.Equal(7, promoteJson.GetProperty("user").GetProperty("gradeLevel").GetInt32());
        Assert.Equal(1, promoteJson.GetProperty("graduationHistory").GetArrayLength());

        // Verifikasi kini siswa dapat mengakses daftar mapel SMP
        var smpSubjects = await gradHttp.GetFromJsonAsync<JsonElement>("/quiz/api/subjects?grade=7");
        Assert.Equal("SMP", smpSubjects.GetProperty("level").GetString());
        Assert.True(smpSubjects.GetProperty("subjects").GetArrayLength() >= 1);

        // 15. Ujian Akhir (Rangkuman acak Semester 1 Ganjil + Semester 2 Genap untuk siswa)
        var firstSmpSubId = smpSubjects.GetProperty("subjects")[0].GetProperty("id").GetInt64();
        var finalExamRes = await gradHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/play?subjectId={firstSmpSubId}&chapterId=0&mode=final_exam");
        Assert.True(finalExamRes.GetProperty("isFinalExam").GetBoolean());
        var finalSemesters = finalExamRes.GetProperty("semestersIncluded").EnumerateArray().Select(x => x.GetInt32()).ToList();
        Assert.Contains(1, finalSemesters);
        Assert.Contains(2, finalSemesters);
        Assert.True(finalExamRes.GetProperty("questions").GetArrayLength() >= 4);

        var finalFinishRes = await gradHttp.PostAsJsonAsync("/quiz/api/play/finish", new
        {
            sessionId = finalExamRes.GetProperty("sessionId").GetString()
        });
        Assert.Equal(HttpStatusCode.OK, finalFinishRes.StatusCode);
        var finalFinishJson = await finalFinishRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(finalFinishJson.GetProperty("isFinalExam").GetBoolean());

        // 16. Konfigurasi Nama Aplikasi Dinamis (Admin -> Public Config)
        var pubBefore = await _http.GetFromJsonAsync<JsonElement>("/quiz/api/config/public");
        var origAppName = pubBefore.GetProperty("appName").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(origAppName));

        var updAppName = await adminHttp.PutAsJsonAsync("/quiz/api/admin/settings", new
        {
            settings = new Dictionary<string, string>
            {
                ["app_name"] = "Akademi Cerdas Nusantara"
            }
        });
        Assert.Equal(HttpStatusCode.OK, updAppName.StatusCode);

        var pubAfter = await _http.GetFromJsonAsync<JsonElement>("/quiz/api/config/public");
        Assert.Equal("Akademi Cerdas Nusantara", pubAfter.GetProperty("appName").GetString());

        // Kembalikan nama aplikasi semula
        await adminHttp.PutAsJsonAsync("/quiz/api/admin/settings", new
        {
            settings = new Dictionary<string, string>
            {
                ["app_name"] = origAppName
            }
        });
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
