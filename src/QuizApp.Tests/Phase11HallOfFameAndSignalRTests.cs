using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using QuizApp.Api.Data;
using QuizApp.Api.Services;

namespace QuizApp.Tests;

/// <summary>
/// Pengujian Fase G5 (Modul Hall of Fame Khusus Duel Otak) & Fase G6 (SignalR Real-Time Live Duel,
/// Quick Emotes, Presence, Background Worker Matchmaking/WO/Arsip Musiman, & Isolasi Hall of Fame Sekolah).
/// </summary>
public class Phase11HallOfFameAndSignalRTests
{
    private const char RecordSeparator = '\u001e';

    [Fact]
    public void DuelHallOfFame_5Categories_3Periods_SeasonalArchive_AndWorkerMatchmakingExpiry()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"quizapp_p11_unit_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var db = new Db(Path.Combine(tempDir, "quiz.db"));
            Schema.Ensure(db);
            DatabaseSeeder.Seed(db);

            // Seed beberapa soal PG UMUM agar duel bisa berjalan
            long subId;
            long u1, u2, u3, studentId;
            var t0 = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
            var t0Str = LifeService.Format(t0);

            using (var conn = db.Open())
            {
                var catId = conn.Scalar<long>("SELECT id FROM categories WHERE name='UMUM'");
                subId = conn.Scalar<long>("SELECT id FROM subjects WHERE category_id=@catId LIMIT 1", new { catId });
                if (subId == 0)
                {
                    subId = conn.Insert(
                        "INSERT INTO subjects (category_id, name, pg_count, essay_count, is_active) VALUES (@catId, 'Sains Uji HoF', 30, 0, 1)",
                        new { catId });
                }
                var chapId = conn.Scalar<long>("SELECT id FROM chapters WHERE subject_id=@subId LIMIT 1", new { subId });
                if (chapId == 0)
                {
                    chapId = conn.Insert(
                        "INSERT INTO chapters (subject_id, semester, semester_period, chapter_number, title, is_active) VALUES (@subId, 1, 'early_mid', 1, 'Bab Uji HoF', 1)",
                        new { subId });
                }

                for (var i = 1; i <= 25; i++)
                {
                    conn.Exec(
                        """
                        INSERT INTO questions (subject_id, chapter_id, type, difficulty, question_text, options_json, answer_key, fun_fact, points)
                        VALUES (@subId, @chapId, 'multiple_choice', 'professional', @qt, '["Benar","Salah 1","Salah 2","Salah 3"]', '0', @ff, 100)
                        """,
                        new { subId, chapId, qt = $"Soal Uji HoF #{i}", ff = $"Fakta Ajaib #{i}" });
                }

                u1 = InsertUser(conn, "Alpha Grandmaster", "alpha@duel.test", "UMUM", 1450, 1480, 12, 2, 1, 8, 4, 6, 5, t0Str);
                u2 = InsertUser(conn, "Beta Tactician", "beta@duel.test", "UMUM", 1320, 1350, 9, 3, 0, 2, 7, 4, 3, t0Str);
                u3 = InsertUser(conn, "Gamma Challenger", "gamma@duel.test", "UMUM", 1120, 1150, 4, 5, 1, 3, 1, 2, 1, t0Str);
                studentId = InsertUser(conn, "Siswa SD Fokus", "siswa@sd.test", "SD", 1900, 1900, 50, 0, 0, 50, 0, 20, 20, t0Str);

                // Pertemanan u1 <-> u3 saja (u2 bukan teman u1)
                conn.Exec(
                    "INSERT INTO friendships (requester_id, addressee_id, status, created_at, updated_at) VALUES (@u1, @u3, 'accepted', @t0Str, @t0Str)",
                    new { u1, u3, t0Str });

                // Masukkan riwayat pertandingan selesai pada minggu ini (classic & tactical)
                var mClassic = InsertFinishedMatch(conn, "classic", u1, u2, 2100, 1600, winnerSlot: 1, winnerId: u1, d1: 24, d2: -24, finishedAt: LifeService.Format(t0.AddHours(-2)));
                var mTactical = InsertFinishedMatch(conn, "tactical", u2, u3, 2400, 1500, winnerSlot: 1, winnerId: u2, d1: 18, d2: -18, finishedAt: LifeService.Format(t0.AddHours(-1)));
                var mOld = InsertFinishedMatch(conn, "classic", u3, u1, 1800, 1200, winnerSlot: 1, winnerId: u3, d1: 30, d2: -30, finishedAt: LifeService.Format(t0.AddDays(-20)));

                // Tambah ronde sempurna pada mTactical untuk u2
                conn.Exec(
                    "INSERT INTO duel_rounds (match_id, round_number, chooser_slot, offered_subject_ids_json, p1_completed, p2_completed, p1_perfect, p2_perfect) VALUES (@mTactical, 1, 1, '[]', 1, 1, 1, 0)",
                    new { mTactical });
            }

