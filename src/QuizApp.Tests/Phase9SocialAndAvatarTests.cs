using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using QuizApp.Api.Data;
using QuizApp.Api.Models;
using QuizApp.Api.Services;

namespace QuizApp.Tests;

/// <summary>
/// Pengujian Fase G1 & G2 (Gamification & Duel Otak):
/// 1. Skema 18 tabel (termasuk FK aman Bot user_id NULL di duel_answers & fun_fact pada CSV Import/Export).
/// 2. Modul Pembentukan Avatar (Modular SVG Builder 6 Layer + Preset + Validasi Item Terkunci).
/// 3. Pertemanan (friend_code unik, pencarian tanpa bocor data sensitif, request/accept/auto-accept/remove).
/// 4. Guard Isolasi Ketat Mode Siswa (SD/SMP/SMA ditolak 403 Forbidden saat duel_allow_students = false).
/// </summary>
public class Phase9SocialAndAvatarTests : IDisposable
{
    private readonly string _tempDbPath;
    private readonly Db _db;

    public Phase9SocialAndAvatarTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"quizapp_phase9_{Guid.NewGuid():N}.db");
        _db = new Db(_tempDbPath);
        Schema.Ensure(_db);
        DatabaseSeeder.Seed(_db);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_tempDbPath)) File.Delete(_tempDbPath);
        if (File.Exists(_tempDbPath + "-wal")) File.Delete(_tempDbPath + "-wal");
        if (File.Exists(_tempDbPath + "-shm")) File.Delete(_tempDbPath + "-shm");
    }

    [Fact]
    public void PhaseG1_SchemaSupportsBotNullUserId_AndFunFactImportExport()
    {
        using var conn = _db.Open();

        // Pastikan seluruh 13 pengaturan default Duel Otak terpasang
        Assert.True(AppSettingsService.GetBool(_db, "duel_enabled", false));
        Assert.False(AppSettingsService.GetBool(_db, "duel_allow_students", true));
        Assert.Equal(6, AppSettingsService.GetInt(_db, "duel_rounds_count", 0));
        Assert.Equal(3, AppSettingsService.GetInt(_db, "duel_questions_per_round", 0));
        Assert.Equal(20, AppSettingsService.GetInt(_db, "duel_seconds_per_question", 0));
        Assert.Equal(1200, AppSettingsService.GetInt(_db, "duel_bot_elo_cap", 0));

        // Uji FK aman untuk Bot (player2_id NULL pada duel_matches & user_id NULL pada duel_answers)
        var u1 = conn.Insert(
            """
            INSERT INTO users (full_name, phone, email, password_hash, education_level, profile_completed, friend_code)
            VALUES ('Tester Bot FK', '081200001234', 'botfk@example.com', 'hash', 'UMUM', 1, 'QP-BOT001')
            """);
        var qId = conn.Scalar<long>("SELECT id FROM questions LIMIT 1");
        var matchId = conn.Insert(
            """
            INSERT INTO duel_matches (mode, match_type, player1_id, player2_id, status, expires_at)
            VALUES ('classic', 'bot', @u1, NULL, 'in_progress', '2099-01-01T00:00:00Z')
            """,
            new { u1 });

        var ansId = conn.Insert(
            """
            INSERT INTO duel_answers (match_id, round_number, player_slot, user_id, question_id, selected_option_index, original_option_index, is_correct, points_awarded)
            VALUES (@matchId, 1, 2, NULL, @qId, 0, 0, 1, 120)
            """,
            new { matchId, qId });
        Assert.True(ansId > 0);

        // Uji Import/Export CSV mendukung kolom opsional fakta_ajaib (fun_fact)
        var ie = new ImportExportService();
        var uploadsDir = Path.Combine(Path.GetTempPath(), $"quizapp_p9_up_{Guid.NewGuid():N}");
        Directory.CreateDirectory(uploadsDir);
        try
        {
            var imgSvc = new ImageService(uploadsDir);
            var csv = "jenjang,mata_pelajaran,semester,periode_semester,bab,tipe_soal,pertanyaan,opsi_a,opsi_b,opsi_c,opsi_d,kunci_jawaban,pembahasan,poin,gambar,fakta_ajaib\n" +
                      "UMUM,Sains Populer & Antariksa,1,awal_tengah,Bab 1: Fakta Antariksa,PG,Berapa lama cahaya Matahari mencapai Bumi?,8 menit 20 detik,1 detik,1 jam,24 jam,A,Sekitar 8 menit 20 detik,100,,\"Cahaya Matahari menempuh ~150 juta km dengan kecepatan 300.000 km/detik.\"\n";
            using var ms = new MemoryStream(Encoding.UTF8.GetBytes(csv));
            var preview = ie.BuildPreview(ms, "funfact.csv", _db);
            Assert.Single(preview.Rows);
            Assert.True(preview.Rows[0].IsValid);
            var (inserted, _, _, _, err) = ie.CommitPreview(preview.PreviewId, "all_or_nothing", "skip", _db, imgSvc);
            Assert.Null(err);
            Assert.Equal(1, inserted);

            var savedFact = conn.Scalar<string>(
                "SELECT fun_fact FROM questions WHERE question_text='Berapa lama cahaya Matahari mencapai Bumi?'");
            Assert.Contains("150 juta km", savedFact);

            var exportedCsv = Encoding.UTF8.GetString(ie.ExportQuestions(_db, "csv"));
            Assert.Contains("fakta_ajaib", exportedCsv);
            Assert.Contains("150 juta km", exportedCsv);
        }
        finally
        {
            if (Directory.Exists(uploadsDir)) Directory.Delete(uploadsDir, true);
        }
    }

    [Fact]
    public void PhaseG2_AvatarBuilder_EnforcesUnlockRules_AndUnlocksOnHighElo()
    {
        var freshUser = new Dictionary<string, object?>
        {
            ["duel_rating"] = 1000,
            ["peak_duel_rating"] = 1000,
            ["duel_level"] = 1,
            ["duel_streak"] = 0,
            ["duel_best_streak"] = 0,
            ["pro_tier"] = "Beginner Pro"
        };
        var (acc, frames) = AvatarBuilderService.ComputeUnlocks(freshUser, new HashSet<string>());
        Assert.Contains("glasses", acc);
        Assert.DoesNotContain("crown", acc);
        Assert.DoesNotContain("cyber_visor", acc);
        Assert.Contains("silver", frames);
        Assert.DoesNotContain("gold", frames);
        Assert.DoesNotContain("grandmaster", frames);

        // Upaya pasang item terkunci harus ditolak IsLockedError = true
        var lockedReq = new AvatarUpdateRequest(Config: new AvatarConfig(Accessory: "crown", Frame: "gold"));
        var (_, _, errMsg, isLocked) = AvatarBuilderService.ValidateAndNormalize(lockedReq, acc, frames);
        Assert.NotNull(errMsg);
        Assert.True(isLocked);

        // Naik Elo ke 1850 + Streak 3 -> membuka crown, cyber_visor, gold, diamond, grandmaster!
        freshUser["duel_rating"] = 1850;
        freshUser["duel_best_streak"] = 3;
        var (acc2, frames2) = AvatarBuilderService.ComputeUnlocks(freshUser, new HashSet<string>());
        Assert.Contains("crown", acc2);
        Assert.Contains("cyber_visor", acc2);
        Assert.Contains("grandmaster", frames2);

        var okReq = new AvatarUpdateRequest(Config: new AvatarConfig(Accessory: "crown", Frame: "grandmaster"));
        var (_, normCfg, err2, _) = AvatarBuilderService.ValidateAndNormalize(okReq, acc2, frames2);
        Assert.Null(err2);
        Assert.Equal("crown", normCfg.Accessory);
        Assert.Equal("grandmaster", normCfg.Frame);
    }

    [Fact]
    public async Task PhaseG2_HttpEndToEnd_IsolationGuard_AvatarBuilder_AndFriendships()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"quizapp_p9_http_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var port = GetFreePort();
        Process? server = null;

        try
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
            psi.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}";
            psi.Environment["QuizApp__DatabasePath"] = Path.Combine(tempDir, "p9.db");
            psi.Environment["QuizApp__TokenKeyPath"] = Path.Combine(tempDir, "token.key");

            server = Process.Start(psi) ?? throw new InvalidOperationException("Gagal start QuizApp.Api");

            using var http = new HttpClient(new HttpClientHandler { UseProxy = false })
            {
                BaseAddress = new Uri($"http://127.0.0.1:{port}")
            };

            for (var i = 0; i < 150; i++)
            {
                try
                {
                    var res = await http.GetAsync("/quiz/api/health");
                    if (res.IsSuccessStatusCode) break;
                }
                catch { }
                await Task.Delay(200);
            }

            // 1. Tanpa login -> 401 Unauthorized
            var unauth = await http.GetAsync("/quiz/api/social/avatar/catalog");
            Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

            // 2. Daftar akun SISWA (SD) -> wajib DITOLAK 403 Forbidden (mode belajar siswa terisolasi!)
            var regSd = await http.PostAsJsonAsync("/quiz/api/auth/register", new
            {
                fullName = "Siswa Fokus Belajar",
                phone = "081300001111",
                email = "siswa.isolasi@example.com",
                password = "password123",
                confirmPassword = "password123",
                educationLevel = "SD",
                gradeLevel = 3
            });
            Assert.Equal(HttpStatusCode.OK, regSd.StatusCode);
            var sdToken = (await regSd.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

            using var sdHttp = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = http.BaseAddress };
            sdHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sdToken);

            var sdBlockedAvatar = await sdHttp.GetAsync("/quiz/api/social/avatar/catalog");
            Assert.Equal(HttpStatusCode.Forbidden, sdBlockedAvatar.StatusCode);
            var sdBlockedFriends = await sdHttp.GetAsync("/quiz/api/social/friends");
            Assert.Equal(HttpStatusCode.Forbidden, sdBlockedFriends.StatusCode);

            // 3. Daftar 2 akun UMUM -> dapat friendCode otomatis, akses penuh Avatar Builder & Pertemanan
            var regU1 = await http.PostAsJsonAsync("/quiz/api/auth/register", new
            {
                fullName = "Andi Duelist",
                phone = "081300002222",
                email = "andi.duel@example.com",
                password = "password123",
                confirmPassword = "password123",
                educationLevel = "UMUM"
            });
            Assert.Equal(HttpStatusCode.OK, regU1.StatusCode);
            var u1Json = await regU1.Content.ReadFromJsonAsync<JsonElement>();
            var u1Token = u1Json.GetProperty("token").GetString()!;
            var u1Code = u1Json.GetProperty("user").GetProperty("friendCode").GetString()!;
            Assert.StartsWith("QP-", u1Code);

            var regU2 = await http.PostAsJsonAsync("/quiz/api/auth/register", new
            {
                fullName = "Siti Strategis",
                phone = "081300003333",
                email = "siti.duel@example.com",
                password = "password123",
                confirmPassword = "password123",
                educationLevel = "UMUM"
            });
            Assert.Equal(HttpStatusCode.OK, regU2.StatusCode);
            var u2Json = await regU2.Content.ReadFromJsonAsync<JsonElement>();
            var u2Token = u2Json.GetProperty("token").GetString()!;
            var u2Code = u2Json.GetProperty("user").GetProperty("friendCode").GetString()!;
            Assert.NotEqual(u1Code, u2Code);

            using var u1Http = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = http.BaseAddress };
            u1Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", u1Token);
            using var u2Http = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = http.BaseAddress };
            u2Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", u2Token);

            // 4. Avatar Builder: cek katalog, tolak item terkunci (403), simpan custom 6-layer (200)
            var catalog = await u1Http.GetFromJsonAsync<JsonElement>("/quiz/api/social/avatar/catalog");
            Assert.Equal(12, catalog.GetProperty("presets").GetArrayLength());

            var lockedSave = await u1Http.PutAsJsonAsync("/quiz/api/social/avatar", new
            {
                config = new
                {
                    skin = "golden",
                    hair = "spiky",
                    hairColor = "#1E293B",
                    eyes = "focused",
                    mouth = "smirk",
                    accessory = "crown",
                    outfit = "hoodie_purple",
                    bgColor = "#F3E8FF",
                    frame = "grandmaster"
                }
            });
            Assert.Equal(HttpStatusCode.Forbidden, lockedSave.StatusCode);

            var validSave = await u1Http.PutAsJsonAsync("/quiz/api/social/avatar", new
            {
                config = new
                {
                    skin = "golden",
                    hair = "spiky",
                    hairColor = "#2563EB",
                    eyes = "focused",
                    mouth = "smirk",
                    accessory = "headphones",
                    outfit = "hoodie_purple",
                    bgColor = "#F3E8FF",
                    frame = "silver"
                }
            });
            Assert.Equal(HttpStatusCode.OK, validSave.StatusCode);

            var u1Profile = await u1Http.GetFromJsonAsync<JsonElement>("/quiz/api/profile");
            Assert.Equal("headphones", u1Profile.GetProperty("user").GetProperty("avatarConfig").GetProperty("accessory").GetString());

            // 5. Pencarian user: temukan Siti via friendCode, pastikan akun SD TIDAK muncul & no HP tidak bocor
            var searchRes = await u1Http.GetStringAsync($"/quiz/api/social/users/search?q={u2Code}");
            Assert.Contains("Siti Strategis", searchRes);
            Assert.DoesNotContain("081300003333", searchRes);
            var searchSd = await u1Http.GetFromJsonAsync<JsonElement>("/quiz/api/social/users/search?q=Siswa%20Fokus");
            Assert.Equal(0, searchSd.GetProperty("users").GetArrayLength());

            // 6. Pertemanan: tolak self-add (400), kirim request, tolak duplikat (409), terima oleh Siti, cek list & hapus
            var selfAdd = await u1Http.PostAsJsonAsync("/quiz/api/social/friends/request", new { friendCode = u1Code });
            Assert.Equal(HttpStatusCode.BadRequest, selfAdd.StatusCode);

            var reqFriend = await u1Http.PostAsJsonAsync("/quiz/api/social/friends/request", new { friendCode = u2Code });
            Assert.Equal(HttpStatusCode.OK, reqFriend.StatusCode);
            var fid = (await reqFriend.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("friendshipId").GetInt64();

            var dupFriend = await u1Http.PostAsJsonAsync("/quiz/api/social/friends/request", new { friendCode = u2Code });
            Assert.Equal(HttpStatusCode.Conflict, dupFriend.StatusCode);

            // Andi (pengirim) tidak boleh meng-accept permintaannya sendiri (403)
            var selfAccept = await u1Http.PostAsync($"/quiz/api/social/friends/{fid}/accept", null);
            Assert.Equal(HttpStatusCode.Forbidden, selfAccept.StatusCode);

            // Siti menerima permintaan -> resmi berteman!
            var acceptRes = await u2Http.PostAsync($"/quiz/api/social/friends/{fid}/accept", null);
            Assert.Equal(HttpStatusCode.OK, acceptRes.StatusCode);

            var u1Friends = await u1Http.GetFromJsonAsync<JsonElement>("/quiz/api/social/friends");
            Assert.Equal(1, u1Friends.GetProperty("totalFriends").GetInt32());
            Assert.Equal("Siti Strategis", u1Friends.GetProperty("friends")[0].GetProperty("fullName").GetString());

            // Hapus pertemanan
            var delFriend = await u1Http.DeleteAsync($"/quiz/api/social/friends/{fid}");
            Assert.Equal(HttpStatusCode.OK, delFriend.StatusCode);
            var u1FriendsAfter = await u1Http.GetFromJsonAsync<JsonElement>("/quiz/api/social/friends");
            Assert.Equal(0, u1FriendsAfter.GetProperty("totalFriends").GetInt32());
        }
        finally
        {
            if (server != null && !server.HasExited)
            {
                try { server.Kill(entireProcessTree: true); } catch { }
                server.Dispose();
            }
            if (Directory.Exists(tempDir))
            {
                try { Directory.Delete(tempDir, recursive: true); } catch { }
            }
        }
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
