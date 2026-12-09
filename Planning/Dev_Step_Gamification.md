# Tahapan Pengembangan (Development Steps): Gamification & Duel Otak

> **Status:** ✅ Selesai 100% (Fase G1 s.d. Fase G9 — 69/69 Pengujian Lulus di SQLite & PostgreSQL 16 + Validasi Live 3 Kontainer Docker Port `3388`)  
**Dokumen Referensi:** [Gamification.md](./Gamification.md) & [Dev_Step.md](./Dev_Step.md)  
**Target Database:** PostgreSQL 16 (`Npgsql 8.0.5`) — dengan fallback SQLite untuk pengujian lokal tanpa Docker  
**Target Klien Mode Duel:** Browser Modern Mobile/Desktop + PWA (`/duel/`) — siap dikonsumsi Mobile App (Android/Flutter) via API & SignalR Hub yang sama  
**Target Klien Mode Siswa (Dipertahankan Utuh):** Apple iPad 1 (Safari iOS 5.1.1) di `/quiz/` (100% Pure ES5 & CSS Klasik)  
**Stack:** ASP.NET Core 8 Minimal API + SignalR + Rate Limiter + `IHostedService` + PostgreSQL 16 + Nginx WebSocket Proxy

---

## Aturan Teknis Lintas Fase (Wajib Dipatuhi)

1. **Zero Regression untuk Mode Belajar Siswa (`/quiz/`):**
   * Seluruh alur siswa (`SD` / `SMP` / `SMA`), 5 Nyawa Global, Semester 1/2, Ujian Akhir, Lapor Kelulusan, dan **Hall of Fame Sekolah** (`/quiz/api/hall-of-fame`) **tidak boleh rusak atau bercampur dengan Duel Otak**.
   * Audit `Phase5LegacyClientAuditTests` (100% ES5 murni & CSS2.1 pada `/quiz/`) wajib tetap lulus 100%.
2. **Isolasi Ketat Mode & *Auth-First*:**
   * Seluruh API `/quiz/api/duel/*`, `/quiz/api/social/*`, dan `/quiz/hubs/duel` **wajib terautentikasi** (Bearer Token).
   * Akun `SD`/`SMP`/`SMA` ditolak (`403 Forbidden`) selama kebijakan Admin `duel_allow_students = false` (default).
3. **Otoritas Server (*Server-Authoritative*):**
   * Daftar kategori ronde, soal 6 ronde, urutan opsi teracak, kunci jawaban, timer soal (`opened_at`/`deadline_at`), kuota kartu Mode Taktis, perhitungan skor + Elo + XP, dan Hall of Fame Duel **seluruhnya diproses & divalidasi di server**.
4. **Persistensi & Relasi Aman di PostgreSQL 16:**
   * Seluruh state pertandingan & timer per soal tersimpan persisten di PostgreSQL (termasuk `player_slot` + `user_id NULL` untuk Bot agar tidak pernah melanggar `FOREIGN KEY`).

---

## Fase G1 — Fondasi Skema PostgreSQL (8 Tabel Baru), Fakta Ajaib & Konfigurasi Duel

**Tujuan:** Menyiapkan seluruh skema PostgreSQL 16 (dan fallback SQLite), migrasi kolom `users` & `questions`, pengaturan Admin default, serta dukungan kolom `fun_fact` di Bank Soal & Import/Export.

### Target File
* `src/QuizApp.Api/Data/Schema.cs`
* `src/QuizApp.Api/Services/AppSettingsService.cs`
* `src/QuizApp.Api/Services/ImportExportService.cs`
* `src/QuizApp.Api/Models/AdminModels.cs` & `src/QuizApp.Api/Endpoints/AdminEndpoints.cs`

### Langkah Pengerjaan
1. **Migrasi Kolom Tabel Eksisting (`Schema.cs`):**
   * Tambahkan kolom idempoten pada `users`:
     * `avatar_id TEXT NOT NULL DEFAULT 'av_01'`
     * `avatar_config_json TEXT NULL` (konfigurasi Modular SVG Avatar Builder)
     * `friend_code TEXT UNIQUE NULL` (auto-generate kode 8 karakter alfanumerik saat registrasi + backfill user lama)
     * `duel_rating INTEGER NOT NULL DEFAULT 1000`
     * `peak_duel_rating INTEGER NOT NULL DEFAULT 1000`
     * `duel_xp INTEGER NOT NULL DEFAULT 0`
     * `duel_level INTEGER NOT NULL DEFAULT 1`
     * `duel_wins INTEGER NOT NULL DEFAULT 0`
     * `duel_losses INTEGER NOT NULL DEFAULT 0`
     * `duel_draws INTEGER NOT NULL DEFAULT 0`
     * `duel_classic_wins INTEGER NOT NULL DEFAULT 0`
     * `duel_tactical_wins INTEGER NOT NULL DEFAULT 0`
     * `duel_streak INTEGER NOT NULL DEFAULT 0`
     * `duel_best_streak INTEGER NOT NULL DEFAULT 0`
     * `duel_perfect_rounds INTEGER NOT NULL DEFAULT 0`
   * Tambahkan kolom idempoten pada `questions`:
     * `fun_fact TEXT NULL`
     * `times_answered BIGINT NOT NULL DEFAULT 0`
     * `times_correct BIGINT NOT NULL DEFAULT 0`
     * `option_stats_json TEXT NULL` (array hitungan pilihan per indeks opsi asli `[c0, c1, c2, c3]`)
