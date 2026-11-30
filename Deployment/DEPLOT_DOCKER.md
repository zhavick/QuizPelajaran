# Panduan Deployment Docker — Game Quiz Edukasi (SD – SMA)

Dokumen ini menjelaskan cara membangun, menjalankan, mem-backup, dan memelihara aplikasi **Game Quiz Edukasi (.NET 8 Minimal API + SQLite)** menggunakan **Docker** dan **Docker Compose**.

Konfigurasi ini dirancang agar berjalan mulus di server **Linux ARM64** (Raspberry Pi, Orange Pi, ARM Cloud) maupun **Linux/macOS AMD64**, menggunakan protokol **HTTP** agar **Apple iPad 1 (Safari iOS 5.1.1)** dapat terhubung tanpa error sertifikat TLS modern.

### Konfigurasi Port
* **API (`.NET Minimal API`):** Port **`1736`**
* **UI (`Nginx` → Game Client & Admin Panel):** Port **`3388`**

---

## 1. Struktur File Deployment Docker

| File | Fungsi |
| :--- | :--- |
| [Dockerfile](../Dockerfile) | Multi-stage build (.NET 8 SDK → ASP.NET 8 Runtime) dengan dukungan multi-arsitektur (`arm64` & `amd64`), listen di port `1736`. |
| [.dockerignore](../.dockerignore) | Mengecualikan `bin/`, `obj/`, file database lokal, dan folder `Planning/` agar image tetap kecil. |
| [docker-compose.yml](../docker-compose.yml) | Menjalankan 2 kontainer: `quizapp` (API port `1736`) dan `nginx` (UI port `3388`) dengan persistent volumes. |
| [Deployment/nginx.conf](./nginx.conf) | Konfigurasi Nginx HTTP Port `3388` yang meneruskan `/quiz/`, `/quiz/admin/`, dan `/uploads/` ke `quizapp:1736` (limit upload `55M` untuk ZIP gambar). |

---

## 2. Prasyarat Server
* **Docker Engine** versi 20.10+
* **Docker Compose** plugin (`docker compose version`)
* Port **`1736`** (API) dan **`3388`** (UI) tersedia dan dibuka pada firewall bila diakses dari jaringan lokal/iPad.

---

## 3. Cara Menjalankan (Quick Start)

Jalankan perintah berikut dari **root folder aplikasi**:

### Opsi A — Menggunakan `.env` (Direkomendasikan)
Buat file `.env` di root folder (opsional):
```env
QUIZ_ADMIN_PASSWORD=PasswordAdminKuat2026
QUIZ_API_PORT=1736
QUIZ_UI_PORT=3388
```
Lalu bangun dan jalankan seluruh kontainer di latar belakang:
```bash
docker compose up -d --build
```

### Opsi B — Langsung Jalankan dengan Nilai Default (`API: 1736`, `UI: 3388`)
```bash
docker compose up -d --build
```

---

## 4. Verifikasi Layanan

1. **Cek status kontainer:**
   ```bash
   docker compose ps
   ```
   Pastikan `quizapp-api` berstatus `Up (healthy)` dan `quizapp-nginx` berstatus `Up`.

2. **Cek endpoint Health Check API (Port `1736`):**
   ```bash
   curl http://localhost:1736/quiz/api/health
   ```
   Atau melalui UI Proxy (Port `3388`):
   ```bash
   curl http://localhost:3388/quiz/api/health
   ```

3. **Akses Aplikasi:**
   * **Game Siswa (iPad 1 / Mobile / Desktop):** `http://<IP-SERVER>:3388/quiz/`
   * **Dashboard Admin:** `http://<IP-SERVER>:3388/quiz/admin/`
   * **Direct API Endpoint:** `http://<IP-SERVER>:1736/quiz/api/*`

> **Catatan iPad 1 (Safari iOS 5.1.1):** Pastikan mengakses melalui **`http://<IP-SERVER>:3388/quiz/`** (bukan `https://`) di jaringan lokal/sekolah agar tidak terblokir protokol TLS 1.2/1.3.

---

## 5. Persistensi Data & Backup SQLite

Database SQLite (`quiz.db`), kunci token (`token.key`), dan gambar soal hasil kompresi tersimpan pada Docker named volumes:
* `quizapp_data` → `/app/Data`
* `quizapp_uploads` → `/app/wwwroot/uploads`

### Backup Database & Gambar
```bash
# Backup SQLite secara aman ke folder lokal ./backups
mkdir -p backups
docker cp quizapp-api:/app/Data/quiz.db "./backups/quiz_$(date +%Y%m%d_%H%M%S).db"

# Backup seluruh gambar soal
docker run --rm -v quizapp_quizapp_uploads:/src -v "$(pwd)/backups":/dst alpine \
  tar -czf "/dst/uploads_$(date +%Y%m%d_%H%M%S).tar.gz" -C /src .
```

---

## 6. Pembaruan Aplikasi & Troubleshooting

### Update Kode & Rebuild Tanpa Menghapus Data
```bash
docker compose up -d --build --force-recreate
```
Data di volume `quizapp_data` dan `quizapp_uploads` tetap aman selama Anda **tidak** menjalankan `docker compose down -v`.

### Melihat Log Aplikasi
```bash
docker compose logs -f quizapp
docker compose logs -f nginx
```

### Menghentikan Layanan
```bash
docker compose down
```
