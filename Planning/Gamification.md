# Dokumen Perencanaan & Brainstorming: Gamification & Duel Otak

> **Status:** Implementasi Selesai 100% — Fase G1 s.d. G9 Terverifikasi (69/69 Tests di SQLite & PostgreSQL 16 + Full Docker Stack Port `3388`)  
> **Target Backend:** ASP.NET Core 8 Minimal API + SignalR + Rate Limiter + PostgreSQL 16 (`Npgsql 8.0.5`, 18 tabel) + SQLite Fallback  
> **Bank Soal Siap Duel:** **1.977 soal PG `UMUM` unik** (7 kategori, 100% dilengkapi pembahasan untuk 💡 Fakta Ajaib) dari total **5.225 soal** ter-seed otomatis  
> **Prinsip Utama:** Mempertahankan **100% Mode Belajar Siswa (`SD`/`SMP`/`SMA` + iPad 1 Safari iOS 5.1.1)** secara utuh dan terisolasi, sambil menghadirkan pengalaman **Duel Otak** modern bagi pengguna terdaftar **Ilmu Umum (`UMUM`)**.

---

## 1. Visi & Konsep Inti (*Brainstorming Summary*)

**Duel Otak** adalah mode kuis kompetitif yang pintar, penuh warna, dan menyenangkan di mana pengguna terdaftar dapat menantang teman atau pemain lain untuk berduel secara bersamaan (*real-time*) maupun bergiliran (*turn-based*), sekaligus menambah wawasan lewat **Fakta Ajaib**, merakit **Avatar Kustom**, dan memperebutkan posisi puncak di **Hall of Fame Duel Otak**.

### Pilar Fitur Utama
1. **Wajib Terdaftar (*Auth-First*)**
   - Seluruh fitur Ilmu Umum & Duel Otak hanya dapat diakses setelah pengguna **mendaftar dan login** (memiliki akun & token autentikasi).
   - Tanpa akun, pengguna tidak bisa masuk kategori pelajaran umum, berduel, menyimpan skor/Elo, membentuk avatar, menambah teman, atau masuk **Hall of Fame Duel**.
2. **Pilihan Mode Pertandingan**
   - **Mode Klasik (*Classic Mode*)**: Adu kecerdasan murni **6 Ronde × 3 Soal Pilihan Ganda (18 soal)**. Kedua pemain bergantian memilih 1 dari 3 kategori acak per ronde.
   - **Mode Taktis (*Tactical Mode*)**: Format 6 Ronde × 3 Soal PG yang diperkaya **kartu strategi (*Power-Ups*)** terbatas per duel dan divalidasi ketat di server:
     - **`50:50`** — Menghilangkan 2 opsi jawaban salah *(kuota: 2× per duel)*.
     - **`2× Poin`** — Menggandakan bobot skor pada soal saat ini *(kuota: 1× per duel)*.
     - **`+10 Detik` (*Time Boost*)** — Menambah batas waktu menjawab soal di server *(kuota: 1× per duel)*.
     - **`Statistik Jawaban` (*Crowd Insight*)** — Menampilkan persentase pilihan pemain lain berdasarkan data historis `questions.option_stats_json` *(kuota: 1× per duel)*.
     - **`🛡️ Perisai` (*Shield — Opsional*)** — Menyelamatkan 50% poin dasar & melindungi bonus ronde sempurna bila salah menjawab *(kuota: 1× per duel)*.
3. **Fakta Ajaib (*Fun Fact / "Tahukah Kamu?"*)**
   - Setiap soal dapat memiliki fakta menarik ringkas (`questions.fun_fact`, 1–2 kalimat) yang tampil **setelah pemain menjawab** tanpa pernah membocorkan kunci jawaban sebelumnya.
