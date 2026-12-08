using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using QuizApp.Api.Services;

namespace QuizApp.Tests;

/// <summary>
/// Pengujian Fase G3 & G4 (Mesin Duel Otak Mode Klasik + Mode Taktis Server-Authoritative):
/// 1. Penilaian 3 Lapis (Skor + Speed Bonus + 2x Poin + Perisai, Elo Anti-Bot-Farming & Anti-Win-Trading, XP/Level).
/// 2. Simulasi penuh 6 ronde x 3 PG (18 soal unik tanpa duplikat) melawan Bot AI + Fakta Ajaib anti-bocoran.
/// 3. Mode Taktis: 50:50, 2x Poin, +10 Detik, Statistik Penonton, Perisai, persistensi saat refresh, & penolakan kuota habis/mode klasik.
/// 4. Matchmaking acak 2 pemain, Forfeit, Rematch, dan batas harian Friendly Ranked (3x/hari).
/// </summary>
public class Phase10DuelEngineAndTacticalTests
{
    [Fact]
    public void EloAndScoring_Enforces3TierRules_AndBotEloCap()
    {
        // Skor dasar + speed bonus + 2x poin + perisai
        var (b1, s1, t1) = EloRatingService.ComputeQuestionScore(true, 4000, 20000, doublePointsActive: false, shieldActive: false);
        Assert.Equal(100, b1);
        Assert.Equal(40, s1);
        Assert.Equal(140, t1);

        var (b2, s2, t2) = EloRatingService.ComputeQuestionScore(true, 4000, 20000, doublePointsActive: true, shieldActive: false);
        Assert.Equal(200, b2);
        Assert.Equal(80, s2);
        Assert.Equal(280, t2);

        var (b3, s3, t3) = EloRatingService.ComputeQuestionScore(false, 5000, 20000, doublePointsActive: false, shieldActive: true);
        Assert.Equal(50, b3);
        Assert.Equal(0, s3);
        Assert.Equal(50, t3);

        // Anti-Bot-Farming cap 1200
        var (dAtCap, _) = EloRatingService.ComputeEloDeltas(1200, 5, 1180, 10, 1.0, isRanked: true, isBotOpponent: true, botEloCap: 1200);
        Assert.Equal(0, dAtCap);

        var (dNearCap, _) = EloRatingService.ComputeEloDeltas(1198, 5, 1200, 10, 1.0, isRanked: true, isBotOpponent: true, botEloCap: 1200);
        Assert.Equal(2, dNearCap);

        // Unranked friendly -> delta 0
        var (du1, du2) = EloRatingService.ComputeEloDeltas(1100, 10, 1100, 10, 1.0, isRanked: false, isBotOpponent: false);
        Assert.Equal(0, du1);
        Assert.Equal(0, du2);

        // XP & Level progression
        Assert.Equal(1, EloRatingService.ComputeLevelFromXp(0));
        Assert.Equal(2, EloRatingService.ComputeLevelFromXp(100));
        Assert.Equal(3, EloRatingService.ComputeLevelFromXp(250));
    }