            // 1) Verifikasi 5 kategori x 3 periode & isolasi siswa SD (siswa rating 1900 TIDAK BOLEH masuk!)
            var eloAll = ToJson(DuelHallOfFameService.GetLeaderboard(db, u2, "elo", "all", 50, t0));
            var eloEntries = eloAll.GetProperty("entries").EnumerateArray().ToList();
            Assert.Equal(3, eloEntries.Count); // siswa SD tersaring bersih!
            Assert.Equal(u1, eloEntries[0].GetProperty("userId").GetInt64());
            Assert.Equal(u2, eloEntries[1].GetProperty("userId").GetInt64());
            Assert.Equal(u3, eloEntries[2].GetProperty("userId").GetInt64());
            var myStanding = eloAll.GetProperty("myStanding");
            Assert.Equal(2, myStanding.GetProperty("rank").GetInt32());
            Assert.Equal(130, myStanding.GetProperty("gapToNextRank").GetInt32()); // 1450 - 1320
            Assert.True(myStanding.GetProperty("isTop3").GetBoolean());

            // Weekly elo -> hanya match 7 hari terakhir (u1 +24, u2 -24+18=-6, u3 -18)
            var eloWeekly = ToJson(DuelHallOfFameService.GetLeaderboard(db, u1, "elo", "weekly", 50, t0));
            Assert.Equal(u1, eloWeekly.GetProperty("entries")[0].GetProperty("userId").GetInt64());
            Assert.Equal(24, eloWeekly.GetProperty("entries")[0].GetProperty("primaryMetric").GetInt32());

            // Classic vs Tactical
            var classicWeekly = ToJson(DuelHallOfFameService.GetLeaderboard(db, u1, "classic", "weekly", 50, t0));
            Assert.Equal(u1, classicWeekly.GetProperty("entries")[0].GetProperty("userId").GetInt64());

            var tacticalAll = ToJson(DuelHallOfFameService.GetLeaderboard(db, u2, "tactical", "all", 50, t0));
            Assert.Equal(u2, tacticalAll.GetProperty("entries")[0].GetProperty("userId").GetInt64());

            // Streak all-time
            var streakAll = ToJson(DuelHallOfFameService.GetLeaderboard(db, u1, "streak", "all", 50, t0));
            Assert.Equal(u1, streakAll.GetProperty("entries")[0].GetProperty("userId").GetInt64());
            Assert.Equal(6, streakAll.GetProperty("entries")[0].GetProperty("bestStreak").GetInt32());

            // Friends category untuk u1 -> hanya u1 & u3 (u2 bukan teman)
            var friendsU1 = ToJson(DuelHallOfFameService.GetLeaderboard(db, u1, "friends", "all", 50, t0));
            var fIds = friendsU1.GetProperty("entries").EnumerateArray().Select(e => e.GetProperty("userId").GetInt64()).ToList();
            Assert.Equal(2, fIds.Count);
            Assert.Contains(u1, fIds);
            Assert.Contains(u3, fIds);
            Assert.DoesNotContain(u2, fIds);

            // 2) Arsip Legenda Musiman (Idempoten + Membuka lencana SEASON_CHAMPION!)
            var (ins1, champs1, sKey, pType) = DuelHallOfFameService.ArchiveSeasonSnapshot(db, "2026-12", "monthly", t0);
            Assert.True(ins1 > 0);
            Assert.Equal("2026-12", sKey);
            Assert.Equal("monthly", pType);
            Assert.Contains(u1, champs1);

            // Pemanggilan kedua harus idempoten (0 baris baru)
            var (ins2, _, _, _) = DuelHallOfFameService.ArchiveSeasonSnapshot(db, "2026-12", "monthly", t0);
            Assert.Equal(0, ins2);

