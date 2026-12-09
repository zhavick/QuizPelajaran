# Tahapan Pengembangan (Development Steps): Game Quiz Edukasi (SD – SMA & Ilmu Umum / Duel Otak)

> **Status:** ✅ Selesai 100% (Fase 1–12 & Gamifikasi Fase G1–G9 — **69/69 Tests Passed** di SQLite & PostgreSQL 16 + Full Docker Stack Port `3388`)  
**Dokumen Referensi:** [master_plan_game_quiz_edukasi_ipad_1_legacy_modern_backend.md](./master_plan_game_quiz_edukasi_ipad_1_legacy_modern_backend.md), [Gamification.md](./Gamification.md), & [Dev_Step_Gamification.md](./Dev_Step_Gamification.md)  
**Target Klien Belajar Siswa:** Apple iPad 1 (Safari iOS 5.1.1 — 1024×768) & Browser Modern (`/quiz/` — 100% ES5 & CSS Klasik)  
**Target Klien Arena Duel Otak:** Browser Modern Mobile/Desktop + PWA (`/duel/` — khusus `UMUM`, terisolasi dari siswa)  
**Target Admin Panel:** Browser Desktop/Mobile Modern (`/quiz/admin/` — 7 Modul Terpadu)  
**Stack:** ASP.NET Core 8 Minimal API + SignalR + Rate Limiter + PostgreSQL 16 (`Npgsql`, 18 tabel) + SQLite Fallback + Nginx WebSocket Proxy

---

## Aturan Teknis Lintas Fase (Wajib Dipatuhi)
1. **Klien Permainan (`/quiz/`) 100% ES5 & CSS Klasik:** Dilarang menggunakan `let`, `const`, `=>`, template literals, `fetch`, `Promise`, `display: flex`, `display: grid`, `vw/vh`, `calc()`, maupun CSS Variables (`var(--...)`).
2. **Isolasi Ketat Jenjang & Bab Semester:** Siswa SD tidak pernah melihat mapel SMP/SMA (misal Kimia), dan soal dari periode *Tengah–Akhir Semester* tidak boleh bocor ke kuis *Awal–Tengah Semester*.
3. **Otoritas Server (Anti-Manipulasi):** Perhitungan 5 nyawa + pemulihan 5 jam, validasi hak jenjang, pengacakan opsi PG, evaluasi esai, serta perolehan bintang/skor diproses dan diverifikasi di server.
4. **Anti-Bocoran Jawaban PG:** Saat siswa salah memilih opsi PG, sistem tidak menampilkan atau menyorot jawaban yang benar.

---

## Fase 1 — Fondasi Proyek Backend & Skema Database (`SQLite`)
**Tujuan:** Menyiapkan kerangka proyek .NET Minimal API, koneksi SQLite, inisialisasi skema tabel lengkap, serta data contoh awal (*seed data*) yang sudah terisolasi per jenjang dan bab semester.

### Langkah Pengerjaan
1. **Inisialisasi Proyek .NET:**
   * Buat proyek .NET Web/Minimal API dan struktur folder (`Endpoints/`, `Services/`, `Models/`, `Data/`, `wwwroot/quiz/`, `wwwroot/admin/`, `wwwroot/uploads/`).
   * Pasang dependensi NuGet: `Microsoft.Data.Sqlite` (atau EF Core/Dapper ringan), `SixLabors.ImageSharp`, `MiniExcel` / `ClosedXML`, dan `CsvHelper`.
2. **Konfigurasi Database & Migrasi Otomatis (`quiz.db`):**
   * Aktifkan `PRAGMA foreign_keys = ON;` dan `PRAGMA journal_mode = WAL;` pada SQLite.
   * Implementasikan inisialisasi otomatis 7 tabel:
     * `users` (akun, profil sekolah, `education_level`, `grade_level`, `lives = 5`, `lives_updated_at`)
     * `categories` (`SD`, `SMP`, `SMA`)
     * `subjects` (terikat `category_id`, plus `essay_mode`: `'standard'` | `'math_plain'`)
     * `chapters` (`subject_id`, `semester` `1|2`, `semester_period` `'early_mid'|'mid_late'`, `chapter_number`, `title`)
     * `questions` (terikat `subject_id` dan `chapter_id`)
     * `user_progress` (`user_id`, `subject_id`, `chapter_id`, `best_stars`, `best_score`, `is_completed`)
     * `scores` (riwayat skor, `stars_earned`, `correct_pg`, `correct_essay`)
3. **Seeder Data Kurikulum Contoh:**
   * Isi data awal untuk **SD** (*Matematika SD* dengan `essay_mode = 'math_plain'`, *IPA SD*, *Bahasa Indonesia SD*), **SMP** (*Matematika SMP*, *IPA Terpadu*, *Bahasa Inggris*), dan **SMA** (*Kimia*, *Fisika*, *Matematika SMA*).
   * Pastikan setiap mapel memiliki contoh bab di `Semester 1` & `Semester 2` untuk kedua periode (`early_mid` dan `mid_late`), serta soal PG, Benar/Salah, dan Esai.

### Checklist Selesai Fase 1
- [x] Aplikasi berjalan dan otomatis membuat `quiz.db` dengan 7 tabel beserta relasi `FOREIGN KEY`.
- [x] Seed data SD, SMP, SMA (termasuk Kimia hanya di SMA) serta bab `early_mid` & `mid_late` terisi tanpa duplikasi saat restart.

