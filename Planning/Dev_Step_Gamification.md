# Tahapan Pengembangan (Development Steps): Gamification & Duel Otak

**Dokumen Referensi:** [Gamification.md](./Gamification.md) & [Dev_Step.md](./Dev_Step.md)  
**Target Database:** PostgreSQL 16 (`Npgsql 8.0.5`) — dengan fallback SQLite untuk pengujian lokal tanpa Docker  
**Target Klien Mode Duel:** Browser Modern Mobile/Desktop + PWA (`/duel/`) — siap dikonsumsi Mobile App (Android/Flutter) via API & SignalR Hub yang sama  
**Target Klien Mode Siswa (Dipertahankan Utuh):** Apple iPad 1 (Safari iOS 5.1.1) di `/quiz/` (100% Pure ES5 & CSS Klasik)  
**Stack:** ASP.NET Core 8 Minimal API + SignalR + Rate Limiter + `IHostedService` + PostgreSQL 16 + Nginx WebSocket Proxy

---

## Aturan Teknis Lintas Fase (Wajib Dipatuhi)

1. **Zero Regression untuk Mode Belajar Siswa (`/quiz/`):**
   * Seluruh alur siswa (`SD` / `SMP` / `SMA`), 5 Nyawa Global, Semester 1/2, Ujian Akhir, Lapor Kelulusan, dan Hall of Fame **tidak boleh rusak atau terganggu**.
   * Audit `Phase5LegacyClientAuditTests` (100% ES5 murni & CSS2.1 pada `/quiz/`) wajib tetap lulus 100%.
2. **Isolasi Ketat Mode & *Auth-First*:**
   * Seluruh API `/quiz/api/duel/*`, `/quiz/api/social/*`, dan `/quiz/hubs/duel` **wajib terautentikasi** (Bearer Token).
   * Akun `SD`/`SMP`/`SMA` ditolak (`403 Forbidden`) selama kebijakan Admin `duel_allow_students = false` (default).
3. **Otoritas Server (*Server-Authoritative*):**
   * Daftar kategori ronde, soal 6 ronde, kunci jawaban, durasi jawab (`elapsed_ms`), kuota kartu Mode Taktis (`50:50`, `2× Poin`, `+10 Detik`, `Statistik`), dan perhitungan Elo **seluruhnya diproses & divalidasi di server**.
4. **Persistensi Penuh di PostgreSQL 16:**
   * Seluruh state pertandingan duel disimpan persisten di PostgreSQL (bukan in-memory saja), sehingga aman saat restart kontainer maupun perpindahan koneksi real-time ↔ turn-based.

---

## Fase G1 — Fondasi Skema PostgreSQL, Fakta Ajaib & Pengaturan Gamifikasi

**Tujuan:** Menyiapkan seluruh struktur tabel gamifikasi di PostgreSQL 16 (dan fallback SQLite), migrasi kolom `users` & `questions`, pengaturan Admin default, serta dukungan kolom `fun_fact` di Import/Export.

### Target File
* `src/QuizApp.Api/Data/Schema.cs`
* `src/QuizApp.Api/Services/AppSettingsService.cs`
* `src/QuizApp.Api/Services/ImportExportService.cs`
* `src/QuizApp.Api/Models/AdminModels.cs` & `src/QuizApp.Api/Endpoints/AdminEndpoints.cs`

### Langkah Pengerjaan
1. **Migrasi Kolom Tabel Eksisting (`Schema.cs`):**
   * Tambahkan kolom idempoten pada `users`:
     * `avatar_id TEXT NOT NULL DEFAULT 'av_01'`
     * `friend_code TEXT UNIQUE NULL` (auto-generate kode 8 karakter alfanumerik saat registrasi / backfill untuk user lama)
     * `duel_rating INTEGER NOT NULL DEFAULT 1000`
     * `duel_wins INTEGER NOT NULL DEFAULT 0`
     * `duel_losses INTEGER NOT NULL DEFAULT 0`
     * `duel_draws INTEGER NOT NULL DEFAULT 0`
     * `duel_streak INTEGER NOT NULL DEFAULT 0`
     * `duel_best_streak INTEGER NOT NULL DEFAULT 0`
   * Tambahkan kolom idempoten pada `questions`:
     * `fun_fact TEXT NULL`
     * `times_answered BIGINT NOT NULL DEFAULT 0`
     * `times_correct BIGINT NOT NULL DEFAULT 0`
