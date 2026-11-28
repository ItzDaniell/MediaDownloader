<div align="center">

<img src="./public/logo.png" alt="MediaDownloader Logo" width="120" height="120" />

# MediaDownloader

**A modern, fast, and lightweight desktop application for extracting audio and video from YouTube and X (Twitter).**

[![Release](https://img.shields.io/badge/version-1.0.0-10b981.svg)](https://github.com)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Tauri 2](https://img.shields.io/badge/Tauri-2.0-24c8db.svg)](https://tauri.app/)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512bd4.svg)](https://dotnet.microsoft.com/)
[![React 19](https://img.shields.io/badge/React-19.0-61dafb.svg)](https://react.dev/)

[Features](#key-features) •
[Architecture](#architecture) •
[Tech Stack](#tech-stack) •
[Development](#local-development) •
[API Reference](#backend-api-reference) •
[License](#license)

---

</div>

## About MediaDownloader

**MediaDownloader** is a desktop media extraction utility engineered for speed, reliability, and a distraction-free user experience. Built on a hybrid **Tauri 2.0 + .NET 8 Sidecar + React 19** architecture, it pairs a lightweight native shell with a dedicated local `.NET 8` extraction engine powered by `yt-dlp` and `FFmpeg`.

Everything runs **100% locally** on your machine without third-party web converters, ads, or external tracking services.

---

## Key Features

### Multi-Platform Extraction
- Native support for **YouTube** (standard videos and Shorts) and **X (Twitter)**.
- Automatic URL sanitization (strips playlist and tracking query parameters) and real-time platform detection.
- Automatic fallback stream resolution for X/Twitter media.

### High-Compatibility Formats
- **MP3 Audio**: High-fidelity `192 kbps` audio extraction powered by FFmpeg.
- **MP4 Video**: Universal `H.264 (avc1)` + `AAC (m4a)` streams for seamless playback across all devices and editors.

### Real-Time Progress & Live Phase Tracking
- Streams live percentage, transfer speed, ETA, and processing stages (*metadata analysis*, *quality selection*, *transfer*, *FFmpeg conversion*) via **Server-Sent Events (SSE)** with automatic polling fallback.
- Support for instant mid-download cancellation with clean child-process termination.

### Zero-Configuration Tooling
- Automatically detects system installations or downloads portable binaries of `yt-dlp` and `FFmpeg` into `%LOCALAPPDATA%\MediaDownloader`.
- Parent-process PID watchdog guarantees the `.NET 8` sidecar terminates cleanly whenever the desktop window closes.

### Design & Usability
- **Obsidian Dark** and **Alabaster Light** themes with persistent preference storage.
- Modular Shadcn-style UI components paired with smooth **Motion** animations.
- Native OS folder picker (`@tauri-apps/plugin-dialog`), one-click clipboard paste, and direct File Explorer integration.

---

## Architecture

MediaDownloader follows the **Tauri 2.0 Sidecar** pattern:

```text
React 19 + Tailwind CSS 4 (WebView UI)
   ├── Tauri IPC ──> Tauri 2.0 Host (Rust Native Window, Dialogs, Explorer, Lifecycle)
   └── HTTP / SSE ─> .NET 8 Minimal API Sidecar (Self-Contained Single-File Engine)
                        ├── yt-dlp (Media Extraction)
                        └── FFmpeg (Audio/Video Transcoding & Muxing)
```

---

## Tech Stack

| Layer | Technologies |
| :--- | :--- |
| **Desktop Shell** | Tauri 2.0 (Rust, Edition 2024) |
| **Core Engine** | .NET 8 Minimal API (Self-Contained Single-File Sidecar) |
| **Media Tooling** | `yt-dlp`, `FFmpeg` (auto-managed portable binaries) |
| **Frontend** | React 19, TypeScript |
| **Styling & UI** | Tailwind CSS 4, Shadcn-style primitives, CVA, Lucide Icons |
| **Animations** | Framer Motion |
| **Build Tooling** | Vite 8, pnpm |

---

## Local Development

### Prerequisites

1. **Node.js**: Version 20 or higher.
2. **pnpm**: Package manager (`npm install -g pnpm`).
3. **Rust & Build Tools**: Rust toolchain (`rustup`) and C++ Build Tools for Windows (Visual Studio Build Tools).
4. **.NET 8 SDK**: Required to compile the local extraction engine.

> End users installing the packaged `.exe` or `.msi` release do not need Node.js, Rust, .NET, `yt-dlp`, or `FFmpeg` pre-installed.

### Installation Steps

1. **Clone the repository:**
   ```bash
   git clone https://github.com/YOUR_USERNAME/MediaDownloader.git
   cd MediaDownloader
   ```

2. **Install frontend dependencies:**
   ```bash
   pnpm install
   ```

3. **Build the .NET 8 sidecar (required on first setup or after backend changes):**
   ```bash
   pnpm build:backend
   ```

4. **Run in development mode:**
   ```bash
   pnpm tauri dev
   ```

5. **Build production installers (`.exe` NSIS and `.msi`):**
   ```bash
   pnpm build:release
   ```
   Compiled installers are generated in `src-tauri/target/release/bundle/`.

---

## Backend API Reference

The embedded `.NET 8` sidecar listens on `http://127.0.0.1:5123` (configurable via the `PORT` environment variable):

| Method | Endpoint | Description |
| :--- | :--- | :--- |
| `GET` | `/health` | Health check and engine version |
| `GET` | `/api/default-path` | Returns the default download directory (`Downloads/MediaDownloader`) |
| `GET` | `/api/tools/status` | Reports status, version, and path of `yt-dlp` and `FFmpeg` |
| `POST` | `/api/tools/ensure` | Verifies and downloads portable `yt-dlp` and `FFmpeg` if missing |
| `POST` | `/api/validate-url` | Validates URL, detects platform (`YouTube` / `X`), and cleans parameters |
| `POST` | `/api/download/start` | Starts a background download job and returns its `jobId` |
| `GET` | `/api/download/{jobId}/progress` | Streams live progress updates via Server-Sent Events (SSE) |
| `GET` | `/api/download/{jobId}/status` | Returns the latest status snapshot for a download job |
| `POST` | `/api/download/{jobId}/cancel` | Cancels an active download and terminates its process tree |

---

## Privacy

MediaDownloader operates strictly on the user's machine:
- Zero telemetry, analytics, or personal data collection.
- No accounts or third-party cloud conversion servers required.
- All downloaded files and portable binaries remain local to your system.

---

## License

Distributed under the **MIT License**. See the [LICENSE](LICENSE) file for more information.