---

## Fase 2 — Autentikasi Siswa, Profil Sekolah & Sistem 5 Nyawa Global
**Tujuan:** Membangun alur pendaftaran wajib, login, pengisian profil sekolah dengan sinkronisasi otomatis Jenjang ↔ Kelas, serta mesin pemulihan 5 nyawa berbasis waktu server.

### Langkah Pengerjaan
1. **Keamanan & Sesi Siswa:**
   * Buat helper *password hashing* (`PBKDF2` / `Rfc2898DeriveBytes` bawaan .NET) dan manajemen token sesi ringan (JWT/token tersimpan atau signed token) yang mudah dibaca oleh `XMLHttpRequest` di iPad 1.
2. **Endpoint Auth & Profil (`AuthEndpoints.cs`):**
   * `POST /quiz/api/auth/register`: Validasi wajib `full_name`, `phone`, `email` (unik), `password`, dan `education_level` (`SD` / `SMP` / `SMA`). Inisialisasi `lives = 5` dan `profile_completed = 0`.
   * `POST /quiz/api/auth/login`: Login dengan email atau no. telepon + password; kembalikan token sesi + status `profile_completed` + profil siswa.
   * `PUT /quiz/api/profile/school`: Input wajib `school_name`, `grade_level` (`1`–`12`), dan `homeroom_teacher`.
   * **Logika Sinkronisasi Otomatis Jenjang ↔ Kelas:**
     * `1–6` $\rightarrow$ `SD`, `7–9` $\rightarrow$ `SMP`, `10–12` $\rightarrow$ `SMA`.
     * Jika `education_level` sebelumnya tidak cocok dengan `grade_level` yang dikirim (misal sebelumnya `SMP` lalu diisi kelas `1`), server otomatis mengoreksi `education_level` menjadi `SD` dan mengembalikan flag `level_adjusted = true` beserta pesan penjelasannya.
3. **Service 5 Nyawa Global & Top-Up Proporsional (`LifeService.cs`):**
   * `GET /quiz/api/lives`: Hitung waktu berjalan dari `lives_updated_at` terhadap `DateTime.UtcNow`:
     * Jika `elapsed >= 300 menit` (5 jam) $\rightarrow$ pulih penuh menjadi `5` nyawa.
     * Jika `elapsed < 300 menit` $\rightarrow$ hitung `recovered = floor(elapsed_minutes / 60)`. Kembalikan `current_lives`, `recoverable_lives`, `next_life_in_seconds`, dan `full_in_seconds`.
   * `POST /quiz/api/lives/topup`: Terapkan penambahan nyawa proporsional sesuai waktu berjalan ke database (geser `lives_updated_at` sebesar `recovered * 60 menit` agar sisa menit tidak hangus; jika mencapai `5`, reset penuh).
   * Helper internal untuk mengurangi `1` nyawa saat siswa salah menjawab sesuai aturan arena kuis (batas minimum `0`).

### Checklist Selesai Fase 2
- [x] User tidak bisa mengakses API kuis sebelum login dan melengkapi profil sekolah (`profile_completed == 1`).
- [x] Input kelas `1` ketika dropdown awal `SMP` otomatis mengubah `education_level` menjadi `SD`.
- [x] Simulasi waktu `2 jam 30 menit` dengan nyawa `1` memulihkan tepat `+2` nyawa (menjadi `3`) dan menyisakan `30 menit` menuju nyawa ke-4; simulasi `>= 5 jam` langsung mengembalikan ke `5` nyawa.

---

## Fase 3 — Engine Kuis, Kurikulum Semester/Bab, Esai Matematika, Bintang & Hall of Fame
**Tujuan:** Menyediakan API gameplay yang adil, terisolasi per jenjang & bab semester, mendukung esai kunci/mendekati/Matematika tanpa notasi, serta mencatat bintang dan Hall of Fame.

### Langkah Pengerjaan
1. **Endpoint Kurikulum Terisolasi (`CurriculumEndpoints.cs`):**
   * `GET /quiz/api/subjects`: Hanya mengembalikan mata pelajaran aktif milik `user.education_level` (SD tidak pernah menerima mapel SMP/SMA).
   * `GET /quiz/api/chapters?subjectId=...&semester=...`: Validasi bahwa `subjectId` milik jenjang siswa, kelompokkan bab ke `early_mid` dan `mid_late`, serta sertakan `best_stars`, `best_score`, dan `is_completed` dari tabel `user_progress`.
2. **Endpoint Pengambilan Soal & Pengacakan Opsi (`PlayEndpoints.cs`):**
   * `GET /quiz/api/play?subjectId=...&chapterId=...`:
     * Validasi ketat: user sudah login, `profile_completed == 1`, `lives > 0`, `subject` sesuai `user.education_level`, dan `chapterId` milik `subjectId`.
     * Ambil soal khusus dari `chapterId` tersebut (menjamin soal *Awal–Tengah* tidak tercampur *Tengah–Akhir*).
     * **Fisher-Yates Shuffle** untuk setiap soal `multiple_choice`: acak urutan `options` dan simpan mapping indeks jawaban benar di server/session token kuis (jangan kirim jawaban benar PG mentah jika evaluasi dilakukan di server, atau gunakan token verifikasi per soal agar anti-bocoran).
