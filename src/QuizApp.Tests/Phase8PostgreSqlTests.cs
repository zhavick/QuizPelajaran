using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using QuizApp.Api.Data;

namespace QuizApp.Tests;

/// <summary>
/// Pengujian dukungan PostgreSQL (Npgsql):
/// 1. Normalisasi connection string (URI postgres:// & key-value Npgsql).
/// 2. Pengujian End-to-End HTTP nyata terhadap server QuizApp.Api yang terhubung ke PostgreSQL 16
///    ketika variabel lingkungan QUIZAPP_TEST_PG_CONN tersedia.
/// </summary>
public class Phase8PostgreSqlTests
{
    [Fact]
    public void NormalizePostgresConnectionString_SupportsUriAndKeyValue()
    {
        var uri = "postgres://quizapp:secret123@pg-host:5433/quizdb";
        var dbFromUri = Db.UsePostgreSql(uri);
        Assert.Equal(DbProvider.PostgreSql, dbFromUri.Provider);
        Assert.True(dbFromUri.IsPostgreSql);
        Assert.Equal("pg-host:5433/quizdb", dbFromUri.DatabasePath);

        var kv = "Host=localhost;Port=5432;Database=quizapp;Username=quizapp;Password=pass";
        var dbFromKv = Db.UsePostgreSql(kv);
        Assert.Equal(DbProvider.PostgreSql, dbFromKv.Provider);
        Assert.Equal("localhost:5432/quizapp", dbFromKv.DatabasePath);
    }