    [Fact]
    public async Task DuelEngine_Full6RoundClassicBot_TacticalPowerups_Matchmaking_AndAntiWinTrading()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"quizapp_p10_{Guid.NewGuid():N}");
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
            psi.Environment["QuizApp__DatabasePath"] = Path.Combine(tempDir, "p10.db");
            psi.Environment["QuizApp__TokenKeyPath"] = Path.Combine(tempDir, "token.key");

            server = Process.Start(psi) ?? throw new InvalidOperationException("Gagal start server");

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

            // Daftar 2 akun UMUM
            var u1 = await RegisterUmum(http, "Bima Klasik", "bima.p10@example.com", "081400001111");
            var u2 = await RegisterUmum(http, "Citra Taktis", "citra.p10@example.com", "081400002222");

            using var h1 = AuthClient(http.BaseAddress!, u1.Token);
            using var h2 = AuthClient(http.BaseAddress!, u2.Token);

            // ==================== 1. SIMULASI PENUH 6 RONDE MODE KLASIK VS BOT AI ====================
            var botStart = await h1.PostAsJsonAsync("/quiz/api/duel/challenge", new { opponentType = "bot", mode = "classic" });
            Assert.Equal(HttpStatusCode.OK, botStart.StatusCode);
            var botMatchId = (await botStart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("matchId").GetInt64();

            var seenQuestionIds = new HashSet<long>();
            JsonElement lastAnsJson = default;

            for (var round = 1; round <= 6; round++)
            {
                var detail = await h1.GetFromJsonAsync<JsonElement>($"/quiz/api/duel/{botMatchId}");
                var rObj = detail.GetProperty("rounds").EnumerateArray().First(r => r.GetProperty("roundNumber").GetInt32() == round);

                // Pada ronde ganjil (1,3,5) P1 memilih kategori; pada ronde genap (2,4,6) Bot sudah memilih otomatis!
                if (rObj.GetProperty("chosenSubjectId").ValueKind == JsonValueKind.Null)
                {
                    var offeredSubId = rObj.GetProperty("offeredSubjects")[0].GetProperty("id").GetInt64();
                    var chooseRes = await h1.PostAsJsonAsync($"/quiz/api/duel/{botMatchId}/round/choose-category", new
                    {
                        roundNumber = round,
                        subjectId = offeredSubId
                    });
                    Assert.Equal(HttpStatusCode.OK, chooseRes.StatusCode);
                }

                var playRaw = await h1.GetStringAsync($"/quiz/api/duel/{botMatchId}/round/play?round={round}");
                Assert.DoesNotContain("answerKey", playRaw, StringComparison.OrdinalIgnoreCase);

                var playJson = JsonDocument.Parse(playRaw).RootElement;
                var questions = playJson.GetProperty("questions").EnumerateArray().ToList();
                Assert.Equal(3, questions.Count);

                // Pastikan Mode Klasik MENOLAK pemakaian power-up (400 BadRequest)
                if (round == 1)
                {
                    var classicPu = await h1.PostAsJsonAsync($"/quiz/api/duel/{botMatchId}/round/powerup", new
                    {
                        roundNumber = 1,
                        questionId = questions[0].GetProperty("questionId").GetInt64(),
                        powerupType = "fifty_fifty"
                    });
                    Assert.Equal(HttpStatusCode.BadRequest, classicPu.StatusCode);
                }

                foreach (var q in questions)
                {
                    var qId = q.GetProperty("questionId").GetInt64();
                    Assert.True(seenQuestionIds.Add(qId), $"Soal #{qId} terulang dalam 1 pertandingan 6 ronde!");
                    Assert.Equal(JsonValueKind.Null, q.GetProperty("funFact").ValueKind);

                    var ansRes = await h1.PostAsJsonAsync($"/quiz/api/duel/{botMatchId}/round/answer", new
                    {
                        roundNumber = round,
                        questionId = qId,
                        selectedOptionIndex = 0
                    });
                    Assert.Equal(HttpStatusCode.OK, ansRes.StatusCode);
                    lastAnsJson = await ansRes.Content.ReadFromJsonAsync<JsonElement>();

                    // Setelah dijawab, Fakta Ajaib (funFact) wajib muncul!
                    var ff = lastAnsJson.GetProperty("funFact").GetString();
                    Assert.False(string.IsNullOrWhiteSpace(ff));
                }
            }

            Assert.Equal(18, seenQuestionIds.Count);
            Assert.True(lastAnsJson.GetProperty("matchFinished").GetBoolean());

            var finishedDetail = await h1.GetFromJsonAsync<JsonElement>($"/quiz/api/duel/{botMatchId}");
            Assert.Equal("finished", finishedDetail.GetProperty("status").GetString());

            // Cek Lobby: XP bertambah, FIRST_DUEL terbuka, & Category Mastery terisi
            var lobby1 = await h1.GetFromJsonAsync<JsonElement>("/quiz/api/duel/lobby");
            Assert.True(lobby1.GetProperty("me").GetProperty("duelXp").GetInt32() >= 20);
            Assert.Contains(lobby1.GetProperty("achievements").EnumerateArray(),
                a => a.GetProperty("code").GetString() == "FIRST_DUEL" && a.GetProperty("unlocked").GetBoolean());
            Assert.Contains(lobby1.GetProperty("categoryMastery").EnumerateArray(),
                cm => cm.GetProperty("answered").GetInt64() > 0);

            // ==================== 2. MODE TAKTIS + QUICK MATCH 2 PEMAIN + POWER-UPS ANTI-CHEAT ====================
            var q1 = await h1.PostAsJsonAsync("/quiz/api/duel/challenge", new { opponentType = "random", mode = "tactical" });
            Assert.Equal(HttpStatusCode.OK, q1.StatusCode);
            Assert.True((await q1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("queued").GetBoolean());

            // Pemain 2 masuk Quick Match dengan mode sama -> langsung terpasangkan!
            var q2 = await h2.PostAsJsonAsync("/quiz/api/duel/challenge", new { opponentType = "random", mode = "tactical" });
            Assert.Equal(HttpStatusCode.OK, q2.StatusCode);
            var q2Json = await q2.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(q2Json.GetProperty("matched").GetBoolean());
            var tacMatchId = q2Json.GetProperty("matchId").GetInt64();

            var tacDetail = await h1.GetFromJsonAsync<JsonElement>($"/quiz/api/duel/{tacMatchId}");
            var tacSubId = tacDetail.GetProperty("rounds")[0].GetProperty("offeredSubjects")[0].GetProperty("id").GetInt64();
            Assert.Equal(HttpStatusCode.OK, (await h1.PostAsJsonAsync($"/quiz/api/duel/{tacMatchId}/round/choose-category", new { roundNumber = 1, subjectId = tacSubId })).StatusCode);

            var tacPlay1 = await h1.GetFromJsonAsync<JsonElement>($"/quiz/api/duel/{tacMatchId}/round/play?round=1");
            var tq0 = tacPlay1.GetProperty("questions")[0];
            var tq1 = tacPlay1.GetProperty("questions")[1];
            var tq2 = tacPlay1.GetProperty("questions")[2];
            var q0Id = tq0.GetProperty("questionId").GetInt64();
            var q1Id = tq1.GetProperty("questionId").GetInt64();
            var q2Id = tq2.GetProperty("questionId").GetInt64();
            var origDeadline = DateTime.Parse(tq0.GetProperty("deadlineAt").GetString()!);

            // Aktifkan 50:50 + extra_time + crowd_stats + double_points pada soal 0
            var pu50 = await h1.PostAsJsonAsync($"/quiz/api/duel/{tacMatchId}/round/powerup", new { roundNumber = 1, questionId = q0Id, powerupType = "fifty_fifty" });
            Assert.Equal(HttpStatusCode.OK, pu50.StatusCode);
            var pu50Json = await pu50.Content.ReadFromJsonAsync<JsonElement>();
            var eliminated = pu50Json.GetProperty("eliminatedOptions").EnumerateArray().Select(x => x.GetInt32()).ToList();
            Assert.Equal(2, eliminated.Count);
            Assert.Equal(1, pu50Json.GetProperty("remainingPowerups").GetProperty("fiftyFifty").GetInt32());

            // Duplikat fifty_fifty pada soal yang sama harus ditolak (400)
            var dupPu = await h1.PostAsJsonAsync($"/quiz/api/duel/{tacMatchId}/round/powerup", new { roundNumber = 1, questionId = q0Id, powerupType = "fifty_fifty" });
            Assert.Equal(HttpStatusCode.BadRequest, dupPu.StatusCode);

            // extra_time (+10 detik)
            var puTime = await h1.PostAsJsonAsync($"/quiz/api/duel/{tacMatchId}/round/powerup", new { roundNumber = 1, questionId = q0Id, powerupType = "extra_time" });
            Assert.Equal(HttpStatusCode.OK, puTime.StatusCode);
            var newDeadline = DateTime.Parse((await puTime.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("deadlineAt").GetString()!);
            Assert.True((newDeadline - origDeadline).TotalSeconds >= 9.5);

            // crowd_stats (jumlah persentase = 100)
            var puCrowd = await h1.PostAsJsonAsync($"/quiz/api/duel/{tacMatchId}/round/powerup", new { roundNumber = 1, questionId = q0Id, powerupType = "crowd_stats" });
            Assert.Equal(HttpStatusCode.OK, puCrowd.StatusCode);
            var pctSum = (await puCrowd.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("crowdPercentages").EnumerateArray().Sum(x => x.GetInt32());
            Assert.Equal(100, pctSum);

            // double_points (kuota 1 -> langsung habis, percobaan kedua di soal 1 harus ditolak 400!)
            var puDouble = await h1.PostAsJsonAsync($"/quiz/api/duel/{tacMatchId}/round/powerup", new { roundNumber = 1, questionId = q0Id, powerupType = "double_points" });
            Assert.Equal(HttpStatusCode.OK, puDouble.StatusCode);
            var puDoubleDepleted = await h1.PostAsJsonAsync($"/quiz/api/duel/{tacMatchId}/round/powerup", new { roundNumber = 1, questionId = q1Id, powerupType = "double_points" });
            Assert.Equal(HttpStatusCode.BadRequest, puDoubleDepleted.StatusCode);

            // Simulasikan refresh browser -> GET /round/play wajib mempertahankan eliminatedOptions & activePowerups!
            var tacPlayReload = await h1.GetFromJsonAsync<JsonElement>($"/quiz/api/duel/{tacMatchId}/round/play?round=1");
            Assert.Equal(2, tacPlayReload.GetProperty("questions")[0].GetProperty("eliminatedOptions").GetArrayLength());

            // Jawab soal 0 dengan salah satu opsi yang TERELIMINASI tidak akan benar -> pastikan eliminated tidak pernah mengandung jawaban benar!
            var ans0 = await (await h1.PostAsJsonAsync($"/quiz/api/duel/{tacMatchId}/round/answer", new { roundNumber = 1, questionId = q0Id, selectedOptionIndex = eliminated[0] }))
                .Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(ans0.GetProperty("isCorrect").GetBoolean());
            Assert.DoesNotContain(ans0.GetProperty("correctOptionIndex").GetInt32(), eliminated);

            // Uji Perisai (shield) pada soal 1: meski salah memilih (pakai fifty_fifty lalu pilih opsi tereliminasi), tetap dapat +50 poin!
            await h1.PostAsJsonAsync($"/quiz/api/duel/{tacMatchId}/round/powerup", new { roundNumber = 1, questionId = q1Id, powerupType = "shield" });
            var pu50q1 = await (await h1.PostAsJsonAsync($"/quiz/api/duel/{tacMatchId}/round/powerup", new { roundNumber = 1, questionId = q1Id, powerupType = "fifty_fifty" }))
                .Content.ReadFromJsonAsync<JsonElement>();
            var wrongIdxQ1 = pu50q1.GetProperty("eliminatedOptions")[0].GetInt32();
            var ans1 = await (await h1.PostAsJsonAsync($"/quiz/api/duel/{tacMatchId}/round/answer", new { roundNumber = 1, questionId = q1Id, selectedOptionIndex = wrongIdxQ1 }))
                .Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(ans1.GetProperty("isCorrect").GetBoolean());
            Assert.True(ans1.GetProperty("shieldSaved").GetBoolean());
            Assert.Equal(50, ans1.GetProperty("pointsAwarded").GetInt32());

            // Uji Forfeit -> Pemain 1 menyerah, Pemain 2 otomatis menang + Elo naik!
            var forfeitRes = await h1.PostAsync($"/quiz/api/duel/{tacMatchId}/forfeit", null);
            Assert.Equal(HttpStatusCode.OK, forfeitRes.StatusCode);
            var forfeitJson = await forfeitRes.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(2, forfeitJson.GetProperty("winnerSlot").GetInt32());
            Assert.True(forfeitJson.GetProperty("p2RatingDelta").GetInt32() > 0);

            // ==================== 3. REMATCH & ANTI WIN-TRADING (MAX 3x RANKED/HARI PER PASANGAN) ====================
            // Sudah ada 1 match ranked selesai (tacMatchId). Buat 2 friendly ranked lagi (total 3), lalu match ke-4 harus isRanked = false!
            for (var k = 2; k <= 3; k++)
            {
                var fr = await (await h1.PostAsJsonAsync("/quiz/api/duel/challenge", new { opponentType = "friend", friendCode = u2.FriendCode, mode = "classic" }))
                    .Content.ReadFromJsonAsync<JsonElement>();
                Assert.True(fr.GetProperty("isRanked").GetBoolean());
                var fid = fr.GetProperty("matchId").GetInt64();
                await h2.PostAsync($"/quiz/api/duel/{fid}/accept", null);
                await h1.PostAsync($"/quiz/api/duel/{fid}/forfeit", null);
            }

            // Rematch (duel ke-4 hari ini antar pasangan sama) -> otomatis Unranked (isRanked = false)!
            var rematchRes = await h1.PostAsync($"/quiz/api/duel/{tacMatchId}/rematch", null);
            Assert.Equal(HttpStatusCode.OK, rematchRes.StatusCode);
            var rematchJson = await rematchRes.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(rematchJson.GetProperty("isRanked").GetBoolean());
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

    private static async Task<(string Token, string FriendCode)> RegisterUmum(HttpClient http, string name, string email, string phone)
    {
        var res = await http.PostAsJsonAsync("/quiz/api/auth/register", new
        {
            fullName = name,
            phone,
            email,
            password = "password123",
            confirmPassword = "password123",
            educationLevel = "UMUM"
        });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var j = await res.Content.ReadFromJsonAsync<JsonElement>();
        return (j.GetProperty("token").GetString()!, j.GetProperty("user").GetProperty("friendCode").GetString()!);
    }

    private static HttpClient AuthClient(Uri baseAddress, string token)
    {
        var c = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = baseAddress };
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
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