3. **Engine Evaluasi Jawaban (`QuizEvaluatorService.cs`):**
   * **Verifikasi Pilihan Ganda & Benar/Salah:** Endpoint cek jawaban (misal `POST /quiz/api/play/answer`) mengembalikan `is_correct` (`true`/`false`), skor yang didapat, serta sisa nyawa terbaru—**tanpa mengembalikan `correct_option` ketika jawaban salah**.
   * **Evaluasi Esai 3-Lapis + Mode Matematika (`math_plain`):**
     * Jika `subject.essay_mode == "math_plain"`, jalankan pra-normalisasi teks biasa: konversi koma/titik desimal (`0,5` $\leftrightarrow$ `0.5`), evaluasi nilai pecahan sederhana (`1/2` = `0.5`), samakan pangkat teks biasa (`cm2`/`cm^2`/`cm persegi` $\rightarrow$ `cm2`), hapus pemisah ribuan (`1.000` $\rightarrow$ `1000`), normalkan spasi satuan (`25cm` $\rightarrow$ `25 cm`), dan alias umum (`pi` $\rightarrow$ `3.14`).
     * Jalankan berturut-turut: **Exact/Alias Match** (`|`), **Keyword Scoring**, dan **Levenshtein Distance / Similarity Ratio** untuk jawaban mendekati (*near match*).
4. **Penyelesaian Kuis, Bintang & Hall of Fame:**
   * `POST /quiz/api/play/finish`: Hitung total skor dan **Bintang (`1`–`3 ★`)** berdasarkan persentase pencapaian; catat riwayat ke `scores`; lakukan upsert ke `user_progress` jika `stars` atau `score` lebih tinggi dari rekor sebelumnya.
   * `GET /quiz/api/hall-of-fame?scope=level|all&school=...`: Agregasi `SUM(best_stars)` dan `SUM(best_score)` per user dari `user_progress`, diurutkan `total_stars DESC, total_score DESC`.

### Checklist Selesai Fase 3
- [x] Akun SD memanggil `GET /quiz/api/play` dengan ID mapel Kimia SMA selalu ditolak (`403 Forbidden`).
- [x] Opsi PG selalu teracak antar permintaan; respon saat salah tidak mengandung kunci jawaban benar.
- [x] Jawaban esai Matematika `"1/2"`, `"0,5"`, `"25 cm2"` terbaca benar tanpa simbol khusus, dan typo ringan esai umum terdeteksi sebagai *near match*.
- [x] Hall of Fame mengurutkan peraih bintang terbanyak lalu skor tertinggi dengan akurat.

---

## Fase 4 — Backend Admin, Auto-Image Optimizer & Import/Export (CSV / Excel / ZIP)
**Tujuan:** Membangun API manajemen konten admin termasuk konversi gambar otomatis untuk iPad 1 dan alur import/export massal 2-tahap.

### Langkah Pengerjaan
1. **Auth & CRUD Admin (`AdminEndpoints.cs`):**
   * Login admin sederhana berbasis password/token sesi terpisah dari akun siswa.
   * CRUD `categories`, `subjects` (termasuk pengaturan `essay_mode`), `chapters` (`semester`, `semester_period`, `chapter_number`, `title`), dan `questions`.
   * Endpoint manajemen siswa (`GET /quiz/api/admin/students`, reset nyawa/skor bila diperlukan) dan rekap nilai/bintang.
2. **Auto-Image Optimizer (`ImageService.cs`):**
   * `POST /quiz/api/admin/upload`: Terima `.jpg`, `.png`, `.webp` (maks ukuran terukur), resize proporsional lebar maks `600px`, encode ulang menjadi `.jpg` ringan ke `wwwroot/uploads/`.
3. **Import & Export Massal (`ImportExportService.cs`):**
   * `GET /quiz/api/admin/import/template?format=xlsx|csv`: Generate template seragam (`id`, `jenjang`, `mata_pelajaran`, `semester`, `periode_semester`, `bab`, `tipe_soal`, `pertanyaan`, `opsi_a`–`opsi_d`, `kunci_jawaban`, `pembahasan`, `poin`, `gambar`) lengkap dengan contoh baris dan *dropdown validation* pada `.xlsx`.
   * `POST /quiz/api/admin/import/preview`:
     * Support `.xlsx` (`MiniExcel`/`ClosedXML`), `.csv` (`CsvHelper` dengan auto-detect delimiter `,` vs `;` dan UTF-8 BOM), serta `.zip` (`template` + folder `images/`).
     * Validasi tiap baris (wajib isi, tipe soal, periode semester `awal_tengah`/`tengah_akhir`, kunci jawaban, duplikat) dan kembalikan laporan pratinjau + daftar error per nomor baris.
   * `POST /quiz/api/admin/import/commit`:
     * Jalankan dalam satu transaksi SQLite (`BEGIN TRANSACTION ... COMMIT`), auto-create jenjang/mapel/bab bila belum ada (atau gunakan target pilihan form), dukung kebijakan *All-or-Nothing* vs *Skip Invalid* dan mode duplikat (*Skip* / *Upsert* / *Insert All*), serta jalankan `ImageService` untuk gambar dari `.zip` atau URL.
   * `GET /quiz/api/admin/export`: Export bank soal dan/atau rekap nilai siswa ke `.csv` / `.xlsx` dengan sanitasi *Formula Injection* (`=`, `+`, `-`, `@`).