2. **Pembuatan 5 Tabel Gamifikasi Baru (`PostgresSql` & `Sql` di `Schema.cs`):**
   * `friendships` (`id`, `requester_id`, `addressee_id`, `status` [`pending`|`accepted`|`blocked`], `created_at`, `updated_at`, `UNIQUE(requester_id, addressee_id)`).
   * `duel_matches` (`id`, `mode` [`classic`|`tactical`], `match_type` [`realtime`|`turn_based`|`bot`], `education_level`, `player1_id`, `player2_id` [nullable jika bot], `bot_profile_json`, `status` [`waiting_accept`|`in_progress`|`finished`|`declined`|`expired`], `total_rounds`, `questions_per_round`, `seconds_per_question`, `current_round`, `current_turn_user_id`, `p1_score`, `p2_score`, `p1_total_ms`, `p2_total_ms`, `p1_powerups_json`, `p2_powerups_json`, `winner_id`, `p1_rating_delta`, `p2_rating_delta`, `expires_at`, `created_at`, `finished_at`).
   * `duel_rounds` (`id`, `match_id`, `round_number`, `chooser_user_id`, `offered_subject_ids_json`, `chosen_subject_id`, `question_ids_json`, `p1_completed`, `p2_completed`, `started_at`, `completed_at`, `UNIQUE(match_id, round_number)`).
   * `duel_answers` (`id`, `match_id`, `round_number`, `user_id` [0 untuk bot], `question_id`, `selected_option`, `is_correct`, `points_awarded`, `elapsed_ms`, `powerup_used`, `answered_at`, `UNIQUE(match_id, round_number, user_id, question_id)`).
   * `duel_matchmaking_queue` (`id`, `user_id` UNIQUE, `education_level`, `mode`, `rating`, `enqueued_at`).
   * Buat indeks penting: `ix_duel_matches_p1`, `ix_duel_matches_p2`, `ix_duel_matches_status`, `ix_duel_answers_match`, `ix_friendships_users`, `ix_users_duel_rating`.
3. **Konfigurasi Kebijakan Duel Default (`AppSettingsService.cs`):**
   * Tambahkan key default: `duel_enabled` (`true`), `duel_allow_students` (`false`), `duel_tactical_enabled` (`true`), `duel_rounds_count` (`6`), `duel_questions_per_round` (`3`), `duel_seconds_per_question` (`20`), `duel_bot_fallback` (`true`), `duel_bot_wait_seconds` (`12`), `duel_turn_timeout_hours` (`48`), `duel_max_active_matches` (`5`), `show_fun_fact_students` (`false`).
4. **Dukungan `fun_fact` pada Bank Soal & Import/Export:**
   * Tambahkan field opsional `FunFact` pada `QuestionUpsertRequest`, CRUD Bank Soal, dan kolom opsional `fakta_ajaib` pada template/impor/ekspor CSV & Excel.

### Checklist Selesai Fase G1
- [ ] `Schema.Ensure` sukses idempoten membuat 15 tabel (10 lama + 5 baru) di **PostgreSQL 16** dan **SQLite**.
- [ ] Seluruh 62 pengujian eksisting (`Phase1`–`Phase8`) tetap lulus tanpa regresi.
- [ ] Impor & edit soal dengan kolom `fun_fact` tersimpan dan terbaca kembali dengan akurat.

---

## Fase G2 — Sistem Avatar Preset, Pertemanan & Guard Isolasi Mode

**Tujuan:** Membangun identitas sosial pengguna (Avatar Preset + `friend_code` + Daftar Teman) serta middleware/helper proteksi ketat agar hanya pengguna terdaftar yang berhak yang dapat mengakses arena Duel.

### Target File
* `src/QuizApp.Api/Services/AvatarCatalog.cs` *(baru)*
* `src/QuizApp.Api/Services/SocialService.cs` *(baru)*
* `src/QuizApp.Api/Endpoints/SocialEndpoints.cs` *(baru)*
* `src/QuizApp.Api/Models/SocialModels.cs` *(baru)*
* `src/QuizApp.Api/Services/AuthContext.cs` & `src/QuizApp.Api/Endpoints/AuthEndpoints.cs`
* `src/QuizApp.Api/wwwroot/duel/img/avatars/` *(16–24 aset avatar ringan)*

