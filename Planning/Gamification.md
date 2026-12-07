# Dokumen Perencanaan & Brainstorming: Gamification & Duel Otak

> **Status:** Tahap Perencanaan & Spesifikasi (Belum Masuk Implementasi Kode)  
> **Target Backend:** ASP.NET Core 8 Minimal API + SignalR + PostgreSQL 16 (`Npgsql`)  
> **Prinsip Utama:** Mempertahankan **100% Mode Belajar Siswa (`SD`/`SMP`/`SMA` + iPad 1 Safari iOS 5.1.1)** secara utuh dan terisolasi, sambil menghadirkan pengalaman **Duel Otak** modern bagi pengguna terdaftar **Ilmu Umum (`UMUM`)**.

---

## 1. Visi & Konsep Inti (*Brainstorming Summary*)

**Duel Otak** adalah mode kuis kompetitif yang pintar, penuh warna, dan menyenangkan di mana pengguna terdaftar dapat menantang teman atau pemain lain untuk berduel secara bersamaan (*real-time*) maupun bergiliran (*turn-based*), sekaligus menambah wawasan lewat **Fakta Ajaib** di setiap pertanyaan.

### Pilar Fitur Utama
1. **Wajib Terdaftar (*Auth-First*)**
   - Seluruh fitur Ilmu Umum & Duel Otak hanya dapat diakses setelah pengguna **mendaftar dan login** (memiliki akun & token autentikasi).
   - Tanpa akun, pengguna tidak bisa masuk kategori pelajaran umum, berduel, menyimpan skor/Elo, memilih avatar, menambah teman, atau masuk **Top List**.
2. **Pilihan Mode Pertandingan**
   - **Mode Klasik (*Classic Mode*)**: Adu kecerdasan murni **6 Ronde × 3 Soal Pilihan Ganda (18 soal)**. Kedua pemain bergantian memilih 1 dari 3 kategori acak per ronde. Pemenang ditentukan dari total skor tertinggi (tie-breaker: total waktu jawab tercepat).
   - **Mode Taktis (*Tactical Mode*)**: Format 6 Ronde × 3 Soal PG yang diperkaya **kartu strategi (*Power-Ups*)** terbatas per duel dan divalidasi ketat di server:
     - **`50:50`** — Menghilangkan 2 opsi jawaban salah *(kuota: 2× per duel)*.
     - **`2× Poin`** — Menggandakan bobot skor pada soal saat ini *(kuota: 1× per duel)*.
     - **`+10 Detik` (*Time Freeze / Boost*)** — Menambah waktu menjawab soal *(kuota: 1× per duel)*.
     - **`Statistik Jawaban` (*Crowd Insight*)** — Menampilkan persentase pilihan pemain lain berdasarkan data historis `questions` *(kuota: 1× per duel)*.
3. **Fakta Ajaib (*Fun Fact / "Tahukah Kamu?"*)**
   - Setiap soal dapat memiliki fakta menarik ringkas (`questions.fun_fact`, 1–2 kalimat) yang tampil **setelah pemain menjawab** (atau di layar ringkasan ronde) tanpa pernah membocorkan kunci jawaban sebelumnya.
4. **Grafis Menyegarkan & Sistem Avatar**
   - Koleksi **16–24 Avatar Preset** bergaya ilustrasi penuh warna (ringan, tanpa risiko moderasi foto unggahan liar) + bingkai lencana **Pro Tier** (*Beginner Pro*, *Advance Pro*, *Expert Pro*).
   - Tampil pada profil pemain, lobby duel, kartu *head-to-head*, daftar teman, dan **Top List**.
5. **Sistem Pertemanan & Matchmaking**
   - **Tantang Teman**: Cari lewat nama/email atau **Kode Teman unik** (`friend_code`), kirim permintaan pertemanan, lihat status online, lalu kirim tantangan duel (pilih Klasik atau Taktis).
   - **Lawan Acak (*Quick Match*)**: Matchmaking otomatis berdasarkan rentang rating Elo terdekat.
   - **Bot AI Fallback**: Jika dalam 10–15 detik tidak ada lawan manusia yang online di antrean acak, sistem dapat memasangkan pemain dengan **Bot AI realistis** (akurasi adaptif & jeda jawab alami) agar pemain langsung bisa bermain.
6. **Top List (Papan Peringkat Kompetitif)**
   - Peringkat berbasis **Rating Elo** (awal `1000`), lengkap dengan statistik `Menang / Seri / Kalah`, `Win Streak`, dan `Best Streak`.
   - Filter tampilan: **Top Global**, **Top Teman**, dan **Top Mingguan/Bulanan**.