4. **Modul Pembentukan Avatar (*Modular SVG Avatar Builder*)**
   - Pengguna dapat **merakit avatarnya sendiri** dari 6 lapisan vektor SVG ringan (tajam di semua layar, nol upload foto bebas sehingga aman dari moderasi):
     1. Bentuk wajah & warna kulit (6–8 pilihan)
     2. Gaya rambut / hijab / topi & warna (12–16 pilihan)
     3. Mata & alis (8 pilihan)
     4. Ekspresi mulut (8 pilihan)
     5. Aksesoris (kacamata, headphone, pita, mahkota, kumis, dll.)
     6. Warna pakaian, latar belakang, serta **Bingkai Prestasi (*Unlockable Frame*)** Perunggu/Perak/Emas/Berlian/Grandmaster
   - Dilengkapi tombol **🎲 Acak Avatar** dan **Preset Instan** bagi pengguna yang ingin cepat. Konfigurasi tersimpan hemat (~150 byte) di `users.avatar_config_json`.
   - Item aksesoris & bingkai spesial terbuka otomatis dari **Level XP**, **Win Streak**, **Pro Tier**, atau prestasi **Hall of Fame Duel**.
5. **Sistem Pertemanan, Matchmaking, Quick Emotes & Rematch**
   - **Tantang Teman**: Cari lewat nama/email atau **Kode Teman unik** (`friend_code` berformat `QP-XXXXXX`), lihat status online real-time, rekor *Head-to-Head* (*"Kamu vs Budi: 5–3"*), tombol **Rematch**, dan **6 Quick Emotes non-toksik** yang divalidasi whitelist & di-throttle di server (*🍀 Semangat!*, *👏 Jawaban Keren!*, *🤔 Hmm... Sulit!*, *😮 Wah, Cepat Banget!*, *🔥 On Fire!*, *🤝 Pertandingan Seru!*).
   - **Lawan Acak (*Quick Match*)**: Matchmaking otomatis berdasarkan rentang rating Elo terdekat.
   - **Bot AI Fallback**: Jika dalam 10–15 detik tidak ada lawan manusia di antrean acak, sistem memasangkan pemain dengan **Bot AI realistis** (akurasi adaptif & jeda jawab alami).
6. **Modul Hall of Fame Khusus Duel Otak / Quiz Duel *(Terpisah dari Hall of Fame Sekolah)***
   - Papan kehormatan khusus arena **Duel Otak** dengan **Podium Juara 1–3** (menampilkan Avatar SVG + Bingkai Divisi Elo + Lencana Pro Tier) serta kartu **"Posisi Kamu Saat Ini & Jarak ke Peringkat Di Atas"**.
   - **5 Kategori Hall of Fame Duel**:
     1. **🏆 Grandmaster Elo (All-Time & Peak Rating)** — Peringkat rating Elo tertinggi beserta rekor `peak_duel_rating` dan divisi (*Bronze, Silver, Gold, Platinum, Diamond, Grandmaster*).
     2. **🛡️ Raja Mode Klasik** — Peringkat kemenangan & skor tertinggi khusus Mode Klasik.
     3. **🎯 Raja Mode Taktis** — Peringkat kemenangan & skor tertinggi khusus Mode Taktis.
     4. **🔥 Rekor Win Streak & Ronde Sempurna** — Pemegang *best win streak* terpanjang dan total *perfect rounds* (3/3 benar) terbanyak.
     5. **👥 Hall of Fame Teman** — Peringkat kompetitif di dalam lingkaran pertemanan pemain.
   - **Filter Periode & Arsip Legenda Musiman**:
     - Filter periode **`Sepanjang Masa (All-Time)`**, **`Mingguan (Weekly)`**, dan **`Bulanan (Monthly)`**.
     - **Arsip Juara Musiman (*Hall of Fame Seasons*)**: Mengabadikan Top 3 juara setiap bulan/musim pada tabel `duel_hall_of_fame_seasons` lengkap dengan snapshot avatar, rating, dan gelar juara.