### Langkah Pengerjaan
1. **Katalog Avatar Preset (`AvatarCatalog.cs`):**
   * Definisikan 16–24 avatar ilustrasi ringan (`av_01` s.d. `av_24`, nama, warna latar, kategori tema: *Ilmuwan, Astronot, Detektif, Penjelajah, Musisi, Koki, Dokter, Robot*, dll.).
   * Simpan aset ringan (< 25 KB per gambar) di `wwwroot/duel/img/avatars/`.
2. **Pembaruan Profil Pengguna (`AuthContext.cs` & `AuthEndpoints.cs`):**
   * Auto-generate `friend_code` unik (format mis. `QP-7X9K2M`) saat registrasi & backfill otomatis untuk akun yang sudah ada.
   * Sertakan `avatarId`, `friendCode`, `duelRating`, `duelWins`, `duelLosses`, `duelDraws`, dan `duelStreak` di `StudentProfileDto` (tetap backward-compatible dengan klien `/quiz/`).
3. **Guard Isolasi Mode (`AuthHelper.RequireDuelEligible`):**
   * Periksa token login valid → cek `duel_enabled == true` → cek `education_level == "UMUM"` (atau `duel_allow_students == true`). Jika tidak memenuhi, kembalikan `403 Forbidden` dengan kode `DUEL_NOT_ALLOWED`.
4. **Endpoint Sosial (`SocialEndpoints.cs`):**
   * `GET /quiz/api/social/avatars` — daftar avatar preset & status aktif user.
   * `PUT /quiz/api/social/avatar` — ganti `avatar_id` (validasi terhadap `AvatarCatalog`).
   * `GET /quiz/api/social/friends` — daftar teman aktif, permintaan masuk (`incoming`), dan permintaan terkirim (`outgoing`).
   * `GET /quiz/api/social/users/search?q=...` — cari pengguna `UMUM` berdasarkan `friend_code`, nama, atau email (terbatas max 20 hasil, tidak membocorkan data sensitif seperti no. HP/password).
   * `POST /quiz/api/social/friends/request` — kirim permintaan pertemanan.
   * `POST /quiz/api/social/friends/{id}/accept` & `/decline` & `DELETE /quiz/api/social/friends/{id}`.

### Checklist Selesai Fase G2
- [ ] Akun siswa `SD`/`SMP`/`SMA` ditolak `403 Forbidden` saat memanggil API sosial/duel (ketika `duel_allow_students = false`).
- [ ] Pengguna `UMUM` dapat memilih avatar, melihat `friend_code`, mencari teman, dan menerima permintaan pertemanan.
- [ ] Permintaan pertemanan duplikat atau menambah diri sendiri ditolak dengan status HTTP yang tepat (`400`/`409`).

---

## Fase G3 — Mesin Duel Otak (Mode Klasik 6 Ronde × 3 PG, Bot AI & Top List Elo)

**Tujuan:** Membangun mesin inti pertandingan **Duel Otak Mode Klasik** yang persisten di PostgreSQL, lengkap dengan pengacakan kategori/soal, simulasi lawan Bot AI, perhitungan Elo Rating, dan papan peringkat **Top List**.

### Target File
* `src/QuizApp.Api/Services/EloRatingService.cs` *(baru)*
* `src/QuizApp.Api/Services/DuelBotService.cs` *(baru)*
* `src/QuizApp.Api/Services/DuelService.cs` *(baru)*
* `src/QuizApp.Api/Endpoints/DuelEndpoints.cs` *(baru)*
* `src/QuizApp.Api/Models/DuelModels.cs` *(baru)*

### Langkah Pengerjaan
1. **Mesin Elo Rating (`EloRatingService.cs`):**
   * Rumus Elo standar: $E_A = \frac{1}{1 + 10^{(R_B - R_A)/400}}$, $\Delta R_A = \text{round}(K \cdot (S_A - E_A))$.
   * `K = 32` untuk < 20 pertandingan, `K = 24` untuk >= 20 pertandingan; lantai rating minimum `100`.
   * Lawan Bot AI memakai bobot `K = 12` agar Top List tetap adil terhadap pertandingan antar-manusia.
   * Perbarui `duel_wins`, `duel_losses`, `duel_draws`, `duel_streak`, dan `duel_best_streak` dalam satu transaksi PostgreSQL.
