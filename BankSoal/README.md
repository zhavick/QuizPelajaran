# Bank Soal & Panduan Import Data Kuis — SDIT Darul Hikmah

Folder ini berisi format template dan contoh data bank soal yang dapat diimpor langsung oleh Admin ke dalam sistem **QuizApp** melalui Dashboard Admin (`/quiz/admin`).

---

## 1. Daftar File di Folder Ini

1. **`bank_soal_sdit_darul_hikmah_20_soal_per_bab.csv`**
   - Berisi **160 butir soal lengkap** (8 Bab x 20 Soal per Bab) sesuai kurikulum SDIT Darul Hikmah:
     - **Fiqih SD Kelas 1**:
       - Bab 1: Mengenal Rukun Islam dan Syahadatain (20 Soal)
       - Bab 2: Thaharah dan Tata Cara Bersuci (20 Soal)
       - Bab 3: Mengenal Shalat Fardhu Lima Waktu (20 Soal)
       - Bab 4: Adab Harian Anak Muslim (20 Soal)
     - **Bahasa Indonesia SD Kelas 1**:
       - Bab 1: Mengenal Huruf dan Suku Kata (20 Soal)
       - Bab 2: Membaca Kata dan Kalimat Santun (20 Soal)
       - Bab 3: Memahami Cerita Bergambar dan Tokoh (20 Soal)
       - Bab 4: Mengenal Lingkungan Sekolah dan Adab (20 Soal)
   - Komposisi per bab: **14 Pilihan Ganda (PG)**, **3 Benar/Salah (BS)**, dan **3 Esai (ESAI)**.
   - Poin: PG = 100 poin, BS = 100 poin, ESAI = 150 poin.

2. **`template_kosong_bank_soal.csv`**
   - File template kosong dengan baris header baku yang dapat diedit oleh Bapak/Ibu Guru untuk membuat bank soal mata pelajaran atau kelas lainnya.

---

## 2. Struktur Kolom File Import (CSV / Excel)

| No | Nama Kolom | Wajib | Keterangan & Aturan Nilai |
|:---|:---|:---:|:---|
| 1 | `id` | Tidak | Kosongkan untuk soal baru. Isi ID jika ingin memperbarui (*update*) soal lama. |
| 2 | `jenjang` | **Ya** | `SD`, `SMP`, atau `SMA`. |
| 3 | `mata_pelajaran` | **Ya** | Nama mapel, contoh: `Fiqih SD Kelas 1`, `Bahasa Indonesia SD Kelas 1`. |
| 4 | `semester` | **Ya** | `1` (Ganjil) atau `2` (Genap). |
| 5 | `periode_semester` | **Ya** | `awal_tengah` (Materi UTS/PTS) atau `tengah_akhir` (Materi UAS/PAS). |
| 6 | `bab` | **Ya** | Format: `Bab [Nomor]: [Judul Bab]`, misal: `Bab 1: Mengenal Rukun Islam`. |
| 7 | `tipe_soal` | **Ya** | `PG` (Pilihan Ganda), `BS` (Benar/Salah), atau `ESAI` (Esai Singkat). |
| 8 | `pertanyaan` | **Ya** | Teks pertanyaan/soal kuis. |
| 9 | `opsi_a` | PG/BS | Opsi A untuk PG. Untuk BS isi `Benar`. Kosongkan untuk ESAI. |
| 10 | `opsi_b` | PG/BS | Opsi B untuk PG. Untuk BS isi `Salah`. Kosongkan untuk ESAI. |
| 11 | `opsi_c` | PG | Opsi C untuk PG. Kosongkan untuk BS & ESAI. |
| 12 | `opsi_d` | PG | Opsi D untuk PG. Kosongkan untuk BS & ESAI. |
| 13 | `kunci_jawaban` | **Ya** | • PG: `A`, `B`, `C`, atau `D`<br>• BS: `Benar` atau `Salah`<br>• ESAI: Kunci kata/frasa, gunakan pemisah pipe (`\|`) untuk alternatif jawaban (contoh: `syahadat\|dua kalimah syahadat`). |
| 14 | `pembahasan` | Tidak | Penjelasan jawaban yang muncul saat evaluasi belajar. |
| 15 | `poin` | **Ya** | Bobot nilai per soal (standar: 100 untuk PG/BS, 150 untuk ESAI). |
| 16 | `gambar` | Tidak | Nama file gambar jika soal berupa tebak gambar (opsional). |

---

## 3. Cara Mengimpor Soal via Dashboard Admin

1. Buka browser dan akses halaman admin: **`http://localhost:3388/quiz/admin/`** (atau port server yang berjalan).
2. Masukkan password admin (default: `admin123`).
3. Pilih menu tab **`Import / Export`**.
4. Di bagian **Unggah File**, pilih file `bank_soal_sdit_darul_hikmah_20_soal_per_bab.csv` (atau file CSV/Excel yang telah disiapkan).
5. Klik **`Upload & Pratinjau`**.
6. Sistem akan menampilkan tabel **Preview Validasi** dengan indikator baris valid (berwarna hijau).
7. Pilih kebijakan:
   - Kebijakan Error: *All-or-Nothing* (Simpan hanya jika semua valid) atau *Skip Invalid*.
   - Duplikasi: *Skip* (Lewati jika soal sudah ada) atau *Upsert*.
8. Klik tombol **`Konfirmasi Import`**. Soal, mapel, dan bab akan otomatis terdaftar ke dalam database!