### Checklist Selesai Fase 4
- [x] Gambar `.webp`/`.png` 2000px otomatis tersimpan sebagai `.jpg` $\le 600$ px.
- [x] Import file CSV ber-delimiter `;` (format Excel Indonesia), `.xlsx`, dan `.zip` bergambar lolos tahap preview dan tersimpan atomik ke bab & semester yang benar.

---

## Fase 5 — Game Client Responsive Penuh Warna & Legacy-Safe (`/quiz/`)
**Tujuan:** Membangun seluruh antarmuka pemain yang berwarna di semua elemen, adaptif tema per jenjang, responsive di layar modern maupun iPad 1 (iOS 5.1.1), dan 100% bebas error ES5.

### Langkah Pengerjaan
1. **Arsitektur HTML & CSS Klasik Responsive (`wwwroot/quiz/css/style.css`):**
   * Setup `<meta name="viewport" content="width=device-width, initial-scale=1.0">` dan `apple-mobile-web-app-capable`.
   * Implementasikan layout fluid (`width: 100%`, `max-width: 1024px`, `-webkit-box-sizing: border-box`), grid 2-kolom dengan `float`/`inline-block`/`table-cell`, serta `@media screen and (max-width: 768px)` & `(max-width: 480px)` untuk menumpuk kolom secara rapi di layar ponsel.
   * Definisikan tema warna lengkap di semua elemen tanpa CSS Variables:
     * `.theme-sd` (layar awal & SD: ceria, warna cerah, ikon lucu, font besar, tombol empuk)
     * `.theme-smp` (segar & enerjik)
     * `.theme-sma` (*vibrant* & fokus akademik)
   * Siapkan warna berbeda untuk tombol opsi `A, B, C, D` serta class animasi `.option-blink-green` dan `.option-wrong`.
2. **Logika Klien ES5 Murni (`wwwroot/quiz/js/*.js`):**
   * `api.js`: Pembungkus `XMLHttpRequest` berbasis callback ES5 + manajemen token & cache sesi di `localStorage`.
   * `auth.js`: Form Daftar & Login wajib, Form Profil Sekolah, serta listener `onchange`/`onblur` untuk **auto-sync Jenjang ↔ Kelas** secara instan (`1–6 -> SD`, `7–9 -> SMP`, `10–12 -> SMA`) beserta banner notifikasi ramah anak.
   * `menu.js`: Tampilan pilih Mapel (sudah terfilter jenjang), pilih Semester `1`/`2`, daftar Bab terpisah (`Awal–Tengah Semester` vs `Tengah–Akhir Semester`) lengkap dengan **lencana Bintang & Skor**, serta widget **5 Nyawa Global + timer top-up 5 jam**.
   * `game.js`: Render soal teks & soal tebak gambar, pengisian posisi opsi teracak, efek **berkedip warna hijau** via `setInterval` ES5 saat jawaban benar diikuti **pindah otomatis langsung ke soal berikutnya** tanpa tombol next (~750 ms), penandaan salah **tanpa membocorkan kunci** dengan **tombol `Soal Berikutnya` khusus untuk jawaban salah**, input esai di posisi atas layar (beserta petunjuk khusus tanpa notasi untuk Matematika), dan layar hasil akhir (**Bintang & Skor**).
   * `hall-of-fame.js`: Halaman Hall of Fame dengan podium Top 3, daftar peringkat berdasarkan **Bintang terbanyak & Skor**, serta filter per jenjang/semua.
3. **Aset Ringan Ramah iOS 5:**
   * Sediakan ikon/maskot `.png` terkompresi dan efek suara `.mp3` ringan dengan aktivasi pada sentuhan pertama.

### Checklist Selesai Fase 5
- [x] Zero syntax error di JavaScript engine ES5 (tidak ada `let`, `const`, `=>`, `fetch`, `Promise`, `flex`, `grid`).
- [x] Tampilan penuh warna di semua elemen, tema otomatis berubah sesuai jenjang (`SD`/`SMP`/`SMA`), dan layout rapi di `1024×768` (iPad 1) maupun `375×667` (Mobile).
- [x] Klik jawaban benar berkedip hijau lalu langsung otomatis pindah ke soal berikutnya tanpa tombol next; klik jawaban salah tidak menampilkan jawaban benar dan memunculkan tombol `Soal Berikutnya`.

---

## Fase 6 — Dashboard Admin Modern (`/quiz/admin`)
**Tujuan:** Membangun panel pengelolaan terpadu bagi guru/admin di browser desktop/mobile modern.

### Langkah Pengerjaan
1. **Halaman Login & Navigasi Dashboard Admin:** Login admin dan ringkasan statistik (jumlah soal per jenjang, jumlah siswa, top Hall of Fame).
2. **Manajemen Kurikulum & Bank Soal:**
   * Kelola Jenjang, Mata Pelajaran (termasuk toggle `essay_mode`: `Standard` vs `Matematika Tanpa Notasi`), Semester & Bab (`early_mid` / `mid_late`).
   * Form tambah/edit soal + upload gambar dengan pratinjau hasil kompresi `.jpg` maks `600px`.