2. **Persona Bot AI (`DuelBotService.cs`):**
   * Sediakan 8–12 persona Bot realistis (nama, avatar, rentang rating) dengan probabilitas benar adaptif (mis. 55%–80% sesuai rating pemain) dan waktu jawab simulasi realistis (`elapsed_ms`).
   * Saat pemain menyelesaikan 1 ronde melawan Bot, Bot langsung mengisi jawaban ronde tersebut & memilih kategori ronde berikutnya (jika gilirannya) secara deterministik di server.
3. **Mesin State Pertandingan 6 Ronde (`DuelService.cs`):**
   * **Pembuatan Match**: Validasi jumlah duel aktif `<= duel_max_active_matches`; buat `duel_matches` + generate ronde 1 dengan 3 opsi kategori acak dari `subjects` (`UMUM` aktif yang memiliki soal PG cukup).
   * **Pemilihan Kategori Ronde**: Hanya `chooser_user_id` yang boleh memilih 1 dari 3 kategori yang ditawarkan; server langsung mengunci 3 soal PG acak yang **belum pernah muncul pada ronde sebelumnya di match yang sama**.
   * **Pengambilan Soal Ronde**: Acak posisi opsi A–D (Fisher-Yates per pemain atau konsisten per ronde via mapping server) **tanpa mengirim `answer_key`**.
   * **Submit Jawaban**:
     * Verifikasi opsi di server, hitung `is_correct` & skor dasar (+ bonus kecepatan opsional untuk tie-breaker `elapsed_ms`), perbarui statistik global `questions.times_answered` & `times_correct`.
     * Kembalikan `isCorrect`, `correctOption` (setelah dijawab), `funFact` (*Fakta Ajaib*), skor ronde terbaru, dan status apakah ronde/duel selesai.
   * **Penyelesaian Match (Ronde 6 Tuntas)**:
     * Tentukan pemenang (`p1_score` vs `p2_score`, tie-breaker `p1_total_ms` vs `p2_total_ms`, atau seri).
     * Jalankan `EloRatingService` dan simpan `p1_rating_delta`, `p2_rating_delta`, `winner_id`, `finished_at`.
4. **Endpoint Duel & Top List (`DuelEndpoints.cs`):**
   * `GET /quiz/api/duel/lobby` — daftar undangan masuk, duel aktif (giliran saya / menunggu lawan), dan riwayat 20 duel terakhir.
   * `POST /quiz/api/duel/challenge` — tantang teman (`targetUserId`), cari lawan acak (`matchmaking`), atau langsung latih tanding Bot (`bot`), dengan parameter `mode: "classic" | "tactical"`.
   * `POST /quiz/api/duel/{id}/accept`, `/decline`, `/forfeit`.
   * `GET /quiz/api/duel/{id}` — papan skor *head-to-head* lengkap 6 ronde (avatar, rating, kategori tiap ronde, titik hijau/merah per 3 soal).
   * `POST /quiz/api/duel/{id}/round/choose-category` — pilih kategori ronde berjalan.
   * `GET /quiz/api/duel/{id}/round/play` — ambil 3 soal PG ronde aktif.
   * `POST /quiz/api/duel/{id}/round/answer` — kirim jawaban 1 soal & terima hasil + **Fakta Ajaib**.
   * `GET /quiz/api/duel/toplist?scope=global|friends&limit=50` — papan peringkat Top List Elo + posisi peringkat saya.

### Checklist Selesai Fase G3
- [ ] Alur lengkap duel 6 ronde × 3 soal (18 soal unik tanpa duplikat) antara 2 akun manusia maupun melawan Bot AI berjalan mulus di PostgreSQL.
- [ ] Skor, tie-breaker waktu, perubahan Elo, Win Streak, dan Top List Global/Teman terhitung akurat.
- [ ] Kunci jawaban tidak pernah bocor sebelum soal dijawab; Fakta Ajaib muncul tepat setelah jawaban dikirim.

---

## Fase G4 — Mode Taktis (*Tactical Power-Ups*) Server-Authoritative

**Tujuan:** Menghidupkan **Mode Taktis** dengan 4 kartu strategi yang seru, adil, dan 100% divalidasi di server agar tidak bisa dimanipulasi dari browser.

### Target File
* `src/QuizApp.Api/Services/DuelService.cs`
* `src/QuizApp.Api/Endpoints/DuelEndpoints.cs`
* `src/QuizApp.Api/Models/DuelModels.cs`