7. **Retensi Gamifikasi: Statistik Kekuatan Kategori, Lencana (*Achievements*) & Misi Harian**
   - **Category Mastery**: Persentase akurasi pemain per kategori Ilmu Umum untuk membantu strategi pemilihan kategori ronde.
   - **Achievements & Daily Quests**: Misi harian & pencapaian (mis. *Menang 3× Beruntun*, *Ronde Sempurna 3/3*, *Main 1 Duel Hari Ini*) yang memberi **XP** dan membuka aksesoris/bingkai Avatar.

---

## 2. Sistem Penilaian & Skor (3 Lapisan Tegas)

Untuk menjaga keseimbangan permainan dan mencegah eksploitasi (*win-trading* / *bot-farming*), sistem penilaian dibagi menjadi **3 lapisan**:

| Lapisan | Aturan Mode Klasik | Aturan Mode Taktis | Anti-Exploit & Tie-Breaker |
| :--- | :--- | :--- | :--- |
| **1. Skor Pertandingan (*Match Score*)** | Benar = **+100 poin** + **Bonus Kecepatan** `0–50` poin ($\lfloor 50 \times \frac{\text{sisa\_ms}}{\text{batas\_ms}} \rfloor$). Salah/Timeout = `0`. | Sama dengan Klasik + efek **`2× Poin`** (`200` + `2× SpeedBonus`), efek **`🛡️ Perisai`**, & **Bonus Ronde Sempurna (`+50`)** saat 3/3 benar. | Pemenang = total skor tertinggi → bila seri, jumlah benar terbanyak → bila masih seri, total waktu jawab (`total_ms`) tercepat → bila identik, **Seri (Draw)**. |
| **2. Rating Kompetitif (*Elo Rating* — Hall of Fame)** | Rating awal `1000`, lantai minimum `100`. Ranked/Quick Match: `K = 32` (<20 match) / `K = 24` ($\ge$20 match). | Dihitung ke **Elo Rating** utama sekaligus tercatat pada statistik kemenangan **Mode Taktis** untuk kategori *Raja Mode Taktis*. | **Anti-Win-Trading:** Duel antar teman yang sama hanya dihitung Elo maks **3× per hari** (lebihnya *Friendly Unranked*). **Anti-Bot-Farming:** Lawan Bot AI pakai `K = 10` dan hanya bisa menaikkan Elo maksimal sampai **`1200`**. *Forfeit*/WO timeout dihitung kalah Elo penuh. |
| **3. XP, Level & Lencana (*Progression*)** | Menang `+60 XP`, Seri `+35 XP`, Kalah `+20 XP`, + bonus Ronde Sempurna `+15 XP`. | Sama dengan Klasik + progres lencana *Ahli Taktik*. | **XP tidak pernah turun**, sehingga pemain tetap progresif membuka item **Avatar Builder** & lencana meski sempat kalah Elo. |

### Divisi Gelar Hall of Fame Duel (Otomatis dari Elo Rating)
- **Bronze**: `< 1000`
- **Silver**: `1000 – 1199`
- **Gold**: `1200 – 1399`
- **Platinum**: `1400 – 1599`
- **Diamond**: `1600 – 1799`
- **Grandmaster**: `>= 1800`

---

## 3. Prinsip Isolasi Perilaku: Mode Belajar Siswa vs Mode Umum & Duel

Sistem menerapkan **Strict Mode Isolation** pada UI dan API backend agar **mode belajar siswa lama tetap 100% utuh, aman untuk anak, dan kompatibel iPad 1**:

| Aspek | Mode Belajar Siswa (`SD` / `SMP` / `SMA`) | Mode Ilmu Umum & Duel (`UMUM`) |
| :--- | :--- | :--- |
| **Antarmuka Klien** | `/quiz/` (100% Pure ES5 & CSS2.1, aman iPad 1 Safari iOS 5.1.1) | `/duel/` (Modern Responsive Web + PWA) & Dashboard Ilmu Umum |
| **Fokus Aktivitas** | Belajar per bab Semester 1 (Ganjil), Semester 2 (Genap), & Ujian Akhir | **Solo Pro Quiz** (30/50/70 PG, Pro Tier 98%) & **Arena Duel Otak** |
| **Akses Duel & Sosial** | **Nonaktif secara default** (`duel_allow_students = false`, ditolak `403 Forbidden` di API) demi fokus belajar & *child safety* | **Aktif penuh** (Tantang Teman, Lawan Acak, Live Duel, Quick Emotes) |
| **Papan Peringkat** | Tetap **Hall of Fame Sekolah** (`/quiz/api/hall-of-fame`) — murni berdasarkan bintang & skor kurikulum kelas | **Hall of Fame Khusus Duel Otak** (`/quiz/api/duel/hall-of-fame`) — Elo, Klasik, Taktis, Streak, Teman, & Arsip Musiman |
| **Ekonomi Nyawa & Nilai** | **5 Nyawa Global**, bintang bab (`user_progress`), `scores` | Solo memakai kebijakan Admin (`umum_*`); Duel memakai **Active Match Slots** (bebas nyawa solo), **Elo**, & **XP** |
| **Kenaikan Jenjang** | Lapor Kelulusan `SD 1–6 → SMP 7–9 → SMA 10–12` | Saat siswa **SMA Kelas 12 Lulus**, akun otomatis naik ke `UMUM` dan otomatis membuka akses Solo Pro + Duel Otak |

---

## 4. Kebutuhan Sistem Selain Database PostgreSQL

Database **PostgreSQL 16** (`Npgsql`) sudah siap. Komponen tambahan yang diperlukan untuk mendukung Duel Otak secara penuh:

### A. Layer Komunikasi Real-Time (*ASP.NET Core SignalR* + *Nginx WebSocket*)
1. **SignalR Hub (`DuelHub` — bawaan .NET 8)**: presence online teman, notifikasi tantangan masuk real-time, sinkronisasi ronde/timer/skor/emotes, serta *reconnect grace period* (20 detik).
2. **Reverse Proxy (`Deployment/nginx.conf`)**: header WebSocket Upgrade untuk `/quiz/hubs/` (`Upgrade`, `Connection "upgrade"`, `proxy_read_timeout 3600s`) dan routing `/duel/`.
3. **Mode Hybrid**: Live Real-Time saat kedua pemain online bersamaan; otomatis *Turn-Based* bila lawan offline.

### B. Pemisahan Klien (*Multi-Client, Single Backend*)
- **`/quiz/`**: tetap 100% Legacy ES5 & CSS2.1 untuk siswa & iPad 1 Safari iOS 5.1.1.
- **`/duel/`**: Web Modern + PWA (installable di HP, aset lokal tanpa CDN luar, termasuk bundel SignalR client lokal).
- **Mobile App (Android / Flutter)** *(Opsional fase lanjut)*: mengonsumsi REST API & SignalR Hub yang sama persis.

### C. Background Workers (`IHostedService`) & Rate Limiter
- **Matchmaking Worker**: memasangkan antrean rating terdekat (±150, melebar tiap 5 detik) + Bot AI fallback setelah 12 detik.
- **Expiry & Seasonal Snapshot Worker**: memproses duel kedaluwarsa (*WO*) serta otomatis membuat arsip juara bulanan **Hall of Fame Duel** setiap pergantian bulan.
- **Rate Limiting bawaan .NET 8**: melindungi endpoint auth, pencarian teman, tantangan duel, emotes, dan submit jawaban dari spam.

### D. Anti-Cheat & Persistensi State Per Soal
- Seluruh soal ronde, urutan opsi teracak per pemain, waktu buka soal (`opened_at`), batas waktu (`deadline_at`), dan power-up aktif disimpan persisten di tabel **`duel_question_states`** sehingga tahan refresh browser & restart server.

