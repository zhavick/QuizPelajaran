# 🌟 QuizPelajaran — Platform Game Kuis Edukasi Multi-Jenjang & Multi-Semester

[![.NET 8.0](https://img.shields.io/badge/.NET-8.0-blue.svg)](https://dotnet.microsoft.com/)
[![Tests](https://img.shields.io/badge/Tests-69%20Passed-brightgreen.svg)]()
[![Target Client](https://img.shields.io/badge/Client-Apple%20iPad%201%20(iOS%205.1.1)%20%2B%20Duel%20PWA-orange.svg)]()
[![Database](https://img.shields.io/badge/Database-PostgreSQL%2016%20%2B%20SQLite%20Fallback-336791.svg)]()
[![Customized for](https://img.shields.io/badge/School-SDIT%20Darul%20Hikmah-emerald.svg)]()

**QuizPelajaran** adalah platform game kuis edukasi interaktif berbasis web yang dirancang khusus untuk memadukan **backend modern berperforma tinggi (.NET 8 Minimal API + PostgreSQL 16 / SQLite fallback + SignalR WebSocket)** dengan **antarmuka belajar siswa ramah perangkat lawas (*Apple iPad 1 iOS 5.1.1 Safari*) di `/quiz/`** serta **Arena Gamifikasi Duel Otak / Quiz Duel Modern & PWA di `/duel/`**.

Aplikasi ini telah dikhususkan dan disesuaikan untuk kurikulum **SDIT Darul Hikmah**, mencakup mata pelajaran umum dan keislaman dengan struktur **Semester 1 (Ganjil)** dan **Semester 2 (Genap)**, serta dilengkapi **Bank Soal resmi berbobot 20 butir soal per bab (18 Pilihan Ganda + 2 Esai)**.

---

## 📑 Daftar Isi
1. [Fitur Unggulan Sistem](#-fitur-unggulan-sistem)
2. [Kurikulum & Struktur Bank Soal](#-kurikulum--struktur-bank-soal)
3. [Arsitektur Teknis & Kompatibilitas iPad 1](#-arsitektur-teknis--kompatibilitas-ipad-1)
4. [Mekanik Gameplay & Penilaian](#-mekanik-gameplay--penilaian)
5. [Arena Gamifikasi Duel Otak / Quiz Duel (`/duel/`)](#-arena-gamifikasi-duel-otak--quiz-duel-duel)
6. [Dashboard Admin (7 Modul Terpadu)](#-dashboard-admin-7-modul-terpadu)
7. [Panduan Instalasi & Menjalankan Aplikasi](#-panduan-instalasi--menjalankan-aplikasi)
8. [Deployment (Docker & Nginx)](#-deployment-docker--nginx)
9. [Struktur Direktori Proyek](#-struktur-direktori-proyek)

---

## 🚀 Fitur Unggulan Sistem

### 1. Kustomisasi Spesifik SDIT Darul Hikmah
* Penyediaan mata pelajaran khas sekolah Islam terpadu di DKI Jakarta, meliputi **Fiqih**, **Bahasa Arab**, **Bahasa Indonesia**, **Matematika**, **Pendidikan Pancasila**, **Pendidikan Lingkungan dan Budaya Jakarta (PLBJ)**, **IPAS**, **Bahasa Inggris**, **PJOK**, **Seni Rupa**, dan **Seni Budaya**.
* Konten soal sarat dengan nilai-nilai adab anak muslim, kosakata Bahasa Arab dasar, wawasan kebangsaan Pancasila, pelestarian lingkungan & budaya Betawi Jakarta, serta materi akademik yang selaras.

### 2. Pembagian Batas Semester Ganjil & Genap yang Jelas
* Setiap mata pelajaran memiliki bab yang terbagi rata:
  * 🍂 **Semester 1 (Ganjil)**: Materi Bab 1 & Bab 2 (Periode Penilaian Tengah Semester & Akhir Semester Ganjil).
  * 🌱 **Semester 2 (Genap)**: Materi Bab 3 & Bab 4 (Periode Penilaian Tengah Semester & Kenaikan Kelas).
* Antarmuka dilengkapi tab filter: `[Semua Semester]`, `[Semester 1 (Ganjil)]`, dan `[Semester 2 (Genap)]`, lengkap dengan bilah pemisah visual putus-putus dan badge penanda tiap kartu.
* Progres Bab Tuntas dan Skor Bintang dihitung dan disajikan terpisah per semester.

### 3. Pilihan Kelas Dinamis (`1`–`6` dan `*` Semua Kelas)
* Saat siswa mendaftar atau menyetel profil, tersedia pilihan dropdown kelas (`1` s.d. `6` atau `*` untuk Semua Kelas).
* **Isolasi Tampilan**: Jika memilih Kelas 1, siswa hanya melihat mata pelajaran khusus Kelas 1 (mapel duplikat umum disaring otomatis).
* **Mode Semua Kelas (`*`)**: Menampilkan seluruh katalog mata pelajaran lintas kelas.

### 4. Sistem 5 Nyawa Global Real-Time
* Setiap siswa memiliki batas maksimum **5 Nyawa**.
* Nyawa berkurang jika siswa kehabisan waktu atau salah menjawab.
* **Pemulihan Bertahap Waktu Server**:
  * Pulih bertahap secara proporsional: **+1 Nyawa setiap 60 menit** (1 jam).
  * Pemulihan penuh **5 Nyawa dalam 300 menit** (5 jam).
  * Sisa menit pemulihan tidak hangus saat siswa melakukan klaim *Top-Up*.

### 5. Evaluasi Esai Pintar 3-Lapis (Khusus Matematika & Sains)
* **Mode Standar**: Pencocokan eksak, sinonim/alternatif (`|`), kata kunci (*keyword scoring*), dan *Levenshtein Distance* untuk mentoleransi saltik (*typo*) ringan.
* **Mode Matematika Tanpa Notasi (`math_plain`)**:
  * Menerima koma maupun titik desimal (`0,5` = `0.5`).
  * Mengevaluasi pecahan biasa (`1/2` = `0.5`).
  * Mentoleransi spasi dan penulisan satuan (`25 cm2` = `25cm²` = `25 cm persegi`).
  * Menghilangkan separator ribuan (`1.000` = `1000`).

---

## 📚 Kurikulum & Struktur Bank Soal

Setiap bab memiliki bobot akademis standar **20 butir soal per bab**:
* **18 Soal Pilihan Ganda (PG)** — 100 poin per soal.
* **2 Soal Esai (ESAI)** — 150 poin per soal (dilengkapi alternatif jawaban & pembahasan).

### Rekapitulasi Bank Soal SDIT Darul Hikmah (Kelas 1, 2, dan 3)

| No | Mata Pelajaran | Tingkat Kelas | Jumlah Bab | Total Soal | Distribusi per Bab |
|:---:|:---|:---:|:---:|:---:|:---:|
| 1 | **Matematika SD** | Kelas 1, 2, 3 | 12 Bab | **240 Soal** | 18 PG + 2 Esai |
| 2 | **Bahasa Indonesia SD** | Kelas 1, 2, 3 | 12 Bab | **240 Soal** | 18 PG + 2 Esai |
| 3 | **Pendidikan Pancasila SD** | Kelas 1, 2, 3 | 12 Bab | **240 Soal** | 18 PG + 2 Esai |
| 4 | **IPAS SD** | Kelas 1, 2, 3 | 12 Bab | **240 Soal** | 18 PG + 2 Esai |
| 5 | **Bahasa Inggris SD** | Kelas 1, 2, 3 | 12 Bab | **240 Soal** | 18 PG + 2 Esai |
| 6 | **PJOK SD** | Kelas 1, 2, 3 | 12 Bab | **240 Soal** | 18 PG + 2 Esai |
| 7 | **Seni Budaya SD** | Kelas 1, 2, 3 | 12 Bab | **240 Soal** | 18 PG + 2 Esai |
| 8 | **Fiqih SD** | Kelas 1, 2, 3 | 12 Bab | **240 Soal** | 18 PG + 2 Esai |
| 9 | **Pendidikan Lingkungan dan Budaya Jakarta (PLBJ) SD** | Kelas 1, 2, 3 | 12 Bab | **240 Soal** | 18 PG + 2 Esai |
| 10 | **Bahasa Arab SD** | Kelas 1, 2, 3 | 12 Bab | **240 Soal** | 18 PG + 2 Esai |
| 11 | **Seni Rupa SD** | Kelas 1, 2, 3 | 12 Bab | **240 Soal** | 18 PG + 2 Esai |
| 12 | **Aqidah Akhlak SD** *(Tambahan SDIT)* | Kelas 2 | 4 Bab | **80 Soal** | 18 PG + 2 Esai |
| 13 | **Al-Qur'an Hadits SD** *(Tambahan SDIT)* | Kelas 2 | 4 Bab | **80 Soal** | 18 PG + 2 Esai |
| 14 | **Informatika (TIK) SD** *(Tambahan SDIT)* | Kelas 2 | 4 Bab | **80 Soal** | 18 PG + 2 Esai |
| **TOTAL** | **14 Mata Pelajaran SDIT** *(11 Inti Kls 1–3 + 3 Tambahan Kls 2)* | **Kelas 1–3** | **144 Bab** | **2.880 Soal** | **18 PG + 2 Esai per Bab** |

> Data ini otomatis di-seed saat aplikasi pertama kali dijalankan via [seed_sd_kelas_1_3.csv](file:///c:/TEMP/VSCODE/QuizApp/QuizApp/src/QuizApp.Api/Data/seed_sd_kelas_1_3.csv), [seed_sd_tambahan.csv](file:///c:/TEMP/VSCODE/QuizApp/QuizApp/src/QuizApp.Api/Data/seed_sd_tambahan.csv) (**80 soal**), [seed_ilmu_umum.csv](file:///c:/TEMP/VSCODE/QuizApp/QuizApp/src/QuizApp.Api/Data/seed_ilmu_umum.csv) (**1.200 soal**), [seed_ilmu_umum_cerdas_cermat.csv](file:///c:/TEMP/VSCODE/QuizApp/QuizApp/src/QuizApp.Api/Data/seed_ilmu_umum_cerdas_cermat.csv) (**277 soal Cerdas Cermat Pengetahuan Umum**), dan [seed_kontemporer_500.csv](file:///c:/TEMP/VSCODE/QuizApp/QuizApp/src/QuizApp.Api/Data/seed_kontemporer_500.csv) (**500 soal kontemporer & teori yang relevan saat ini**) — total **1.977 soal PG `UMUM` unik** siap untuk kuis profesional maupun **Arena Duel Otak** (100% dilengkapi pembahasan untuk **💡 Fakta Ajaib**). Seluruh mata pelajaran/kategori juga telah dilengkapi **contoh soal bergambar** (`42 gambar .jpg` maksimal lebar `600px`, ringan 11–41 KB di `wwwroot/quiz/img/`) yang 100% kompatibel dengan Safari iPad 1 iOS 5.1.1.

### Mode Akses Awal, Dashboard Ilmu Umum (Profesional 30 PG / 5 Menit) & Kenaikan Jenjang Otomatis
* **2 Pilihan Awal**: Pengguna memilih antara **1. Akses Ilmu Umum** (`UMUM`) atau **2. Pelajaran Sekolah Berdasarkan Kelas** (`SD` 1–6, `SMP` 7–9, `SMA` 10–12).
* **Dashboard Ilmu Umum Profesional**: Akun `UMUM` langsung masuk tanpa form sekolah/wali kelas ke halaman khusus berisi **Informasi Aturan & Kebijakan**, **Statistik Nilai Pribadi**, pintasan **⚔️ Arena Duel Otak**, dan **List Kategori Ilmu Umum** (**1.977 soal 100% Pilihan Ganda profesional/dewasa tanpa esai** di 7 kategori).
* **Sesi 30 / 50 / 70 Soal PG + Pengali Bintang + Timer 5 Menit & Toggle Topik Admin**:
  * Admin mengatur `umum_show_topics` (`false` = 1 topik umum acak penuh seluruh kategori; `true` = tampilkan topik spesifik dan kuis fokus pada topik terpilih).
  * User bebas memilih **30 Soal (`1×` maks 3★)**, **50 Soal (`2×` maks 6★)**, atau **70 Soal (`3×` maks 9★)** — semakin besar jumlah soal, semakin cepat mengumpulkan bintang!
  * Batas waktu default **5 menit (`300 detik`)** ber-countdown real-time (validasi server) dan seluruh parameter kebijakan diatur dari **Panel Admin → 3. Konfigurasi Aplikasi**.
* **Tingkatan Profesional Otomatis (Beginner Pro → Advance Pro → Expert Pro hingga 98%)**:
  * Tidak dapat dipilih manual; semua pengguna Ilmu Umum memulai dari **Beginner Pro** dan naik otomatis berdasarkan akumulasi bintang ke **Advance Pro (`49%`)** lalu **Expert Pro (`98%` dari total seluruh soal Ilmu Umum)**.
* **Laporan Kelulusan & Kenaikan Jenjang Otomatis**: Siswa kelas tertentu dapat melaporkan kelulusan/kenaikan kelas (`POST /quiz/api/profile/graduate`) agar otomatis naik tingkat (`SD 1→6 → SMP 7→9 → SMA 10→12 → UMUM`) dengan riwayat tersimpan di tabel `user_graduations` tanpa menghapus skor lama.

---

## 🛠️ Arsitektur Teknis & Kompatibilitas iPad 1

Untuk menjamin kelancaran 100% pada **Apple iPad Generasi 1 (Safari iOS 5.1.1)**:
* **Frontend Game (`/quiz/`)**:
  * Ditulis murni dalam **JavaScript ES5** (tanpa `const`, `let`, `=>`, `Promise`, `fetch`, `async/await`, template literals).
  * Komunikasi API via `XMLHttpRequest` (AJAX) callback klasik.
  * **CSS Klasik Responsif**: Bebas dari `display: flex`, `display: grid`, CSS Variables (`var(--)`), `calc()`, dan satuan viewport `vw/vh`. Menggunakan layout fluid `float`, `margin`, dan persentase yang teruji aman.
  * Dilindungi oleh suite pengujian otomatis [Phase5LegacyClientAuditTests.cs](file:///c:/TEMP/VSCODE/QuizApp/QuizApp/src/QuizApp.Tests/Phase5LegacyClientAuditTests.cs).
* **Backend (`/quiz/api/` & `/quiz/hubs/duel`)**:
  * Dibangun dengan **ASP.NET Core .NET 8 Minimal API + SignalR WebSocket + Rate Limiting**.
  * Database utama **PostgreSQL 16** (`Npgsql`, 18 tabel) dengan fallback otomatis **SQLite** (`PRAGMA journal_mode = WAL; PRAGMA foreign_keys = ON;`) untuk pengembangan lokal.
  * Optimasi gambar otomatis: file gambar yang diunggah dikonversi menjadi format `.jpg` dengan lebar maksimum 600px agar hemat memori RAM iPad 1 (256 MB).

---

## 🎮 Mekanik Gameplay & Penilaian

1. **Anti-Bocoran Jawaban & Alur Transisi Soal**:
   * Opsi pilihan ganda diacak menggunakan algoritma *Fisher-Yates Shuffle* di server pada setiap sesi baru.
   * Kunci jawaban asli tidak pernah dikirim ke browser saat bermain.
   * **Jawaban Benar (Auto-Lanjut)**: Saat siswa menjawab benar, tombol berkedip hijau (untuk PG) disertai umpan balik poin singkat (~750 ms) lalu **langsung otomatis berpindah ke pertanyaan berikutnya** (atau ke layar hasil jika sudah di soal terakhir) tanpa tombol *Soal Berikutnya*.
   * **Jawaban Salah (Tombol Berikutnya)**: Jika siswa menjawab salah, sistem **tidak menampilkan jawaban yang benar** agar siswa terdorong membaca dan mencoba lagi, serta **khusus untuk jawaban salah muncul tombol `Soal Berikutnya »`** (atau `Selesaikan & Lihat Bintang` / `Nyawa Habis — Lihat Hasil`) agar siswa dapat mencermati umpan balik sebelum melanjutkan.
2. **Sistem Bintang & Hall of Fame**:
   * **★★★ 3 Bintang**: Nilai $\ge 85\%$.
   * **★★☆ 2 Bintang**: Nilai $70\% - 84\%$.
   * **★☆☆ 1 Bintang**: Nilai $50\% - 69\%$.
   * **☆☆☆ 0 Bintang**: Nilai $< 50\%$.
   * **Hall of Fame Sekolah (`/quiz/api/hall-of-fame`)**: Peringkat siswa diurutkan berdasarkan akumulasi perolehan **Bintang Terbanyak**, lalu **Total Skor Tertinggi** (100% terisolasi dari data Duel Otak).

---

## ⚔️ Arena Gamifikasi Duel Otak / Quiz Duel (`/duel/`)

Modul **Duel Otak** hadir sebagai klien modern responsif & installable **PWA** di `/duel/` khusus untuk pengguna terdaftar `UMUM` (terisolasi ketat dengan HTTP `403` untuk siswa `SD`/`SMP`/`SMA` selama `duel_allow_students = false`):
* **Format 6 Ronde × 3 Soal PG (18 Soal Unik)**: Bergantian memilih kategori dari bank **1.977 soal PG `UMUM`** tanpa pengulangan soal. Timer dan opsi teracak disimpan di server (`duel_question_states`) sehingga refresh browser tidak mereset waktu.
* **2 Mode Permainan**:
  * **🛡️ Mode Klasik**: Adu kecerdasan & kecepatan murni (`+100` poin dasar + *Speed Bonus* `0–50`).
  * **🎯 Mode Taktis (*Server-Authoritative Power-Ups*)**: 5 kartu strategi persisten (`50:50` [2×], `2× Poin` [1×], `+10 Detik` [1×], `Statistik Penonton` [1×], `Perisai` [1×]) + Bonus Ronde Sempurna (`+50`).
* **Penilaian 3 Lapis & Anti-Exploit**:
  1. **Skor Pertandingan** (*Base + Speed Bonus* + tie-breaker skor → jumlah benar → waktu tercepat).
  2. **Elo Rating Kompetitif** (`K = 32/24`, divisi *Bronze → Grandmaster*, batas harian *Friendly Ranked* 3×/hari anti-win-trading, & *Bot Elo Cap* `1200`).
  3. **XP, Level & 9 Lencana Pencapaian (*Achievements*)** yang membuka aksesoris & bingkai eksklusif Avatar.
* **Modul Pembentukan Avatar SVG Modular**: 6 layer interaktif (*Kulit, Rambut/Hijab/Topi, Mata, Mulut, Aksesoris, Pakaian/Latar & Bingkai Divisi*), 12 preset cepat, tombol acak, dan item *unlockable* — bebas aset gambar berat dan tampil seragam di seluruh halaman.
* **Hall of Fame Khusus Duel Otak (`/quiz/api/duel/hall-of-fame`)**: 5 kategori (*Grandmaster Elo, Raja Klasik, Raja Taktis, Unstoppable & Perfectionist, Lingkaran Teman*) × 3 periode (*Sepanjang Masa, 7 Hari, 30 Hari*), Podium Top 3, kartu `myStanding`, dan **Arsip Legenda Musiman** (`duel_hall_of_fame_seasons` + lencana `SEASON_CHAMPION`).
* **Real-Time SignalR (`/quiz/hubs/duel`) & Background Workers**: Tantangan instan, pembaruan skor live, status teman online, 6 *Quick Emotes* non-toksik, *grace period* 20 detik, Matchmaking otomatis (pelebaran jendela Elo + fallback **10 Persona Bot AI** setelah 12 detik), serta penyelesaian WO otomatis saat duel kedaluwarsa.
* **💡 Fakta Ajaib**: Edukasi singkat yang muncul setelah setiap soal dijawab (anti-bocoran sebelum submit).

---

## 🛡️ Dashboard Admin (7 Modul Terpadu)

Tersedia di `/quiz/admin/` (login wajib `username` + `password`):
1. **Pengelolaan User** (termasuk badge Elo Duel & tombol **Reset Duel** tercatat di Audit Trail).
2. **Audit Trail** (dilengkapi 3 grafik SVG interaktif & filter `DUEL`, `ARCHIVE_HOF`, `RESET_DUEL_RATING`).
3. **Konfigurasi Aplikasi** (pengaturan umum, kebijakan Ilmu Umum, dan seluruh 13 kebijakan **Duel Otak**).
4. **Import & Export Massal** (`.xlsx`, `.csv`, `.zip` gambar + kolom `fun_fact`).
5. **Master Data Quiz** (Jenjang, Mata Pelajaran, Bab Semester).
6. **Bank Soal Data Quiz** (termasuk editor & status **💡 Fakta Ajaib** + auto-optimize gambar iPad 1).
7. **Monitoring Duel & Moderasi Hall of Fame Duel** (KPI live Duel, daftar pertandingan berpagination, pemicu manual arsip juara musiman, serta statistik seluruh **18 tabel PostgreSQL/SQLite**).

---

## 💻 Panduan Instalasi & Menjalankan Aplikasi

### Prasyarat:
* [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
* Web Browser (Google Chrome, Mozilla Firefox, Edge, atau Safari iOS 5.1.1)

### Langkah Menjalankan:
1. **Clone Repositori**:
   ```bash
   git clone https://github.com/zhavick/QuizPelajaran.git
   cd QuizPelajaran
   ```
2. **Jalankan Unit Test**:
   ```bash
   dotnet test ./src/QuizApp.sln
   ```
   *(Seluruh 69 pengujian — termasuk SQLite, PostgreSQL 16 via `QUIZAPP_TEST_PG_CONN`, SignalR WebSocket, dan audit iPad 1 — harus berstatus `Passed`)*
3. **Jalankan Aplikasi Web**:
   ```bash
   cd src/QuizApp.Api
   dotnet run
   ```
4. **Buka Aplikasi di Browser**:
   * **Game Client Siswa & Ilmu Umum (iPad 1 Safe)**: [http://localhost:1736/quiz/](http://localhost:1736/quiz/) *(atau port `3388` via Docker Nginx)*
   * **Arena Duel Otak & PWA (Modern Web)**: [http://localhost:1736/duel/](http://localhost:1736/duel/) *(atau port `3388` via Docker Nginx)*
   * **Dashboard Admin (7 Modul)**: [http://localhost:1736/quiz/admin/](http://localhost:1736/quiz/admin/) 
---

## 🐳 Deployment (Docker & Nginx)

### Menjalankan dengan Docker Compose:
```bash
docker compose up -d --build
```
Aplikasi akan aktif di port `3388`.

### Catatan Penting untuk iPad 1 (iOS 5.1.1):
* Safari pada iOS 5.1.1 tidak mendukung protokol cipher suite modern **TLS 1.3 / TLS 1.2**.
* Oleh karena itu, koneksi jaringan lokal sekolah disarankan menggunakan **HTTP Port 80 atau Port 3388 langsung tanpa paksaan HTTPS/SSL redirection**, atau menggunakan konfigurasi *Reverse Proxy Nginx* yang disediakan pada [Deployment/nginx.conf](file:///c:/TEMP/VSCODE/QuizApp/QuizApp/Deployment/nginx.conf).

---

## 📁 Struktur Direktori Proyek

```text
QuizApp/
├── BankSoal/                                                  # Master data dan template bank soal (5.225 soal ter-seed)
│   ├── bank_soal_sdit_darul_hikmah_2880_soal_20_per_bab.csv   # Bank soal master SDIT 2.880 butir (20/bab)
│   ├── bank_soal_sdit_darul_hikmah_kelas_2_lengkap_1120_soal.csv # Paket lengkap 14 mapel Kelas 2 (1.120 soal)
│   ├── bank_soal_tambahan_arab_senirupa_inggris_pjok_80_soal.csv # Paket 80 soal Bahasa Arab, Seni Rupa, Inggris & PJOK
│   ├── bank_soal_pancasila_dan_plbj_480_soal.csv              # Bank soal khusus Pancasila & PLBJ (480 butir)
│   ├── bank_soal_sdit_darul_hikmah_20_soal_per_bab.csv        # Bank soal sampel Kelas 1 (160 butir)
│   ├── bank_soal_ilmu_umum_1200_soal.csv                      # Bank soal Ilmu Umum dasar (1.200 PG)
│   ├── bank_soal_ilmu_umum_cerdas_cermat_277_soal.csv         # Bank soal Cerdas Cermat Pengetahuan Umum (277 PG)
│   ├── bank_soal_ilmu_umum_kontemporer_500_soal.csv           # Bank soal Kontemporer & Teori Modern UMUM (500 PG)
│   ├── template_kosong_bank_soal.csv                          # Template kosong untuk guru
│   └── README.md                                              # Panduan pengisian & import bank soal (+ fun_fact)
├── Deployment/                                                # Konfigurasi deployment & panduan Docker
│   ├── DEPLOY_DOCKER.md
│   └── nginx.conf
├── Planning/                                                  # Dokumen perencanaan, master plan & gamifikasi
│   ├── master_plan_game_quiz_edukasi_ipad_1_legacy_modern_backend.md
│   ├── Dev_Step.md
│   ├── Gamification.md
│   └── Dev_Step_Gamification.md
├── src/
│   ├── QuizApp.Api/                                           # Proyek Web API (.NET 8 + SignalR)
│   │   ├── Data/                                              # Skema 18 tabel PG16/SQLite, Seeder & 5 CSV seed
│   │   ├── Endpoints/                                         # Minimal API (Auth, Play, Social, Duel, DuelHoF, Admin)
│   │   ├── Hubs/                                              # SignalR DuelHub (/quiz/hubs/duel)
│   │   ├── Services/                                          # Business logic (Duel, Elo, Bot, Avatar, HoF, Workers)
│   │   └── wwwroot/                                           # Aset statis client (100% bebas CDN luar)
│   │       ├── duel/                                          # Klien modern & PWA Duel Otak + Avatar SVG + SignalR Lite
│   │       ├── quiz/                                          # Client game legacy-safe (ES5 & CSS murni iPad 1)
│   │       └── quiz/admin/                                    # Dashboard admin modern (7 modul)
│   ├── QuizApp.Tests/                                         # Suite pengujian otomatis Phase1–Phase11 (69 tes)
│   └── QuizApp.sln
├── docker-compose.yml
├── Dockerfile
├── .gitignore
└── README.md                                                  # Dokumentasi utama proyek
```

---

*Dikembangkan dengan dedikasi untuk kemajuan pendidikan anak-anak Indonesia, khususnya generasi penerus SDIT Darul Hikmah.* 🎓🇮🇩