2. **Pembuatan 8 Tabel Gamifikasi Baru (`PostgresSql` & `Sql` di `Schema.cs`):**
   * `friendships` (`id`, `requester_id`, `addressee_id`, `status` [`pending`|`accepted`|`blocked`], `created_at`, `updated_at`, `UNIQUE(requester_id, addressee_id)`).
   * `duel_matches` (`id`, `mode` [`classic`|`tactical`], `match_type` [`realtime`|`turn_based`|`bot`], `is_ranked` [`0`|`1`], `education_level`, `player1_id`, `player2_id` [NULL bila Bot], `bot_profile_json`, `status` [`waiting_accept`|`in_progress`|`finished`|`declined`|`expired`], `total_rounds`, `questions_per_round`, `seconds_per_question`, `current_round`, `current_turn_slot`, `p1_score`, `p2_score`, `p1_correct`, `p2_correct`, `p1_total_ms`, `p2_total_ms`, `p1_powerups_json`, `p2_powerups_json`, `winner_slot` [`0`|`1`|`2`], `winner_id` [NULL bila seri/bot], `p1_rating_delta`, `p2_rating_delta`, `expires_at`, `created_at`, `finished_at`).
   * `duel_rounds` (`id`, `match_id`, `round_number`, `chooser_slot`, `offered_subject_ids_json`, `chosen_subject_id`, `question_ids_json`, `p1_completed`, `p2_completed`, `p1_perfect`, `p2_perfect`, `started_at`, `completed_at`, `UNIQUE(match_id, round_number)`).
   * `duel_question_states` (`id`, `match_id`, `round_number`, `player_slot` [`1`|`2`], `question_id`, `shuffled_options_json`, `option_map_json`, `opened_at`, `deadline_at`, `active_powerups_json`, `eliminated_options_json`, `UNIQUE(match_id, round_number, player_slot, question_id)`).
   * `duel_answers` (`id`, `match_id`, `round_number`, `player_slot` [`1`|`2`], `user_id` [NULL bila Bot, `REFERENCES users(id)`], `question_id`, `selected_option_index`, `original_option_index`, `is_correct`, `base_points`, `speed_bonus`, `points_awarded`, `elapsed_ms`, `powerup_used`, `answered_at`, `UNIQUE(match_id, round_number, player_slot, question_id)`).
   * `duel_matchmaking_queue` (`id`, `user_id` UNIQUE, `education_level`, `mode`, `rating`, `enqueued_at`).
   * `duel_hall_of_fame_seasons` (`id`, `season_key` [mis. `2026-12` atau `2026-W49`], `period_type` [`weekly`|`monthly`], `category` [`elo`|`classic`|`tactical`|`streak`], `rank_pos`, `user_id`, `player_name`, `avatar_id`, `avatar_config_json`, `pro_tier`, `division`, `metric_value`, `wins`, `losses`, `draws`, `archived_at`, `UNIQUE(season_key, period_type, category, rank_pos)`).
   * `user_achievements` (`id`, `user_id`, `achievement_code`, `unlocked_at`, `UNIQUE(user_id, achievement_code)`).
   * Buat indeks penting: `ix_duel_matches_p1`, `ix_duel_matches_p2`, `ix_duel_matches_status`, `ix_duel_matches_finished_at`, `ix_duel_answers_match`, `ix_duel_qstate_match`, `ix_friendships_users`, `ix_users_duel_rating`, `ix_duel_hof_season`.
3. **Konfigurasi Kebijakan Duel Default (`AppSettingsService.cs`):**
   * Tambahkan key default: `duel_enabled` (`true`), `duel_allow_students` (`false`), `duel_tactical_enabled` (`true`), `duel_rounds_count` (`6`), `duel_questions_per_round` (`3`), `duel_seconds_per_question` (`20`), `duel_bot_fallback` (`true`), `duel_bot_wait_seconds` (`12`), `duel_turn_timeout_hours` (`48`), `duel_max_active_matches` (`5`), `duel_friendly_ranked_daily_cap` (`3`), `duel_bot_elo_cap` (`1200`), `show_fun_fact_students` (`false`).
4. **Dukungan `fun_fact` pada Bank Soal & Import/Export:**
   * Tambahkan field opsional `FunFact` pada `QuestionUpsertRequest`, CRUD Bank Soal, dan kolom opsional `fakta_ajaib` pada template/impor/ekspor CSV & Excel.

### Checklist Selesai Fase G1
- [x] `Schema.Ensure` sukses idempoten membuat 18 tabel (10 lama + 8 baru) di **PostgreSQL 16** dan **SQLite**.
- [x] Foreign key `duel_answers.user_id` mendukung `NULL` (Bot) tanpa error `23503`.
- [x] Seluruh 62 pengujian eksisting (`Phase1`–`Phase8`) tetap lulus tanpa regresi.

