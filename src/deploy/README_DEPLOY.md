# Panduan Deployment — Game Quiz Edukasi & Arena Duel Otak (Linux ARM64 + Nginx HTTP)

> **Rekomendasi Produksi:** Untuk deployment berbasis kontainer lengkap dengan **PostgreSQL 16 (18 tabel)**, **API .NET 8 + SignalR**, dan **Nginx WebSocket Proxy (Port `3388`)**, gunakan panduan [Deployment/DEPLOY_DOCKER.md](../../Deployment/DEPLOY_DOCKER.md) (`docker compose up -d --build`).

## 1. Menjalankan Secara Lokal (Pengembangan)
```bash
cd src/QuizApp.Api
dotnet run --urls http://0.0.0.0:1736
```
*(Secara default memakai fallback SQLite lokal; atur environment variable `DATABASE_URL` atau `QuizApp__ConnectionString` untuk terhubung ke PostgreSQL 16.)*

* **Game Client Siswa & Ilmu Umum (iPad 1 / Mobile / Desktop):** `http://<IP-SERVER>:1736/quiz/` *(atau port `3388` via Nginx)*
* **Arena Duel Otak & PWA (Modern Web — Khusus `UMUM`):** `http://<IP-SERVER>:1736/duel/` *(atau port `3388` via Nginx)*
* **SignalR Real-Time WebSocket Hub:** `ws://<IP-SERVER>:1736/quiz/hubs/duel` *(atau port `3388` via Nginx)*
* **Dashboard Admin (7 Modul):** `http://<IP-SERVER>:1736/quiz/admin/` *(Login wajib **Username** default `admin` + **Password** default `admin123`, ubah via Dashboard Admin atau `appsettings.json` pada `QuizApp:AdminUsername` & `QuizApp:AdminPassword`)*.

## 2. Publish untuk Server Linux ARM64
```bash
chmod +x src/deploy/publish-arm64.sh
./src/deploy/publish-arm64.sh
```
Salin isi folder `src/deploy/publish-linux-arm64/` ke `/opt/quizapp` pada server Linux ARM64:
```bash
sudo mkdir -p /opt/quizapp/Data /opt/quizapp/wwwroot/uploads
sudo chown -R www-data:www-data /opt/quizapp
```

## 3. Aktivasi Service `systemd`
```bash
sudo cp src/deploy/quizapp.service /etc/systemd/system/quizapp.service
sudo systemctl daemon-reload
sudo systemctl enable --now quizapp
sudo systemctl status quizapp
```

## 4. Konfigurasi Nginx HTTP + WebSocket (Aman untuk iPad 1 iOS 5.1.1 & SignalR `/duel/`)
Gunakan [Deployment/nginx.conf](../../Deployment/nginx.conf) (sudah mencakup routing `/quiz/`, `/duel/`, `/quiz/admin/`, `/uploads/`, serta header WebSocket `Upgrade` / `Connection "upgrade"` untuk `/quiz/hubs/`):
```bash
sudo cp Deployment/nginx.conf /etc/nginx/sites-available/quizapp
sudo ln -sf /etc/nginx/sites-available/quizapp /etc/nginx/sites-enabled/quizapp
sudo nginx -t && sudo systemctl reload nginx
```
Akses dari Safari iPad 1 melalui `http://<IP-atau-Domain-Server>:3388/quiz/` dan Arena Duel Otak melalui `http://<IP-atau-Domain-Server>:3388/duel/`.
