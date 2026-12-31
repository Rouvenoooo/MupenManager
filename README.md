# MupenManager

A Windows desktop launcher and TAS (Tool-Assisted Speedrun) toolkit built around **Mupen64** (stable and nightly repacks), Lua scripting, and external TAS tools like STROOP, tailored mainly for Super Mario 64 and ROM hacks.

---

## Warning / Disclaimer

**This project was entirely vibecoded with AI.**  
**Note: The UI is currently a bit buggy / rough around the edges, but all core features work as intended.**  

Because of the AI-generated codebase, things can look messy or behave unexpectedly depending on your setup. Use it at your own risk and always keep manual backups of your `.m64` movies and savestates before modifying or replaying files.

---

## Features

### Library & ROM Management
- **ROM Library:** Add individual ROMs or scan folders without moving your files (only file paths are stored).
- **Cover Art & Verification:** Automatic cover downloads, SHA-256 hash computation, and one-click/double-click game launching.
- **BPS Patcher:** Apply `.bps` patches onto a copy of a ROM without modifying your original base ROM.

### Emulator & Tooling Setup
- **Mupen64 Downloader & Host Manager:** Download and update Mupen64 stable or nightly x64 repacks directly from `https://mupen64.com`, switch active hosts, and manage `config.ini` layouts.
- **STROOP & Lua Integration:** Launch STROOP alongside Mupen64 and manage active Lua scripts.

### M64 Movies, Savestates & Backups
- **Header-Based ROM Matching:** Reads the `.m64` header (ROM name and CRC32) to automatically match movies to the right ROM in your library.
- **Double-Click Launching & Auto-Fast-Forward:** Double-click any `.m64` movie or savestate to launch it directly in Mupen64, toggle Read-Only mode, or automatically fast-forward to a target frame on startup.
- **M64 Header Editor:** Edit author name, description, and rerecord count directly from the launcher.
- **Automatic Sorting & 2-Minute Recording Autosave:** Separates `.m64` movies and savestates into dedicated folders, creates timestamped `.m64` snapshots in `Backups\`, and rotates periodic Lua autosaves into a dedicated `Autosaves\` folder while recording.

### Built-in SM64 TAS Bruteforcer
- **Evolutionary Input Search:** Generates Lua bruteforce scripts for Mupen64 to optimize **Max Horizontal Speed (`hSpeed`)**, **Max Height (`yPos`)**, or **Distance to Target Coordinates (`X, Y, Z`)**, including one-click coordinate import from the live RAM HUD.
- **Custom Frame Windows & Filters:** Configure `FROM_FRAME` and `TO_FRAME`, attempts per step, allowed buttons (`A`, `B`, `Z` plus analog stick), an **Anti-Bonk filter**, and **Auto-Chaining**.
- **Live Status & Replay Injection:** Tracks attempts, best values, and saved chains live in the launcher, and injects the winning input chain back into your `.m64` (creating a backup first).

### M64 Part-Replacer / Splicer & Frame Input Editor
- **Movie Splicing:** Extract a specific frame range from a donor `.m64` and insert it into your current `.m64` at a chosen start frame, automatically recalculating header frame counts (`0x18`), VI counts (`0x0C`), and file sizes.
- **Frame-by-Frame Input Editor:** Table-based `.m64` input editor to inspect and edit stick coordinates, toggle controller buttons, or insert and delete individual frames.

### Live SM64 RAM HUD & Ghost Comparison
- **On-Screen RAM Overlay:** Displays `hSpeed`, `ySpeed`, `X/Y/Z` coordinates, facing yaw, and action IDs live in Mupen64, with support for custom ROM hack RAM address profiles.
- **Comparison Ghost / Split Timer:** Compare your current run live against a reference `.m64` trajectory.

---

## Planned Features (Work in Progress)

- **Interactive Onboarding Walkthrough:** First-time guided tour with pointer callout bubbles explaining every tab and workflow.

---

## Setup & Usage

1. Download the latest `.zip` archive from the **Releases** page (or build from source).
2. Extract and run `MupenManager.exe` (Windows x64 with .NET Desktop Runtime).
3. Open the **Emulator download** tab to install Mupen64, add your ROMs in **Library**, and load your `.m64` movies or savestates.