---

## Fase G2 — Modul Pembentukan Avatar (*Modular SVG Builder*), Pertemanan & Guard Isolasi

**Tujuan:** Membangun **Modul Pembentukan Avatar** modular (6 layer SVG + Preset Cepat + Bingkai Unlockable), manajemen pertemanan (`friend_code`, rekor *Head-to-Head*), serta guard isolasi ketat mode siswa.

### Target File
* `src/QuizApp.Api/Services/AvatarBuilderService.cs` *(baru — katalog layer, preset, validasi unlockable)*
* `src/QuizApp.Api/Services/SocialService.cs` *(baru)*
* `src/QuizApp.Api/Endpoints/SocialEndpoints.cs` *(baru)*
* `src/QuizApp.Api/Models/SocialModels.cs` *(baru)*
* `src/QuizApp.Api/Services/AuthContext.cs` & `src/QuizApp.Api/Endpoints/AuthEndpoints.cs`

### Langkah Pengerjaan
1. **Modul Pembentukan Avatar (`AvatarBuilderService.cs`):**
   * Definisikan katalog item 6 layer modular:
     * `skin` (8 warna kulit & bentuk wajah)
     * `hair` (14 gaya rambut/hijab/topi) + `hairColor` (10 warna)
     * `eyes` (8 gaya mata & alis)
     * `mouth` (8 ekspresi mulut)
     * `accessory` (none, kacamata, kacamata hitam, headphone, pita, kumis, mahkota *[unlockable]*, kacamata futuristik *[unlockable]*)
     * `outfit` & `bgColor` (10 pilihan) + `frame` (default, bronze, silver, gold, diamond, grandmaster — *unlockable* dari Divisi Elo, Win Streak, Pro Tier, atau Hall of Fame).
   * Sediakan 12 **Preset Cepat** dan validator server `ValidateAndNormalize(configJson, unlockedItems)` agar user tidak bisa memasang item/bingkai terkunci secara ilegal.
2. **Pembaruan Profil Pengguna (`AuthContext.cs` & `AuthEndpoints.cs`):**
   * Auto-generate `friend_code` unik (`QP-XXXXXXXX`) saat registrasi + backfill akun eksisting.
   * Sertakan ringkasan avatar & statistik duel (`avatarId`, `avatarConfig`, `friendCode`, `duelRating`, `duelDivision`, `duelXp`, `duelLevel`, `duelWins`, `duelLosses`, `duelDraws`, `duelStreak`) di `StudentProfileDto` (tetap backward-compatible dengan `/quiz/`).
3. **Guard Isolasi Mode (`AuthHelper.RequireDuelEligible`):**
   * Wajib Bearer token valid → cek `duel_enabled == true` → cek `education_level == "UMUM"` (atau `duel_allow_students == true`). Tolak selain itu dengan `403 Forbidden` (`DUEL_NOT_ALLOWED`).
4. **Endpoint Avatar & Sosial (`SocialEndpoints.cs`):**
   * `GET /quiz/api/social/avatar/catalog` — katalog 6 layer, preset cepat, status item terbuka/terkunci & syarat membuka.
   * `PUT /quiz/api/social/avatar` — simpan konfigurasi hasil rakitan `AvatarConfig` atau pilih preset.
   * `GET /quiz/api/social/friends` — daftar teman (termasuk rekor *Head-to-Head* `myWins` vs `friendWins` & status online), permintaan masuk (`incoming`), dan terkirim (`outgoing`).
   * `GET /quiz/api/social/users/search?q=...` — cari pengguna `UMUM` lewat `friend_code`, nama, atau email (maks 20 hasil, tanpa membocorkan no. HP/password).
   * `POST /quiz/api/social/friends/request`, `POST /quiz/api/social/friends/{id}/accept`, `/decline`, `DELETE /quiz/api/social/friends/{id}`.

### Checklist Selesai Fase G2
- [x] Akun siswa `SD`/`SMP`/`SMA` ditolak `403 Forbidden` saat memanggil API avatar/sosial/duel (ketika `duel_allow_students = false`).
- [x] User `UMUM` dapat merakit avatar modular (6 layer), memakai preset/acak, dan ditolak bila mencoba memakai bingkai/aksesoris yang belum terbuka.
- [x] Pertemanan, kode teman unik, dan rekor *Head-to-Head* terhitung akurat.

---

## Fase G3 — Mesin Duel Otak (Mode Klasik, Penilaian 3 Lapis, Bot AI & Category Mastery)

**Tujuan:** Membangun mesin inti **Duel Otak Mode Klasik** (6 ronde × 3 PG), penilaian 3 lapis (*Match Score + Speed Bonus*, *Elo Anti-Farming*, *XP/Level & Achievements*), Bot AI adaptif, **Fakta Ajaib**, dan statistik kekuatan kategori.

