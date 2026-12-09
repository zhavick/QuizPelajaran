# Panduan Deployment Docker — Game Quiz Edukasi (SD – SMA)

Dokumen ini menjelaskan cara membangun, menjalankan, mem-backup, dan memelihara aplikasi **Game Quiz Edukasi (.NET 8 Minimal API + PostgreSQL 16)** menggunakan **Docker** dan **Docker Compose**.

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
| [docker-compose.yml](../docker-compose.yml) | Menjalankan 3 kontainer: `postgres` (PostgreSQL 16 Alpine), `quizapp` (API port `1736`), dan `nginx` (UI port `3388`) dengan persistent volumes. |
| [Deployment/nginx.conf](./nginx.conf) | Konfigurasi Nginx HTTP Port `3388` yang meneruskan `/quiz/`, `/duel/`, `/quiz/admin/`, `/uploads/`, serta **WebSocket SignalR** `/quiz/hubs/` (`Upgrade` & `Connection "upgrade"`) ke `quizapp:1736` (limit upload `55M` untuk ZIP gambar). |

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
QUIZ_PG_DB=quizapp
QUIZ_PG_USER=quizapp
QUIZ_PG_PASSWORD=PasswordPostgresKuat2026
QUIZ_PG_PORT=5433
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
   * **Game Siswa & Ilmu Umum (iPad 1 / Mobile / Desktop):** `http://<IP-SERVER>:3388/quiz/`
   * **Arena Duel Otak & PWA (Modern Web — Khusus `UMUM`):** `http://<IP-SERVER>:3388/duel/`
   * **SignalR Real-Time WebSocket Hub:** `ws://<IP-SERVER>:3388/quiz/hubs/duel`
   * **Dashboard Admin (7 Modul Terpadu):** `http://<IP-SERVER>:3388/quiz/admin/`
   * **Direct API Endpoint:** `http://<IP-SERVER>:1736/quiz/api/*`

4. **Verifikasi Cepat Arena Duel Otak & WebSocket:**
   ```bash
   # Cek PWA Arena Duel Otak melalui Nginx Port 3388
   curl -I http://localhost:3388/duel/
   curl http://localhost:3388/duel/manifest.json

   # Cek Database PostgreSQL 16 (18 tabel termasuk 8 tabel Gamifikasi Duel Otak)
   docker exec quizapp-postgres psql -U quizapp -d quizapp -c "\dt"
   ```

> **Catatan iPad 1 (Safari iOS 5.1.1):** Pastikan mengakses melalui **`http://<IP-SERVER>:3388/quiz/`** (bukan `https://`) di jaringan lokal/sekolah agar tidak terblokir protokol TLS 1.2/1.3. Halaman `/duel/` terpisah 100% dari `/quiz/` sehingga siswa sekolah (`SD`/`SMP`/`SMA`) tetap fokus belajar.

---

## 5. Persistensi Data & Backup PostgreSQL

Database **PostgreSQL 16**, kunci token (`token.key`), dan gambar soal hasil kompresi tersimpan pada Docker named volumes:
* `quizapp_pgdata` → `/var/lib/postgresql/data` (Database PostgreSQL 16)
* `quizapp_data` → `/app/Data` (`token.key`)
* `quizapp_uploads` → `/app/wwwroot/uploads`

### Backup Database PostgreSQL & Gambar
```bash
# Backup PostgreSQL secara aman ke folder lokal ./backups
mkdir -p backups
docker exec quizapp-postgres pg_dump -U quizapp -d quizapp > "./backups/quizapp_$(date +%Y%m%d_%H%M%S).sql"

# Restore PostgreSQL dari file SQL backup
# cat ./backups/quizapp_YYYYMMDD_HHMMSS.sql | docker exec -i quizapp-postgres psql -U quizapp -d quizapp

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