### Langkah Pengerjaan
1. **Inisialisasi Kuota Power-Up per Pemain (`p1_powerups_json` / `p2_powerups_json`):**
   * Saat `mode == "tactical"`, inisialisasi kuota di database:
     * `fifty_fifty`: `2`
     * `double_points`: `1`
     * `extra_time`: `1`
     * `crowd_stats`: `1`
   * Tolak penggunaan power-up pada `mode == "classic"` (`400 BadRequest`).
2. **Endpoint Aktivasi Kartu Taktis (`POST /quiz/api/duel/{id}/round/powerup`):**
   * Input: `{ roundNumber, questionId, powerupType }`.
   * Validasi ketat: match aktif, mode `tactical`, kuota > 0, soal belum dijawab, dan maksimal 1–2 power-up tertentu per soal (tidak boleh spam `fifty_fifty` dua kali pada soal yang sama).
   * Efek respons server:
     * **`fifty_fifty`**: kembalikan 2 indeks opsi salah yang harus dinonaktifkan di UI.
     * **`double_points`**: tandai multiplier `2×` pada state soal aktif sehingga `SubmitAnswer` otomatis menggandakan poin bila benar.
     * **`extra_time`**: tambahkan `+10` detik pada batas waktu soal aktif di server & kembalikan `addedSeconds: 10`.
     * **`crowd_stats`**: hitung persentase distribusi jawaban berdasarkan `questions.times_answered` / `times_correct` (dengan distribusi probabilistik natural jika data historis masih minim) dan kembalikan persentase 4 opsi A–D.
3. **Pencatatan & Transparansi Hasil:**
   * Simpan `powerup_used` di `duel_answers` sehingga pada papan skor akhir ronde kedua pemain dapat melihat ikon kartu taktis yang sempat dipakai.

### Checklist Selesai Fase G4
- [ ] Kuota power-up berkurang persisten di PostgreSQL; percobaan memakai kuota habis atau di Mode Klasik ditolak (`400`).
- [ ] `50:50` tidak pernah menghilangkan opsi jawaban yang benar; `2× Poin` tepat menggandakan poin saat benar; `+10 Detik` memperpanjang batas validasi waktu server.

---

## Fase G5 — Real-Time Live Duel (`SignalR Hub`), Background Workers, Rate Limiter & Nginx WebSocket

**Tujuan:** Memungkinkan dua pemain **berduel di waktu yang sama secara real-time**, mengelola antrean matchmaking otomatis, menangani timeout/WO, dan menyiapkan reverse proxy Nginx untuk WebSocket.

### Target File
* `src/QuizApp.Api/Hubs/DuelHub.cs` *(baru)*
* `src/QuizApp.Api/Services/PresenceTracker.cs` *(baru)*
* `src/QuizApp.Api/Services/DuelBackgroundWorker.cs` *(baru)*
* `src/QuizApp.Api/Program.cs`
* `Deployment/nginx.conf`

### Langkah Pengerjaan
1. **Presence Tracker & SignalR Hub (`PresenceTracker.cs`, `DuelHub.cs`):**
   * Daftarkan `builder.Services.AddSignalR()` dan `app.MapHub<DuelHub>("/quiz/hubs/duel")` di `Program.cs`.
   * Autentikasi koneksi Hub menggunakan `TokenService` (membaca header `Authorization: Bearer ...` atau query `?access_token=...` untuk WebSocket browser) + verifikasi `RequireDuelEligible`.
   * Event Hub (Server → Client):
     * `FriendPresenceChanged(userId, isOnline)` — indikator hijau/abu-abu di Daftar Teman.
     * `ChallengeReceived(matchSummary)` — popup undangan duel masuk secara langsung.
     * `MatchMatched(matchId, opponent)` — notifikasi saat Quick Match menemukan lawan (manusia atau Bot).
     * `MatchUpdated(matchSnapshot)` — sinkronisasi real-time saat lawan memilih kategori, menyelesaikan soal/ronde, memakai power-up, atau match selesai.
     * `OpponentDisconnected(userId, graceSeconds)` & `OpponentReconnected(userId)`.
   * Mode **Hybrid**: bila lawan sedang tidak terhubung ke Hub, semua aksi tetap tersimpan di PostgreSQL sehingga otomatis berjalan sebagai *Turn-Based Duel* yang bisa dibalas kapan saja sebelum `expires_at`.
