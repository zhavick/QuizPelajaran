# Panduan Deployment — Game Quiz Edukasi (Linux ARM64 + Nginx HTTP)

## 1. Menjalankan Secara Lokal (Pengembangan)
```bash
cd src/QuizApp.Api
dotnet run --urls http://0.0.0.0:1736
```
* **Game Client (iPad 1 / Mobile / Desktop):** `http://<IP-SERVER>:1736/quiz/` (atau `http://<IP-SERVER>:3388/quiz/` melalui Nginx)
* **Dashboard Admin:** `http://<IP-SERVER>:1736/quiz/admin/` (Password default: `admin123`, ubah di `appsettings.json` pada `QuizApp:AdminPassword`).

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

## 4. Konfigurasi Nginx HTTP (Port 80 — Aman untuk iPad 1 iOS 5.1.1)
```bash
sudo cp src/deploy/nginx-quizapp.conf /etc/nginx/sites-available/quizapp
sudo ln -sf /etc/nginx/sites-available/quizapp /etc/nginx/sites-enabled/quizapp
sudo nginx -t && sudo systemctl reload nginx
```
Akses dari Safari iPad 1 melalui `http://<IP-atau-Domain-Server>/quiz/`.