### E. Konfigurasi & Moderasi Admin Panel (7 Modul Terpadu)
- **Modul 1 (Pengelolaan User)**: menampilkan badge Elo & rekor Duel + tombol **Reset Duel** (`POST /quiz/api/admin/users/{id}/reset-duel-rating`, tercatat di Audit Trail `RESET_DUEL_RATING`).
- **Modul 3 (Konfigurasi Aplikasi)**: seluruh 13 pengaturan Duel (`duel_enabled`, `duel_allow_students` [`false`], `duel_tactical_enabled`, `duel_rounds_count` [`6`], `duel_questions_per_round` [`3`], `duel_seconds_per_question` [`20`], `duel_turn_timeout_hours` [`48`], `duel_bot_wait_seconds` [`12`], `duel_max_active_matches` [`5`], `duel_friendly_ranked_daily_cap` [`3`], `duel_bot_elo_cap` [`1200`], `duel_hof_archive_enabled` [`true`], dan `show_fun_fact_students` [`false`]).
- **Modul 6 (Bank Soal) & Modul 4 (Import/Export)**: field opsional `fun_fact` (*💡 Fakta Ajaib*) lengkap dengan indikator status di tabel soal (otomatis fallback ke `sample_answer`/pembahasan).
- **Modul 7 (Monitoring Duel & Moderasi Hall of Fame Duel)**: KPI live Duel (`GET /quiz/api/admin/duels/stats`), daftar pertandingan berpagination (`GET /quiz/api/admin/duels`), pemicu manual arsip juara musiman (`POST /quiz/api/admin/duels/hall-of-fame/snapshot`, tercatat di Audit Trail `ARCHIVE_HOF`), serta statistik seluruh **18 tabel** PostgreSQL/SQLite.

---

## 5. Rancangan Skema Tambahan PostgreSQL (Final)

Seluruh 10 tabel eksisting tetap utuh. Tambahan skema gamifikasi (**8 tabel baru** + migrasi kolom pada `users` & `questions`):

1. **Kolom tambahan pada tabel eksisting**:
   - `users`: `avatar_id`, `avatar_config_json`, `friend_code`, `duel_rating` (`1000`), `peak_duel_rating` (`1000`), `duel_xp` (`0`), `duel_level` (`1`), `duel_wins`, `duel_losses`, `duel_draws`, `duel_classic_wins`, `duel_tactical_wins`, `duel_streak`, `duel_best_streak`, `duel_perfect_rounds`.
   - `questions`: `fun_fact TEXT NULL`, `times_answered BIGINT DEFAULT 0`, `times_correct BIGINT DEFAULT 0`, `option_stats_json TEXT NULL`.
2. **8 Tabel Baru**:
   - `friendships` — relasi pertemanan (`pending`, `accepted`, `blocked`).
   - `duel_matches` — header duel (`mode`, `match_type`, `is_ranked`, skor, waktu total, power-up kuota, pemenang, perubahan Elo, `expires_at`, `finished_at`).
   - `duel_rounds` — 6 ronde per match (pemilih kategori, 3 kategori ditawarkan, kategori dipilih, daftar 3 `question_id`).
   - `duel_question_states` — state per soal per pemain (`player_slot`, urutan opsi teracak, `opened_at`, `deadline_at`, power-up aktif, opsi tereliminasi `50:50`).
   - `duel_answers` — jawaban per pemain per soal (`player_slot`, `user_id` nullable untuk Bot, `original_option_index`, `is_correct`, `points_awarded`, `elapsed_ms`, `powerup_used`).
   - `duel_matchmaking_queue` — antrean pencarian lawan acak.
   - `duel_hall_of_fame_seasons` — arsip resmi juara Hall of Fame Duel per periode/musim (`season_key`, `category`, `rank`, `user_id`, snapshot nama/avatar/rating/wins/streak, `archived_at`).
   - `user_achievements` — lencana (*achievements*) & item avatar yang sudah terbuka per user.

---

## 6. Roadmap Implementasi (9 Fase)

Rincian langkah teknis, endpoint, struktur tabel, dan checklist pengujian tiap fase tertuang lengkap di [Dev_Step_Gamification.md](./Dev_Step_Gamification.md).