2. **Background Worker (`DuelBackgroundWorker.cs` — `BackgroundService`):**
   * **Loop Matchmaking (setiap 2 detik)**:
     * Pasangkan 2 pemain di `duel_matchmaking_queue` dengan `mode` sama dan selisih rating $\le 150$ (melebar $+100$ tiap 5 detik menunggu).
     * Jika `duel_bot_fallback == true` dan pemain menunggu $\ge$ `duel_bot_wait_seconds` (default 12 detik), langsung buat match melawan **Bot AI** dan kirim event `MatchMatched`.
   * **Loop Expiry & Cleanup (setiap 60 detik)**:
     * Tandai duel `waiting_accept` atau `in_progress` yang melewati `expires_at` sebagai `expired` (kemenangan WO untuk pemain yang sudah menyelesaikan gilirannya) dan perbarui Elo.
3. **Rate Limiting (`Program.cs`):**
   * Konfigurasi ASP.NET Core built-in `RateLimiter` (`FixedWindow` per IP/user) untuk endpoint sensitif: registrasi/login, kirim tantangan duel, cari teman, dan submit jawaban.
4. **Nginx WebSocket & Routing (`/duel/`) (`Deployment/nginx.conf`):**
   * Tambahkan `location /quiz/hubs/` dengan header `Upgrade $http_upgrade`, `Connection "upgrade"`, `proxy_read_timeout 3600s`.
   * Tambahkan `location /duel/` menuju `http://quizapp:1736/duel/` serta redirect `/duel` → `/duel/`.

### Checklist Selesai Fase G5
- [ ] Dua browser berbeda yang sama-sama login akun `UMUM` menerima notifikasi tantangan dan update skor ronde secara real-time (< 500 ms) lewat `/quiz/hubs/duel`.
- [ ] Quick Match berhasil memasangkan 2 pemain acak, dan otomatis memasangkan dengan Bot AI jika hanya ada 1 pemain setelah 12 detik.
- [ ] Duel yang melewati `expires_at` otomatis diselesaikan oleh background worker.
- [ ] Konfigurasi `Deployment/nginx.conf` lulus uji proxy WebSocket.

---

## Fase G6 — Antarmuka Klien Modern & PWA (`/duel/`)

**Tujuan:** Membangun pengalaman visual **Duel Otak** yang penuh warna, responsif (mobile-first & desktop), installable sebagai PWA, dengan avatar, animasi kartu taktis, efek suara opsional, Fakta Ajaib, dan Top List—terpisah bersih dari `/quiz/` legacy iPad 1.

### Target File
* `src/QuizApp.Api/wwwroot/duel/index.html` *(baru)*
* `src/QuizApp.Api/wwwroot/duel/duel.css` *(baru)*
* `src/QuizApp.Api/wwwroot/duel/duel.js` *(baru)*
* `src/QuizApp.Api/wwwroot/duel/manifest.json` *(baru — PWA)*
* `src/QuizApp.Api/wwwroot/duel/lib/signalr.min.js` *(lokal agar tidak tergantung CDN eksternal/offline LAN)*
* `src/QuizApp.Api/wwwroot/quiz/index.html` & `menu.js` *(tambahkan tombol akses cepat `⚔️ Arena Duel Otak` khusus pada Dashboard `UMUM` saja, tidak tampil di mode siswa)*

### Langkah Pengerjaan
1. **Gerbang Autentikasi Wajib (`#duel-auth-view`):**
   * Form Login & Register khusus `UMUM` (lengkap dengan Confirm Password, berbagi token & sesi dengan `/quiz/` jika sudah login akun `UMUM`).
   * Jika akun yang login adalah siswa `SD`/`SMP`/`SMA` (dan `duel_allow_students = false`), tampilkan pesan ramah dengan tombol kembali ke halaman belajar `/quiz/`.
2. **Lobby Duel Penuh Warna (`#duel-lobby-view`):**
   * Header profil pemain: Avatar + bingkai Pro Tier + Rating Elo + Win Streak + tombol ganti Avatar + toggle SFX (suara).
   * Kartu aksi utama: **⚡ Lawan Acak (Quick Match)** & **👥 Tantang Teman** dengan pemilih mode **🛡️ Mode Klasik** vs **🎯 Mode Taktis**.
   * Daftar **Undangan Masuk** (Terima/Tolak), **Duel Aktif** (badge *Giliran Kamu!* vs *Menunggu Lawan*), dan **Riwayat Duel**.