---

## 2. Prinsip Isolasi Perilaku: Mode Belajar Siswa vs Mode Umum & Duel

Sistem menerapkan **Strict Mode Isolation** pada UI dan API backend agar **mode belajar siswa lama tetap 100% utuh, aman untuk anak, dan kompatibel iPad 1**:

| Aspek | Mode Belajar Siswa (`SD` / `SMP` / `SMA`) | Mode Ilmu Umum & Duel (`UMUM`) |
| :--- | :--- | :--- |
| **Antarmuka Klien** | `/quiz/` (100% Pure ES5 & CSS2.1, aman iPad 1 Safari iOS 5.1.1) | `/duel/` (Modern Responsive Web + PWA) & Dashboard Ilmu Umum |
| **Fokus Aktivitas** | Belajar per bab Semester 1 (Ganjil), Semester 2 (Genap), & Ujian Akhir | **Tab 1: Solo Pro Quiz** (30/50/70 PG, Pro Tier 98%) & **Tab 2: Duel Otak** |
| **Akses Duel & Sosial** | **Nonaktif secara default** (`duel_allow_students = false`, ditolak `403 Forbidden` di API) demi fokus belajar & *child safety* | **Aktif penuh** (Tantang Teman, Lawan Acak, Live Duel, Top List) |
| **Ekonomi Nyawa & Nilai** | **5 Nyawa Global**, bintang bab (`user_progress`), `scores`, & **Hall of Fame Sekolah** | Solo memakai kebijakan Admin (`umum_*`); Duel memakai **Active Match Slots** (bebas nyawa solo) & **Elo Rating** |
| **Kenaikan Jenjang** | Lapor Kelulusan `SD 1–6 → SMP 7–9 → SMA 10–12` | Saat siswa **SMA Kelas 12 Lulus**, akun otomatis naik ke `UMUM` dan otomatis membuka akses Solo Pro + Duel Otak |
| **Avatar & Fakta Ajaib** | Opsional edukatif & aman (dikontrol kebijakan Admin) | Aktif penuh sebagai inti pengalaman gamifikasi |

---

## 3. Kebutuhan Sistem Selain Database PostgreSQL

Database **PostgreSQL 16** (`Npgsql`) sudah siap. Untuk mendukung **Duel Otak** secara penuh—terutama duel **di waktu yang sama (*real-time*)**—berikut komponen tambahan yang diperlukan sebelum pengembangan dimulai:

### A. Layer Komunikasi Real-Time (*ASP.NET Core SignalR* + *Nginx WebSocket*)
1. **SignalR Hub (`DuelHub` — bawaan .NET 8, tanpa library eksternal berat)**:
   - Mengelola *presence* (siapa teman yang sedang online).
   - Mengirim notifikasi undangan duel masuk secara langsung (*real-time push* di dalam aplikasi).
   - Menyinkronkan perpindahan ronde, timer soal, pemilihan kategori, penggunaan kartu Taktis, dan skor *head-to-head* secara bersamaan.
   - Menangani *reconnect grace period* (15–30 detik) bila koneksi internet seluler pemain sempat putus sebentar.
2. **Pembaruan Reverse Proxy (`Deployment/nginx.conf`)**:
   - Menambahkan dukungan **WebSocket Upgrade** untuk endpoint SignalR (`/quiz/hubs/duel`):
     ```nginx
     proxy_http_version 1.1;
     proxy_set_header Upgrade $http_upgrade;
     proxy_set_header Connection "upgrade";
     proxy_read_timeout 3600s;
     ```
   - Menambahkan routing `/duel/` untuk klien web modern / PWA.
3. **Mode Hybrid (*Real-Time* + *Turn-Based Fallback*)**:
   - Jika kedua pemain sedang online di room → **Live Real-Time Duel**.
   - Jika teman sedang offline (belum buka aplikasi) → otomatis berjalan sebagai **Turn-Based Asynchronous Duel** dengan batas waktu balas (mis. 24–48 jam).

### B. Pemisahan Klien (*Multi-Client, Single Backend*)
- **Klien A — `/quiz/` (Dipertahankan 100% Legacy ES5)**:
  - Tetap dikhususkan untuk siswa sekolah & perangkat **iPad 1 (Safari iOS 5.1.1)**. Tidak boleh ditambah library ES6/CSS Grid/SignalR modern agar tidak melanggar audit `Phase5LegacyClientAuditTests`.