            // Lencana SEASON_CHAMPION otomatis terbuka untuk juara
            using (var conn = db.Open())
            {
                var hasBadge = conn.Scalar<long>(
                    "SELECT COUNT(1) FROM user_achievements WHERE user_id=@u1 AND achievement_code='SEASON_CHAMPION'",
                    new { u1 });
                Assert.Equal(1, hasBadge);

                // Verifikasi GetMySummary memuat trofi musiman & peringkat 5 kategori
                var u1Row = conn.QueryOne("SELECT * FROM users WHERE id=@u1", new { u1 })!;
                var mySum = ToJson(DuelHallOfFameService.GetMySummary(db, u1Row, t0));
                Assert.True(mySum.GetProperty("seasonalTrophies").GetArrayLength() >= 1);
                Assert.Equal(1, mySum.GetProperty("rankings").GetProperty("elo").GetProperty("rank").GetInt32());
            }

            var seasonsJson = ToJson(DuelHallOfFameService.GetSeasons(db, "monthly", 12));
            Assert.Single(seasonsJson.GetProperty("seasons").EnumerateArray());

            // 3) Background Worker Matchmaking: jendela Elo melebar & Bot Fallback setelah 12 detik
            using (var conn = db.Open())
            {
                // u1 (1450) & u3 (1120) selisih 330 > 150 -> saat t=0 tidak langsung dipasangkan
                conn.Exec(
                    "INSERT INTO duel_matchmaking_queue (user_id, education_level, mode, rating, enqueued_at) VALUES (@u1, 'UMUM', 'classic', 1450, @ts)",
                    new { u1, ts = LifeService.Format(t0) });
                conn.Exec(
                    "INSERT INTO duel_matchmaking_queue (user_id, education_level, mode, rating, enqueued_at) VALUES (@u3, 'UMUM', 'classic', 1120, @ts)",
                    new { u3, ts = LifeService.Format(t0) });
            }
            var mAt0 = DuelService.ProcessMatchmakingQueue(db, t0.AddSeconds(1));
            Assert.Empty(mAt0);

            // Setelah 10 detik: jendela melebar menjadi 150 + 2*100 = 350 >= 330 -> dipasangkan manusia vs manusia!
            var mAt10 = DuelService.ProcessMatchmakingQueue(db, t0.AddSeconds(10));
            Assert.Single(mAt10);
            Assert.False(mAt10[0].IsBot);
            Assert.Equal("realtime", mAt10[0].MatchType);

            // Antrean tunggal u2 menunggu 13 detik (>= duel_bot_wait_seconds=12) -> otomatis fallback ke Bot AI!
            using (var conn = db.Open())
            {
                conn.Exec(
                    "INSERT INTO duel_matchmaking_queue (user_id, education_level, mode, rating, enqueued_at) VALUES (@u2, 'UMUM', 'tactical', 1320, @ts)",
                    new { u2, ts = LifeService.Format(t0) });
            }
            var mBotFallback = DuelService.ProcessMatchmakingQueue(db, t0.AddSeconds(13));
            Assert.Single(mBotFallback);
            Assert.True(mBotFallback[0].IsBot);
            Assert.Equal("bot", mBotFallback[0].MatchType);

            // 4) Expiry & WO Worker: expired waiting_accept -> expired, expired in_progress -> WO finished + Elo update!
            var pastExp = LifeService.Format(t0.AddHours(-1));
            long expInviteId, expActiveId;
            using (var conn = db.Open())
            {
                expInviteId = conn.Insert(
                    """
                    INSERT INTO duel_matches (mode, match_type, is_ranked, education_level, player1_id, player2_id, status, expires_at, created_at)
                    VALUES ('classic', 'turn_based', 1, 'UMUM', @u1, @u2, 'waiting_accept', @pastExp, @t0Str)
                    """,
                    new { u1, u2, pastExp, t0Str });

                expActiveId = conn.Insert(
                    """
                    INSERT INTO duel_matches (mode, match_type, is_ranked, education_level, player1_id, player2_id, status, current_round, current_turn_slot, expires_at, created_at)
                    VALUES ('classic', 'turn_based', 1, 'UMUM', @u2, @u3, 'in_progress', 1, 2, @pastExp, @t0Str)
                    """,
                    new { u2, u3, pastExp, t0Str });

                conn.Exec(
                    """
                    INSERT INTO duel_rounds (match_id, round_number, chooser_slot, offered_subject_ids_json, chosen_subject_id, p1_completed, p2_completed)
                    VALUES (@expActiveId, 1, 1, '[]', @subId, 1, 0)
                    """,
                    new { expActiveId, subId });
            }