3. **Wizard Import & Export CSV/Excel/ZIP:**
   * Tombol unduh template `.xlsx` & `.csv`.
   * Upload file -> tampilkan tabel **Preview Validasi** (highlight hijau untuk valid, merah + pesan nomor baris untuk error, info jenjang/mapel/bab baru yang akan dibuat).
   * Pilihan kebijakan error (*All-or-Nothing* vs *Skip Invalid*) & duplikat (*Skip* / *Upsert* / *Insert All*) sebelum tombol **Konfirmasi Import**.
   * Tombol export bank soal & export rekap nilai siswa.
4. **Manajemen Data Siswa & Rekap Bintang:**
   * Tabel siswa terdaftar lengkap (`nama`, `email`, `no_telp`, `jenjang`, `nama_sekolah`, `kelas`, `wali_kelas`, `sisa_nyawa`) beserta pencarian/filter dan rekap perolehan bintang.

### Checklist Selesai Fase 6
- [x] Admin dapat menambah bab per semester/periode, mengimpor 50+ soal lewat Excel/CSV melalui preview, dan mengekspor kembali data dengan aman.

---

## Fase 7 — Pengujian End-to-End, Verifikasi Legacy & Deployment
**Tujuan:** Memastikan seluruh alur berjalan bebas bug sebelum dirilis ke server produksi (Linux ARM64 + Nginx HTTP).

### Langkah Pengerjaan
1. **Pengujian Skenario Kritis (QA Checklist):**
   * **Alur Onboarding:** Daftar wajib (no telp, email, password, dropdown jenjang) $\rightarrow$ isi sekolah, kelas, wali kelas $\rightarrow$ uji kasus pilih `SMP` lalu isi kelas `1` (harus otomatis kembali ke `SD`).
   * **Isolasi Kurikulum:** Login akun `SD` dan verifikasi mapel `Kimia` (SMA) tidak muncul di daftar maupun API; verifikasi soal `mid_late` tidak muncul di kuis `early_mid`.
   * **Mekanik Nyawa 5 Jam:** Habiskan nyawa, uji pemulihan di `< 5 jam` (proporsional 1 nyawa/jam) dan `>= 5 jam` (full 5 nyawa).
   * **Gameplay & Penilaian:** Verifikasi opsi PG teracak di tiap sesi, kedip hijau dan pindah otomatis ke soal berikutnya saat benar, tidak ada bocoran kunci serta muncul tombol `Soal Berikutnya` khusus saat salah, esai Matematika menerima `1/2`, `0,5`, `25 cm2`, hasil akhir menampilkan bintang + skor, dan Hall of Fame terurut sesuai bintang & skor.
   * **Import & Kompatibilitas Browser:** Uji import `.csv` (delimiter `,` dan `;`), `.xlsx`, dan `.zip`; uji tampilan Game Client di simulator/perangkat Safari iOS 5.1.1 (1024×768) serta viewport mobile responsive (`375px`).
2. **Build & Deployment Server (Linux ARM64 + Nginx):**
   * Publish aplikasi .NET untuk target `linux-arm64`.
   * Buat unit service `systemd` agar aplikasi berjalan otomatis di latar belakang (`localhost:5000`).
   * Konfigurasikan **Nginx Reverse Proxy** pada **HTTP Port 80** rute `/quiz/` (tanpa paksa HTTPS agar iPad 1 iOS 5.1.1 tidak terblokir TLS modern) serta batas `client_max_body_size` untuk upload paket `.zip` admin.

### Checklist Selesai Fase 7
- [x] Seluruh skenario QA lolos tanpa error konsol di Safari iOS 5.1.1 maupun browser modern.
- [x] Aplikasi berjalan stabil di server via `systemd` + Nginx HTTP Port 80.

---

## Fase 8 — Kustomisasi SDIT Darul Hikmah & Bank Soal Masif (2.160 Soal)
**Tujuan:** Mengintegrasikan kurikulum tematik, keislaman, kebangsaan, dan muatan lokal DKI Jakarta khusus SDIT Darul Hikmah untuk Kelas 1–3, menyusun bank soal 20 soal per bab (18 PG + 2 ESAI), serta menambahkan pembagian semester visual dan filter kelas responsif.

### Langkah Pengerjaan
1. **Kurikulum Khusus SDIT Darul Hikmah:**
   * 9 Mata Pelajaran per tingkat (Kelas 1, 2, 3): *Matematika SD*, *Bahasa Indonesia SD*, *Pendidikan Pancasila SD*, *IPAS SD*, *Bahasa Inggris SD*, *PJOK SD*, *Seni Budaya SD*, *Fiqih SD*, dan *Pendidikan Lingkungan dan Budaya Jakarta (PLBJ) SD*.
   * Total 27 mata pelajaran SDIT dengan 108 bab (4 bab per mapel: Bab 1–2 Semester 1 Ganjil, Bab 3–4 Semester 2 Genap), ditambah mapel umum *Pendidikan Pancasila SD* & *PLBJ SD* pada `SeedData.cs`.
2. **Bank Soal Masif 20 Soal per Bab (2.160 Soal):**
   * Format berbobot tinggi: tepat **18 Pilihan Ganda (100 poin)** dan **2 Esai (150 poin)** per bab.
   * Total soal: $27 \text{ mapel} \times 4 \text{ bab} \times 20 \text{ soal} = 2.160 \text{ soal}$.
   * Tersimpan idempoten di `src/QuizApp.Api/Data/seed_sd_kelas_1_3.csv`, `BankSoal/bank_soal_sdit_darul_hikmah_2160_soal_20_per_bab.csv`, dan paket khusus `BankSoal/bank_soal_pancasila_dan_plbj_480_soal.csv`.
