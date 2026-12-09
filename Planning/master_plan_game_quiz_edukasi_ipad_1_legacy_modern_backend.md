# Master Plan: Aplikasi Game Quiz Edukasi (SD – SMA & Ilmu Umum / Duel Otak)
**Status:** ✅ Terimplementasi Penuh (Fase 1–12 & Gamifikasi Fase G1–G9 — **69/69 Tests Passed** di SQLite & PostgreSQL 16 + Live Docker Stack Port `3388`)  
**Target Klien Belajar Siswa:** Apple iPad Generasi 1 (Mobile Safari iOS 5.1.1 — 1024×768) & Perangkat Modern (`/quiz/` — 100% ES5 & CSS Klasik)  
**Target Klien Arena Duel Otak:** Browser Modern Mobile/Desktop + PWA (`/duel/` — khusus `UMUM`, terisolasi penuh dari siswa)  
**Target Panel Admin:** Browser Desktop/Mobile Modern (`/quiz/admin/` — 7 Modul Terpadu)  
**Arsitektur Backend:** ASP.NET Core 8 Minimal API + SignalR + Rate Limiter + PostgreSQL 16 (`Npgsql`, 18 Tabel) + SQLite Fallback  
**Dokumen Pendamping:** [Dev_Step.md](./Dev_Step.md), [Gamification.md](./Gamification.md), & [Dev_Step_Gamification.md](./Dev_Step_Gamification.md)

---

## 1. Ringkasan Konsep & Visi Produk
Aplikasi ini adalah platform **Game Quiz Edukasi** interaktif yang dirancang **responsive** lintas ukuran layar namun tetap berjalan mulus pada perangkat keras klasik seperti **iPad 1 (RAM 256 MB, iOS 5.1.1)** tanpa mengalami *crash* atau layar kosong (*blank screen*), sambil tetap memberikan kemudahan pengelolaan bank soal bagi Admin melalui perangkat modern.

### Nilai Utama (Core Value)
1. **100% Legacy-Safe & Responsive Client:** Antarmuka permainan ditulis dengan standar web klasik (HTML5 dasar, CSS2.1/CSS3 awal dengan *Media Queries* adaptif, dan JavaScript ES5 murni) agar tampil rapi di berbagai ukuran layar sekaligus merespons instan di iPad 1.
2. **UI Penuh Warna & Adaptif Sesuai Jenjang (SD – SMA):** Seluruh elemen antarmuka dibuat berwarna cerah dan menarik, dengan tema visual serta gaya bahasa yang otomatis menyesuaikan jenjang siswa (**SD** ceria/ramah anak, **SMP** enerjik, **SMA** modern-akademik) serta alur pendaftaran akun & profil sekolah wajib.
3. **Kurikulum Terstruktur Berbasis Semester & Bab:** Isolasi ketat mata pelajaran per jenjang (`SD`, `SMP`, `SMA`) lengkap dengan pembagian **Semester (1 & 2)** dan **Bab** (periode **Awal–Tengah Semester** dan **Tengah–Akhir Semester**) serta dukungan **soal bergambar** (*"Gambar apa ini?"*).
4. **Sistem 5 Nyawa Global, Bintang & Hall of Fame:** Memberikan **5 Nyawa** dengan pemulihan proporsional hingga penuh dalam **5 jam**, penghargaan **Bintang & Skor** di setiap pelajaran/bab yang dituntaskan, serta halaman **Hall of Fame** peraih bintang & skor terbanyak.
5. **Variasi Mekanik, Fair Gameplay & Esai Matematika Mudah:** Menggabungkan soal Pilihan Ganda (posisi opsi diacak tiap sesi, kedip hijau saat benar, tanpa membocorkan jawaban benar saat salah), Benar/Salah, dan Esai (**kata kunci, jawaban mendekati, serta jawaban Matematika tanpa notasi simbol rumit**).
6. **Zero-Maintenance Database:** Menggunakan **SQLite** sebagai penyimpanan tunggal yang ringan, portabel, dan mudah di-backup.

---

## 2. Spesifikasi Kompatibilitas Keras & Responsive Legacy-Safe (iPad 1 / iOS 5.1.1)
Untuk menjamin aplikasi tampil **responsive** di layar ponsel, tablet, maupun desktop modern sekaligus berjalan tanpa error di Safari iOS 5.1.1, seluruh kode pada sisi klien permainan (*Game Client*) wajib mematuhi aturan teknis berikut:

* **JavaScript Murni ES5:**
  * Wajib menggunakan `var` dan `function() {}`.
  * **Dilarang keras** menggunakan sintaks ES6+: `const`, `let`, *arrow functions* (`=>`), *template literals* (`` ` ``), `Promise`, `async/await`, `fetch()`, atau `class`.
  * Komunikasi ke server menggunakan `XMLHttpRequest` standar.
* **Layout Responsive Berbasis CSS Klasik (Tanpa Flex/Grid):**
  * Menggunakan `<meta name="viewport" content="width=device-width, initial-scale=1.0">` dan mode *Web App Fullscreen* (`apple-mobile-web-app-capable`), dioptimalkan untuk **iPad 1 Landscape (1024 × 768)** serta otomatis beradaptasi ke layar lebih kecil/besar.
  * **Teknik Responsive yang Diizinkan (Didukung iOS 5.1.1):** *Fluid width* berbasis persentase (`%`), `max-width`, `-webkit-box-sizing: border-box; box-sizing: border-box;`, layout `float` / `inline-block` / `table / table-cell`, serta **CSS3 Media Queries** (`@media screen and (max-width: 768px)`, `max-width: 480px`) untuk menumpuk kolom menjadi 1 kolom di layar sempit.
  * **Dilarang** menggunakan `display: flex`, `display: grid`, unit `vw`/`vh`, `calc()`, maupun *CSS Variables* (`var(--color)`).
* **Standar Media (Gambar & Audio):**
  * Gambar soal wajib berformat **`.jpg`** atau **`.png`** (dilarang `.webp` atau `.avif` karena tidak didukung iOS 5).
  * Ukuran gambar otomatis dikompresi oleh server menjadi maksimal lebar **`600px`** (~50 KB) agar tidak membebani memori Safari.
  * Audio efek suara menggunakan format **`.mp3`** dengan pemicu sentuhan pertama (*user touch gesture*).
* **Konektivitas Jaringan (HTTP / TLS):**
  * Aplikasi disajikan melalui protokol **HTTP (Port 80)** pada jaringan lokal atau subdomain khusus, karena Safari iOS 5.1.1 tidak mendukung sertifikat HTTPS modern (TLS 1.2/1.3).

---

## 3. Alur Permainan & Mekanik Gameplay (*Core Loop*)

### A. Tampilan Awalan Ramah Anak, UI Penuh Warna & Sistem Pendaftaran Siswa
Untuk memulai kuis, pemain **wajib memiliki akun dan melakukan pendaftaran/login terlebih dahulu** (tidak dapat bermain secara anonim):

1. **Tampilan Awal (*Welcome Screen* Ramah Anak) & UI Penuh Warna:**
   * **Berwarna di Semua Elemen:** Seluruh elemen antarmuka—mulai dari latar belakang halaman, bilah status (*header*), kartu pertanyaan, lencana skor/nyawa/timer, tombol pilihan `A / B / C / D` (masing-masing opsi berwarna cerah berbeda), kolom input esai, hingga layar skor—dirancang **penuh warna** dengan kontras teks yang jelas dan ramah mata (memakai kode warna hex klasik tanpa *CSS Variables* agar aman di iPad 1).
   * **Tema Adaptif Sesuai Jenjang (`SD` → `SMP` → `SMA`):**
     * **Layar Awal (Sebelum Login):** Menggunakan tema ramah anak **SD** yang paling inklusif dan bersahabat: warna cerah ceria (biru langit, kuning matahari, hijau apel, oranye), ilustrasi/ikon edukatif ringan (`.png` terkompresi ramah iOS 5 seperti maskot, buku, bintang, piala), sudut membulat (`border-radius`), huruf besar (`18px–24px`), dan tombol sentuh berukuran besar (tinggi minimal `50px`).
     * **Setelah Login / Terdaftar:** Tampilan Game Client otomatis menyesuaikan kelas tema pada `<body>` berdasarkan `education_level` siswa:
       * **`theme-sd` (SD Kelas 1–6):** Sangat ceria & *playful*, warna primer cerah, ikon lucu, huruf ekstra besar, bahasa sapaan hangat (*"Halo Adik Pintar!"*).
       * **`theme-smp` (SMP Kelas 7–9):** Segar & enerjik (*youthful*), kombinasi warna toska, biru elektrik, ungu, dan aksen kuning, kartu lebih ringkas, bahasa penyemangat (*"Siap Taklukkan Tantangan?"*).
       * **`theme-sma` (SMA Kelas 10–12):** *Vibrant-modern & fokus akademik*, tetap penuh warna di setiap elemen (kombinasi navy-cyan, indigo, emerald, amber), tipografi lebih tegas, dan bahasa kompetitif (*"Tunjukkan Prestasimu!"*).
   * **Navigasi Sederhana:** Menampilkan sapaan hangat (*"Halo Sobat Pintar! Yuk Daftar atau Masuk untuk Mulai Kuis!"*) dengan dua pilihan tombol utama: **"Daftar Akun Baru"** dan **"Masuk (Sudah Punya Akun)"**.
2. **Tahap 1 — Pendaftaran Akun Wajib:**
   * Pemain wajib mengisi formulir pendaftaran berisi:
     * **Nama Lengkap / Nama Panggilan** (ditampilkan pada sapaan & papan skor).
     * **Nomor Telepon** (wajib diisi, validasi format angka nomor HP).
     * **Email** (wajib diisi, validasi format email & unik per akun).
     * **Password** (wajib diisi, disimpan di server dalam bentuk *password hash* aman — misal `PBKDF2`/`BCrypt`).
     * **Dropdown Jenjang Pendidikan:** Pilihan wajib menggunakan `<select>` standar (`SD`, `SMP`, `SMA`) yang ramah *picker wheel* iPad 1.
3. **Tahap 2 — Lengkapi Profil Sekolah (Setelah Akun Terdaftar):**
   * Segera setelah pendaftaran tahap 1 berhasil, pemain diarahkan ke halaman lanjutan untuk mengisi data kelas dan sekolah:
     * **Nama Sekolah** (misal: `SDN 01 Harapan Bangsa`).
     * **Kelas** (input/pilihan kelas `1` sampai `12`).
     * **Nama Wali Kelas** (misal: `Ibu Siti Aminah, S.Pd.`).
   * **Aturan Sinkronisasi Otomatis Jenjang ↔ Kelas (Client ES5 & Server Validation):**
     * Pemetaan baku jenjang terhadap tingkat kelas:
       * **SD:** Kelas **1 – 6**
       * **SMP:** Kelas **7 – 9**
       * **SMA:** Kelas **10 – 12**
     * **Koreksi Otomatis (*Auto-Revert*):** Jika saat mendaftar pemain memilih dropdown jenjang **SMP** (rentang kelas 7–9), lalu pada tahap profil sekolah pemain mengisi atau memilih **Kelas 1**, maka sistem secara otomatis **mengembalikan/mengubah jenjang pemain menjadi `SD`** (begitu pula Kelas `7–9` otomatis ke `SMP`, dan Kelas `10–12` otomatis ke `SMA`).
     * Perubahan otomatis ini disertai pesan info yang jelas di layar (contoh: *"Kelas 1 adalah tingkat SD — jenjang kamu otomatis disesuaikan kembali ke SD"*), sehingga data jenjang dan kelas selalu konsisten sebelum masuk ke pemilihan kuis.
   * Setelah profil lengkap, token sesi disimpan di `localStorage` iPad agar pemain tidak perlu login ulang pada sesi berikutnya (disediakan tombol **"Ganti Akun / Keluar"** apabila iPad dipakai bergantian oleh siswa lain).

### B. Alur Navigasi Arena Kuis, Pemilihan Bab Semester & Isolasi Mata Pelajaran
1. **Pemilihan Mata Pelajaran & Bab Kurikulum Semester (Isolasi Ketat Sesuai Jenjang):**
   * **Filter Jenjang Ketat:** Sistem **hanya menampilkan mata pelajaran yang sesuai dengan `education_level` akun siswa**. Mata pelajaran jenjang SMP atau SMA (contoh: **Kimia**, **Fisika SMA**, **Ekonomi**, **Sosiologi**) tidak akan pernah muncul pada akun SD, begitu pula sebaliknya—divalidasi ganda di UI dan API server (`GET /quiz/api/subjects`, `GET /quiz/api/play`).
   * **Pemilihan Semester & Bab Materi:**
     * Setelah memilih **Mata Pelajaran** (misal *Matematika*, *IPA*, *Bahasa Indonesia*), siswa memilih **Semester** (**Semester 1 / Ganjil** atau **Semester 2 / Genap**) dan **Bab** yang akan dipelajari.
     * Bab-bab pada tiap semester dikelompokkan tegas ke dalam 2 periode kurikulum:
       1. **Periode Awal – Tengah Semester (`early_mid`):** Bab awal sampai menjelang PTS/UTS (misal *Bab 1 – Bab 3*).
       2. **Periode Tengah – Akhir Semester (`mid_late`):** Bab setelah UTS sampai akhir semester/PAS (misal *Bab 4 – Bab 6*).
     * **Kesesuaian Soal Ketat:** Pertanyaan yang disajikan pada sesi kuis **harus berasal dari bab dan periode semester yang dipilih**—soal periode Tengah–Akhir Semester tidak akan keluar saat siswa berlatih Bab Awal–Tengah Semester, dan sebaliknya.
     * Setiap kartu Mata Pelajaran/Bab yang sudah diselesaikan langsung menampilkan **jumlah Bintang (`★`) dan Skor terbaik** yang pernah diraih siswa.
2. **Arena Kuis (3 Babak / *Stages*) & Umpan Balik Visual:**
   * **Status Nyawa Global di Header:** Menampilkan sisa dari **5 Nyawa Global (`❤️❤️❤️❤️❤️`)** yang berlaku untuk menuntaskan seluruh mata pelajaran & bab, beserta *timer* pemulihan jika nyawa kurang dari 5.
   * **Babak 1 — Pemanasan (Pilihan Ganda):** 4 opsi tombol besar berwarna (`A, B, C, D`). **Posisi ke-4 opsi jawaban selalu diacak** setiap kali soal dimuat untuk sesi bermain. Dilengkapi *timer* per soal dan bonus *Streak Multiplier* (`x1`, `x2`, `x3`) untuk jawaban beruntun yang cepat.
   * **Babak 2 — Ketelitian (PG / Benar-Salah):** Kombinasi Pilihan Ganda (dengan **opsi jawaban teracak**) dan soal *True/False* (2 tombol besar berwarna `Benar` / `Salah` posisi tetap). Jawaban yang salah mengurangi **1 Nyawa Global** (`lives - 1`).
   * **Umpan Balik Pilihan Ganda (Ramah Anak & Anti-Bocoran):**
     * **Jika Jawaban Benar:** Tombol pilihan yang diklik pemain **berkedip berwarna hijau cerah** selama ±750 ms (diimplementasikan via `setInterval` toggle class ES5 agar animasi kedip berjalan mulus di Safari iPad 1), diiringi umpan balik poin, lalu **otomatis langsung berpindah ke pertanyaan berikutnya** tanpa menampilkan tombol *Soal Berikutnya* (atau langsung menyelesaikan sesi jika sudah di soal terakhir).
     * **Jika Jawaban Salah:** Tombol yang dipilih hanya memberi tanda salah (misal warna merah/oranye lembut dan ikon `✕`), sistem **TIDAK menampilkan atau menyorot jawaban yang benar** agar siswa terdorong belajar dan tidak menghafal kunci jawaban secara instan, serta **khusus untuk jawaban salah muncul tombol `Soal Berikutnya »`** (atau `Selesaikan & Lihat Bintang` / `Nyawa Habis — Lihat Hasil`) untuk melanjutkan.
   * **Babak 3 — Babak Penentuan / Bos (Esai):** Pemain mengetik jawaban pada kolom input berwarna kontras di bagian atas layar (agar tidak tertutup *virtual keyboard* iPad) dan menekan tombol **"Kirim Jawaban"**. Khusus mata pelajaran **Matematika**, ditampilkan petunjuk singkat bahwa siswa cukup mengetik angka/teks biasa tanpa simbol notasi matematika.
3. **Layar Hasil Akhir (Bintang & Skor) & Review:**
   * Jika pelajaran/bab berhasil diselesaikan, layar hasil menampilkan **perolehan Bintang (`★`) sesuai akurasi/pencapaian beserta Total Skor**, status kelulusan per babak (**tanpa membocorkan kunci jawaban untuk soal Pilihan Ganda yang salah**), serta tombol akses cepat ke **Hall of Fame**.

### C. Mekanik Pengacakan Opsi & Penilaian Soal
1. **Pengacakan Posisi Jawaban Pilihan Ganda (*Fisher-Yates Option Shuffling*):**
   * Setiap soal bertipe `multiple_choice` memiliki urutan opsi (`A, B, C, D`) yang **diacak di setiap sesi permainan** (baik saat payload soal disusun di backend maupun saat inisialisasi soal di klien) menggunakan algoritma *Fisher-Yates Shuffle*.
   * Indeks `answer_key` (`0`–`3`) ikut dipetakan ulang (*remapped*) mengikuti posisi baru opsi yang benar, sehingga siswa tidak bisa menghafal pola letak huruf jawaban (misalnya selalu menekan `A` atau `C`).
   * Soal bertipe `true_false` (*Benar / Salah*) tidak diacak posisinya agar konsistensi UI tetap intuitif bagi anak SD.
2. **Sistem Penilaian Soal Esai (Jawaban Kunci, Mendekati & Matematika Tanpa Notasi):**
   Backend maupun klien mendukung 3 lapis evaluasi plus mode khusus Matematika agar penilaian tetap adil dan mudah digunakan di keyboard sentuh iPad 1:
   * **Lapis 1 — Exact / Alias Match (Jawaban Kunci Persis):** Jawaban pemain dinormalisasi (`toLowerCase()`, trim spasi berlebih, hapus tanda baca), lalu dicocokkan langsung dengan daftar variasi jawaban kunci (contoh: `["soekarno", "ir soekarno", "ir. soekarno"]`) $\rightarrow$ **Skor Penuh (100%)**.
   * **Lapis 2 — Keyword Scoring (Kecocokan Kata Kunci):** Untuk esai penjelasan, sistem menghitung jumlah kata kunci wajib (*keywords*) yang terkandung dalam jawaban pemain (termasuk pencocokan akar kata/sub-string yang relevan). Jika memenuhi ambang batas minimal kata kunci $\rightarrow$ **Skor Penuh / Parsial Proporsional**.
   * **Lapis 3 — Approximate / Fuzzy Match (Jawaban Mendekati):** Jika jawaban tidak persis sama dengan kunci (misal salah ketik ringan seperti `"sukarno"` vs `"soekarno"`, atau `"fotosintesis"` vs `"fotosintessis"`), sistem menghitung jarak kemiripan teks menggunakan **Levenshtein Distance / Similarity Ratio** (serta kemiripan kata kunci mendekati):
     * Kemiripan sangat tinggi (misal $\ge 80\%$ untuk kata $\ge 5$ huruf) $\rightarrow$ diterima sebagai **Jawaban Mendekati Benar** (mendapat **poin penuh atau poin parsial**, misal 75%–80%, sesuai pengaturan bobot) dengan umpan balik ramah: *"Hampir tepat!"*.
     * Kemiripan sedang (misal $60\%$–$79\%$) $\rightarrow$ dapat diberi **poin apresiasi parsial** (misal 50%) atau ditandai mendekati.
   * **Mode Khusus Esai Matematika (`math_plain` — Tanpa Notasi Matematika):**
     * Siswa **tidak diwajibkan mengetik simbol/notasi matematika** (`²`, `³`, `×`, `÷`, `√`, `π`, `°`, pecahan bertingkat `½`).
     * Sistem melakukan pra-normalisasi khusus untuk mata pelajaran Matematika:
       * **Desimal & Pecahan Sederhana:** Menganggap `0,5`, `0.5`, `1/2`, dan `setengah` setara secara nilai numerik apabila dikonversi ke bentuk desimal.
       * **Pangkat & Satuan Teks Biasa:** Menyamakan `cm2`, `cm^2`, `cm persegi` dengan `cm²`; menghilangkan spasi antara angka dan satuan (`25cm` = `25 cm`); serta menghapus pemisah ribuan (`1.000` = `1000`).
       * **Simbol & Operator Umum:** Menyamakan `pi` dengan `3.14` / `3,14`, `akar 16` atau `4` jika kunci bernilai numerik, serta simbol `*` / `x` / `kali` dan `/` / `:` / `bagi` dalam ekspresi sederhana.

### D. Sistem 5 Nyawa Global (Top-Up 5 Jam), Bintang Penyelesaian & Hall of Fame
1. **Sistem 5 Nyawa Global & Mekanisme Top-Up Proporsional Berbasis Waktu:**
   * Setiap akun siswa memiliki kuota **5 Nyawa Global (`max_lives = 5`)** untuk menuntaskan seluruh mata pelajaran dan bab.
   * Jika nyawa berkurang karena kesalahan menjawab (hingga minimum `0`), siswa tidak langsung kehilangan progres jangka panjang, melainkan nyawa akan pulih seiring waktu hingga penuh kembali dalam **5 jam (300 menit)**:
     * **Jika waktu tunggu $\ge 5$ jam:** Nyawa dapat langsung di-topup menjadi **Full (`5` nyawa)**.
     * **Jika waktu tunggu $< 5$ jam:** Pembagian pemulihan nyawa disesuaikan secara proporsional terhadap masa waktu berjalan dengan laju **1 nyawa per 1 jam (60 menit)** — yaitu $\text{pulih} = \lfloor \text{menit\_berjalan} / 60 \rfloor$, dibatasi maksimal `5`. (Contoh: setelah `2 jam 25 menit`, siswa berhak mengklaim/top-up `+2 nyawa`, dan sisa `25 menit` tetap dihitung menuju nyawa berikutnya).
   * Perhitungan waktu (`lives_updated_at`) dikelola secara otoritatif oleh **server (.NET + SQLite UTC)** sehingga tidak dapat dimanipulasi dengan mengubah jam lokal perangkat iPad.
2. **Penghargaan Bintang & Skor Penyelesaian Pelajaran:**
   * Setiap mata pelajaran / bab yang diselesaikan menghasilkan **Skor Total** dan **Perolehan Bintang (`1`–`3` Bintang per bab/pelajaran)**:
     * `★★★` (3 Bintang): Akurasi/pencapaian $\ge 85\%$
     * `★★☆` (2 Bintang): Akurasi/pencapaian $65\%$ – $84\%$
     * `★☆☆` (1 Bintang): Pelajaran tuntas dengan akurasi $< 65\%$ (memenuhi batas selesai)
   * Pada halaman daftar **Mata Pelajaran & Bab**, setiap pelajaran yang sudah dituntaskan menampilkan **lencana Bintang (`★★★`) dan Skor terbaik** siswa tersebut.
3. **Halaman Hall of Fame (`/quiz/#hall-of-fame`):**
   * Halaman khusus penuh warna bergaya podium juara untuk menampilkan **peraih bintang terbanyak berdasarkan akumulasi Bintang dan Total Skor** (`ORDER BY total_stars DESC, total_score DESC`).
   * Menampilkan peringkat `#1, #2, #3...`, nama siswa, jenjang & kelas, nama sekolah, jumlah total bintang (`★`), dan total akumulasi skor terbaik dari seluruh pelajaran yang sudah diselesaikan.
   * Dilengkapi filter tab per **Jenjang (`SD`, `SMP`, `SMA`)**, **Sekolah**, atau **Semua Siswa**.

---

## 4. Arsitektur Sistem & Desain Database (SQLite)

### A. Pemisahan Antarmuka
| Rute URL | Target Pengguna | Teknologi | Deskripsi |
| :--- | :--- | :--- | :--- |
| `/quiz/` | Pemain (iPad 1 & Modern) | HTML Klasik + CSS2.1/Media Query + JS ES5 | Antarmuka game **responsive legacy-safe**, penuh warna, adaptif jenjang (`SD`/`SMP`/`SMA`), mencakup daftar/login, profil sekolah, pilih mapel/semester/bab, arena kuis 5 nyawa, bintang hasil, serta halaman **Hall of Fame**. |
| `/quiz/admin` | Admin / Guru (PC) | HTML5 Modern + JS / Razor | Dashboard manajemen jenjang, mapel, semester/bab, CRUD soal, upload gambar otomatis, import/export CSV & Excel, data siswa, dan rekap nilai/bintang. |
| `/quiz/api/*` | Sistem Internal | .NET Minimal API + SQLite | REST API JSON ringan untuk auth siswa, profil sekolah, filter mapel & bab semester, nyawa & top-up waktu server, pengacakan opsi PG, evaluasi esai, progres bintang, Hall of Fame, serta import massal. |

### B. Skema Tabel SQLite (`quiz.db`)

```sql
-- 1. Tabel Akun, Profil Sekolah & Status Nyawa Global Siswa
CREATE TABLE users (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    full_name TEXT NOT NULL,
    phone TEXT NOT NULL,
    email TEXT NOT NULL UNIQUE,
    password_hash TEXT NOT NULL,
    education_level TEXT NOT NULL,      -- 'SD', 'SMP', 'SMA' (disinkronkan otomatis dengan grade_level)
    school_name TEXT NULL,              -- Diisi setelah pendaftaran tahap 1
    grade_level INTEGER NULL,           -- 1-6 (SD), 7-9 (SMP), 10-12 (SMA)
    homeroom_teacher TEXT NULL,         -- Nama wali kelas
    profile_completed INTEGER DEFAULT 0,-- 0: belum lengkapi sekolah/kelas/wali, 1: lengkap
    lives INTEGER DEFAULT 5,            -- Kuota nyawa global (0-5)
    lives_updated_at TEXT DEFAULT CURRENT_TIMESTAMP, -- Timestamp UTC acuan pemulihan 5 jam
    created_at TEXT DEFAULT CURRENT_TIMESTAMP
);

-- 2. Tabel Jenjang Utama (SD, SMP, SMA — terisolasi ketat antarjenjang)
CREATE TABLE categories (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL UNIQUE,          -- 'SD', 'SMP', 'SMA'
    sort_order INTEGER DEFAULT 0
);

-- 3. Tabel Mata Pelajaran (Terikat ke 1 Jenjang Spesifik)
CREATE TABLE subjects (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    category_id INTEGER NOT NULL,
    name TEXT NOT NULL,                 -- Contoh SD: IPA, Matematika SD; SMA: Kimia, Fisika
    essay_mode TEXT DEFAULT 'standard', -- 'standard' | 'math_plain' (Matematika tanpa notasi rumit)
    pg_count INTEGER DEFAULT 20,
    essay_count INTEGER DEFAULT 5,
    is_active INTEGER DEFAULT 1,
    FOREIGN KEY (category_id) REFERENCES categories(id) ON DELETE CASCADE
);

-- 4. Tabel Bab & Kurikulum Semester (Awal-Tengah vs Tengah-Akhir Semester)
CREATE TABLE chapters (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    subject_id INTEGER NOT NULL,
    semester INTEGER NOT NULL DEFAULT 1,-- 1 (Ganjil) atau 2 (Genap)
    semester_period TEXT NOT NULL,      -- 'early_mid' (Awal-Tengah) | 'mid_late' (Tengah-Akhir)
    chapter_number INTEGER NOT NULL,    -- Urutan bab (1, 2, 3, ...)
    title TEXT NOT NULL,                -- Judul bab (misal: "Bab 1: Operasi Hitung Pecahan")
    is_active INTEGER DEFAULT 1,
    FOREIGN KEY (subject_id) REFERENCES subjects(id) ON DELETE CASCADE
);

-- 5. Tabel Bank Soal (Terikat ke Mapel & Bab Semester Spesifik)
CREATE TABLE questions (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    subject_id INTEGER NOT NULL,
    chapter_id INTEGER NOT NULL,   -- Mengunci kesesuaian soal terhadap bab & periode semester
    type TEXT NOT NULL,            -- 'multiple_choice', 'true_false', 'essay'
    question_text TEXT NOT NULL,
    image_url TEXT NULL,           -- Path relatif gambar JPG/PNG (NULL jika tanpa gambar)
    options_json TEXT NULL,        -- JSON Array untuk opsi PG, NULL untuk esai
    answer_key TEXT NOT NULL,      -- Indeks jawaban PG ("0"-"3") atau variasi kunci esai ("kata1|kata2")
    sample_answer TEXT NULL,       -- Kunci jawaban ideal / pembahasan akhir
    points INTEGER DEFAULT 100,
    created_at TEXT DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (subject_id) REFERENCES subjects(id) ON DELETE CASCADE,
    FOREIGN KEY (chapter_id) REFERENCES chapters(id) ON DELETE CASCADE
);

-- 6. Tabel Progres Terbaik & Bintang Siswa per Bab (untuk Menu & Hall of Fame)
CREATE TABLE user_progress (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    user_id INTEGER NOT NULL,
    subject_id INTEGER NOT NULL,
    chapter_id INTEGER NOT NULL,
    best_stars INTEGER DEFAULT 0,  -- 1 sampai 3 bintang
    best_score INTEGER DEFAULT 0,
    is_completed INTEGER DEFAULT 1,
    completed_at TEXT DEFAULT CURRENT_TIMESTAMP,
    UNIQUE(user_id, chapter_id),
    FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
    FOREIGN KEY (subject_id) REFERENCES subjects(id) ON DELETE CASCADE,
    FOREIGN KEY (chapter_id) REFERENCES chapters(id) ON DELETE CASCADE
);

-- 7. Tabel Riwayat Skor Bermain
CREATE TABLE scores (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    user_id INTEGER NOT NULL,
    subject_id INTEGER NOT NULL,
    chapter_id INTEGER NOT NULL,
    player_name TEXT NOT NULL,
    total_score INTEGER NOT NULL,
    stars_earned INTEGER DEFAULT 0,
    correct_pg INTEGER DEFAULT 0,
    correct_essay INTEGER DEFAULT 0,
    played_at TEXT DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
    FOREIGN KEY (subject_id) REFERENCES subjects(id) ON DELETE CASCADE,
    FOREIGN KEY (chapter_id) REFERENCES chapters(id) ON DELETE CASCADE
);
```

---

## 5. Spesifikasi Fitur Panel Admin (`/quiz/admin`)

### A. Fitur Utama Dashboard Admin
1. **Autentikasi Sederhana:** Proteksi halaman admin menggunakan password/token sesi agar hanya pembuat soal yang dapat mengubah data.
2. **Manajemen Jenjang, Mata Pelajaran & Bab Semester:** Tambah, ubah, atau nonaktifkan mata pelajaran pada jenjang tertentu (`SD`, `SMP`, `SMA`) beserta pengaturan mode evaluasi esai (`Standard` atau `Matematika Tanpa Notasi / math_plain`). Di dalam tiap mapel, admin mengelola **Semester (`1` / `2`)**, **Periode Semester (`Awal–Tengah Semester` vs `Tengah–Akhir Semester`)**, dan daftar **Bab** sehingga soal tersusun sesuai alur kurikulum. Mapel SMP/SMA (seperti Kimia) diisolasi agar tidak pernah tampil di SD.
3. **Editor Soal dengan Auto-Image Optimizer:**
   * Form input soal yang mendukung pilihan tipe soal (`Pilihan Ganda`, `Benar/Salah`, `Esai`) dan penempatan langsung ke **Bab & Periode Semester** tertentu.
   * **Upload Gambar:** Mendukung unggah file gambar (`.jpg`, `.png`, `.webp` dari PC admin). Backend secara otomatis mengubah formatnya menjadi **`.jpg`** dengan lebar maksimal **`600px`** (menggunakan library seperti `SixLabors.ImageSharp` di .NET) sebelum menyimpannya ke folder `wwwroot/uploads/`.
4. **Import & Export Massal (CSV / Excel `.xlsx` / JSON):** Memungkinkan admin mengunggah puluhan hingga ratusan soal sekaligus melalui file spreadsheet template, melakukan pratinjau validasi sebelum disimpan, serta mem-backup atau mengedit ulang bank soal melalui export.
5. **Manajemen Siswa, Progres Bintang, Hall of Fame & Rekap Skor:** Melihat daftar siswa terdaftar (nama, email, no. telp, jenjang, nama sekolah, kelas, wali kelas), sisa nyawa siswa, rekap perolehan bintang & skor per bab/mapel, peringkat Hall of Fame, export rekap nilai ke CSV/Excel, dan fitur reset papan skor.

### B. Spesifikasi Import & Export Massal (CSV & Excel)
Agar guru atau admin dapat menyiapkan bank soal secara offline di **Microsoft Excel**, **Google Sheets**, atau **LibreOffice Calc** tanpa harus menginput satu per satu melalui form web, sistem mendukung alur import terstruktur sebagai berikut:

1. **Format File yang Didukung:**
   * **Excel (`.xlsx`):** Format utama yang direkomendasikan karena aman terhadap karakter khusus, koma, baris baru (*multiline*), dan mendukung *dropdown validation* pada file template.
   * **CSV (`.csv`):** Encoding UTF-8 (termasuk UTF-8 BOM hasil export Excel) dengan **deteksi delimiter otomatis** (koma `,` maupun titik koma `;` yang umum dihasilkan Excel dengan pengaturan regional Indonesia/Eropa).
   * **Opsional Paket Gambar (`.zip`):** Jika ingin mengimpor banyak soal bergambar sekaligus, admin dapat mengunggah file `.zip` berisi 1 file `.xlsx`/`.csv` beserta folder `images/` yang berisi aset gambar terkait.

2. **Struktur Kolom Template Seragam (`template_soal.xlsx` / `template_soal.csv`):**
   Satu skema tabel datar (*flat table*) digunakan secara konsisten untuk CSV maupun Excel agar mudah diisi oleh admin:

   | Nama Kolom | Wajib? | Aturan & Format Pengisian | Contoh Nilai |
   | :--- | :--- | :--- | :--- |
   | `id` | Opsional | Kosongkan untuk soal baru; isi ID soal jika melakukan mode *Update/Upsert* hasil export. | `105` atau *(kosong)* |
   | `jenjang` | Kondisional* | Nama jenjang terisolasi (`SD`, `SMP`, `SMA`; *auto-create* jika belum ada). | `SD`, `SMP`, `SMA` |
   | `mata_pelajaran` | Kondisional* | Nama mata pelajaran di bawah jenjang terkait (*auto-create* jika belum ada). | `IPA`, `Sejarah`, `Matematika` |
   | `semester` | Kondisional* | `1` (Ganjil) atau `2` (Genap). | `1` |
   | `periode_semester` | Kondisional* | `awal_tengah` (`early_mid`) atau `tengah_akhir` (`mid_late`). | `awal_tengah` |
   | `bab` | Kondisional* | Nomor/judul bab di bawah mapel & semester terkait (*auto-create* jika belum ada). | `Bab 1: Bilangan Bulat` |
   | `tipe_soal` | Wajib | `PG` (`multiple_choice`), `BS` (`true_false`), atau `ESAI` (`essay`). | `PG` |
   | `pertanyaan` | Wajib | Teks pertanyaan soal. | `Ibu kota negara Indonesia adalah...` |
   | `opsi_a` | Kondisional | Wajib untuk `PG`. Untuk `BS`, default `Benar` jika dikosongkan. Kosongkan untuk `ESAI`. | `Jakarta` |
   | `opsi_b` | Kondisional | Wajib untuk `PG`. Untuk `BS`, default `Salah` jika dikosongkan. Kosongkan untuk `ESAI`. | `Bandung` |
   | `opsi_c` | Kondisional | Wajib untuk `PG`; kosongkan untuk `BS` dan `ESAI`. | `Surabaya` |
   | `opsi_d` | Kondisional | Wajib untuk `PG`; kosongkan untuk `BS` dan `ESAI`. | `Medan` |
   | `kunci_jawaban` | Wajib | **PG:** `A`/`B`/`C`/`D` (atau `0`-`3`). **BS:** `Benar`/`Salah` (`True`/`False`/`A`/`B`). **ESAI:** variasi jawaban/kata kunci dipisah tanda pipa `\|` agar tidak bentrok dengan koma CSV. | `A` atau `soekarno\|ir soekarno` |
   | `pembahasan` | Opsional | Penjelasan singkat yang ditampilkan pada layar review pemain. | `Jakarta ditetapkan sebagai...` |
   | `poin` | Opsional | Nilai poin dasar soal (bilangan bulat positif, default `100`). | `100` |
   | `gambar` | Opsional | Nama file di dalam paket `.zip` (misal `komodo.png`), path lokal di server, atau URL gambar eksternal (`https://...`). | `komodo.png` |

   *\*Catatan: Kolom `jenjang`, `mata_pelajaran`, `semester`, `periode_semester`, dan `bab` boleh dikosongkan apabila admin memilih langsung **"Target Mapel & Bab"** pada form upload di Dashboard Admin.*

3. **Alur Kerja Import 2-Tahap (*Dry-Run Preview & Atomic Commit*):**
   * **Tahap 1 — Unduh Template (`GET /quiz/api/admin/import/template`):** Admin mengunduh file `.xlsx` (dilengkapi contoh baris untuk PG, BS, Esai serta *Excel Data Validation dropdown* pada kolom `tipe_soal` & `periode_semester`) atau `.csv`.
   * **Tahap 2 — Unggah & Validasi Preview (`POST /quiz/api/admin/import/preview`):**
     * Backend membaca file di memori tanpa langsung menulis ke database.
     * Memvalidasi setiap baris: kelengkapan kolom wajib, validitas `tipe_soal`, `semester`, `periode_semester`, kecocokan opsi & `kunci_jawaban`, format `poin`, serta mendeteksi potensi soal duplikat atau jenjang/mapel/bab baru yang akan dibuat otomatis.
     * Mengembalikan **laporan pratinjau** ke UI Admin: jumlah baris valid, daftar jenjang/mapel/bab baru yang terdeteksi, tabel preview soal, dan pesan error spesifik per nomor baris (misal: *"Baris 12: Tipe PG wajib memiliki opsi_a sampai opsi_d"*).
     * Admin dapat memilih kebijakan penanganan baris error (**Batalkan seluruh import jika ada error** / *All-or-Nothing*, atau **Impor baris yang valid saja** / *Skip Invalid*) serta mode duplikat (**Lewati duplikat**, **Timpa/Upsert berdasarkan ID**, atau **Tambahkan semua**).
   * **Tahap 3 — Konfirmasi & Eksekusi (`POST /quiz/api/admin/import/commit`):**
     * Backend menyimpan `categories`, `subjects`, `chapters`, dan `questions` dalam **satu transaksi SQLite (`BEGIN TRANSACTION ... COMMIT`)** agar bersifat atomik dan cepat.
     * Jika kolom `gambar` berisi file dari `.zip` atau URL eksternal yang valid, backend otomatis memprosesnya melalui **Auto-Image Optimizer** (konversi ke `.jpg`, lebar maks `600px`) sehingga langsung aman untuk memori iPad 1.

4. **Keamanan, Performa & Implementasi Teknis Backend (.NET):**
   * **Library Rekomendasi:** `MiniExcel` (sangat hemat memori/streaming, ideal untuk server ARM64) atau `ClosedXML` untuk parsing & pembuatan template `.xlsx`, serta `CsvHelper` untuk parsing `.csv` yang tangguh.
   * **Proteksi Export (*CSV/Excel Formula Injection*):** Saat fitur export (`GET /quiz/api/admin/export`) menghasilkan file `.csv`/`.xlsx`, sel teks yang diawali karakter berbahaya (`=`, `+`, `-`, `@`) disanitasi agar tidak dieksekusi sebagai formula berbahaya di Excel admin.
   * **Batasan Upload:** Ukuran maksimal file spreadsheet dibatasi (misal `10 MB`, atau `50 MB` untuk paket `.zip` bergambar) dengan validasi ekstensi & *magic bytes* file.

---

## 6. Spesifikasi Tata Letak Layar (iPad 1 `1024 × 768` & Responsive Browser Lama)

### Mode 0: Layar Awalan Ramah Anak SD, Daftar & Profil Sekolah
```text
+-----------------------------------------------------------------------+
|  ★ PETUALANGAN KUIS PINTAR ★                  [ Sudah Punya Akun? ]  |
+-----------------------------------------------------------------------+
|  +-----------------------+  Yuk Daftar Dulu Sebelum Bermain!          |
|  |   [ MASKOT CERIA ]    |                                            |
|  |   "Halo Adik Pintar!  |  Nama Lengkap : [_______________________]  |
|  |    Siap jadi juara    |  No. Telepon  : [_______________________]  |
|  |    hari ini?"         |  Email        : [_______________________]  |
|  |                       |  Password     : [_______________________]  |
|  |   Warna cerah, huruf  |  Jenjang      : [ SD (Kelas 1-6)      v ]  |
|  |   besar & tombol empuk|                                            |
|  +-----------------------+        [  DAFTAR & LANJUTKAN  >>  ]        |
+-----------------------------------------------------------------------+
```
*Setelah daftar, siswa melengkapi **Nama Sekolah**, **Kelas (`1`–`12`)**, dan **Nama Wali Kelas**. Jika siswa sebelumnya memilih dropdown SMP (kelas 7–9) lalu mengisi Kelas `1`, jenjang otomatis kembali ke **`SD`**. Pada layar ponsel/sempit (`@media max-width: 768px`), kolom maskot dan form otomatis menumpuk vertikal 1 kolom.*

### Mode 0B: Pilih Mapel, Bab Semester (Status Bintang) & Hall of Fame
```text
+-----------------------------------------------------------------------+
| Halo, Budi (SD - Kls 4) | Nyawa: ❤️❤️❤️❤️❤️ (Full) | [🏆 Hall of Fame] |
+-----------------------------------------------------------------------+
|  Pilih Mapel: [ Matematika SD ] [ IPA SD ] [ B. Indonesia ] ...       |
|  Semester   : [ Semester 1 (Ganjil) ]   [ Semester 2 (Genap) ]        |
+-----------------------------------------------------------------------+
|  Periode Awal – Tengah Semester (UTS)                                 |
|  > Bab 1: Bilangan Bulat        [ ★★★  Tuntas | Skor: 2.450 ] [Main]  |
|  > Bab 2: Pecahan Sederhana     [ ★★☆  Tuntas | Skor: 1.800 ] [Main]  |
|  Periode Tengah – Akhir Semester (UAS)                                |
|  > Bab 4: Pengukuran Waktu      [ Belum Selesai             ] [Main]  |
+-----------------------------------------------------------------------+
```
*Jika nyawa `< 5`, header menampilkan countdown pemulihan proporsional (1 nyawa/jam, penuh dalam 5 jam) beserta tombol klaim/top-up.*

### Mode 1: Soal Teks Standar (`image_url == null`)
```text
+-----------------------------------------------------------------------+
| [Matematika SD - Bab 2]  Soal 5 / 25   Nyawa: ❤️❤️❤️❤️❤️  Skor: 450 |
+-----------------------------------------------------------------------+
|                                                                       |
|   Pertanyaan:                                                         |
|   Ibu membeli 1/2 kg gula dan 1/2 kg tepung. Total berat belanjaan    |
|   ibu adalah...                                                       |
|                                                                       |
+-----------------------------------+-----------------------------------+
|  [ A ]  1 kg                      |  [ B ]  2 kg                      |
+-----------------------------------+-----------------------------------+
|  [ C ]  1,5 kg                    |  [ D ]  0,5 kg                    |
+-----------------------------------+-----------------------------------+
```

### Mode 2: Soal Tebak Gambar (`image_url != null`)
```text
+-----------------------------------------------------------------------+
| [IPA SD - Bab 3]       Soal 12 / 25   Nyawa: ❤️❤️❤️❤️♡  Skor: 1150  |
+-----------------------------------------------------------------------+
|  +------------------------+                                           |
|  |                        |   Pertanyaan:                             |
|  |   [ GAMBAR SOAL ]      |   Perhatikan gambar hewan di samping!     |
|  |    (Max 320x220px)     |   Hewan langka asli Indonesia ini         |
|  |                        |   berasal dari pulau...                   |
|  +------------------------+                                           |
+-----------------------------------+-----------------------------------+
|  [ A ]  Pulau Komodo              |  [ B ]  Pulau Kalimantan          |
+-----------------------------------+-----------------------------------+
|  [ C ]  Pulau Sumatera            |  [ D ]  Pulau Papua               |
+-----------------------------------+-----------------------------------+
```

### Mode 3: Layar Hall of Fame (`/quiz/#hall-of-fame`)
```text
+-----------------------------------------------------------------------+
|  🏆 HALL OF FAME — PERAIH BINTANG TERBANYAK 🏆        [ < Kembali ]   |
+-----------------------------------------------------------------------+
|  Filter: [ Jenjang Saya (SD) ] [ Semua ]   Urut: Bintang ★ & Skor     |
+-----------------------------------------------------------------------+
|  #1  🥇 Siti Nurhaliza (SD Kls 5 - SDN 01)    | ★ 24  | Skor: 18.400  |
|  #2  🥈 Budi Santoso   (SD Kls 4 - SDN 02)    | ★ 21  | Skor: 16.950  |
|  #3  🥉 Rina Wijaya    (SD Kls 6 - SDN 01)    | ★ 19  | Skor: 15.200  |
+-----------------------------------------------------------------------+
```
*Catatan:*
* *Seluruh elemen UI—latar halaman, header, kartu soal, badge nyawa/skor, hingga tombol opsi `A, B, C, D`—dibuat **berwarna cerah**, responsive via CSS klasik (`%`, `float`/`inline-block`, `@media`), dan otomatis mengikuti tema jenjang user (`theme-sd`, `theme-smp`, `theme-sma`).*
* *Posisi opsi `A, B, C, D` pada setiap soal Pilihan Ganda diacak otomatis di setiap sesi permainan.*
* *Jika jawaban **benar**, tombol berkedip **hijau** lalu **langsung otomatis pindah ke pertanyaan berikutnya** tanpa tombol next; jika **salah**, tombol menandakan salah, **tidak menampilkan jawaban yang benar**, dan **khusus memunculkan tombol `Soal Berikutnya`**.*
* *Pada babak Esai khusus pelajaran **Matematika**, ditampilkan petunjuk input teks biasa tanpa notasi matematika rumit (contoh: `1/2`, `0,5`, `25 cm2`).*
* *Setelah pelajaran/bab selesai, layar hasil menampilkan **perolehan Bintang (`★`) dan Skor** secara jelas.*

---

## 7. Roadmap Implementasi (Tahapan Eksekusi di Google Antigravity)
1. **Tahap 1 — Fondasi Backend & SQLite:**
   * Membuat proyek .NET Minimal API + SQLite beserta inisialisasi otomatis tabel (`users` dengan kuota nyawa & timestamp pemulihan, `categories`, `subjects` dengan `essay_mode`, `chapters` berbasis semester & periode `early_mid`/`mid_late`, `questions`, `user_progress`, `scores`) dan data contoh (*seed data*) yang terisolasi per jenjang (`SD`, `SMP`, `SMA` — misal Kimia hanya pada jenjang SMA, bukan SD).
2. **Tahap 2 — Endpoint Auth Siswa, Nyawa 5 Jam, Kurikulum Bab, Hall of Fame & API Kuis:**
   * Membangun endpoint autentikasi & profil siswa (`POST /quiz/api/auth/register`, `POST /quiz/api/auth/login`, `PUT /quiz/api/profile/school` dengan validasi sinkronisasi jenjang–kelas dan *password hashing*).
   * Membangun endpoint **5 Nyawa Global & Top-Up Proporsional** (`GET /quiz/api/lives`, `POST /quiz/api/lives/topup` dengan perhitungan server UTC 1 nyawa/jam dan full di 5 jam).
   * Membangun endpoint daftar mapel & bab semester terisolasi per jenjang (`GET /quiz/api/subjects`, `GET /quiz/api/chapters` lengkap dengan status bintang & skor terbaik siswa) dan `GET /quiz/api/play` (validasi jenjang + bab/periode semester + **pengacakan posisi opsi PG** via *Fisher-Yates*).
   * Membangun endpoint evaluasi esai (`POST /quiz/api/play/check-essay` / submit akhir) dengan pencocokan **jawaban kunci, jawaban mendekati** (*Levenshtein / Fuzzy & Keyword Match*), **normalisasi Matematika tanpa notasi** (`math_plain`), perhitungan **Bintang (`1–3 ★`)**, pembaruan `user_progress`, serta endpoint **`GET /quiz/api/hall-of-fame`** (urut bintang terbanyak & skor tertinggi).
   * Membangun endpoint `POST /quiz/api/admin/upload` (konversi otomatis ke `.jpg` maks `600px`) serta endpoint import/export massal (`GET /quiz/api/admin/import/template`, `POST /quiz/api/admin/import/preview`, `POST /quiz/api/admin/import/commit`, `GET /quiz/api/admin/export`) untuk format `.csv`, `.xlsx`, dan `.zip`.
3. **Tahap 3 — Game Client Responsive Penuh Warna & Adaptif Jenjang Khusus iPad 1 (`/quiz/`):**
   * Membangun antarmuka permainan dalam HTML/CSS2.1+MediaQuery/ES5 murni yang **responsive di browser modern maupun browser lama (iPad 1 iOS 5.1.1)** dan **berwarna di semua elemen** dengan kelas tema adaptif (`theme-sd`, `theme-smp`, `theme-sma`).
   * Mencakup layar daftar/login wajib, halaman lanjutan profil sekolah (auto-sync Jenjang ↔ Kelas `SD 1–6`, `SMP 7–9`, `SMA 10–12`), pemilihan mapel & bab semester dengan lencana bintang, indikator **5 Nyawa + timer top-up 5 jam**, tata letak dinamis soal teks/gambar, opsi PG teracak dengan efek **berkedip hijau lalu otomatis lanjut ke soal berikutnya** saat benar serta **tidak membocorkan kunci dan memunculkan tombol `Soal Berikutnya` khusus saat salah**, mode input esai ramah Matematika, layar hasil **Bintang & Skor**, serta halaman **Hall of Fame**.
4. **Tahap 4 — Dashboard Admin (`/quiz/admin`):**
   * Membangun antarmuka admin modern untuk pengelolaan jenjang, mata pelajaran (termasuk `essay_mode`), semester & bab (`early_mid`/`mid_late`), bank soal, pratinjau gambar, wizard import CSV/Excel (unduh template, unggah, preview validasi baris, konfirmasi simpan), export bank soal, manajemen data siswa terdaftar (sekolah, kelas, wali kelas, sisa nyawa), serta rekap bintang & Hall of Fame.
5. **Tahap 5 — Deployment & Reverse Proxy:**
   * Menjalankan aplikasi sebagai service `systemd` pada server Linux ARM64 dan mengonfigurasi Nginx pada rute HTTP agar dapat langsung diakses oleh Safari iPad 1 maupun perangkat modern tanpa kendala SSL.
6. **Tahap 6 — Kustomisasi SDIT Darul Hikmah & Bank Soal Masif (2.880+ Soal):**
   * Penyesuaian kurikulum khusus SDIT Darul Hikmah (Kelas 1–3, 11 mata pelajaran inti + 3 mapel tambahan Kelas 2: *Aqidah Akhlak*, *Al-Qur'an Hadits*, *Informatika/TIK*), total 144 bab × 20 soal/bab (18 PG + 2 Esai) dilengkapi 42 gambar `.jpg` ramah iPad 1, pembagian visual Semester 1 (Ganjil), Semester 2 (Genap), dan **Ujian Akhir (Ganjil + Genap acak)**.
7. **Tahap 7 — Ilmu Umum Profesional (`1.977` PG), Pro Tier 98%, Kenaikan Jenjang, & Migrasi PostgreSQL 16:**
   * Penambahan akses **Ilmu Umum (`UMUM`)** dengan Dashboard khusus, 3 pilihan sesi (`30/50/70` soal PG dengan pengali bintang `1×/2×/3×`), sistem kenaikan tingkat otomatis (*Beginner Pro → Advance Pro 49% → Expert Pro 98%*), laporan kelulusan otomatis siswa (`user_graduations`), serta total **1.977 soal PG `UMUM` unik** (1.200 dasar + 277 Cerdas Cermat + 500 Kontemporer).
   * Migrasi database utama ke **PostgreSQL 16 (`Npgsql 8.0.5`)** dengan fallback otomatis SQLite, pengerasan login Admin (`username` + `password` eksplisit), serta deployment **Docker Compose 3 kontainer** (`quizapp-postgres`, `quizapp-api`, `quizapp-nginx`).
8. **Tahap 8 — Gamifikasi & Arena Duel Otak (`/duel/` PWA, SignalR Real-Time, Avatar SVG, Hall of Fame Duel & Admin 7 Modul):**
   * Diuraikan lengkap di [Gamification.md](./Gamification.md) dan [Dev_Step_Gamification.md](./Dev_Step_Gamification.md): skema **18 tabel**, **Modul Pembentukan Avatar SVG Modular** (6 layer + 12 preset + *unlockables*), sistem Pertemanan (`friend_code`, *Head-to-Head*), **Duel 6 Ronde × 3 PG** Mode Klasik & Mode Taktis (5 kartu *server-authoritative*), Penilaian 3 Lapis (Skor/Speed Bonus, Elo Anti-Win-Trading & Bot Cap `1200`, XP/Level/9 Achievements), **10 Persona Bot AI**, **💡 Fakta Ajaib**, **Hall of Fame Khusus Duel Otak** (5 kategori × 3 periode + arsip legenda musiman), **SignalR Real-Time (`/quiz/hubs/duel`)**, *Background Workers*, *Rate Limiting*, klien modern & PWA **`/duel/`** (bebas CDN luar), serta **Panel Admin 7 Modul** (termasuk Monitoring Duel & Moderasi Hall of Fame).
9. **Tahap 9 — Audit Isolasi, Pengujian Penuh (`69/69`) & Validasi Docker Stack Port `3388`:**
   * Seluruh 69 tes otomatis (`Phase1`–`Phase11`) lulus di SQLite & PostgreSQL 16, `10/10` file JS lulus `node --check`, `Phase5LegacyClientAuditTests` menjamin `/quiz/` 100% aman untuk iPad 1 Safari iOS 5.1.1, dan seluruh layanan (`/quiz/`, `/duel/`, `/quiz/admin/`, & WebSocket `/quiz/hubs/duel`) terverifikasi sehat melalui Nginx Port `3388`.