### Target File
* `src/QuizApp.Api/Services/EloRatingService.cs` *(baru)*
* `src/QuizApp.Api/Services/DuelBotService.cs` *(baru)*
* `src/QuizApp.Api/Services/AchievementService.cs` *(baru)*
* `src/QuizApp.Api/Services/DuelService.cs` *(baru)*
* `src/QuizApp.Api/Endpoints/DuelEndpoints.cs` *(baru)*
* `src/QuizApp.Api/Models/DuelModels.cs` *(baru)*

### Langkah Pengerjaan
1. **Mesin Penilaian 3 Lapis (`EloRatingService.cs` & `AchievementService.cs`):**
   * **Skor Pertandingan**: Benar = `+100` + Speed Bonus $\lfloor 50 \times \frac{\text{sisa\_ms}}{\text{batas\_ms}} \rfloor$ (`0–50`), Salah/Timeout = `0`. Tie-breaker: total skor → total benar → total `elapsed_ms` tercepat → seri.
   * **Elo Rating + Anti-Exploit**:
     * Ranked/Quick Match: `K = 32` (<20 match) / `K = 24` ($\ge$20 match), floor `100`, update `peak_duel_rating` bila mencetak rekor tertinggi baru.
     * Friendly Duel antar teman yang sama: maks `duel_friendly_ranked_daily_cap` (`3×/hari`) dihitung Elo, selebihnya otomatis `is_ranked = 0`.
     * Lawan Bot AI: `K = 10` dan tidak menaikkan rating melewati `duel_bot_elo_cap` (`1200`).
     * Hitung divisi gelar otomatis (*Bronze → Grandmaster*).
   * **XP, Level & Achievements**:
     * Tambah XP (`+60` menang, `+35` seri, `+20` kalah, `+15` per ronde sempurna 3/3) dan naikkan `duel_level`.
     * Evaluasi otomatis lencana (*First Blood*, *Hat-Trick 3 Streak*, *Unstoppable 5 Streak*, *Perfectionist 3/3*, *Tactician*, *Top 10 Legend*) ke `user_achievements` yang membuka aksesoris/bingkai Avatar.
2. **Persona Bot AI (`DuelBotService.cs`):**
   * 10 persona Bot realistis (nama, avatar modular SVG, rating) dengan probabilitas benar adaptif & simulasi waktu jawab alami, menulis ke `duel_answers` dengan `player_slot = 2, user_id = NULL`.
3. **Mesin State Pertandingan & `duel_question_states` (`DuelService.cs`):**
   * Buat match + ronde 1 dengan 3 opsi kategori acak `UMUM`.
   * Saat pemain membuka soal (`GET /round/play` atau per soal), buat/baca baris `duel_question_states` dengan `shuffled_options_json`, `option_map_json`, `opened_at`, dan `deadline_at` di PostgreSQL.
   * Saat `POST /round/answer`: hitung `elapsed_ms` dari `opened_at` server, cek `deadline_at` (+ toleransi latensi jaringan 1,5 detik), perbarui `questions.times_answered`, `times_correct`, dan `option_stats_json`, lalu kembalikan hasil + **Fakta Ajaib (`fun_fact`)**.
   * Saat ronde 6 selesai oleh kedua slot → finalisasi pemenang, Elo, XP, Achievements, dan update `duel_classic_wins` / `duel_tactical_wins` / `duel_perfect_rounds`.
4. **Endpoint Inti Duel (`DuelEndpoints.cs`):**
   * `GET /quiz/api/duel/lobby` — undangan masuk, duel aktif, riwayat duel, dan ringkasan *Category Mastery* (akurasi per 6 kategori).
   * `POST /quiz/api/duel/challenge` (Teman / Quick Match / Bot) & `POST /quiz/api/duel/{id}/rematch`.
   * `POST /quiz/api/duel/{id}/accept`, `/decline`, `/forfeit`.
   * `GET /quiz/api/duel/{id}` — papan skor *head-to-head* 6 ronde lengkap.
   * `POST /quiz/api/duel/{id}/round/choose-category`, `GET /quiz/api/duel/{id}/round/play`, `POST /quiz/api/duel/{id}/round/answer`.

### Checklist Selesai Fase G3
- [x] Duel 6 ronde × 3 PG (18 soal unik) antara 2 manusia & melawan Bot berjalan penuh di PostgreSQL.
- [x] Penilaian 3 lapis (*Match Score + Speed Bonus*, *Elo Anti-Win-Trading & Bot Cap*, *XP/Level/Achievements*) terverifikasi akurat.
- [x] Refresh browser di tengah soal tidak mereset timer karena `deadline_at` tersimpan di `duel_question_states`.

---

## Fase G4 — Mode Taktis (*Tactical Power-Ups*) Server-Authoritative

**Tujuan:** Menghidupkan **Mode Taktis** dengan kartu strategi persisten di `duel_question_states` yang 100% divalidasi oleh server.

### Target File
* `src/QuizApp.Api/Services/DuelService.cs`
* `src/QuizApp.Api/Endpoints/DuelEndpoints.cs`
* `src/QuizApp.Api/Models/DuelModels.cs`