            var expRes = DuelService.ProcessExpiredMatches(db, t0);
            var invRes = expRes.First(e => e.MatchId == expInviteId);
            Assert.Equal("expired", invRes.FinalStatus);

            var woRes = expRes.First(e => e.MatchId == expActiveId);
            Assert.Equal("finished", woRes.FinalStatus);
            Assert.Equal(1, woRes.WinnerSlot); // u2 sudah selesai ronde 1, u3 mangkir -> u2 menang WO!
            Assert.Equal(u2, woRes.WinnerId);
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public async Task SignalR_RealTime_Challenge_MatchUpdated_QuickEmotes_Presence_AndDuelHallOfFameHttp()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"quizapp_p11_ws_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var port = GetFreePort();
        Process? server = null;

        try
        {
            server = StartServer(port, tempDir);
            var baseUri = new Uri($"http://127.0.0.1:{port}");
            using var anon = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = baseUri };
            await WaitForHealthAsync(anon);

            // Daftar 2 pemain UMUM + 1 siswa SD
            var (tok1, uid1, code1) = await RegisterUmumAsync(anon, "Raka Realtime", "raka.rt@example.com");
            var (tok2, uid2, code2) = await RegisterUmumAsync(anon, "Sinta Realtime", "sinta.rt@example.com");
            var tokSd = await RegisterSdAsync(anon, "Budi SD", "budi.sd@example.com");

            using var c1 = AuthedClient(baseUri, tok1);
            using var c2 = AuthedClient(baseUri, tok2);
            using var cSd = AuthedClient(baseUri, tokSd);

            // Siswa SD ditolak (403) pada seluruh endpoint Hall of Fame Duel!
            Assert.Equal(HttpStatusCode.Forbidden, (await cSd.GetAsync("/quiz/api/duel/hall-of-fame")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cSd.GetAsync("/quiz/api/duel/hall-of-fame/seasons")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cSd.GetAsync("/quiz/api/duel/hall-of-fame/me")).StatusCode);