3. **Filter Kelas & Pembagian Visual Semester (Klien ES5):**
   * Filter dropdown kelas (`1–6` dan `*` untuk Semua Kelas).
   * Filter deduplikasi di server: saat kelas dipilih (misal Kelas 1), mapel umum tanpa tingkat otomatis disembunyikan agar tidak muncul duplikat.
   * Tab pembagian semester visual: `[Semua Semester]`, `[Semester 1 (Ganjil)]`, dan `[Semester 2 (Genap)]` dengan lencana warna pembeda.
   * Ekspor method `QuizMenu.selectSubjectAndSemester` dan `QuizMenu.setSemesterView` yang ramah iPad 1 Safari iOS 5.1.1.

### Checklist Selesai Fase 8
- [x] 2.160 soal terverifikasi lengkap (18 PG + 2 ESAI per bab) dan ter-seed ke dalam database.
- [x] UI menu mata pelajaran memisahkan Semester Ganjil dan Genap dengan rapi.
- [x] Filter kelas dropdown berfungsi mulus tanpa duplikasi nama mapel.
- [x] 54/54 pengujian unit test dan integrasi lolos (Passed).

---

## Fase 9 — Pengembangan Kelas 2 Lengkap (14 Mapel), Soal Bergambar, & 6 Modul Panel Admin
**Tujuan:** Melengkapi seluruh mata pelajaran SD Kelas 2 beserta 3 mapel tambahan khas SDIT, memperkaya seluruh mata pelajaran dengan soal bergambar ramah iPad 1, dan menghadirkan 6 modul administrasi terpadu di `/quiz/admin`.

