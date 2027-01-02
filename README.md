# MupenManager

A Windows desktop launcher and all-in-one TAS (Tool-Assisted Speedrun) suite built around **Mupen64** (stable and nightly repacks), SM64LuaRedux, STROOP, and the wider Super Mario 64 TAS toolchain.

Built with C# / .NET 10 WinForms (x64), no third-party packages.

![Platform](https://img.shields.io/badge/platform-Windows%20x64-0078D6)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![Version](https://img.shields.io/badge/version-0.8.3-brightgreen)
![Status](https://img.shields.io/badge/status-active-success)

---

## Disclaimer

> [!WARNING]
> **This project was entirely vibecoded with AI.**
> Most features work as intended, but not every edge case has been tested yet. Things may behave unexpectedly depending on your setup. Use at your own risk and keep manual backups of your `.m64` movies and savestates before modifying or replaying files.
>
> **No ROMs or game data are included.** You must supply your own legally dumped ROMs. Nintendo, Super Mario 64, and the Nintendo 64 are trademarks of their respective owners; this project is not affiliated with or endorsed by them.

---

## Features

### Library, ROMs & File Explorer

- **ROM Library** — add individual ROMs or scan folders without moving your files; only file paths are stored.
- **Cover Art & Verification** — automatic cover matching (89-cover bundled SM64 hack pack, custom covers, sidecar PNGs, libretro fallback), SHA-256 hash computation, and double-click game launching.
- **BPS Patcher** — apply `.bps` patches onto a copy of a ROM without modifying your original base ROM.
- **Integrated TAS File Explorer (`Files`)** — browse manager folders in-app with Copy, Cut, Paste, Duplicate, Rename and Delete; deleted items are moved to `Backups\Deleted\<timestamp>\`.
- **Interactive Onboarding (`?`)** — guided 10-step callout tour explaining every tab and workflow, restartable anytime via the `?` button in the header.

### Emulator, Multi-Instance & Tooling

- **Mupen64 Downloader & Host Manager** — download or update Mupen64 stable/nightly x64 repacks from `https://mupen64.com`, switch active hosts, and manage `config.ini` / `config.json` host layouts.
- **Multi-Instance Manager & Window Tiling (`Instances`)** — save launch presets (ROM and Lua scripts per instance), launch one or all instances (`Launch all`), and tile running Mupen64 windows (`Grid`, `Side by side`, `Stacked`, `Cascade`).
- **STROOP & Lua Integration** — start STROOP alongside Mupen64, manage a `Luas\` script library with inline editor, and pass multiple Lua scripts to Mupen (`a.lua;b.lua;...`).
- **Video Capture & Codec Setup** — 64-bit VfW codec picker from the registry, one-click UtVideo installer, `avi.cfg` / `config.json` prep, and a hotkey editor for frame advance, savestate slots, fast-forward and movie Read-Only.
- **Tool Downloads (`Tools`)** — direct downloads for BPS Patcher, STROOP Refactor, WAFEL, Camera Scripts, Bruteforce Scripts, Bruteforce GUI and the Mupen64 website.

### M64 Movies, Savestates & Backups

- **Header-Based ROM Matching** — reads ROM name and CRC32 from the `.m64` header to automatically match movies to the right ROM in your library.
- **Double-Click Launching & Auto-Fast-Forward** — launch any `.m64` or savestate directly, toggle Read-Only mode, or automatically fast-forward to a target frame on startup.
- **M64 Header Editor** — edit author, description and rerecord count directly from the launcher.
- **Savestate Linking & Sorting** — matches savestates to movies by name, copies linked states next to the movie for the session, and sweeps them back afterwards.
- **Autosaves & Backups** - rotates up to five timestamped Lua autosaves into `Autosaves\<MovieName>\` while recording, and snapshots `.m64` files to `Backups\<MovieName>\` on edits, header saves, replays, splices and overwrites.
- **Live Rerecord Overlay** - while a movie plays in Read-Only mode, a floating always-on-top panel offers `Ab hier rerecorden (Backup + Savestate)` or global `F9`. The script backs up the movie to `Backups\<Movie>_before_rerecord_f<Frame>_<Timestamp>.m64`, saves `Savestates\<Movie>_rerecord_f<Frame>.st`, switches to recording from that frame onward with all earlier frames preserved, resets speed to normal and pauses. The panel confirms the exact frame and hides the button.

### 720p60 MP4 Video Export & Input Display

- **Automatic UtVideo Prep (`ULY0`)** — writes `ULY0` into `avi.cfg` and sets `frontend.encoder_type = 0` in the active host config before capture so `--avi` starts cleanly.
- **One-Click MP4 Export** — records through Mupen64's built-in AVI capture to `Videos\.capture\`, then encodes with FFmpeg to `Videos\<movie>.mp4`:
  - `Source (config CRF / preset)`
  - `720p60 (Standard / Discord)` — Lanczos scale to 720p at 60 fps, `libx264`, CRF 18, AAC 192k, `faststart`.
  - Linked savestates are copied next to the movie before capture so the export starts from the movie's savestate.
- **Auto-Watch & Encode** — optional background watcher that converts new manual `.avi` recordings to `Videos\<name>_720p60.mp4` as soon as Mupen finishes writing them.
- **Optional N64 Input Display & Frame-Counter** — compact bottom-left HUD burned into exported videos: analog stick circle with `X/Y` values, lit A/B/Z/Start/L/R/C shapes, frame counter and rerecord count.

> [!IMPORTANT]
> **Video capture requires the 64-bit UtVideo Codec Suite** (`UtVideo YUV420 BT.601 VCM` / `ULY0`). Install it first, or use `Install UtVideo Codec (x64)` in the app:  
> https://github.com/umezawatakeshi/utvideo/releases
>
> FFmpeg is resolved from `Tools\ffmpeg`, then `PATH`, and downloaded automatically from BtbN FFmpeg-Builds when missing.

### Built-in SM64 Bruteforcer & Trick Presets

- **Evolutionary Input Search & Trick Presets** — generates Lua bruteforce scripts for Mupen64 with one-click SM64 presets:
  - **Sign-Dive Speed-Chain**
  - **BLJ Rhythm Optimizer**
  - **Longjump / Run-Up Optimizer**
  - **Loading-Screen RNG Finder (`0x8038EEE0`)**
- **Custom Objectives** — Max Horizontal Speed (`hSpeed`), Max Height (`yPos`), Min 3D Distance to `X/Y/Z`, Reach Target RNG Index (`0..65113`), Max Longjump Distance and Max Negative `hSpeed`.
- **Frame Windows & Filters** — `FROM_FRAME` / `TO_FRAME`, attempts per step, allowed buttons (A, B, Z plus analog stick), anti-bonk filter and auto-chaining.
- **Live Status & Replay Injection** — polls attempts, best values and saved chains live into the launcher, and can inject the winning input chain back into your `.m64` (backup first).

### Splicer, Input Editor, TAS HUD & Trajectory Diff

- **M64 Part-Replacer / Splicer** — extract a frame range from a donor `.m64` and insert it into your movie at a chosen frame, recalculating header frame counts (`0x18`), VI counts (`0x0C`) and file size. Includes a **2D Run Diff (X/Z)** canvas comparing two `.xyz` trajectories.
- **Frame-by-Frame Input Editor** - table-based `.m64` editor for stick coordinates and all 14 buttons, with insert/delete frames and `Save as new .m64` (the source movie is never modified). Right-click a frame row and choose `Ab diesem Frame weiter-rerecorden` to fast-forward to exactly that frame and run the same backup, savestate and continue-recording transition without deleting earlier frames.
- **Live SM64 RAM HUD, Ghost & 2D Trajectory** — displays `hSpeed`, `ySpeed`, `X/Y/Z`, facing yaw, action ID and RNG with per-ROM RAM profiles (vanilla SM64 US by default), records `.xyz` ghost tracks, compares against a ghost, and plots 2D `X/Z` trajectories.

### Look & Feel

- Five themes: Midnight, Emerald, Plum, Sunset, Daylight.
- Per-monitor DPI aware, custom title bar with embedded logo.
- Interactive onboarding tour on first start.

---

## Requirements

- Windows 10/11 x64
- .NET 10 Desktop Runtime (x64)
- Mupen64 stable or nightly x64 repack (downloadable from within the app)
- 64-bit UtVideo Codec Suite for AVI/MP4 capture
- FFmpeg (auto-downloaded if missing)
- Optional: STROOP 0.6.4, SM64LuaRedux (bundled with the Mupen64 repack)

## Getting Started

1. Download the latest release from the **Releases** page (or build from source).
2. Extract the archive and run `MupenManager.exe`.
3. Follow the on-screen tour (`?` restarts it at any time).
4. In **Emulator Download**, install or import Mupen64 stable/nightly and STROOP.
5. In **Library**, add your ROMs and apply `.bps` patches if needed.
6. In **M64S**, double-click a movie to launch it, or use **Export as MP4** for video.
7. For video export, install the 64-bit UtVideo codec first if you have not already.

## Build from Source

Requirements: .NET 10 SDK, Windows x64.

```powershell
.\build.ps1
```

or:

```powershell
dotnet build src\MupenManager\MupenManager.csproj -c Release
dotnet publish src\MupenManager\MupenManager.csproj -c Release -o MupenManager
```

`build.ps1` publishes to `MupenManager\`.

## Command Line

```
MupenManager.exe [--root <dir>] [--import <repack folder>]
```

- `--root <dir>` — override the manager root folder (default: folder containing `MupenManager.exe`; `MUPENMANAGER_ROOT` is also read).
- `--import <repack folder>` — copy a Mupen64 repack into the manager root without touching the source, then scan the configured ROM directory.

## Folder Layout (runtime root)

```
MupenManager\
  MupenManager.exe, MupenManager.dll, ...
  Config\manager.json          manager settings
  Config\ram_profiles.json     per-ROM RAM address presets (TAS HUD)
  Games\<id>\                  game.json, cover.png
  Covers\pack\                 89 bundled SM64 hack covers + catalog.json
  Covers\custom\               optional local covers
  Emulator\Mupen64\stable\     Mupen64 stable host
  Emulator\Mupen64\nightly\    Mupen64 nightly host
  Emulator\STROOP\             STROOP 0.6.4
  Tools\<name>\                downloaded tools (BPS patcher, WAFEL, ffmpeg, ...)
  GameData\<id>\               per-game profiles, patches, scripts, docs
  M64s\ (or Movies\)           .m64 movies
  Savestates\                  .st / .savestate files
  Autosaves\<MovieName>\       autosave_1.st .. autosave_5.st
  Luas\                        Lua scripts, generated bruteforce/replay scripts, trajectories
  Videos\                      exported .mp4 files; Videos\.capture\ temporary AVI captures
  Backups\                     timestamped movie, config, savestate and deleted-file backups
  mario_pos.txt                current Mario X/Y/Z written by the TAS HUD
```

## Notes & Known Limits

- The project is AI-assisted and not every edge case has been tested. Keep backups of movies and savestates before editing or replaying.
- Video capture needs the 64-bit UtVideo codec installed. If Mupen writes nothing, check `Emulator\Mupen64\stable\logs\mupen-*.log` and Mupen's TAS Video settings.
- The `.m64` format stores inputs only; the 2D trajectory diff needs a recorded `.xyz` track (`Luas\<MovieName>_track.xyz`).
- Trick presets choose search heuristics only — tune window/attempts and verify the best frame in-game before replaying into a movie.
- Multi-instance launches share `%LOCALAPPDATA%\mupen64-rr-lua\config.json` and the host working directory; use distinct ROMs/Lua scripts/movies per instance.
- `mario_pos.txt` is written by the TAS HUD; the Bruteforcer reads its last value, so run the HUD at least once.
- The hotkey editor targets modern `%LOCALAPPDATA%\mupen64-rr-lua\config.json` hosts only.

## Credits

- [Mupen64](https://mupen64.com/) TAS repack / Mupen64-rr-lua
- SM64LuaRedux for the in-game Lua TAS overlay
- STROOP for the SM64 TAS tooling
- UtVideo Codec Suite (umezawatakeshi)
- FFmpeg (BtbN builds)
- libretro thumbnails for the online cover fallback