3. **Papan Skor Head-to-Head & Arena 6 Ronde (`#duel-match-view` & `#duel-play-view`):**
   * Tampilan papan 6 ronde ala *Duel Otak*: Avatar kiri vs kanan, skor live, 3 indikator bulat hijau/merah per ronde, dan tombol *Pilih Kategori* (3 kartu kategori berwarna).
   * Arena soal: Timer visual *progress bar*, 4 tombol opsi warna-warni, **bar kartu Taktis** (`50:50`, `2× Poin`, `+10s`, `📊 Statistik`) saat Mode Taktis, serta **Kartu 💡 Fakta Ajaib** setelah menjawab.
   * Layar hasil akhir duel: selebrasi Menang/Seri/Kalah, animasi perubahan Elo (`+18 Elo`), tombol *Tantang Ulang (Rematch)*, dan kembali ke Lobby.
4. **Tab Teman, Avatar & Top List:**
   * Manajemen teman (salin `friend_code`, cari teman, indikator online real-time, tombol *Tantang*).
   * Modal pemilih 16–24 Avatar Preset.
   * Halaman **🏆 Top List** dengan podium Juara 1–3, tab *Global* vs *Teman*, badge Pro Tier, rating Elo, dan posisi peringkat saya.
5. **Kesiapan PWA (`manifest.json`):**
   * Konfigurasi nama aplikasi dinamis, warna tema, ikon, dan `display: standalone` agar bisa di-*Add to Home Screen* di HP Android/iOS.

### Checklist Selesai Fase G6
- [ ] Alur lengkap dari login → pilih avatar → tambah teman → duel Klasik/Taktis 6 ronde → Fakta Ajaib → Top List berjalan mulus di layar HP (360px–430px) maupun Desktop.
- [ ] Klien `/duel/` tidak bergantung CDN luar (SignalR JS & aset avatar 100% lokal).
- [ ] Halaman siswa `/quiz/` untuk akun `SD`/`SMP`/`SMA` tetap bersih tanpa tombol Duel dan lulus `Phase5LegacyClientAuditTests`.

---

## Fase G7 — Integrasi Panel Admin (`/quiz/admin/`)

**Tujuan:** Memberi Admin kendali penuh atas kebijakan Duel Otak, pengelolaan Fakta Ajaib pada Bank Soal, serta pemantauan pertandingan dan moderasi Top List.

### Target File
* `src/QuizApp.Api/Endpoints/AdminEndpoints.cs`
* `src/QuizApp.Api/wwwroot/quiz/admin/index.html`
* `src/QuizApp.Api/wwwroot/quiz/admin/admin.js`

### Langkah Pengerjaan
1. **Modul 3 (Konfigurasi Aplikasi):**
   * Tambahkan blok form **Kebijakan Gamifikasi & Duel Otak**: saklar `duel_enabled`, `duel_allow_students`, `duel_tactical_enabled`, `duel_bot_fallback`, `show_fun_fact_students`, serta input angka ronde, soal/ronde, detik/soal, waktu tunggu Bot, timeout giliran, dan batas duel aktif.
2. **Modul 6 (Bank Soal) & Modul 4 (Import/Export):**
   * Tambahkan input textarea opsional **Fakta Ajaib (`fun_fact`)** pada form Tambah/Edit Soal.
   * Tampilkan indikator apakah soal sudah memiliki Fakta Ajaib pada tabel Bank Soal.
3. **Monitoring Duel & Moderasi Top List (Admin):**
   * Endpoint `GET /quiz/api/admin/duels/stats` & `GET /quiz/api/admin/duels` (berpagination): total duel berjalan/selesai, rasio Klasik vs Taktis vs Bot, dan daftar pertandingan terbaru.
   * Endpoint `POST /quiz/api/admin/users/{id}/reset-duel-rating`: reset rating Elo/streak pemain bila ditemukan kecurangan (wajib tercatat di Audit Trail).
   * Perbarui `BuildDatabaseStats` di `AdminEndpoints.cs` agar menampilkan 15 tabel (termasuk 5 tabel Duel & Pertemanan).

