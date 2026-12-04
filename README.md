# 🌟 QuizPelajaran — Platform Game Kuis Edukasi Multi-Jenjang & Multi-Semester

[![.NET 8.0](https://img.shields.io/badge/.NET-8.0-blue.svg)](https://dotnet.microsoft.com/)
[![Tests](https://img.shields.io/badge/Tests-60%20Passed-brightgreen.svg)]()
[![Target Client](https://img.shields.io/badge/Client-Apple%20iPad%201%20(iOS%205.1.1)%20%2B%20Modern%20Web-orange.svg)]()
[![Database](https://img.shields.io/badge/Database-SQLite%20(WAL%20Mode)-lightgrey.svg)]()
[![Customized for](https://img.shields.io/badge/School-SDIT%20Darul%20Hikmah-emerald.svg)]()

**QuizPelajaran** adalah platform game kuis edukasi interaktif berbasis web yang dirancang khusus untuk memadukan **backend modern berperforma tinggi (.NET 8 Minimal API + SQLite)** dengan **antarmuka game ramah perangkat lawas (*Apple iPad 1 iOS 5.1.1 Safari*) maupun perangkat modern (PC, Tablet, Smartphone)**.

Aplikasi ini telah dikhususkan dan disesuaikan untuk kurikulum **SDIT Darul Hikmah**, mencakup mata pelajaran umum dan keislaman dengan struktur **Semester 1 (Ganjil)** dan **Semester 2 (Genap)**, serta dilengkapi **Bank Soal resmi berbobot 20 butir soal per bab (18 Pilihan Ganda + 2 Esai)**.

---

## 📑 Daftar Isi
1. [Fitur Unggulan Sistem](#-fitur-unggulan-sistem)
2. [Kurikulum & Struktur Bank Soal](#-kurikulum--struktur-bank-soal)
3. [Arsitektur Teknis & Kompatibilitas iPad 1](#-arsitektur-teknis--kompatibilitas-ipad-1)
4. [Mekanik Gameplay & Penilaian](#-mekanik-gameplay--penilaian)
5. [Dashboard Admin (6 Modul Terpadu)](#-dashboard-admin-6-modul-terpadu)
6. [Panduan Instalasi & Menjalankan Aplikasi](#-panduan-instalasi--menjalankan-aplikasi)
7. [Deployment (Docker & Nginx)](#-deployment-docker--nginx)
8. [Struktur Direktori Proyek](#-struktur-direktori-proyek)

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

> Data ini otomatis di-seed saat aplikasi pertama kali dijalankan via [seed_sd_kelas_1_3.csv](file:///c:/TEMP/VSCODE/QuizApp/QuizApp/src/QuizApp.Api/Data/seed_sd_kelas_1_3.csv), [seed_sd_tambahan.csv](file:///c:/TEMP/VSCODE/QuizApp/QuizApp/src/QuizApp.Api/Data/seed_sd_tambahan.csv) (**80 soal**), dan [seed_ilmu_umum.csv](file:///c:/TEMP/VSCODE/QuizApp/QuizApp/src/QuizApp.Api/Data/seed_ilmu_umum.csv) (**1.200 soal Ilmu Umum — tepat 200 soal / 10 bab per kategori** untuk 6 kategori: *Pengetahuan Umum Nusantara & Dunia*, *Sains Populer & Antariksa*, *Sejarah & Geografi Dunia*, *Logika & Penalaran TPA*, *Literasi Digital & AI*, serta *Wawasan Kebangsaan TWK*). Seluruh **58 mata pelajaran/kategori** juga telah dilengkapi **contoh soal bergambar** (`42 gambar .jpg` maksimal lebar `600px`, ringan 11–41 KB di `wwwroot/quiz/img/`) yang 100% kompatibel dengan Safari iPad 1 iOS 5.1.1.

### Mode Akses Awal, Dashboard Ilmu Umum (Profesional 30 PG / 5 Menit) & Kenaikan Jenjang Otomatis
* **2 Pilihan Awal**: Pengguna memilih antara **1. Akses Ilmu Umum** (`UMUM`) atau **2. Pelajaran Sekolah Berdasarkan Kelas** (`SD` 1–6, `SMP` 7–9, `SMA` 10–12).
* **Dashboard Ilmu Umum Profesional**: Akun `UMUM` langsung masuk tanpa form sekolah/wali kelas ke halaman khusus berisi **Informasi Aturan & Kebijakan**, **Statistik Nilai Pribadi**, dan **List Kategori Ilmu Umum** (**1.200 soal 100% Pilihan Ganda profesional/dewasa tanpa esai** — 200 soal per kategori).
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
* **Backend (`/quiz/api/`)**:
  * Dibangun dengan **ASP.NET Core .NET 8 Minimal API**.
  * Database **SQLite** dengan `PRAGMA journal_mode = WAL;` dan `PRAGMA foreign_keys = ON;`.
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
   * **Hall of Fame**: Peringkat siswa diurutkan berdasarkan akumulasi perolehan **Bintang Terbanyak**, lalu **Total Skor Tertinggi**.

---

## 📊 Dashboard Admin (6 Modul Terpadu)

Akses panel admin di: `http://localhost:3388/quiz/admin/`

Dashboard Admin dilengkapi **Ringkasan Sistem** (KPI ringkasan + **Statistik Modul Database SQLite** untuk seluruh 9 tabel), **pagination universal di seluruh tabel**, serta **6 modul pengelolaan terpadu**:
1. **Modul Pengelolaan User**:
   * Tambah akun siswa baru, edit biodata lengkap (`nama`, `email`, `no. telp`, `jenjang`, `kelas`, `sekolah`, `wali kelas`, `status profil`), hapus user, reset password, reset nyawa (penuh 5 nyawa), dan reset progres/skor siswa.
   * Filter pencarian berdasarkan teks (nama/email/telepon/sekolah), jenjang (`SD`/`SMP`/`SMA`), dan kelas (`1–12`).
2. **Modul Audit Trail**:
   * Pencatatan otomatis seluruh aktivitas penting ke tabel SQLite `audit_logs` (login admin, pendaftaran user, perubahan user/master data/bank soal, konfigurasi aplikasi, import/export).
   * Dilengkapi **3 chart visualisasi interaktif** (Aktivitas per Modul, Donut Chart Distribusi Jenis Aksi, dan Tren Aktivitas Harian 14 Hari Terakhir) yang tersinkronisasi dengan filter modul/aksi/pencarian, ditambah tombol **Export Audit Trail (.csv)** dan pembersihan log lama.
3. **Modul Konfigurasi Aplikasi**:
   * Pengaturan persisten pada tabel SQLite `app_settings` (nama aplikasi, nama sekolah, jumlah nyawa maksimal, interval pemulihan nyawa, toggle aktif/nonaktif pendaftaran siswa baru `allow_registration`, mode maintenance, kebijakan anti-bocoran kunci PG, batas bintang 1–3).
   * Ganti password admin secara aman (PBKDF2 hash tersimpan persisten) serta panel informasi runtime sistem.
4. **Modul Import & Export**:
   * Unduh template `.xlsx` dan `.csv` seragam (delimiter koma `,` atau titik koma `;` khas Excel Indonesia).
   * **Preview 2-Tahap** untuk `.xlsx`, `.csv`, dan `.zip` bergambar sebelum komitmen transaksi SQLite (mendukung kebijakan error *All-or-Nothing* / *Skip Invalid* dan mode duplikasi *Skip Duplicate* / *Upsert* / *Insert All*).
   * Export Bank Soal (seluruhnya atau filter per mata pelajaran), Export Rekap Nilai Siswa (`.xlsx`/`.csv`), dan Export Audit Trail (`.csv`) dengan sanitasi *Formula Injection*.
5. **Modul Pengelolaan Master Data Quiz (TabPage)**:
   * Disusun dalam antarmuka **TabPage** terpisah untuk **Master Mata Pelajaran**, **Master Bab Semester**, dan **Master Jenjang / Kategori** lengkap dengan penghitung data per tab, CRUD penuh, dan toggle aktif/nonaktif.
6. **Modul Pengelolaan Bank Soal Data Quiz**:
   * CRUD penuh (Tambah, Edit langsung di form, dan Hapus) untuk soal **Pilihan Ganda (`PG`)**, **Benar/Salah (`BS`)**, dan **Esai (`ESAI`)**.
   * Filter lanjutan berdasarkan jenjang, mata pelajaran, bab, tipe soal, status gambar (*bergambar / tanpa gambar*), dan kata kunci.
   * Upload gambar otomatis dikompresi ke `.jpg` maks lebar `600px` ramah iPad 1, ditambah **Galeri Gambar Bawaan (`/quiz/img/`)** siap pilih sekali klik.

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
   *(Seluruh 60 pengujian harus berstatus `Passed`)*
3. **Jalankan Aplikasi Web**:
   ```bash
   cd src/QuizApp.Api
   dotnet run
   ```
4. **Buka Aplikasi di Browser**:
   * **Game Client Siswa**: [http://localhost:1736/quiz/](http://localhost:1736/quiz/) *(atau port `3388` via Docker Nginx)*
   * **Dashboard Admin**: [http://localhost:1736/quiz/admin/](http://localhost:1736/quiz/admin/) *(atau port `3388` via Docker Nginx)*
     *(Password Default Admin: `admin123` — dapat diubah langsung lewat menu **3. Konfigurasi → Ganti Password Admin**)*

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
├── BankSoal/                                                  # Master data dan template bank soal
│   ├── bank_soal_sdit_darul_hikmah_2880_soal_20_per_bab.csv   # Bank soal master 2.880 butir (20/bab)
│   ├── bank_soal_sdit_darul_hikmah_kelas_2_lengkap_1120_soal.csv # Paket lengkap 14 mapel Kelas 2 (1.120 soal)
│   ├── bank_soal_tambahan_arab_senirupa_inggris_pjok_80_soal.csv # Paket 80 soal Bahasa Arab, Seni Rupa, Inggris & PJOK
│   ├── bank_soal_pancasila_dan_plbj_480_soal.csv              # Bank soal khusus Pancasila & PLBJ (480 butir)
│   ├── bank_soal_sdit_darul_hikmah_20_soal_per_bab.csv        # Bank soal sampel Kelas 1 (160 butir)
│   ├── template_kosong_bank_soal.csv                          # Template kosong untuk guru
│   └── README.md                                              # Panduan pengisian bank soal
├── Deployment/                                                # Konfigurasi deployment & panduan Docker
│   ├── DEPLOY_DOCKER.md
│   └── nginx.conf
├── Planning/                                                  # Dokumen perencanaan & master plan
│   ├── Dev_Step.md
│   └── master_plan_game_quiz_edukasi_ipad_1_legacy_modern_backend.md
├── src/
│   ├── QuizApp.Api/                                           # Proyek Web API (.NET 8)
│   │   ├── Data/                                              # Skema SQLite, Seeder, & seed_sd_kelas_1_3.csv
│   │   ├── Endpoints/                                         # Minimal API endpoints (Auth, Play, Admin, dll)
│   │   ├── Services/                                          # Business logic (LifeService, QuizEvaluator, dll)
│   │   └── wwwroot/                                           # Aset statis client
│   │       ├── quiz/                                          # Client game legacy-safe (ES5 & CSS murni)
│   │       └── quiz/admin/                                    # Dashboard admin modern
│   ├── QuizApp.Tests/                                         # Suite pengujian unit & integrasi (60 tes)
│   └── QuizApp.sln
├── docker-compose.yml
├── Dockerfile
├── .gitignore
└── README.md                                                  # Dokumentasi utama proyek
```

---

*Dikembangkan dengan dedikasi untuk kemajuan pendidikan anak-anak Indonesia, khususnya generasi penerus SDIT Darul Hikmah.* 🎓🇮🇩
