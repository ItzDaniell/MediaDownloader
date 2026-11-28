$ErrorActionPreference = "Stop"

Write-Host "=================================================" -ForegroundColor Cyan
Write-Host "  MediaDownloader - Compilacion de Produccion" -ForegroundColor Cyan
Write-Host "=================================================" -ForegroundColor Cyan

# 1. Compilar y copiar sidecar .NET
& "$PSScriptRoot\build-backend.ps1"

# 2. Compilar Frontend + Host Tauri 2.0 + Instaladores
Write-Host "`n==> Compilando Tauri 2.0 (Frontend React + Host Rust + Instaladores)..." -ForegroundColor Cyan
pnpm tauri build

Write-Host "`n==> Compilacion completada con exito!" -ForegroundColor Green
Write-Host "    Instaladores y binario final en: src-tauri\target\release\bundle\" -ForegroundColor Yellow