### Checklist Selesai Fase G7
- [ ] Admin dapat menghidupkan/mematikan Duel Otak & Mode Taktis secara langsung dari Modul 3 tanpa restart server.
- [ ] Admin dapat menambah/mengedit Fakta Ajaib di Bank Soal dan melihat statistik 15 tabel PostgreSQL di Ringkasan Admin.
- [ ] Seluruh aksi moderasi Duel tercatat di Modul 2 (Audit Trail).

---

## Fase G8 — Pengujian Otomatis (`Phase9`–`Phase11`), Audit Isolasi & Deployment Docker

**Tujuan:** Memastikan seluruh fitur gamifikasi & Duel Otak teruji menyeluruh (unit, HTTP API, SignalR real-time, PostgreSQL 16, dan Docker Compose) tanpa merusak fitur lama.

### Target File
* `src/QuizApp.Tests/Phase9SocialAndAvatarTests.cs` *(baru)*
* `src/QuizApp.Tests/Phase10DuelEngineAndTacticalTests.cs` *(baru)*
* `src/QuizApp.Tests/Phase11SignalRAndPostgresDuelTests.cs` *(baru)*
* `Deployment/DEPLOY_DOCKER.md` & `README.md`

### Langkah Pengerjaan
1. **`Phase9SocialAndAvatarTests.cs`:**
   * Uji katalog avatar, ubah avatar, pencarian pengguna, kirim/terima/tolak pertemanan, serta isolasi ketat (`SD`/`SMP`/`SMA` ditolak `403` saat `duel_allow_students = false`).
2. **`Phase10DuelEngineAndTacticalTests.cs`:**
   * Uji simulasi penuh 6 ronde × 3 PG Mode Klasik (2 pemain manusia & melawan Bot AI), tidak ada soal berulang dalam 1 match, kalkulasi Elo & Win Streak, serta Top List Global vs Teman.
   * Uji Mode Taktis: verifikasi `50:50`, `2× Poin`, `+10 Detik`, `Statistik Jawaban`, penolakan penggunaan saat kuota habis, dan penolakan di Mode Klasik.
   * Uji Fakta Ajaib tidak bocor sebelum dijawab dan tampil setelah menjawab.
3. **`Phase11SignalRAndPostgresDuelTests.cs`:**
   * Uji koneksi 2 klien SignalR nyata terhadap `/quiz/hubs/duel` (verifikasi terima event `ChallengeReceived` & `MatchUpdated` real-time).
   * Jalankan seluruh suite pengujian terhadap kontainer **PostgreSQL 16** nyata (`QUIZAPP_TEST_PG_CONN`).
   * Pastikan `Phase5LegacyClientAuditTests` dan seluruh 62 test lama (`Phase1`–`Phase8`) tetap 100% hijau.
4. **Validasi Docker Stack Penuh:**
   * Verifikasi `docker compose config`, build image, dan uji akses end-to-end melalui Nginx Port `3388` (`/quiz/`, `/duel/`, `/quiz/admin/`, dan WebSocket `/quiz/hubs/duel`).

### Checklist Selesai Fase G8
- [ ] 100% seluruh suite pengujian (`Phase1`–`Phase11`) lulus pada SQLite maupun **PostgreSQL 16**.
- [ ] `node --check` lulus pada seluruh file JS (`/quiz/js/*.js`, `/quiz/admin/admin.js`, `/duel/*.js`).
- [ ] `docker compose up -d --build` berjalan sehat (`quizapp-postgres`, `quizapp-api`, `quizapp-nginx`).

---

## Ringkasan Urutan Eksekusi

```text
Fase G1 (Skema PostgreSQL + fun_fact + Settings)
   │
   ▼
Fase G2 (Avatar Preset + Teman + Guard Isolasi Siswa)
   │
   ▼
Fase G3 (Mesin Duel Klasik 6 Ronde + Bot AI + Elo + Top List)
   │
   ▼
Fase G4 (Mode Taktis: 50:50, 2x Poin, +10 Detik, Statistik)
   │
   ▼
Fase G5 (SignalR Real-Time Hub + Workers + Rate Limiter + Nginx WS)
   │
   ▼
Fase G6 (Klien Modern /duel/ + PWA + Integrasi Dashboard UMUM)
   │
   ▼
Fase G7 (Panel Admin: Kebijakan Duel, Fakta Ajaib & Monitoring)
   │
   ▼
Fase G8 (Testing Phase9–Phase11 + Live PostgreSQL 16 + Docker Stack)
```