    [Fact]
    public async Task EndToEnd_PostgreSql16_FullWorkflow_WhenConnectionProvided()
    {
        var pgConn = Environment.GetEnvironmentVariable("QUIZAPP_TEST_PG_CONN");
        if (string.IsNullOrWhiteSpace(pgConn))
        {
            // Lewati secara aman jika lingkungan lokal tidak menyediakan PostgreSQL uji
            return;
        }

        var tempDir = Path.Combine(Path.GetTempPath(), $"quizapp_pg_e2e_{Guid.NewGuid():N}");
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
            psi.Environment["QuizApp__ConnectionString"] = pgConn;
            psi.Environment["QuizApp__TokenKeyPath"] = Path.Combine(tempDir, "token.key");

            server = Process.Start(psi) ?? throw new InvalidOperationException("Gagal menjalankan QuizApp.Api (PostgreSQL)");

            using var http = new HttpClient(new HttpClientHandler { UseProxy = false })
            {
                BaseAddress = new Uri($"http://127.0.0.1:{port}")
            };

            // Tunggu server + schema + auto-seed CSV selesai di PostgreSQL (maks 60 detik)
            JsonElement? healthJson = null;
            for (var i = 0; i < 300; i++)
            {
                if (server.HasExited)
                {
                    var stdErr = await server.StandardError.ReadToEndAsync();
                    var stdOut = await server.StandardOutput.ReadToEndAsync();
                    throw new InvalidOperationException($"QuizApp.Api berhenti prematur (code {server.ExitCode}):\nSTDOUT:\n{stdOut}\nSTDERR:\n{stdErr}");
                }
                try
                {
                    var res = await http.GetAsync("/quiz/api/health");
                    if (res.IsSuccessStatusCode)
                    {
                        healthJson = await res.Content.ReadFromJsonAsync<JsonElement>();
                        break;
                    }
                }
                catch { /* tunggu boot */ }
                await Task.Delay(200);
            }

            Assert.NotNull(healthJson);
            Assert.Equal("ok", healthJson!.Value.GetProperty("status").GetString());
            Assert.Equal("PostgreSQL", healthJson.Value.GetProperty("databaseEngine").GetString());
            Assert.True(healthJson.Value.GetProperty("questions").GetInt64() >= 2500);

            // 1. Register user siswa + cek konflik email case-insensitive (Postgres 23505)
            var uniqueEmail = $"pg.siswa.{Guid.NewGuid():N}@example.com";
            var regRes = await http.PostAsJsonAsync("/quiz/api/auth/register", new
            {
                fullName = "Siswa Postgres",
                phone = "081277770001",
                email = uniqueEmail,
                password = "password123",
                confirmPassword = "password123",
                educationLevel = "SD",
                gradeLevel = 1
            });
            Assert.Equal(HttpStatusCode.OK, regRes.StatusCode);
            var regJson = await regRes.Content.ReadFromJsonAsync<JsonElement>();
            var studentToken = regJson.GetProperty("token").GetString()!;

            var dupRes = await http.PostAsJsonAsync("/quiz/api/auth/register", new
            {
                fullName = "Duplikat Case",
                phone = "081277770002",
                email = uniqueEmail.ToUpperInvariant(),
                password = "password123",
                confirmPassword = "password123",
                educationLevel = "SD",
                gradeLevel = 1
            });
            Assert.Equal(HttpStatusCode.Conflict, dupRes.StatusCode);

            using var studentHttp = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = http.BaseAddress };
            studentHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);

            // 2. Lengkapi profil sekolah -> ambil mapel -> jalankan Ujian Akhir -> selesaikan -> Hall of Fame
            var profRes = await studentHttp.PutAsJsonAsync("/quiz/api/profile/school", new
            {
                schoolName = "SDIT Darul Hikmah",
                gradeLevel = 1,
                homeroomTeacher = "Ibu Aminah"
            });
            Assert.Equal(HttpStatusCode.OK, profRes.StatusCode);

            var subJson = await studentHttp.GetFromJsonAsync<JsonElement>("/quiz/api/subjects?grade=1");
            var firstSubId = subJson.GetProperty("subjects")[0].GetProperty("id").GetInt64();

            var finalPlay = await studentHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/play?subjectId={firstSubId}&chapterId=0&mode=final_exam");
            Assert.True(finalPlay.GetProperty("isFinalExam").GetBoolean());
            var finRes = await studentHttp.PostAsJsonAsync("/quiz/api/play/finish", new
            {
                sessionId = finalPlay.GetProperty("sessionId").GetString()
            });
            Assert.Equal(HttpStatusCode.OK, finRes.StatusCode);

            // Verifikasi Hall of Fame (HAVING COALESCE(SUM(...)) valid di PostgreSQL)
            var hofRes = await studentHttp.GetAsync("/quiz/api/hall-of-fame?scope=level");
            Assert.Equal(HttpStatusCode.OK, hofRes.StatusCode);

            // 3. Register & main Ilmu Umum (30 soal PG profesional)
            var umumEmail = $"pg.umum.{Guid.NewGuid():N}@example.com";
            var regUmum = await http.PostAsJsonAsync("/quiz/api/auth/register", new
            {
                fullName = "Pro Postgres",
                phone = "081277779999",
                email = umumEmail,
                password = "password123",
                confirmPassword = "password123",
                educationLevel = "UMUM"
            });
            Assert.Equal(HttpStatusCode.OK, regUmum.StatusCode);
            var umumToken = (await regUmum.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

            using var umumHttp = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = http.BaseAddress };
            umumHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", umumToken);

            var umumStats = await umumHttp.GetFromJsonAsync<JsonElement>("/quiz/api/profile/stats");
            Assert.Equal("Beginner Pro", umumStats.GetProperty("proTier").GetProperty("currentTier").GetString());

            var umumSubs = await umumHttp.GetFromJsonAsync<JsonElement>("/quiz/api/subjects");
            var umumSubId = umumSubs.GetProperty("subjects")[0].GetProperty("id").GetInt64();
            var umumPlay = await umumHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/play?subjectId={umumSubId}&chapterId=0&questionCount=30");
            Assert.Equal(30, umumPlay.GetProperty("questions").GetArrayLength());

            // 3b. Verifikasi Fase G1 & G2 di PostgreSQL 16: Isolasi Siswa (403), Avatar Builder, & Pertemanan
            var studentSocialDenied = await studentHttp.GetAsync("/quiz/api/social/avatar/catalog");
            Assert.Equal(HttpStatusCode.Forbidden, studentSocialDenied.StatusCode);

            var pgAvatarCatalog = await umumHttp.GetFromJsonAsync<JsonElement>("/quiz/api/social/avatar/catalog");
            Assert.Equal(12, pgAvatarCatalog.GetProperty("presets").GetArrayLength());

            var pgSaveAvatar = await umumHttp.PutAsJsonAsync("/quiz/api/social/avatar", new { presetId = "av_04" });
            Assert.Equal(HttpStatusCode.OK, pgSaveAvatar.StatusCode);

            var pgFriendsList = await umumHttp.GetFromJsonAsync<JsonElement>("/quiz/api/social/friends");
            Assert.Equal(0, pgFriendsList.GetProperty("totalFriends").GetInt32());

            // 3c. Verifikasi Fase G3 & G4 di PostgreSQL 16: Duel Mode Taktis vs Bot AI + Power-Ups + Fakta Ajaib
            var pgDuelStart = await umumHttp.PostAsJsonAsync("/quiz/api/duel/challenge", new { opponentType = "bot", mode = "tactical" });
            Assert.Equal(HttpStatusCode.OK, pgDuelStart.StatusCode);
            var pgMatchId = (await pgDuelStart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("matchId").GetInt64();

            var pgMatchDetail = await umumHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/duel/{pgMatchId}");
            var pgSubId = pgMatchDetail.GetProperty("rounds")[0].GetProperty("offeredSubjects")[0].GetProperty("id").GetInt64();
            Assert.Equal(HttpStatusCode.OK, (await umumHttp.PostAsJsonAsync($"/quiz/api/duel/{pgMatchId}/round/choose-category", new { roundNumber = 1, subjectId = pgSubId })).StatusCode);

            var pgRoundPlay = await umumHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/duel/{pgMatchId}/round/play?round=1");
            var pgQuestions = pgRoundPlay.GetProperty("questions").EnumerateArray().ToList();
            Assert.Equal(3, pgQuestions.Count);

            var pgQ0 = pgQuestions[0].GetProperty("questionId").GetInt64();
            Assert.Equal(HttpStatusCode.OK, (await umumHttp.PostAsJsonAsync($"/quiz/api/duel/{pgMatchId}/round/powerup", new { roundNumber = 1, questionId = pgQ0, powerupType = "fifty_fifty" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await umumHttp.PostAsJsonAsync($"/quiz/api/duel/{pgMatchId}/round/powerup", new { roundNumber = 1, questionId = pgQ0, powerupType = "double_points" })).StatusCode);

            foreach (var pq in pgQuestions)
            {
                var aRes = await umumHttp.PostAsJsonAsync($"/quiz/api/duel/{pgMatchId}/round/answer", new
                {
                    roundNumber = 1,
                    questionId = pq.GetProperty("questionId").GetInt64(),
                    selectedOptionIndex = 0
                });
                Assert.Equal(HttpStatusCode.OK, aRes.StatusCode);
                var aJson = await aRes.Content.ReadFromJsonAsync<JsonElement>();
                Assert.False(string.IsNullOrWhiteSpace(aJson.GetProperty("funFact").GetString()));
            }

            // Setelah Ronde 1 selesai, Bot AI otomatis melengkapi ronde 1 & lanjut ke Ronde 2 di PostgreSQL 16!
            var pgMatchAfterR1 = await umumHttp.GetFromJsonAsync<JsonElement>($"/quiz/api/duel/{pgMatchId}");
            Assert.Equal(2, pgMatchAfterR1.GetProperty("currentRound").GetInt32());

            // 3d. Verifikasi Fase G5 & G6 di PostgreSQL 16: Hall of Fame Duel (5 kategori + /me + /seasons + Isolasi Siswa) & SignalR Hub WebSocket
            Assert.Equal(HttpStatusCode.Forbidden, (await studentHttp.GetAsync("/quiz/api/duel/hall-of-fame")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await umumHttp.PostAsync($"/quiz/api/duel/{pgMatchId}/forfeit", null)).StatusCode);

            foreach (var cat in new[] { "elo", "classic", "tactical", "streak", "friends" })
            {
                var catRes = await umumHttp.GetAsync($"/quiz/api/duel/hall-of-fame?category={cat}&period=all");
                Assert.Equal(HttpStatusCode.OK, catRes.StatusCode);
            }
            var pgHofMe = await umumHttp.GetFromJsonAsync<JsonElement>("/quiz/api/duel/hall-of-fame/me");
            Assert.Equal(1, pgHofMe.GetProperty("losses").GetInt32());

            var pgHofSeasons = await umumHttp.GetAsync("/quiz/api/duel/hall-of-fame/seasons?periodType=monthly");
            Assert.Equal(HttpStatusCode.OK, pgHofSeasons.StatusCode);

            using (var wsPg = new ClientWebSocket())
            {
                wsPg.Options.Proxy = null;
                await wsPg.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/quiz/hubs/duel?access_token={Uri.EscapeDataString(umumToken)}"), CancellationToken.None);
                var hsBytes = Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e");
                await wsPg.SendAsync(hsBytes, WebSocketMessageType.Text, true, CancellationToken.None);
                var buf = new byte[1024];
                var rcv = await wsPg.ReceiveAsync(buf, CancellationToken.None);
                Assert.Equal(WebSocketMessageType.Text, rcv.MessageType);
                Assert.Contains("{}", Encoding.UTF8.GetString(buf, 0, rcv.Count));
                await wsPg.CloseAsync(WebSocketCloseStatus.NormalClosure, "ok", CancellationToken.None);
            }

            // 4. Admin login wajib username + password -> Database Stats (PostgreSQL) & Audit Trail Charts
            var admMissingUser = await http.PostAsJsonAsync("/quiz/api/admin/login", new { password = "admin123" });
            Assert.Equal(HttpStatusCode.BadRequest, admMissingUser.StatusCode);

            var admLogin = await http.PostAsJsonAsync("/quiz/api/admin/login", new { username = "admin", password = "admin123" });
            Assert.Equal(HttpStatusCode.OK, admLogin.StatusCode);
            var admToken = (await admLogin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

            using var adminHttp = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = http.BaseAddress };
            adminHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admToken);

            var dbStats = await adminHttp.GetFromJsonAsync<JsonElement>("/quiz/api/admin/database/stats");
            Assert.Equal("PostgreSQL", dbStats.GetProperty("engine").GetString());
            Assert.Equal(18, dbStats.GetProperty("totalTables").GetInt32());
            Assert.True(dbStats.GetProperty("totalRows").GetInt64() >= 2500);
            Assert.True(dbStats.GetProperty("totalSizeBytes").GetInt64() > 0);

            var auditCharts = await adminHttp.GetAsync("/quiz/api/admin/audit-logs/stats");
            Assert.Equal(HttpStatusCode.OK, auditCharts.StatusCode);

            var usersList = await adminHttp.GetAsync("/quiz/api/admin/users");
            Assert.Equal(HttpStatusCode.OK, usersList.StatusCode);

            // 4b. Verifikasi Fase G8 di PostgreSQL 16: Admin Duel Stats, Daftar Duel, & Snapshot Hall of Fame Duel
            var pgDuelStats = await adminHttp.GetFromJsonAsync<JsonElement>("/quiz/api/admin/duels/stats");
            Assert.True(pgDuelStats.GetProperty("totalMatches").GetInt64() >= 1);
            var pgDuelList = await adminHttp.GetFromJsonAsync<JsonElement>("/quiz/api/admin/duels?page=1&pageSize=10");
            Assert.True(pgDuelList.GetProperty("total").GetInt64() >= 1);
            var pgSnap = await adminHttp.PostAsJsonAsync("/quiz/api/admin/duels/hall-of-fame/snapshot", new { periodType = "monthly", seasonKey = "2026-12" });
            Assert.Equal(HttpStatusCode.OK, pgSnap.StatusCode);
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
