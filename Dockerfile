# ==============================================================================
# Multi-Stage Dockerfile — Game Quiz Edukasi (SD - SMA)
# Mendukung linux/arm64 (Raspberry Pi / Apple Silicon / ARM VPS) & linux/amd64
# ==============================================================================

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Salin csproj & restore lebih dulu untuk memanfaatkan Docker layer cache
COPY src/QuizApp.Api/QuizApp.Api.csproj src/QuizApp.Api/
RUN dotnet restore src/QuizApp.Api/QuizApp.Api.csproj

# Salin seluruh kode sumber & publish dalam mode Release
COPY src/QuizApp.Api/ src/QuizApp.Api/
RUN dotnet publish src/QuizApp.Api/QuizApp.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# ==============================================================================
# Runtime Stage (Ringan)
# ==============================================================================
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Pastikan folder persistensi Data (SQLite) & uploads tersedia
RUN mkdir -p /app/Data /app/wwwroot/uploads

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:1736
ENV ASPNETCORE_ENVIRONMENT=Production
ENV QuizApp__DatabasePath=/app/Data/quiz.db
ENV QuizApp__TokenKeyPath=/app/Data/token.key

EXPOSE 1736

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
  CMD bash -c "exec 3<>/dev/tcp/127.0.0.1/1736 && echo -e 'GET /quiz/api/health HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n' >&3 && grep -q '200 OK' <&3" || exit 1

ENTRYPOINT ["dotnet", "QuizApp.Api.dll"]