### Langkah Pengerjaan
1. **Kuota Kartu Mode Taktis per Pemain:**
   * `fifty_fifty` (`2×`), `double_points` (`1×`), `extra_time` (`1×`), `crowd_stats` (`1×`), dan `shield` (`1×` — opsional via setting).
   * Tolak penggunaan kartu pada `mode == "classic"` (`400 BadRequest`).
2. **Endpoint Aktivasi Kartu (`POST /quiz/api/duel/{id}/round/powerup`):**
   * Simpan status aktivasi langsung di `duel_question_states.active_powerups_json` dan `eliminated_options_json` dalam transaksi bersama pengurangan kuota di `duel_matches`:
     * **`fifty_fifty`**: pilih 2 indeks opsi salah acak dari `option_map_json`, simpan agar konsisten bila halaman di-refresh.
     * **`double_points`**: tandai `2×` pada `active_powerups_json` → menggandakan `base_points + speed_bonus` saat benar.
     * **`extra_time`**: geser `deadline_at` maju `+10 detik` langsung di PostgreSQL.
     * **`crowd_stats`**: baca `questions.option_stats_json` lalu petakan kembali ke urutan opsi teracak di layar pemain via `option_map_json` (dengan fallback distribusi natural jika total sampel < 10).
     * **`shield`**: bila jawaban salah, tetap beri 50% `base_points` (+50 poin) dan tidak memutus syarat ronde sempurna.
3. **Bonus Ronde Sempurna Mode Taktis:**
   * Jika 3/3 benar pada 1 ronde Mode Taktis (atau terlindungi `shield`), tambahkan `+50 poin` bonus ronde.

### Checklist Selesai Fase G4
- [x] Kuota power-up berkurang persisten; refresh halaman tetap mempertahankan efek `50:50`, `2× Poin`, dan tambahan `+10 Detik`.
- [x] Upaya memakai kuota habis, duplikat power-up pada soal yang sama, atau memanggil endpoint di Mode Klasik ditolak (`400`).

---

## Fase G5 — Modul Hall of Fame Khusus Duel Otak / Quiz Duel

**Tujuan:** Membangun **Modul Hall of Fame Khusus Duel Otak** yang prestisius, terpisah penuh dari *Hall of Fame Sekolah*, mendukung 5 kategori kehormatan, filter periode (*All-Time / Mingguan / Bulanan*), serta arsip legenda juara musiman.

### Target File
* `src/QuizApp.Api/Services/DuelHallOfFameService.cs` *(baru)*
* `src/QuizApp.Api/Endpoints/DuelHallOfFameEndpoints.cs` *(baru)*
* `src/QuizApp.Api/Models/DuelModels.cs`

### Langkah Pengerjaan
1. **Engine Agregasi 5 Kategori Hall of Fame Duel (`DuelHallOfFameService.cs`):**
   * **`category=elo`** *(Grandmaster Elo)*: Urutkan berdasarkan `duel_rating DESC, peak_duel_rating DESC, duel_wins DESC` (All-Time), atau total kenaikan/poin menang pada periode `weekly`/`monthly` dari `duel_matches WHERE status='finished' AND finished_at >= @since`.
   * **`category=classic`** *(Raja Mode Klasik)*: Peringkat berdasarkan kemenangan & total skor khusus `mode = 'classic'`.
   * **`category=tactical`** *(Raja Mode Taktis)*: Peringkat berdasarkan kemenangan & total skor khusus `mode = 'tactical'`.
   * **`category=streak`** *(Unstoppable & Perfectionist)*: Peringkat berdasarkan `duel_best_streak DESC, duel_perfect_rounds DESC, duel_wins DESC`.
   * **`category=friends`** *(Hall of Fame Lingkaran Teman)*: Filter pemain yang berada di daftar `friendships` (`status = 'accepted'`) + diri sendiri.
   * Setiap entri menyertakan: `rank`, `userId`, `fullName`, `avatarId`, `avatarConfig`, `proTier`, `division`, `duelRating`, `peakDuelRating`, `duelLevel`, `wins`, `losses`, `draws`, `winRatePercent`, `bestStreak`, `perfectRounds`, `primaryMetric`.
   * Sertakan objek **`myStanding`**: peringkat saya saat ini, jarak poin ke peringkat tepat di atas saya (`gapToNextRank`), dan apakah saya sudah masuk Top 3 / Top 10.
2. **Arsip Legenda Juara Musiman (*Seasonal Legends*):**
   * Method `ArchiveSeasonSnapshot(seasonKey, periodType)` menyimpan Top 3 per kategori (`elo`, `classic`, `tactical`, `streak`) secara idempoten ke `duel_hall_of_fame_seasons` dan otomatis membuka lencana **`SEASON_CHAMPION`** (+ bingkai Avatar *Grandmaster* / *Legend*) bagi para juara.