- **Klien B — `/duel/` (Modern Web App + PWA)**:
  - Dibangun untuk smartphone modern (Android/iOS) & desktop dengan grafis penuh warna, animasi kartu taktis, avatar, efek suara ringan, serta `manifest.json` agar dapat di-*Add to Home Screen* seperti aplikasi mobile.
  - Terhubung ke backend ASP.NET Core 8 yang sama via REST API + SignalR.
- **Klien C — Mobile App Native / Cross-Platform *(Opsional Fase Lanjutan)***:
  - Jika ke depan ingin rilis di **Play Store / App Store** dan membutuhkan **Push Notification (FCM/APNs)** saat HP terkunci, aplikasi Android/Flutter tinggal mengonsumsi REST API + SignalR Hub yang sama tanpa mengubah backend.

### C. Background Workers (`IHostedService` di .NET 8)
1. **Matchmaking Worker**:
   - Memasangkan pemain di antrean `duel_matchmaking_queue` berdasarkan rentang Elo terdekat (±150 poin, melebar tiap 5 detik).
   - Memicu **Bot AI Fallback** setelah waktu tunggu maksimum (mis. 12 detik) jika tidak ada lawan manusia.
2. **Expiry & Timeout Cleanup Worker**:
   - Memproses duel turn-based yang melewati batas waktu (`expires_at`) sebagai kemenangan *Walkover (WO)*.
   - Menutup sesi live duel yang ditinggalkan kedua pemain dan membersihkan antrean matchmaking basi.

### D. Keamanan, Anti-Cheat & Rate Limiting
1. **Server-Authoritative State**:
   - Daftar soal 6 ronde dikunci di server (`duel_rounds`); kunci jawaban **tidak pernah dikirim ke klien**.
   - Durasi jawab dihitung di server (`elapsed_ms`) untuk mencegah manipulasi timer di browser.
   - Pemakaian power-up Mode Taktis (`50:50`, `2× Poin`, `+10 Detik`, `Statistik`) divalidasi & dikurangi kuotanya oleh server.
2. **Autentikasi WebSocket SignalR**:
   - Memvalidasi Bearer Token yang sama (`TokenService`) melalui header Authorization / query string `access_token` khusus koneksi Hub.
3. **Rate Limiting (`Microsoft.AspNetCore.RateLimiting` bawaan .NET 8)**:
   - Membatasi frekuensi kirim jawaban, spam undangan duel, pencarian teman, dan registrasi akun baru.

### E. Aset Grafis, Audio & Pengayaan Konten
1. **Paket Avatar Preset**: 16–24 file ilustrasi avatar ringan (`wwwroot/duel/img/avatars/`, format PNG/WebP/SVG < 25 KB per avatar) + badge bingkai level/tier.
2. **Efek Suara (*SFX*) Ringan**: suara klik, jawaban benar, jawaban salah, peringatan 5 detik terakhir, kartu taktis aktif, menang/kalah — disertai tombol **Mute/Unmute** di UI.
3. **Konten Fakta Ajaib (`fun_fact`)**:
   - Penambahan kolom opsional `fun_fact` pada tabel `questions`, form **Modul 6 (Bank Soal)**, dan template **Modul 4 (Import/Export CSV/Excel)**.
   - Pengisian bertahap fakta ajaib untuk 1.200 soal Ilmu Umum yang sudah ada.

### F. Mesin Rating Elo & Persona Bot AI
1. **Elo Rating Engine**:
   - Rating awal `1000`, `K = 32` untuk pemain baru (< 20 match) dan `K = 24` setelah mapan; batas bawah `100`.
   - Lawan Bot AI memberikan penyesuaian rating terkontrol (atau poin lebih kecil dibanding lawan manusia) agar Top List tetap adil.
2. **Persona Bot AI**:
   - Kumpulan profil Bot (nama manusiawi, avatar, tingkat kesulitan sesuai rating pemain) dengan simulasi waktu jawab realistis dan probabilitas benar sesuai level.

### G. Konfigurasi & Moderasi Admin Panel
Penambahan kontrol di **Modul 3 (Konfigurasi Aplikasi)** & **Monitoring Duel**:
- `duel_enabled` (`true`/`false`) — saklar global Arena Duel.
- `duel_allow_students` (`false` default) — menjaga mode siswa murni belajar.
- `duel_tactical_enabled` (`true`/`false`) — aktif/nonaktifkan Mode Taktis.
- `duel_rounds_count` (`6`), `duel_questions_per_round` (`3`), `duel_seconds_per_question` (`20`).
- `duel_bot_fallback` (`true`/`false`) & `duel_bot_wait_seconds` (`12`).
- `duel_turn_timeout_hours` (`48`) & `duel_max_active_matches` (`5`).
- `show_fun_fact_students` (`true`/`false`) — opsional tampilkan Fakta Ajaib untuk siswa belajar.