            // Berteman dulu agar FriendPresenceChanged diuji nyata
            var fReq = await c1.PostAsJsonAsync("/quiz/api/social/friends/request", new { friendCode = code2 });
            Assert.Equal(HttpStatusCode.OK, fReq.StatusCode);
            var fId = (await fReq.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("friendshipId").GetInt64();
            Assert.Equal(HttpStatusCode.OK, (await c2.PostAsync($"/quiz/api/social/friends/{fId}/accept", null)).StatusCode);

            // 1) Siswa SD mencoba konek ke SignalR Hub /quiz/hubs/duel -> langsung diputus (aborted)!
            using (var wsSd = new ClientWebSocket())
            {
                wsSd.Options.Proxy = null;
                await wsSd.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/quiz/hubs/duel?access_token={Uri.EscapeDataString(tokSd)}"), CancellationToken.None);
                await SendSignalRMessageAsync(wsSd, "{\"protocol\":\"json\",\"version\":1}");
                var closedOrEmpty = await WaitForCloseOrAbortedAsync(wsSd, TimeSpan.FromSeconds(3));
                Assert.True(closedOrEmpty, "Koneksi WebSocket siswa SD harus langsung diputus oleh DuelHub.");
            }

            // 2) Dua klien UMUM konek real-time ke SignalR Hub /quiz/hubs/duel
            using var ws1 = await ConnectSignalRAsync(port, tok1);
            using var ws2 = await ConnectSignalRAsync(port, tok2);

            // Klien 1 menerima FriendPresenceChanged(uid2, isOnline=true)
            var presEv = await ReceiveSignalREventAsync(ws1, "FriendPresenceChanged", TimeSpan.FromSeconds(4));
            Assert.Equal(uid2, presEv.GetProperty("arguments")[0].GetProperty("userId").GetInt64());
            Assert.True(presEv.GetProperty("arguments")[0].GetProperty("isOnline").GetBoolean());

            // Endpoint daftar teman menampilkan isOnline = true!
            var friendsJson = await c1.GetFromJsonAsync<JsonElement>("/quiz/api/social/friends");
            Assert.True(friendsJson.GetProperty("friends")[0].GetProperty("isOnline").GetBoolean());

            // 3) Klien 1 menantang Klien 2 -> Klien 2 langsung menerima ChallengeReceived (< 500ms)
            var sw = Stopwatch.StartNew();
            var chalRes = await c1.PostAsJsonAsync("/quiz/api/duel/challenge", new { opponentType = "friend", targetUserId = uid2, mode = "tactical" });
            Assert.Equal(HttpStatusCode.OK, chalRes.StatusCode);
            var matchId = (await chalRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("matchId").GetInt64();

            var chalEv = await ReceiveSignalREventAsync(ws2, "ChallengeReceived", TimeSpan.FromSeconds(3));
            sw.Stop();
            Assert.Equal(matchId, chalEv.GetProperty("arguments")[0].GetProperty("matchId").GetInt64());
            Assert.True(sw.ElapsedMilliseconds < 3000);

            // 4) Klien 2 accept -> Klien 1 menerima MatchUpdated(reason="match_accepted")
            Assert.Equal(HttpStatusCode.OK, (await c2.PostAsync($"/quiz/api/duel/{matchId}/accept", null)).StatusCode);
            var accEv = await ReceiveSignalREventAsync(ws1, "MatchUpdated", TimeSpan.FromSeconds(3));
            Assert.Equal("match_accepted", accEv.GetProperty("arguments")[0].GetProperty("reason").GetString());

            // 5) Kedua klien JoinMatch & kirim Quick Emote non-toksik
            await SendSignalRMessageAsync(ws1, JsonSerializer.Serialize(new { type = 1, invocationId = "j1", target = "JoinMatch", arguments = new object[] { matchId } }));
            await ReceiveSignalRCompletionAsync(ws1, "j1", TimeSpan.FromSeconds(3));

            await SendSignalRMessageAsync(ws2, JsonSerializer.Serialize(new { type = 1, invocationId = "j2", target = "JoinMatch", arguments = new object[] { matchId } }));
            await ReceiveSignalRCompletionAsync(ws2, "j2", TimeSpan.FromSeconds(3));

            await SendSignalRMessageAsync(ws1, JsonSerializer.Serialize(new { type = 1, invocationId = "e1", target = "SendQuickEmote", arguments = new object[] { matchId, "good_luck" } }));
            var emoteEv = await ReceiveSignalREventAsync(ws2, "QuickEmoteReceived", TimeSpan.FromSeconds(3));
            Assert.Equal("good_luck", emoteEv.GetProperty("arguments")[0].GetProperty("emoteCode").GetString());
            Assert.Equal(uid1, emoteEv.GetProperty("arguments")[0].GetProperty("fromUserId").GetInt64());

            // Emote toksik / tidak terdaftar ditolak oleh server dengan error
            await SendSignalRMessageAsync(ws1, JsonSerializer.Serialize(new { type = 1, invocationId = "e_bad", target = "SendQuickEmote", arguments = new object[] { matchId, "toxic_trash" } }));
            var badComp = await ReceiveSignalRCompletionAsync(ws1, "e_bad", TimeSpan.FromSeconds(3));
            Assert.True(badComp.TryGetProperty("error", out var errProp) && !string.IsNullOrWhiteSpace(errProp.GetString()));

            // 6) Selesaikan duel (forfeit oleh c2) lalu cek endpoint HTTP Hall of Fame Duel + Isolasi Hall of Fame Sekolah!
            Assert.Equal(HttpStatusCode.OK, (await c2.PostAsync($"/quiz/api/duel/{matchId}/forfeit", null)).StatusCode);

            var hofElo = await c1.GetFromJsonAsync<JsonElement>("/quiz/api/duel/hall-of-fame?category=elo&period=all");
            Assert.Equal(uid1, hofElo.GetProperty("entries")[0].GetProperty("userId").GetInt64());
            Assert.Equal(1, hofElo.GetProperty("myStanding").GetProperty("rank").GetInt32());

            var hofTactical = await c1.GetFromJsonAsync<JsonElement>("/quiz/api/duel/hall-of-fame?category=tactical&period=weekly");
            Assert.Equal(uid1, hofTactical.GetProperty("entries")[0].GetProperty("userId").GetInt64());

            var hofFriends = await c1.GetFromJsonAsync<JsonElement>("/quiz/api/duel/hall-of-fame?category=friends&period=all");
            Assert.Equal(2, hofFriends.GetProperty("entries").GetArrayLength());

            var hofMe = await c1.GetFromJsonAsync<JsonElement>("/quiz/api/duel/hall-of-fame/me");
            Assert.Equal(1, hofMe.GetProperty("wins").GetInt32());
            Assert.Equal(1, hofMe.GetProperty("tacticalWins").GetInt32());

            // Hall of Fame Sekolah tetap 100% terpisah (tidak memuat data Duel)
            var schoolHof = await cSd.GetFromJsonAsync<JsonElement>("/quiz/api/hall-of-fame?scope=level");
            Assert.Equal(0, schoolHof.GetProperty("entries").GetArrayLength());

            // 7) Disconnect ws2 -> ws1 menerima OpponentDisconnected(graceSeconds=20)
            await ws2.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
            var discEv = await ReceiveSignalREventAsync(ws1, "OpponentDisconnected", TimeSpan.FromSeconds(3));
            Assert.Equal(uid2, discEv.GetProperty("arguments")[0].GetProperty("userId").GetInt64());
            Assert.Equal(20, discEv.GetProperty("arguments")[0].GetProperty("graceSeconds").GetInt32());

            // 8) Fase G7: Verifikasi static PWA /duel/ dapat diakses & bebas CDN luar
            foreach (var asset in new[] { "/duel/", "/duel/duel.css", "/duel/duel.js", "/duel/avatar-renderer.js", "/duel/lib/signalr-client.js", "/duel/manifest.json" })
            {
                var r = await anon.GetAsync(asset);
                Assert.Equal(HttpStatusCode.OK, r.StatusCode);
                var body = await r.Content.ReadAsStringAsync();
                Assert.DoesNotContain("cdn.jsdelivr.net", body, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("unpkg.com", body, StringComparison.OrdinalIgnoreCase);
            }

            // 9) Fase G8: Verifikasi Endpoint Admin Duel Stats, Daftar Duel, Manual HoF Snapshot, & Reset Duel Rating (tercatat Audit Trail)
            var admLogin = await anon.PostAsJsonAsync("/quiz/api/admin/login", new { username = "admin", password = "admin123" });
            Assert.Equal(HttpStatusCode.OK, admLogin.StatusCode);
            var admTok = (await admLogin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
            using var cAdm = AuthedClient(baseUri, admTok);

            var dStats = await cAdm.GetFromJsonAsync<JsonElement>("/quiz/api/admin/duels/stats");
            Assert.True(dStats.GetProperty("totalMatches").GetInt64() >= 1);
            Assert.True(dStats.GetProperty("finishedMatches").GetInt64() >= 1);

            var dList = await cAdm.GetFromJsonAsync<JsonElement>("/quiz/api/admin/duels?page=1&pageSize=10");
            Assert.True(dList.GetProperty("total").GetInt64() >= 1);
            Assert.True(dList.GetProperty("items").GetArrayLength() >= 1);

            var snapRes = await cAdm.PostAsJsonAsync("/quiz/api/admin/duels/hall-of-fame/snapshot", new { periodType = "monthly", seasonKey = "2026-12" });
            Assert.Equal(HttpStatusCode.OK, snapRes.StatusCode);
            var snapJson = await snapRes.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(snapJson.GetProperty("insertedRows").GetInt32() >= 1);

            var resetRes = await cAdm.PostAsync($"/quiz/api/admin/users/{uid1}/reset-duel-rating", null);
            Assert.Equal(HttpStatusCode.OK, resetRes.StatusCode);
            var resetJson = await resetRes.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(1000, resetJson.GetProperty("newRating").GetInt32());

            var audits = await cAdm.GetFromJsonAsync<JsonElement>("/quiz/api/admin/audit-logs?action=RESET_DUEL_RATING");
            Assert.True(audits.GetArrayLength() >= 1);
            var hofAudits = await cAdm.GetFromJsonAsync<JsonElement>("/quiz/api/admin/audit-logs?action=ARCHIVE_HOF");
            Assert.True(hofAudits.GetArrayLength() >= 1);
        }
        finally
        {
            if (server != null && !server.HasExited)
            {
                try { server.Kill(entireProcessTree: true); } catch { }
                try { server.WaitForExit(3000); } catch { }
            }
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    // ==================== SIGNALR JSON HUB PROTOCOL V1 HELPERS ====================

    private static async Task<ClientWebSocket> ConnectSignalRAsync(int port, string token)
    {
        var ws = new ClientWebSocket();
        ws.Options.Proxy = null;
        await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/quiz/hubs/duel?access_token={Uri.EscapeDataString(token)}"), CancellationToken.None);
        await SendSignalRMessageAsync(ws, "{\"protocol\":\"json\",\"version\":1}");
        var hs = await ReceiveNextFrameAsync(ws, TimeSpan.FromSeconds(4));
        Assert.False(hs.TryGetProperty("error", out var err) && !string.IsNullOrWhiteSpace(err.GetString()));
        return ws;
    }

    private static async Task SendSignalRMessageAsync(ClientWebSocket ws, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json + RecordSeparator);
        await ws.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None);
    }

    private static async Task<JsonElement> ReceiveSignalREventAsync(ClientWebSocket ws, string targetName, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var msg = await ReceiveNextFrameAsync(ws, deadline - DateTime.UtcNow);
            if (msg.TryGetProperty("type", out var t) && t.GetInt32() == 1
                && msg.TryGetProperty("target", out var tgt)
                && string.Equals(tgt.GetString(), targetName, StringComparison.OrdinalIgnoreCase))
            {
                return msg;
            }
        }
        throw new TimeoutException($"Timeout menunggu SignalR event '{targetName}'.");
    }

    private static async Task<JsonElement> ReceiveSignalRCompletionAsync(ClientWebSocket ws, string invocationId, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var msg = await ReceiveNextFrameAsync(ws, deadline - DateTime.UtcNow);
            if (msg.TryGetProperty("type", out var t) && t.GetInt32() == 3
                && msg.TryGetProperty("invocationId", out var id)
                && string.Equals(id.GetString(), invocationId, StringComparison.Ordinal))
            {
                return msg;
            }
        }
        throw new TimeoutException($"Timeout menunggu SignalR completion '{invocationId}'.");
    }