3. **Endpoint Hall of Fame Duel (`DuelHallOfFameEndpoints.cs`):**
   * `GET /quiz/api/duel/hall-of-fame?category=elo|classic|tactical|streak|friends&period=all|weekly|monthly&limit=50`
   * `GET /quiz/api/duel/hall-of-fame/seasons?periodType=monthly|weekly&limit=12` — daftar arsip juara musim/bulan lalu beserta podium Top 3-nya.
   * `GET /quiz/api/duel/hall-of-fame/me` — ringkasan prestasi Hall of Fame pribadi (peringkat di tiap kategori, gelar divisi, *peak rating*, dan riwayat trofi musiman).
   * **Guard Ketat:** Menggunakan `RequireDuelEligible` sehingga 100% terpisah dari `/quiz/api/hall-of-fame` (Hall of Fame Sekolah untuk siswa `SD`/`SMP`/`SMA`).

### Checklist Selesai Fase G5
- [x] Seluruh 5 kategori (`elo`, `classic`, `tactical`, `streak`, `friends`) × 3 periode (`all`, `weekly`, `monthly`) mengembalikan urutan akurat dan `myStanding` yang benar di PostgreSQL 16.
- [x] Arsip juara musiman tersimpan idempoten di `duel_hall_of_fame_seasons` dan membuka lencana/bingkai juara.
- [x] Hall of Fame Sekolah (`/quiz/api/hall-of-fame`) tidak berubah dan tidak tercampur data Duel.

---

## Fase G6 — Real-Time Live Duel (`SignalR Hub`), Quick Emotes, Background Workers & Nginx WS

**Tujuan:** Menghidupkan duel **di waktu yang sama secara real-time**, reaksi cepat non-toksik, matchmaking & expiry otomatis, snapshot musiman Hall of Fame, serta proxy WebSocket Nginx.

### Target File
* `src/QuizApp.Api/Hubs/DuelHub.cs` *(baru)*
* `src/QuizApp.Api/Services/PresenceTracker.cs` *(baru)*
* `src/QuizApp.Api/Services/DuelBackgroundWorker.cs` *(baru)*
* `src/QuizApp.Api/Program.cs`
* `Deployment/nginx.conf`

### Langkah Pengerjaan
1. **Presence Tracker & SignalR Hub (`PresenceTracker.cs`, `DuelHub.cs`):**
   * Daftarkan `builder.Services.AddSignalR()` dan `app.MapHub<DuelHub>("/quiz/hubs/duel")` di `Program.cs`.
   * Autentikasi Bearer token via header / query `?access_token=...` + verifikasi `RequireDuelEligible`.
   * Event Hub:
     * `FriendPresenceChanged(userId, isOnline)`
     * `ChallengeReceived(matchSummary)` & `MatchMatched(matchId, opponent)`
     * `MatchUpdated(matchSnapshot)` (sinkronisasi kategori, skor live, power-up, & hasil akhir)
     * `QuickEmoteReceived(matchId, fromUserId, emoteCode)` — 6 emote non-toksik yang divalidasi whitelist & di-throttle di server!
     * `OpponentDisconnected(userId, graceSeconds)` & `OpponentReconnected(userId)` (grace period 20 detik).
   * Mode **Hybrid**: bila lawan offline, aksi tetap tersimpan di PostgreSQL dan berjalan mulus sebagai Turn-Based Duel.
2. **Background Worker (`DuelBackgroundWorker.cs`):**
   * **Loop Matchmaking (tiap 2 detik)**: pasangkan antrean Elo terdekat (±150 melebar +100 tiap 5 detik) + Bot AI fallback setelah `duel_bot_wait_seconds`.
   * **Loop Expiry & WO (tiap 60 detik)**: selesaikan duel kadaluarsa sebagai WO & update Elo.
   * **Loop Arsip Hall of Fame Musiman (harian)**: otomatis arsipkan juara mingguan/bulanan saat pergantian periode ke `duel_hall_of_fame_seasons`.
3. **Rate Limiting (`Program.cs`) & Nginx WebSocket (`Deployment/nginx.conf`):**
   * Aktifkan `AddRateLimiter` untuk auth, challenge, search teman, emotes, dan submit jawaban.
   * Tambahkan `location /quiz/hubs/` dengan `Upgrade`, `Connection "upgrade"`, `proxy_read_timeout 3600s` serta routing `/duel/`.

### Checklist Selesai Fase G6
- [x] Dua klien online menerima tantangan, skor ronde, dan Quick Emotes secara real-time (< 500 ms) lewat `/quiz/hubs/duel`.
- [x] Quick Match memasangkan 2 pemain acak atau jatuh ke Bot AI setelah 12 detik; duel expired otomatis WO.
- [x] `Deployment/nginx.conf` valid dan meneruskan WebSocket dengan benar.

---

## Fase G7 — Antarmuka Klien Modern & PWA (`/duel/`)

**Tujuan:** Membangun klien **Duel Otak** penuh warna, responsif (mobile-first & desktop), installable sebagai PWA, dengan **Avatar Builder SVG interaktif**, papan duel 6 ronde, Mode Taktis, Fakta Ajaib, dan halaman **Hall of Fame Duel Otak** — terpisah bersih dari `/quiz/` iPad 1.

