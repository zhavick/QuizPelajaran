# Bank Soal & Panduan Import Data Kuis — SDIT Darul Hikmah & Ilmu Umum (Duel Otak)

Folder ini berisi format template dan seluruh master data bank soal (**total 5.225 soal ter-seed otomatis**, termasuk **1.977 soal PG `UMUM`** untuk Solo Pro & **Arena Duel Otak**) yang dapat diimpor langsung oleh Admin ke dalam sistem **QuizApp** melalui Dashboard Admin (`/quiz/admin/`).

---

## 1. Daftar File di Folder Ini

1. **`bank_soal_sdit_darul_hikmah_2880_soal_20_per_bab.csv`**
   - **Bank Soal Master Lengkap Seluruh Mata Pelajaran SDIT Darul Hikmah (Kelas 1–3)**.
   - Total **2.880 butir soal** (36 Mata Pelajaran x 4 Bab = 144 Bab x 20 Soal per Bab).
   - Setiap bab memiliki bobot standar: **18 Pilihan Ganda (PG)** dan **2 Esai (ESAI)** serta dilengkapi contoh soal bergambar `.jpg` ramah iPad 1.
   - Meliputi seluruh 11 mata pelajaran inti (Kelas 1, 2, 3) ditambah 3 mata pelajaran unggulan SDIT Kelas 2:
     - Matematika SD (Kelas 1, 2, 3)
     - Bahasa Indonesia SD (Kelas 1, 2, 3)
     - Pendidikan Pancasila SD (Kelas 1, 2, 3)
     - IPAS SD (Kelas 1, 2, 3)
     - Bahasa Inggris SD (Kelas 1, 2, 3)
     - PJOK SD (Kelas 1, 2, 3)
     - Seni Budaya SD (Kelas 1, 2, 3)
     - Fiqih SD (Kelas 1, 2, 3)
     - Pendidikan Lingkungan dan Budaya Jakarta (PLBJ) SD (Kelas 1, 2, 3)
     - Bahasa Arab SD (Kelas 1, 2, 3)
     - Seni Rupa SD (Kelas 1, 2, 3)
     - **Aqidah Akhlak SD (Kelas 2)** — *Tambahan SDIT*
     - **Al-Qur'an Hadits SD (Kelas 2)** — *Tambahan SDIT*
     - **Informatika / TIK SD (Kelas 2)** — *Tambahan SDIT*

2. **`bank_soal_sdit_darul_hikmah_kelas_2_lengkap_1120_soal.csv`**
   - Paket lengkap khusus **Kelas 2 SDIT Darul Hikmah**: **14 Mata Pelajaran × 4 Bab = 56 Bab × 20 Soal = 1.120 butir soal** (18 PG + 2 Esai & minimal 1–3 soal bergambar di setiap bab).

3. **`bank_soal_tambahan_arab_senirupa_inggris_pjok_80_soal.csv`**
   - Berisi **80 butir soal lengkap** khusus **Bahasa Arab SD**, **Seni Rupa SD**, **Bahasa Inggris SD**, dan **PJOK SD** (masing-masing tepat **20 soal**: 18 PG + 2 Esai dengan 3 soal bergambar per mapel).

4. **`bank_soal_pancasila_dan_plbj_480_soal.csv`**
   - Berisi **480 butir soal lengkap** khusus **Pendidikan Pancasila** (Kelas 1–3, 240 soal) dan **Pendidikan Lingkungan dan Budaya Jakarta / PLBJ** (Kelas 1–3, 240 soal) dengan bobot 20 soal per bab (18 PG + 2 Esai).

5. **`bank_soal_sdit_darul_hikmah_20_soal_per_bab.csv`**
   - Berisi **160 butir soal lengkap** (8 Bab x 20 Soal per Bab) untuk Fiqih & Bahasa Indonesia Kelas 1.

6. **`bank_soal_ilmu_umum_1200_soal.csv`**
   - Bank Soal **Ilmu Umum Profesional** (6 kategori × 200 soal = **1.200 soal PG** dewasa/profesional).

7. **`bank_soal_ilmu_umum_cerdas_cermat_277_soal.csv`**
   - Paket tambahan **277 Soal Pengetahuan Umum Cerdas Cermat** (diimpor & diverifikasi faktanya dari referensi Mamikos, 13 Bab / Topik, 100% Pilihan Ganda 4 opsi A–D + pembahasan singkat, otomatis ter-seed ke kategori **`Cerdas Cermat Pengetahuan Umum`** pada jenjang `UMUM`).

8. **`bank_soal_ilmu_umum_kontemporer_500_soal.csv`**
   - Paket tambahan **500 Soal Kontemporer & Teori Klasik Era Modern khusus `UMUM`** tersebar di seluruh 7 kategori Ilmu Umum (total bank soal Ilmu Umum menjadi **1.977 soal PG unik**, siap untuk Solo Pro & persiapan **Duel Otak**): Literasi Digital AI (+80), Sains Populer & Antariksa (+165), Logika/TPA (+125), Pengetahuan Umum Nusantara & Dunia (+60), TWK (+30), Sejarah & Geografi Dunia (+25), dan Cerdas Cermat Pengetahuan Umum (+15).

9. **`template_kosong_bank_soal.csv`**
   - File template kosong dengan baris header baku yang dapat diedit oleh Bapak/Ibu Guru untuk membuat bank soal baru.

---

## 2. Struktur Kolom File Import (CSV / Excel)

| No | Nama Kolom | Wajib | Keterangan & Aturan Nilai |
|:---|:---|:---:|:---|
| 1 | `id` | Tidak | Kosongkan untuk soal baru. Isi ID jika ingin memperbarui (*update*) soal lama. |
| 2 | `jenjang` | **Ya** | `SD`, `SMP`, `SMA`, atau `UMUM`. |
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
| 16 | `gambar` | Tidak | Path gambar bawaan (`/quiz/img/nama_file.jpg`), path upload (`/uploads/...`), URL `http(s)://`, atau nama file gambar dalam paket `.zip` (opsional). |
| 17 | `fakta_ajaib` / `fun_fact` | Tidak | Fakta menarik singkat (1–2 kalimat) yang tampil sebagai kartu **💡 Fakta Ajaib** setelah pemain menjawab pada **Arena Duel Otak**. Jika dikosongkan, sistem otomatis menggunakan kolom `pembahasan` sebagai fallback. |

---

## 3. Cara Mengimpor Soal via Dashboard Admin

1. Buka browser dan akses halaman admin: **`http://localhost:3388/quiz/admin/`** (atau port server yang berjalan).
2. Masukkan **Username Admin** (default: `admin`) dan **Password Admin** (default: `admin123`).
3. Pilih menu tab **`4. Import & Export`**.
4. Di bagian **Unggah File**, pilih file `bank_soal_sdit_darul_hikmah_20_soal_per_bab.csv` (atau file CSV/Excel yang telah disiapkan).
5. Klik **`Upload & Pratinjau`**.
6. Sistem akan menampilkan tabel **Preview Validasi** dengan indikator baris valid (berwarna hijau).
7. Pilih kebijakan:
   - Kebijakan Error: *All-or-Nothing* (Simpan hanya jika semua valid) atau *Skip Invalid*.
   - Duplikasi: *Skip* (Lewati jika soal sudah ada) atau *Upsert*.
8. Klik tombol **`Konfirmasi Import`**. Soal, mapel, dan bab akan otomatis terdaftar ke dalam database!