### Langkah Pengerjaan
1. **Bank Soal Lengkap Kelas 1–3 & Mapel Tambahan (2.960 Soal Seeding):**
   * Penambahan 4 mapel inti (*Bahasa Arab*, *Seni Rupa*, *Bahasa Inggris*, *PJOK*) + 3 mapel tambahan SDIT Kelas 2 (*Aqidah Akhlak*, *Al-Qur'an Hadits*, *Informatika/TIK*).
   * Total 14 mapel di Kelas 2 (`56 bab`, `1.120 soal`), seluruhnya memiliki 1–3 soal bergambar per bab (`42 gambar .jpg` maks lebar `600px` di `wwwroot/quiz/img/`).
   * Penambahan tombol **Lanjut Sesi Berikutnya** di layar evaluasi kuis untuk bab berikutnya yang belum tuntas pada mata pelajaran yang sama.
2. **Skema SQLite Diperluas Menjadi 9 Tabel (`Schema.cs`):**
   * Penambahan tabel `app_settings` (`key`, `value`, `updated_at`) beserta inisialisasi default oleh `AppSettingsService`.
   * Penambahan tabel `audit_logs` (`created_at`, `actor`, `module`, `action`, `entity_type`, `entity_id`, `summary`, `details`, `ip_address`) beserta helper pencatatan `AuditService`.
3. **6 Modul Admin Terpadu (`AdminEndpoints.cs` + `wwwroot/quiz/admin/`):**
   * **Modul 1 — Pengelolaan User:** CRUD user lengkap, filter jenjang/kelas/pencarian, reset password, reset nyawa, reset progres/skor, serta kompatibilitas mundur rute `/students`.
   * **Modul 2 — Audit Trail:** Riwayat aktivitas admin & pendaftaran user dengan filter modul/aksi/pencarian, **3 chart visualisasi interaktif** (Aktivitas per Modul, Donut Distribusi Aksi, Tren Harian 14 Hari via `GET /quiz/api/admin/audit-logs/stats`), export `.csv`, dan hapus log lama.
   * **Modul 3 — Konfigurasi Aplikasi:** Kelola `app_settings` (termasuk enforcement runtime `allow_registration` pada `AuthEndpoints.cs`), ubah password admin berbasis PBKDF2, dan panel informasi sistem.
   * **Modul 4 — Import & Export:** Unduh template `.xlsx`/`.csv`, preview & commit 2-tahap (`.xlsx`/`.csv`/`.zip`), export bank soal (per mapel / semua), export rekap nilai siswa, dan export audit trail.
   * **Modul 5 — Pengelolaan Master Data Quiz (TabPage):** Navigasi TabPage terpisah untuk Master Mata Pelajaran, Master Bab Semester, dan Master Jenjang/Kategori lengkap dengan CRUD & toggle aktif/nonaktif.
   * **Modul 6 — Pengelolaan Bank Soal Data Quiz:** Create/Edit/Delete soal PG/BS/Esai, filter lanjutan (jenjang, mapel, bab, tipe, status gambar, pencarian), auto-upload `.jpg` 600px, serta pemilih **Galeri Gambar Bawaan** (`GET /quiz/api/admin/images`).
   * **Ringkasan Statistik Database & Pagination Universal:** Statistik Modul Database SQLite (versi, ukuran DB + WAL, journal mode, page count, rincian & proporsi seluruh 9 tabel via `databaseStats` & `GET /quiz/api/admin/database/stats`) pada halaman Ringkasan, serta **pagination universal** pada seluruh 9 tabel tabulasi di Panel Admin.

### Checklist Selesai Fase 9
- [x] 9 tabel SQLite (`app_settings`, `audit_logs`, `categories`, `chapters`, `questions`, `scores`, `subjects`, `user_progress`, `users`) terverifikasi di `Phase1DatabaseTests`.
- [x] Seluruh 6 modul Admin teruji End-to-End di `Phase7EndToEndHttpTests`.
- [x] Seluruh 57/57 pengujian unit, legacy audit iPad 1, dan integrasi lolos (`Passed`).

---

## Fase 10 — Integrasi Ilmu Umum (`UMUM`), 2 Pilihan Awal, & Kenaikan Jenjang Otomatis
**Tujuan:** Menyiapkan fondasi lintas jenjang sebelum tahap Perguruan Tinggi dengan menghadirkan akses **Ilmu Umum**, layar pilihan awal 2 mode, Dashboard khusus Ilmu Umum (Aturan, Statistik Nilai, List Kategori), serta mekanisme laporan kelulusan & kenaikan kelas/jenjang otomatis.

### Langkah Pengerjaan
1. **Fondasi Database & Migrasi Aman (`Schema.cs`, `LevelRules.cs`):**
   * Perluasan `CHECK (education_level IN ('SD','SMP','SMA','UMUM','KULIAH'))` pada tabel `users` beserta migrasi otomatis tanpa kehilangan data untuk database eksisting.
   * Penambahan tabel ke-10 `user_graduations` untuk mencatat riwayat kelulusan & kenaikan kelas/jenjang siswa.
   * Penambahan `LevelRules.ComputeNextPromotion` (`SD 1→6 → SMP 7→9 → SMA 10→12 → UMUM`).
2. **Bank Soal Ilmu Umum Profesional/Dewasa (1.200 Soal / 100% PG Tanpa Esai):**
   * Seeding idempoten via `src/QuizApp.Api/Data/seed_ilmu_umum.csv` & salinan master `BankSoal/bank_soal_ilmu_umum_1200_soal.csv` (6 kategori × 10 topik × 20 PG = 1.200 soal 100% Pilihan Ganda tingkat dewasa/profesional, 0 Esai, 20 soal bergambar `.jpg` per kategori).
   * Setiap sesi Ilmu Umum mendukung pilihan **30 Soal (`1×`★)**, **50 Soal (`2×`★)**, dan **70 Soal (`3×`★)** dengan **batas waktu 5 menit (`300 detik`)** ber-countdown di HUD iPad 1 & validasi waktu server di `PlayEndpoints.cs` / `QuizSessionStore.cs`.
   * Toggle Admin **`umum_show_topics` (`true`/`false`)**: saat `false`, tampil 1 topik umum yang mengacak penuh seluruh 200 soal di kategori tersebut; saat `true`, topik spesifik ditampilkan dan kuis fokus hanya pada topik terpilih.
   * Sistem kenaikan tingkat otomatis (`ProTierService.cs`): **Beginner Pro** → **Advance Pro (`49%`)** → **Expert Pro (`98%` dari total seluruh soal Ilmu Umum)** berdasarkan akumulasi bintang (tidak dapat dipilih manual), lengkap dengan riwayat & Audit Trail `PRO_PROMOTE`.
   * Seluruh kebijakan Ilmu Umum (`umum_show_topics`, `umum_question_count`, `umum_time_limit_seconds`, `umum_difficulty`, `umum_allow_essay`, `umum_points_per_question`, `umum_shuffle_questions`, `umum_passing_score_percent`, `umum_deduct_life_on_wrong`, `umum_advance_threshold_percent`, `umum_expert_threshold_percent`) dapat dikonfigurasi langsung oleh Admin di **Modul 3: Konfigurasi Aplikasi**.
3. **Alur Klien ES5 iPad 1 & API Baru (`AuthEndpoints.cs`, `CurriculumEndpoints.cs`, `/quiz/`):**
   * Layar pilihan awal 2 kartu: **1. Akses Ilmu Umum** vs **2. Pelajaran Berdasarkan Kelas**.
   * Akun `UMUM` langsung aktif (`profile_completed = 1`) menuju **Dashboard Ilmu Umum** (`view-umum-dashboard`) berisi Informasi Aturan, Statistik Nilai Pribadi, dan List Kategori Ilmu Umum (tema `.theme-umum`).
   * Halaman & API kelulusan (`POST /quiz/api/profile/graduate`, `GET /quiz/api/profile/stats`, `view-graduate`) bagi siswa sekolah untuk naik kelas/jenjang otomatis beserta riwayat kelulusan.

### Checklist Selesai Fase 10
- [x] 10 tabel SQLite + migrasi aman tabel `users` lama lolos di `Phase1DatabaseTests`.
- [x] Audit ES5 & CSS klasik iPad 1 tetap 100% hijau di `Phase5LegacyClientAuditTests`.
- [x] Alur Ilmu Umum & promosi kelulusan `SD Kelas 6 -> SMP Kelas 7` teruji E2E di `Phase7EndToEndHttpTests` (**60/60 Passed**).

---

## Fase 11 — Migrasi PostgreSQL 16, Pengerasan Auth, Ujian Akhir, & Perluasan Bank Soal `UMUM` (1.977 PG)
**Tujuan:** Memigrasikan lapisan database utama ke **PostgreSQL 16** (dengan fallback SQLite otomatis), menyempurnakan UX & keamanan akun siswa/admin, menambahkan mode **Ujian Akhir**, serta memperkaya bank soal `UMUM` hingga 1.977 soal PG unik.

### Langkah Pengerjaan
1. **Migrasi PostgreSQL 16 & Docker Compose 3 Kontainer (`Db.cs`, `Schema.cs`, `docker-compose.yml`):**
   * Abstraksi ADO.NET universal (`DbConnection` / `DbTransaction`) mendukung `Npgsql 8.0.5` (PostgreSQL 16) dan `Microsoft.Data.Sqlite` (fallback lokal) dengan `RETURNING id` dan deteksi `23505`/`23503`/`23514`.
   * Menjalankan 3 kontainer terintegrasi: `quizapp-postgres` (`postgres:16-alpine`, port host `5433`), `quizapp-api` (port `1736`), dan `quizapp-nginx` (port `3388`).
2. **Pengerasan Autentikasi & Mode Ujian Akhir:**
   * Penambahan kolom **Konfirmasi Password** pada pendaftaran siswa & penyembunyian dropdown ganti kelas untuk akun siswa kelas tertentu.
   * Penambahan tab **Ujian Akhir (Semester 1 + Semester 2 acak)** di `/quiz/` dan judul `app_name` dinamis di seluruh halaman.
   * Login Panel Admin mewajibkan **Username + Password** secara eksplisit (`400 BadRequest` bila salah satu kosong).
3. **Perluasan Bank Soal `UMUM` menjadi 1.977 Soal PG Unik (7 Kategori):**
   * Penambahan **277 soal Cerdas Cermat Pengetahuan Umum** (`seed_ilmu_umum_cerdas_cermat.csv`, telah diverifikasi faktanya) + **500 soal kontemporer & teori klasik era modern** (`seed_kontemporer_500.csv`) yang tersebar di seluruh 7 kategori `UMUM` (total **5.225 soal** ter-seed di seluruh sistem, 100% dilengkapi pembahasan).

### Checklist Selesai Fase 11
- [x] Pengujian E2E terhadap kontainer **PostgreSQL 16** live lulus di `Phase8PostgreSqlTests`.
- [x] Bank soal `UMUM` mencapai 1.977 soal PG unik siap Solo Pro dan persiapan Duel Otak.

---

## Fase 12 — Ekspansi Gamifikasi & Arena Duel Otak (Fase G1 s.d. Fase G9)
**Tujuan:** Menghadirkan ekosistem kompetitif **Duel Otak / Quiz Duel** lengkap bagi pengguna `UMUM` tanpa mengganggu atau mencampuri mode belajar siswa (`SD`/`SMP`/`SMA` + iPad 1).

### Ringkasan Deliverables (Detail lengkap di [Dev_Step_Gamification.md](./Dev_Step_Gamification.md))
* **Fase G1 & G2:** Perluasan skema menjadi **18 tabel** PostgreSQL/SQLite, 13 pengaturan `duel_*`, kolom `fun_fact` (*💡 Fakta Ajaib*), **Modul Pembentukan Avatar SVG Modular** (6 layer + 12 preset + item *unlockable*), sistem **Pertemanan** (`friend_code`, *Head-to-Head*), dan guard isolasi ketat `AuthHelper.RequireDuelEligible` (`403` untuk siswa).
* **Fase G3 & G4:** Mesin **Duel 6 Ronde × 3 PG (18 soal unik)** Mode Klasik & **Mode Taktis** (5 kartu *server-authoritative*: `50:50`, `2× Poin`, `+10s`, `Statistik`, `Perisai`), Penilaian 3 Lapis (*Match Score + Speed Bonus*, *Elo Anti-Win-Trading & Bot Cap 1200*, *XP/Level/9 Achievements*), **10 Persona Bot AI**, dan `duel_question_states` anti-reset timer saat refresh.
* **Fase G5 & G6:** **Modul Hall of Fame Khusus Duel Otak** (5 kategori × 3 periode, Podium Top 3, `myStanding`, & arsip legenda musiman `duel_hall_of_fame_seasons` + `SEASON_CHAMPION`), **SignalR Real-Time Hub (`/quiz/hubs/duel`)**, 6 *Quick Emotes* non-toksik, *Background Workers* (Matchmaking + Bot fallback 12 dtk + WO expiry + arsip musiman), *Rate Limiting* (`429`), dan proxy WebSocket di `Deployment/nginx.conf`.
* **Fase G7, G8 & G9:** Klien modern & PWA **`/duel/`** (bebas CDN luar, klien SignalR lokal, Avatar Builder `<dialog>`), pintasan `⚔️ Arena Duel Otak` khusus Dashboard `UMUM`, **Panel Admin 7 Modul** (Kebijakan Duel, Fakta Ajaib, Monitoring Duel, pemicu arsip HoF & Reset Duel Rating), serta verifikasi akhir **69/69 tes lulus** di SQLite & PostgreSQL 16 + validasi live 3 kontainer Docker di Port `3388`.

### Checklist Selesai Fase 12
- [x] Seluruh Fase G1–G9 selesai 100% dan terverifikasi (`Phase1`–`Phase11`: **69/69 Passed**, `10/10` file JS lulus `node --check`).
- [x] Stack 3 kontainer Docker (`quizapp-postgres`, `quizapp-api`, `quizapp-nginx`) sehat & WebSocket SignalR aktif melalui Nginx Port `3388`.