### Target File
* `src/QuizApp.Api/wwwroot/duel/index.html` *(baru)*
* `src/QuizApp.Api/wwwroot/duel/duel.css` *(baru)*
* `src/QuizApp.Api/wwwroot/duel/avatar-renderer.js` *(baru — renderer SVG modular reusable)*
* `src/QuizApp.Api/wwwroot/duel/duel.js` *(baru)*
* `src/QuizApp.Api/wwwroot/duel/manifest.json` *(baru — PWA)*
* `src/QuizApp.Api/wwwroot/duel/lib/signalr-client.js` *(lokal, bebas CDN luar)*
* `src/QuizApp.Api/wwwroot/quiz/index.html` & `menu.js` *(tambahkan tombol akses cepat `⚔️ Arena Duel Otak` khusus pada Dashboard `UMUM` saja)*

### Langkah Pengerjaan
1. **Gerbang Autentikasi Wajib (`#duel-auth-view`):** Login/Register `UMUM` (berbagi token dengan `/quiz/`), pesan ramah kembali ke `/quiz/` bila akun siswa.
2. **Modul Pembentukan Avatar Interaktif (`#duel-avatar-modal` + `avatar-renderer.js`):**
   * Pratinjau live SVG besar di atas + tab 6 layer (*Wajah, Rambut/Hijab, Mata, Mulut, Aksesoris, Baju/Latar & Bingkai*).
   * Tombol **🎲 Acak Avatar**, **Preset Cepat**, dan indikator gembok + syarat buka untuk item *unlockable*.
3. **Lobby Duel & Statistik Kategori (`#duel-lobby-view`):**
   * Kartu profil (Avatar SVG + Bingkai Divisi + Elo + Level XP + Win Streak + toggle SFX), grafik mini **Category Mastery** (6 kategori), aksi **Quick Match** / **Tantang Teman** (pilih Klasik/Taktis), undangan masuk, duel aktif, & riwayat.
4. **Arena Duel 6 Ronde & Mode Taktis (`#duel-match-view`, `#duel-play-view`):**
   * Papan 6 ronde *head-to-head* (Avatar SVG kiri vs kanan, 3 titik hasil/ronde, tombol **Quick Emotes**, tombol **Rematch** di akhir).
   * Layar soal: timer bar sinkron server, 4 opsi penuh warna, bar kartu Taktis (`50:50`, `2× Poin`, `+10s`, `Statistik`, `Perisai`), dan kartu **💡 Fakta Ajaib** setelah menjawab.
5. **Halaman Hall of Fame Khusus Duel Otak (`#duel-hof-view`):**
   * **Podium Juara 1–3** (mahkota emas/perak/perunggu + Avatar SVG + Bingkai Divisi + rating/skor).
   * Tab 5 kategori (*🏆 Grandmaster Elo*, *🛡️ Raja Klasik*, *🎯 Raja Taktis*, *🔥 Streak & Sempurna*, *👥 Teman*) + filter periode (*Sepanjang Masa / Mingguan / Bulanan*).
   * Seksi **🏅 Arsip Legenda Musiman** (pemenang bulan/minggu sebelumnya) dan **Kartu Posisi Kamu** di bagian bawah layar.
6. **Tab Teman & Pencapaian (*Achievements*):**
   * Salin `friend_code`, cari teman, indikator online real-time, rekor *Head-to-Head*, tombol *Tantang*, dan galeri lencana terbuka/terkunci.

### Checklist Selesai Fase G7
- [x] Avatar Builder SVG dapat merakit, mengacak, dan menyimpan avatar yang langsung tampil seragam di Lobby, Arena Duel, Teman, dan Hall of Fame Duel.
- [x] Seluruh tab Hall of Fame Duel (5 kategori × 3 periode + Arsip Musiman + Podium 1–3) tampil responsif di HP dan Desktop tanpa CDN luar.
- [x] Halaman siswa `/quiz/` untuk akun `SD`/`SMP`/`SMA` tetap bersih dan lulus `Phase5LegacyClientAuditTests`.

---

## Fase G8 — Integrasi Panel Admin (`/quiz/admin/`)

**Tujuan:** Memberi Admin kendali penuh atas kebijakan Duel Otak, pengelolaan Fakta Ajaib, pemantauan pertandingan, dan moderasi **Hall of Fame Duel**.

### Target File
* `src/QuizApp.Api/Endpoints/AdminEndpoints.cs`
* `src/QuizApp.Api/wwwroot/quiz/admin/index.html`
* `src/QuizApp.Api/wwwroot/quiz/admin/admin.js`

### Langkah Pengerjaan
1. **Modul 3 (Konfigurasi Aplikasi):** Blok *Kebijakan Gamifikasi & Duel Otak* (semua key `duel_*` termasuk `duel_allow_students`, `duel_friendly_ranked_daily_cap`, `duel_bot_elo_cap`, & `show_fun_fact_students`).
2. **Modul 6 (Bank Soal) & Modul 4 (Import/Export):** Input `fun_fact` (*Fakta Ajaib*) + indikator status di tabel Bank Soal.
3. **Monitoring Duel & Moderasi Hall of Fame Duel:**
   * `GET /quiz/api/admin/duels/stats` & `GET /quiz/api/admin/duels` (berpagination).
   * `POST /quiz/api/admin/duels/hall-of-fame/snapshot` — pemicu manual arsip juara musim/bulan Hall of Fame Duel.
   * `POST /quiz/api/admin/users/{id}/reset-duel-rating` — reset rating/streak akun curang (tercatat di Audit Trail).
   * Perbarui `BuildDatabaseStats` menampilkan seluruh **18 tabel** PostgreSQL/SQLite.