### H. Catatan Infrastruktur Skalabilitas Lanjutan *(Belum Perlu Sekarang)*
- Untuk **1 kontainer API + PostgreSQL 16** saat ini, **in-process SignalR** sudah mampu menangani ratusan hingga ribuan koneksi serentak secara ringan.
- **Redis** (*SignalR Backplane + Distributed Cache*) dan **FCM/APNs** (*Push Notification Mobile*) baru dibutuhkan pada tahap skala besar (*multi-instance load balancer* atau rilis Mobile App Native).

---

## 4. Rancangan Skema Tambahan PostgreSQL (Preview)

Seluruh tabel lama (10 tabel) tetap utuh. Tambahan skema gamifikasi:

1. **Kolom tambahan pada tabel eksisting**:
   - `users`: `avatar_id TEXT DEFAULT 'av_01'`, `friend_code TEXT UNIQUE`, `duel_rating INTEGER DEFAULT 1000`, `duel_wins INTEGER DEFAULT 0`, `duel_losses INTEGER DEFAULT 0`, `duel_draws INTEGER DEFAULT 0`, `duel_streak INTEGER DEFAULT 0`, `duel_best_streak INTEGER DEFAULT 0`.
   - `questions`: `fun_fact TEXT NULL`, `times_answered BIGINT DEFAULT 0`, `times_correct BIGINT DEFAULT 0`.
2. **Tabel baru (5 tabel)**:
   - `friendships` — relasi pertemanan (`pending`, `accepted`, `blocked`).
   - `duel_matches` — sesi duel (`mode`: `classic`/`tactical`, `match_type`: `realtime`/`turn_based`/`bot`, `status`, skor, pemenang, perubahan Elo, `expires_at`).
   - `duel_rounds` — 6 ronde per match (pemilih kategori, 3 opsi kategori, kategori terpilih, daftar 3 `question_id`).
   - `duel_answers` — jawaban per pemain per soal, `elapsed_ms`, `powerup_used`, dan poin yang diperoleh.
   - `duel_matchmaking_queue` — antrean pencarian lawan acak berbasis rating & mode.

---

## 5. Roadmap Implementasi Bertahap

| Fase | Fokus Pekerjaan | Deliverable Utama |
| :--- | :--- | :--- |
| **Fase 1** | **Fondasi Sosial, Avatar & Fakta Ajaib** | Migrasi kolom `users` & `questions`, paket Avatar Preset, `friend_code`, API & UI Daftar Teman, kolom `fun_fact` di Bank Soal/CSV. |
| **Fase 2** | **Engine Duel Mode Klasik + Bot AI + Elo** | 5 tabel duel PostgreSQL, `DuelService`, `DuelEndpoints`, `DuelHub` (SignalR) + Nginx WebSocket upgrade, matchmaking acak & Bot fallback, Top List Elo. |
| **Fase 3** | **Mode Taktis & Klien Modern `/duel/` (PWA)** | Power-up server-authoritative (`50:50`, `2× Poin`, `+10 Detik`, `Statistik`), UI `/duel/` penuh warna + animasi + SFX + PWA `manifest.json`. |
| **Fase 4** | **Kontrol Admin, Pengujian & Optimasi** | Kebijakan Duel di Modul 3 Admin, monitoring duel & moderasi rating, pengujian E2E PostgreSQL + SignalR, serta audit isolasi mode siswa iPad 1. |

---

## 6. Keputusan Terbuka Sebelum Coding Dimulai

1. **Target Klien Awal Duel**: Mulai dari **Web Modern + PWA (`/duel/`)** terlebih dahulu, atau langsung paralel membangun proyek **Mobile App (Android / Flutter)**?
2. **Mode Default Duel**: Mendukung **Hybrid (Real-Time saat sama-sama online + Turn-Based saat lawan offline)** atau **Real-Time Live saja**?
3. **Paket Kartu Mode Taktis**: Apakah 4 kartu (**50:50**, **2× Poin**, **+10 Detik**, **Statistik Jawaban**) sudah final, atau ingin menambah/mengubah kartu tertentu?
4. **Hadiah Kemenangan Duel**: Cukup naikkan **Rating Elo + Top List + Badge Win Streak**, atau kemenangan Duel juga menambah **Bintang Pro Tier** Ilmu Umum?
