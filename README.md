# Yt2All

Small **ASP.NET Core** web app: paste a YouTube URL, pick **MP4** or **MP3**, download is produced **on the server** and streamed to the browser. The UI is **Blazor Server**; there is no separate API host.

## What it does

- Resolves video metadata and stream manifests via **[YoutubeExplode](https://github.com/Tyrrrz/YoutubeExplode)**.
- **MP4:** muxes separate video/audio tracks (typical for higher qualities) using **YoutubeExplode.Converter** + **FFmpeg**.
- **MP3:** downloads the best audio-only track, then transcodes to **128 or 256 kbps** CBR with FFmpeg (`libmp3lame`) in `Mp3TranscodeHelper`.
- Exposes minimal HTTP endpoints: `GET /api/video-info` and `GET /api/download` (see `DownloadApiExtensions.cs`).

## Stack

| Piece | Notes |
|--------|--------|
| .NET | Web SDK at repo root (`Yt2All.csproj` for TFM). |
| Blazor | Interactive Server, landing in `Components/Pages/Home.razor`. |
| YoutubeExplode + Converter | NuGet packages for YouTube access and MP4 mux pipeline. |
| FFmpeg | **Must be installed on the machine running `dotnet`** — not in the browser. |

## FFmpeg (required)

The process that runs the app needs a working **`ffmpeg`** binary with **LAME** for MP3 (`libmp3lame`). Most official builds include it.

**Install (examples):**

- **Windows:** [ffmpeg.org](https://ffmpeg.org/download.html) builds, [winget](https://learn.microsoft.com/en-us/windows/package-manager/winget/) (`winget install ffmpeg`), or Chocolatey. Add the folder containing `ffmpeg.exe` to `PATH`.
- **macOS:** `brew install ffmpeg`
- **Linux:** `apt install ffmpeg` (Debian/Ubuntu) or your distro’s package.

**How this repo finds FFmpeg** (`FfmpegLocator.cs`), in order:

1. `FFmpeg:Path` in `appsettings.json` (absolute path to the executable).
2. Environment variable **`FFMPEG_PATH`**.
3. `ffmpeg/ffmpeg` or `ffmpeg/bin/ffmpeg` under the app’s base directory (optional copy at publish — see conditional `ItemGroup` in `Yt2All.csproj`).
4. Otherwise the name `ffmpeg` is passed to the libraries — it must be on **`PATH`**.

If downloads fail with conversion errors, check server logs and confirm `ffmpeg -version` works in the same environment as the app.

## Run locally

```bash
dotnet run
```

Default dev URL is in `Properties/launchSettings.json` (e.g. `http://localhost:5027`).

## Repo layout

- Source at repo root: `Program.cs`, `Api/` (HTTP endpoints), `YouTube/` (manifest + DTOs), `Media/` (FFmpeg + MP3 encode), `Components/`, `wwwroot/`.
- **`README-DEV.md`** — longer Portuguese technical notes for maintainers; listed in **`.gitignore`** so it stays local unless you force-add it.

## Legal / ops

Respect YouTube’s Terms of Service and copyright. Long downloads use extended HTTP client timeouts and `DisableRequestTimeout` on the download route; hosting providers may still impose their own limits.