### Checklist Selesai Fase G8
- [x] Admin dapat mengatur seluruh kebijakan Duel, mengelola `fun_fact`, memicu arsip Hall of Fame Duel, dan memoderasi rating (tercatat di Audit Trail).
- [x] Ringkasan Database Admin menampilkan seluruh 18 tabel dengan akurat.

---

## Fase G9 — Pengujian Otomatis (`Phase9`–`Phase11`), Audit Isolasi & Deployment Docker

**Tujuan:** Memverifikasi seluruh fitur gamifikasi, Avatar Builder, Duel Klasik/Taktis, Hall of Fame Duel, dan SignalR real-time di **PostgreSQL 16** dan Docker Compose tanpa regresi pada mode siswa.

### Target File
* `src/QuizApp.Tests/Phase8PostgreSqlTests.cs` *(diperluas untuk verifikasi PG16 Fase G1–G8 + SignalR WebSocket)*
* `src/QuizApp.Tests/Phase9SocialAndAvatarTests.cs` *(baru)*
* `src/QuizApp.Tests/Phase10DuelEngineAndTacticalTests.cs` *(baru)*
* `src/QuizApp.Tests/Phase11HallOfFameAndSignalRTests.cs` *(baru)*
* `Deployment/DEPLOY_DOCKER.md` & `README.md`

### Langkah Pengerjaan
1. **`Phase9SocialAndAvatarTests.cs`:** Uji Avatar Builder (validasi 6 layer, preset, penolakan item terkunci), `friend_code`, daftar teman, *Head-to-Head*, dan isolasi `403` akun siswa.
2. **`Phase10DuelEngineAndHallOfFameTests.cs`:**
   * Uji simulasi penuh 6 ronde Klasik & Taktis (manusia & Bot AI), `duel_question_states` anti-cheat timer & power-up, rumus penilaian 3 lapis (anti-win-trading cap 3×/hari & bot Elo cap 1200), Fakta Ajaib, XP/Achievements.
   * Uji penuh **Modul Hall of Fame Duel** (5 kategori × 3 periode, `myStanding`, arsip `duel_hall_of_fame_seasons`, dan memastikan `/quiz/api/hall-of-fame` siswa tetap terisolasi).
3. **`Phase11SignalRAndPostgresDuelTests.cs`:**
   * Uji koneksi 2 klien SignalR nyata (live challenge, update ronde, Quick Emotes) + jalankan seluruh suite pengujian terhadap kontainer **PostgreSQL 16** nyata (`QUIZAPP_TEST_PG_CONN`).
   * Verifikasi `Phase5LegacyClientAuditTests` dan seluruh 62 pengujian lama (`Phase1`–`Phase8`) tetap 100% lulus.
4. **Validasi Docker Stack Penuh:** Uji `docker compose config` & akses melalui Nginx Port `3388` (`/quiz/`, `/duel/`, `/quiz/admin/`, `/quiz/hubs/duel`).

### Checklist Selesai Fase G9
- [x] 100% suite pengujian (`Phase1`–`Phase11`) lulus di SQLite & **PostgreSQL 16**.
- [x] `node --check` lulus di seluruh file JS (`/quiz/js/*.js`, `/quiz/admin/admin.js`, `/duel/*.js`).
- [x] `docker compose up -d --build` berjalan sehat untuk 3 kontainer (`quizapp-postgres`, `quizapp-api`, `quizapp-nginx`).

---

## Ringkasan Urutan Eksekusi

```text
Fase G1 (Skema PostgreSQL 8 Tabel Baru + fun_fact + Settings)
   │
   ▼
Fase G2 (Modul Pembentukan Avatar SVG + Teman + Guard Isolasi Siswa)
   │
   ▼
Fase G3 (Mesin Duel Klasik + Penilaian 3 Lapis + Bot AI + XP/Achievements)
   │
   ▼
Fase G4 (Mode Taktis: 50:50, 2x Poin, +10 Detik, Statistik, Perisai)
   │
   ▼
Fase G5 (Modul Hall of Fame Khusus Duel Otak: 5 Kategori + Arsip Musiman)
   │
   ▼
Fase G6 (SignalR Real-Time + Quick Emotes + Workers + Rate Limiter + Nginx WS)
   │
   ▼
Fase G7 (Klien Modern /duel/ + Avatar Builder UI + Hall of Fame Duel UI + PWA)
   │
   ▼
Fase G8 (Panel Admin: Kebijakan Duel, Fakta Ajaib & Moderasi Hall of Fame)
   │
   ▼
Fase G9 (Testing Phase9–Phase11 + Live PostgreSQL 16 + Docker Stack)
```
