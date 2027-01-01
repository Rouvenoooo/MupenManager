# MupenManager

A Windows desktop launcher and all-in-one TAS (Tool-Assisted Speedrun) suite built around **Mupen64** (stable and nightly repacks), Lua scripting, and external TAS tools like STROOP, tailored mainly for Super Mario 64 and ROM hacks.

---

## Warning / Disclaimer

**This project was entirely vibecoded with AI.**  
**Note: While most or all features should work as intended, not every single edge case has been 100% tested yet.**  

Because of the AI-generated codebase, things can still behave unexpectedly depending on your setup. Use it at your own risk and always keep manual backups of your `.m64` movies and savestates before modifying or replaying files.

---

## Features

### Library, ROMs & Integrated TAS File Explorer
- **ROM Library:** Add individual ROMs or scan folders without moving your files (only file paths are stored).
- **Cover Art & Verification:** Automatic cover downloads, SHA-256 hash computation, and one-click/double-click game launching.
- **BPS Patcher:** Apply `.bps` patches onto a copy of a ROM without modifying your original base ROM.
- **Integrated TAS File Explorer (`Files`):** Browse your manager folders directly inside the app with `Copy`, `Cut`, `Paste`, `Duplicate`, `Rename`, and `Delete` actions.
- **Interactive Onboarding Walkthrough (`?`):** Guided callout-bubble tutorial explaining every tab and workflow, accessible anytime via the `?` button in the header.

### Emulator, Multi-Instance & Tooling Setup
- **Mupen64 Downloader & Host Manager:** Download and update Mupen64 stable or nightly x64 repacks directly from `https://mupen64.com`, switch active hosts, and manage `config.ini` / `config.json` layouts.
- **Multi-Instance Manager & Window Tiling (`Instances`):** Save and launch multiple Mupen64 instances at once (`Launch all`), each with its own ROM and Lua scripts, and arrange all running Mupen64 windows automatically (`Grid`, `Side by side`, `Stacked`, `Cascade`).
- **STROOP & Lua Integration:** Launch STROOP alongside Mupen64 and manage active Lua scripts.

### M64 Movies, Savestates & Backups
- **Header-Based ROM Matching:** Reads the `.m64` header (ROM name and CRC32) to automatically match movies to the right ROM in your library.
- **Double-Click Launching & Auto-Fast-Forward:** Double-click any `.m64` movie or savestate to launch it directly in Mupen64, toggle Read-Only mode, or automatically fast-forward to a target frame on startup.
- **M64 Header Editor:** Edit author name, description, and rerecord count directly from the launcher.
- **Automatic Sorting & 2-Minute Recording Autosave:** Separates `.m64` movies and savestates into dedicated folders, creates timestamped `.m64` snapshots in `Backups\`, and rotates periodic Lua autosaves into a dedicated `Autosaves\` folder while recording.

-### 720p60 MP4 Video Export & N64 Input Display
- **Automatic UtVideo Codec Fix (`ULY0`):** Automatically configures `ULY0` (UtVideo YUV420 BT.601 VCM) in Mupen64's config before capture to prevent `--avi` crashes.
- **One-Click 720p60 MP4 Export & Auto-Watch Encoder:** Encodes recordings into `720p60.mp4` (`libx264`, CRF 18, Lanczos scaling) via FFmpeg, including an optional background folder watcher that automatically encodes new `.avi` captures as soon as Mupen64 finishes recording.
- **Optional N64 Input Display Overlay:** Burn an on-screen N64 controller overlay (analog stick circle with `X/Y`    values, active buttons, frame counter, and rerecord count) directly into exported videos.

-### Video Capture Requirement
> **Note:** To use the built-in `--avi` / 720p60 MP4 Video Capture without Mupen64 crashing, make sure to install the **64-bit UtVideo Codec Suite** (`UtVideo YUV420 BT.601 VCM` / `ULY0`) first (`utvideo-23.2.0-win.exe`):  
> https://github.com/umezawatakeshi/utvideo/releases

### Built-in SM64 TAS Bruteforcer & Trick Presets
- **Evolutionary Input Search & Trick Presets:** Generates Lua bruteforce scripts for Mupen64 with 1-click SM64 presets (**Sign-Dive Speed-Chain**, **BLJ Rhythm Optimizer**, **Longjump / Run-Up Optimizer**, and **Loading Screen RNG Finder `0x8038EEE0`**), or custom optimization for **Max Horizontal Speed (`hSpeed`)**, **Max Height (`yPos`)**, and **Target Coordinates (`X, Y, Z`)**.
- **Custom Frame Windows & Filters:** Configure `FROM_FRAME` and `TO_FRAME`, attempts per step, allowed buttons (`A`, `B`, `Z` plus analog stick), an **Anti-Bonk filter**, and **Auto-Chaining**.
- **Live Status & Replay Injection:** Tracks attempts, best values, and saved chains live in the launcher, and injects the winning input chain back into your `.m64` (creating a backup first).

### M64 Part-Replacer / Splicer, Input Editor & Visual Trajectory Diff
- **Movie Splicing:** Extract a specific frame range from a donor `.m64` and insert it into your current `.m64` at a chosen start frame, automatically recalculating header frame counts (`0x18`), VI counts (`0x0C`), and file sizes.
- **Frame-by-Frame Input Editor:** Table-based `.m64` input editor to inspect and edit stick coordinates, toggle controller buttons, or insert and delete individual frames.
- **Live SM64 RAM HUD, Ghost & 2D Trajectory Diff:** Displays `hSpeed`, `ySpeed`, `X/Y/Z` coordinates, facing yaw, and action IDs live in Mupen64 (with custom ROM hack address profiles), alongside a 2D `X/Z` trajectory visualizer and frame-difference comparison between two `.m64` runs.

---

## Setup & Usage

1. Download the latest `.zip` archive from the **Releases** page (or build from source).
2. Extract and run `MupenManager.exe` (Windows x64 with .NET Desktop Runtime).
3. Click the `?` button in the top right for a quick walkthrough, install Mupen64 in **Emulator download**, add your ROMs in **Library**, and load your `.m64` movies or savestates.