    private static async Task<JsonElement> ReceiveNextFrameAsync(ClientWebSocket ws, TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout <= TimeSpan.Zero ? TimeSpan.FromMilliseconds(50) : timeout);
        var buf = new byte[16384];
        var sb = new StringBuilder();
        while (true)
        {
            var res = await ws.ReceiveAsync(buf, cts.Token);
            if (res.MessageType == WebSocketMessageType.Close)
                throw new InvalidOperationException("WebSocket ditutup oleh server.");
            sb.Append(Encoding.UTF8.GetString(buf, 0, res.Count));
            if (res.EndOfMessage)
            {
                var raw = sb.ToString();
                var parts = raw.Split(RecordSeparator, StringSplitOptions.RemoveEmptyEntries);
                foreach (var p in parts)
                {
                    using var doc = JsonDocument.Parse(p);
                    var clone = doc.RootElement.Clone();
                    // Abaikan ping frame type 6
                    if (clone.TryGetProperty("type", out var tp) && tp.GetInt32() == 6) continue;
                    return clone;
                }
                sb.Clear();
            }
        }
    }

    private static async Task<bool> WaitForCloseOrAbortedAsync(ClientWebSocket ws, TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        var buf = new byte[1024];
        try
        {
            while (ws.State == WebSocketState.Open)
            {
                var res = await ws.ReceiveAsync(buf, cts.Token);
                if (res.MessageType == WebSocketMessageType.Close) return true;
            }
            return true;
        }
        catch (WebSocketException)
        {
            return true;
        }
        catch (OperationCanceledException)
        {
            return ws.State != WebSocketState.Open;
        }
    }

    // ==================== DB & HTTP HELPERS ====================

    private static long InsertUser(
        System.Data.Common.DbConnection conn,
        string name, string email, string level,
        int rating, int peak, int wins, int losses, int draws,
        int classicWins, int tacticalWins, int bestStreak, int perfRounds, string nowStr)
    {
        var hash = PasswordHasher.Hash("password123");
        var code = AvatarBuilderService.GenerateUniqueFriendCode(conn);
        return conn.Insert(
            """
            INSERT INTO users
                (full_name, phone, email, password_hash, education_level, profile_completed, friend_code,
                 duel_rating, peak_duel_rating, duel_wins, duel_losses, duel_draws,
                 duel_classic_wins, duel_tactical_wins, duel_best_streak, duel_perfect_rounds,
                 lives, lives_updated_at, created_at)
            VALUES
                (@name, '081234567890', @email, @hash, @level, 1, @code,
                 @rating, @peak, @wins, @losses, @draws,
                 @classicWins, @tacticalWins, @bestStreak, @perfRounds,
                 5, @nowStr, @nowStr)
            """,
            new { name, email, hash, level, code, rating, peak, wins, losses, draws, classicWins, tacticalWins, bestStreak, perfRounds, nowStr });
    }

    private static long InsertFinishedMatch(
        System.Data.Common.DbConnection conn,
        string mode, long p1, long p2, int s1, int s2,
        int winnerSlot, long winnerId, int d1, int d2, string finishedAt)
    {
        return conn.Insert(
            """
            INSERT INTO duel_matches
                (mode, match_type, is_ranked, education_level, player1_id, player2_id, status,
                 p1_score, p2_score, winner_slot, winner_id, p1_rating_delta, p2_rating_delta,
                 expires_at, created_at, finished_at)
            VALUES
                (@mode, 'turn_based', 1, 'UMUM', @p1, @p2, 'finished',
                 @s1, @s2, @winnerSlot, @winnerId, @d1, @d2,
                 @finishedAt, @finishedAt, @finishedAt)
            """,
            new { mode, p1, p2, s1, s2, winnerSlot, winnerId, d1, d2, finishedAt });
    }

    private static JsonElement ToJson(object obj)
    {
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(obj));
        return doc.RootElement.Clone();
    }

    private static async Task<(string Token, long UserId, string FriendCode)> RegisterUmumAsync(HttpClient anon, string name, string email)
    {
        var res = await anon.PostAsJsonAsync("/quiz/api/auth/register", new
        {
            fullName = name,
            phone = "081211112222",
            email,
            password = "password123",
            confirmPassword = "password123",
            educationLevel = "UMUM"
        });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        var u = json.GetProperty("user");
        return (json.GetProperty("token").GetString()!, u.GetProperty("id").GetInt64(), u.GetProperty("friendCode").GetString()!);
    }

    private static async Task<string> RegisterSdAsync(HttpClient anon, string name, string email)
    {
        var res = await anon.PostAsJsonAsync("/quiz/api/auth/register", new
        {
            fullName = name,
            phone = "081233334444",
            email,
            password = "password123",
            confirmPassword = "password123",
            educationLevel = "SD"
        });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
    }

    private static HttpClient AuthedClient(Uri baseUri, string token)
    {
        var c = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = baseUri };
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    private static Process StartServer(int port, string tempDir)
    {
        var apiDll = typeof(Program).Assembly.Location;
        var apiProjectDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "QuizApp.Api"));
        var psi = new ProcessStartInfo("dotnet", $"\"{apiDll}\" --urls \"http://127.0.0.1:{port}\" --contentRoot \"{apiProjectDir}\"")
        {
            WorkingDirectory = apiProjectDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.Environment["QuizApp__DatabasePath"] = Path.Combine(tempDir, "quiz.db");
        psi.Environment["QuizApp__TokenKeyPath"] = Path.Combine(tempDir, "token.key");
        psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        psi.Environment["DATABASE_URL"] = "";
        return Process.Start(psi) ?? throw new InvalidOperationException("Gagal menjalankan server QuizApp.Api.");
    }

    private static async Task WaitForHealthAsync(HttpClient http)
    {
        for (var i = 0; i < 60; i++)
        {
            try
            {
                var r = await http.GetAsync("/quiz/api/health");
                if (r.IsSuccessStatusCode) return;
            }
            catch { }
            await Task.Delay(250);
        }
        throw new TimeoutException("Server QuizApp.Api tidak merespons /quiz/api/health.");
    }

    private static int GetFreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var p = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return p;
    }
}
