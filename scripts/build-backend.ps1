$ErrorActionPreference = "Stop"

Write-Host "==> Compilando Backend .NET 8 (SingleFile Self-Contained win-x64)..." -ForegroundColor Cyan

$publishDir = "src-backend\bin\Release\net8.0\win-x64\publish"
$binariesDir = "src-tauri\binaries"
$targetBin = Join-Path $binariesDir "mediadownloader-core-x86_64-pc-windows-msvc.exe"

dotnet publish "src-backend\MediaDownloader.Core.csproj" -c Release -r win-x64 --self-contained true

if (!(Test-Path $binariesDir)) {
    New-Item -ItemType Directory -Path $binariesDir | Out-Null
}

Copy-Item -Path (Join-Path $publishDir "MediaDownloader.Core.exe") -Destination $targetBin -Force

$debugBinDir = "src-tauri\target\debug"
if (Test-Path $debugBinDir) {
    Stop-Process -Name "mediadownloader-core" -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 600
    Copy-Item -Path (Join-Path $publishDir "MediaDownloader.Core.exe") -Destination (Join-Path $debugBinDir "mediadownloader-core.exe") -Force
}

$sizeMB = [math]::Round((Get-Item $targetBin).Length / 1MB, 2)
Write-Host "==> Sidecar .NET listo: $targetBin ($sizeMB MB)" -ForegroundColor Green
