#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_FILE="$SCRIPT_DIR/../QuizApp.Api/QuizApp.Api.csproj"
OUT_DIR="$SCRIPT_DIR/publish-linux-arm64"

echo "Publishing QuizApp.Api for linux-arm64..."
dotnet publish "$PROJECT_FILE" \
  -c Release \
  -r linux-arm64 \
  --self-contained false \
  -o "$OUT_DIR"

echo "Selesai! Output publish berada di: $OUT_DIR"
