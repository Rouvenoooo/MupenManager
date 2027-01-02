namespace MupenManager.Core;

public sealed record CatalogEntry(string Id, string Title, string Summary, string Info);

/// <summary>Sidebar categories and the text shown in the info column.</summary>
public static class Catalog
{
    public static readonly IReadOnlyList<CatalogEntry> Entries = new List<CatalogEntry>
    {
        new("library", "LIBRARY",
            "One folder per game. ROMs stay where they are; only the path is stored.",
            "Games\\<id>\\game.json holds name, ROM path, version, SHA-256 and notes. " +
            "Games\\<id>\\cover.png holds the box art downloaded online from the libretro " +
            "thumbnails collection (Named_Boxarts) for the Nintendo 64.\n\n" +
            "Scan ROM folder adds every .z64/.n64/.v64 found in the configured ROM directory. " +
            "Add ROM adds a single file from anywhere. Newly found games get their cover art " +
            "downloaded automatically; Download covers checks existing games again. " +
            "The thumbnail list is cached in Covers\\thumbnails.json and refreshed weekly. " +
            "Games with no matching box art keep the initials card.\n\n" +
            "SHA-256 stores the hash in game.json and is used later to check the ROM and BPS " +
            "patches.\n\n" +
            "Launch writes the machine-specific paths into the selected Mupen config.ini, starts " +
            "mupen64.exe with the ROM and optionally starts STROOP next to it."),

        new("instances", "INSTANCES",
            "Launch several Mupen64 instances at once, each with its own ROM and Lua scripts, and arrange their windows.",
            "Each saved preset stores a label, a ROM path and one or more Lua scripts (joined with ';', the " +
            "Mupen64 1.5.0-8 start_lua separator). Script names without a path are resolved in Luas\\, the " +
            "Mupen host folder and the manager root. Launch starts mupen64.exe with --rom ROM --lua \"a;b;c\" " +
            "so every instance gets its own script set while sharing the same host installation.\n\n" +
            "Per-instance Lua requires the modern single-folder host. Legacy plugin-folder hosts can start " +
            "additional ROMs without a per-instance script because they only read lua_script_path from " +
            "config.ini. The modern host keeps its settings in %LOCALAPPDATA%\\mupen64-rr-lua\\config.json, " +
            "shared by all instances; the command line overrides ROM and Lua per process.\n\n" +
            "Launch all starts every saved preset. The running list enumerates mupen64 processes and their " +
            "main windows; Focus brings one to the front and Close sends the close request. Layout buttons " +
            "(Grid, Side by side, Stacked, Cascade) move every running Mupen window into the primary " +
            "screen's working area."),

        new("emulator", "EMULATOR",
            "Mupen64 host from the TAS repack (stable or nightly) plus STROOP as attached tool.",
            "Emulator\\Mupen64\\stable and Emulator\\Mupen64\\nightly come from the TAS repack " +
            "(mupen64.exe, TAS plugins, SM64LuaRedux). Emulator\\STROOP is the STROOP 0.6.4 " +
            "installation (external .NET tool that attaches to the mupen64 process). " +
            "The Emulator Download category fetches the newest Mupen64 repack straight from mupen64.com.\n\n" +
            "Modern single-folder host (1.5.0-8 repack, empty plugin folder): started with --rom and --lua " +
            "(multiple scripts joined with ';') and keeps its own settings in " +
            "%LOCALAPPDATA%\\mupen64-rr-lua\\config.json. The hotkey editor on this page reads and writes " +
            "Frame Advance, Save Current Slot, Load Current Slot, Fast-Forward and Read-Only in that file " +
            "(timestamped backup in Backups\\, every other key preserved; close Mupen before saving).\n\n" +
            "Video Capture & Codec: the dropdown lists 64-bit VfW codecs from " +
            "HKLM\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Drivers32 (vidc.*) plus Uncompressed " +
            "(Full Frames). Selecting one sets frontend.encoder_type = 0 (VFW) in config.json and writes the " +
            "handler FourCC into avi.cfg in the host folder (Mupen 1.5.0-8 WinVFWEncoder reads it). " +
            "Install UtVideo Codec (x64) downloads and runs the current umezawatakeshi/utvideo *-win.exe " +
            "installer elevated and silent, then refreshes the list. Set Capture-Safe Plugin sets " +
            "selected_video_plugin and capture_mode = 3 in config.json (built-in TAS Video, or Rice/Jabo " +
            "from plugin\\ if present) or selected_video_plugin in a legacy config.ini. Every video export also " +
            "forces this state first: avi.cfg gets UtVideo ULY0, the modern config.json gets " +
            "frontend.encoder_type = 0 (VFW, created minimally when missing) and manager.json records " +
            "video_capture_codec = ULY0.\n\n" +
            "Legacy plugin-folder hosts: on launch the manager backs up config.ini to Backups\\ and rewrites " +
            "rom_directory, selected video/audio/input/RSP plugin paths and lua_script_path. Everything else, " +
            "including hotkeys and recent lists, stays as it is."),

        new("download", "EMULATOR DOWNLOAD",
            "Latest Mupen64 repack (stable or nightly) downloaded directly from mupen64.com into Emulator\\Mupen64.",
            "Source page: https://mupen64.com/ and https://mupen64.com/releases.\n\n" +
            "- Stable: reads the newest Windows x64 repack download link from mupen64.com/releases at " +
            "click time and saves it directly into Emulator\\Mupen64\\stable. If the site cannot be " +
            "reached, the stable-windows-x64 branch archive of mupen64/repack is used.\n" +
            "- Nightly: resolves the tip of the nightly-windows-x64 branch of mupen64/repack " +
            "(commit and date) and extracts it into Emulator\\Mupen64\\nightly.\n\n" +
            "Both are full archives with mupen64.exe, runtime DLLs and SM64LuaRedux. A single " +
            "top-level archive folder is flattened, the target folder is replaced and an existing " +
            "config.ini in it is kept. Use for launch switches the host the Launch button starts; " +
            "Start Mupen runs mupen64.exe directly."),

        new("movies", "M64S",
            "Movie files (.m64) with header editor, linked savestates, TAS start options, auto-saves and one-click MP4 export. Double-click starts Mupen directly.",
            "Movies live in M64s\\ (an existing Movies\\ folder from older builds is kept and used instead " +
            "of creating a second folder). Double-click opens the movie in Mupen64 1.5.0-8:\n\n" +
            "- ROM detection reads the .m64 header: ROM name at 0xC4 (32 bytes) and ROM CRC at 0xE4 " +
            "(4 bytes). The manager compares both against the ROM headers of the library and the ROM " +
            "search folder, preferring a ROM whose file name starts with the internal ROM name and the " +
            "active game. Without a match the active game's ROM is used.\n" +
            "- Read-Only checked: mupen64.exe --rom ROM --movie MOVIE when no TAS start option is active; " +
            "otherwise a generated Luas\\_movie_tas.lua calls movie.play and movie.set_readonly(true).\n" +
            "- Read-Only unchecked (edit mode): a timestamped snapshot goes to Backups\\<MovieName>\\ and a " +
            "generated Luas\\_movie_edit.lua calls movie.play and movie.set_readonly(false), started with " +
            "--rom ROM --lua script. When Mupen exits, the movie is snapshotted again.\n\n" +
            "Live rerecord in Read-Only mode: a floating always-on-top panel offers \"Ab hier rerecorden " +
            "(Backup + Savestate)\" or global F9. The generated Lua script copies the current movie to " +
            "Backups\\<MovieName>_before_rerecord_f<Frame>_<Timestamp>.m64, saves " +
            "Savestates\\<MovieName>_rerecord_f<Frame>.st, switches the movie to recording with " +
            "movie.set_readonly(false) and Continue Movie Recording, resets speed to normal and pauses; " +
            "all frames up to the trigger frame stay intact. The panel confirms the exact frame and hides " +
            "the button. The Input-Editor right-click item \"Ab diesem Frame weiter-rerecorden\" starts " +
            "Read-Only playback, fast-forwards to that row's frame and runs the same transition automatically.\n\n" +
            "Movie header panel: Author (0x222, 222 bytes UTF-8), Description (0x300, 256 bytes UTF-8) and " +
            "Rerecords (0x10, 4-byte little-endian; 0x14 holds VI/s, controller count, extended version and " +
            "flags in the M64 layout). Frames are read from 0x18 and the duration is frames / 30; the file " +
            "frame count comes from the bytes after the 0x400 header. Save header writes the header " +
            "only, snapshots the movie to Backups\\<MovieName>\\ first and never touches frame data from 0x400.\n\n" +
            "Backups\\<MovieName>\\ keeps the latest 15 timestamped .m64 snapshots per movie (edit start, " +
            "exit, header save, replay, splicer and input-editor overwrite).\n\n" +
            "TAS Start tab (applied on every movie start):\n" +
            "- Start with SM64 TAS-HUD: generated Lua reads hSpeed (0x8033B1C4), ySpeed (0x8033B1C8), " +
            "X/Y/Z (0x8033B1AC/0x8033B1B0/0x8033B1B4) as floats, Facing Yaw from word 0x8033B19E " +
            "(yaw / 65536 * 360) and Action dword 0x8033B17C, draws them every VI frame and rewrites " +
            "mario_pos.txt with the current X/Y/Z. The Bruteforcer button Apply current Mario XYZ " +
            "fills its target fields from that file.\n" +
            "- Ghost reference: second .m64 (frame progress) and/or a recorded .xyz trajectory (same-frame " +
            "distance and frame difference). While the HUD or a ghost is active, the current run is " +
            "recorded to Luas\\<MovieName>_track.xyz.\n" +
            "- Auto fast-forward to frame X: the starter script runs to frame X and pauses there " +
            "(emu.pause(false); the flag is inverted in Mupen64 1.5.0-8).\n" +
            "- Auto-save while recording (minutes, default 2): edit mode only. Every minutes * 60 * 30 input " +
            "frames the script saves via savestate.savefile without pausing, rotating over " +
            "Autosaves\\<MovieName>\\autosave_1.st..autosave_5.st. The Auto-Saves tab lists those files; " +
            "double-click loads one like a savestate.\n" +
            "- RAM Profiles tab: per-ROM address presets (Config\\ram_profiles.json). A profile mapped to " +
            "the ROM file wins over the globally selected profile; Vanilla SM64 US is the fallback.\n\n" +
            "Export as MP4: first forces the UtVideo ULY0 codec (avi.cfg FourCC=ULY0, modern config.json " +
            "frontend.encoder_type = 0, created when missing), then starts mupen64.exe with --rom ROM --movie MOVIE " +
            "--avi <capture> --close-on-movie-end (fast-forward capture to Videos\\.capture\\<movie>-capture.avi). " +
            "Linked savestates are copied next to the movie before the capture starts so the movie finds its start " +
            "state, and swept back into Savestates after Mupen exits. " +
            "The capture is rejected before FFmpeg when it is missing or not larger than 10 KB. The MP4 preset " +
            "selector offers Source (manager CRF/preset) and 720p60 (Standard / Discord): " +
            "-vf \"scale=-2:720:flags=lanczos,fps=60\" -c:v libx264 -crf 18 -preset medium -pix_fmt yuv420p. " +
            "Output is Videos\\<movie>.mp4 with AAC 192k, faststart and a video-only retry if audio muxing fails. " +
            "ffmpeg.exe is taken from Tools\\ffmpeg or PATH; if missing, the BtbN FFmpeg-Builds win64 GPL zip is " +
            "downloaded into Tools\\ffmpeg automatically. The temporary capture is deleted after a successful " +
            "conversion, a failed conversion leaves it in place.\n\n" +
            "Burn in N64 Input Display & Frame-Counter: checkbox in the M64s toolbar (config " +
            "export_burn_input_overlay). When enabled, the .m64 frames (4 bytes each from 0x400) and the " +
            "rerecord count (0x10) are converted into an ASS subtitle overlay burned into the MP4 by FFmpeg's " +
            "ass filter after the render preset filter. The overlay is a compact 290x108 panel in the bottom-left " +
            "corner of a 960x720 (4:3) canvas at 30 input frames per second: stick circle with red outer / blue " +
            "inner dot, X/Y values (-128..127), compact A/B/Z/Start/L/R/C shapes, \"Frame: X / Total\" per input " +
            "frame and the rerecord count in the header. Each positioned drawing or text run is its own ASS event " +
            "so libass does not shift overlapping shapes; the canvas scales to both the Source and 720p60 " +
            "outputs.\n\n" +
            "Auto-Watch & Encode (.avi -> 720p60 MP4): optional toggle in the M64s toolbar (config " +
            "auto_watch_encode). While enabled a background watcher monitors M64s\\, Movies\\ and " +
            "Videos\\.capture; every finished manual .avi recording larger than 10 KB whose size is stable for " +
            "1.8 s is converted to Videos\\<stem>_720p60.mp4 with the 720p60 preset. Files at or below " +
            "10 KB are skipped with a status line. The watcher pauses while a one-click export runs.\n\n" +
            "Savestates that match the movie name (same stem, or stem plus separator such as " +
            "\"movie 1.st\" or \"movie - anchor.st\") are listed on the right. All linked states are " +
            "copied next to the movie for the session, so Mupen finds accompanying states; when Mupen " +
            "closes, every .st / .savestate in the movie folder is moved back into Savestates\\ " +
            "(identical copies are dropped, newer states replace older ones with a backup, older " +
            "duplicates go to Backups\\)."),
        new("savestates", "SAVESTATES",
            "All savestates (.st / .savestate), linked to movies by name. Double-click loads one directly.",
            "Savestates from m64\\*.st and the loose .st files of the repack are collected here " +
            "during import. The folder watcher moves new .st files created inside the movie folder " +
            "into Savestates\\ automatically while no movie session is running.\n\n" +
            "Each state is matched to its movie by name. Double-click copies the state temporarily into " +
            "the movie folder and starts mupen64.exe with --rom ROM --st STATE; the ROM is taken from " +
            "the matching movie's header (or the active game if no movie matches). On exit the state " +
            "is moved back into Savestates\\."),

        new("patches", "PATCHES",
            "Apply BPS patches to a copy of a ROM. The source ROM is never modified.",
            "The BPS applier follows the reference BPS1 layout and verifies patch CRC, source " +
            "size, source CRC32, output size and output CRC32 before writing anything.\n\n" +
            "Pick a ROM from the library or browse, pick a .bps file, choose an output path. " +
            "The patched ROM lands next to the source by default and is added to the library. " +
            "Per-game patch files live in GameData\\<game>\\patches."),

        new("scripts", "SCRIPTS",
            "Lua library in Luas\\ with inline editor, multi-select launch and SM64LuaRedux as the default overlay.",
            "Luas\\*.lua is the local script library. The list shows every script with a checkbox; each " +
            "checked script is stored in Config\\manager.json as active_lua_scripts and passed together on " +
            "Launch as --lua \"a;b;c\" (Mupen64 1.5.0-8 start_lua splits on ';'). With no library script " +
            "checked, the Redux default SM64LuaRedux\\src\\SM64Lua.lua is used.\n\n" +
            "Create new Lua adds a new file to Luas\\. Select a file to edit it inline (monospace, " +
            "Tab inserts a tab, Ctrl+S saves); the script is written in place when Save script is pressed. " +
            "Delete script asks first and removes the file from the active selection as well.\n\n" +
            "SM64LuaRedux (SM64LuaRedux\\src\\SM64Lua.lua) is the in-game TAS overlay running inside " +
            "Mupen64: RAM watch, angles, presets, RNG, framewalk, ghost, 3D visualization. " +
            "Game-specific scripts live in GameData\\<game>\\scripts."),

        new("bruteforce", "BRUTEFORCE",
            "STROOP bruteforcer module folder plus a pointer to the WAFEL scripts and GUI in Tools.",
            "STROOP's Config\\Config.xml sets BruteforcerModulesPath (default: Bruteforcers). " +
            "Modules placed there appear in STROOP's Bruteforce tab.\n\n" +
            "The WAFEL-based brute-force scripts and the Bruteforce GUI are downloaded from the " +
            "Tools category into Tools\\BruteforceScripts and Tools\\BruteforceGUI; WAFEL itself " +
            "(Python bindings and locked libsm64 DLLs) lives in Tools\\WAFEL. This page lists " +
            "STROOP's own modules and starts STROOP."),

        new("bruteforcer", "BRUTEFORCER",
            "Integrated SM64 TAS bruteforcer: Lua generator, live status from Mupen, auto-chaining and replay into .m64.",
            "The bruteforcer generates a Mupen64 1.5.0-8 Lua script (state machine built on emu.atinput only, no " +
            "frameadvance, no savestate.create) and starts it with --rom ROM --lua script:\n\n" +
            "- Start savestate (.st) and target .m64. The ROM is resolved from the movie header.\n" +
            "- SM64 trick presets (combo \"SM64 Trick-Presets\"): Custom (manual settings), Sign-Dive Speed-Chain " +
            "(B + full stick, optional sign flip, max |hSpeed|), BLJ Rhythm Optimizer (Z held + A alternation, " +
            "NegHSpeed objective, negative hSpeed maximized), Longjump / Run-Up Optimizer (Z before jump, A from " +
            "the jump frame, fine stick jitter, X/Z displacement from the segment start) and Loading-Screen RNG " +
            "Finder (0x8038EEE0, target index 0..65113). Selecting a preset fills objective, allowed buttons, " +
            "frame window and attempts; changing any of those afterwards switches the combo back to Custom. " +
            "The preset id is written to manager.json as bruteforce_preset and into the Lua header.\n" +
            "- Objective: max |hSpeed| (float 0x8033B1C4), max yPos (float 0x8033B1B0), minimum 3D distance " +
            "to a target position (xPos 0x8033B1AC, yPos 0x8033B1B0, zPos 0x8033B1B4), \"Reach target RNG index\", " +
            "max longjump distance (horizontal X/Z displacement from the first mutated frame, read from " +
            "0x8033B1AC/0x8033B1B4) or max negative hSpeed (BLJ / backwards speed).\n" +
            "- Reach target RNG index: target index 0..65113. The script compares memory.readword(0x8038EEE0) " +
            "against the RNG value for that index from the SM64LuaRedux rng_to_index table (0..65113 reachable, " +
            "422 values unreachable) and stops on the hit frame. Use a loading-screen savestate and a window " +
            "covering the loading inputs.\n" +
            "- FROM_FRAME..TO_FRAME defines the mutated window (length TO_FRAME - FROM_FRAME + 1). Frames 0..FROM_FRAME-1 " +
            "run unchanged from the savestate with neutral input; only the window is mutated and measured. " +
            "ATTEMPTS_PER_STEP attempts per stage, optional anti-bonk " +
            "filter (action dword 0x8033B17C against the bonk action IDs 0x20466, 0x20462, 0x20463, 0x20461, " +
            "0x20460), allowed buttons A/B/Z plus analog stick.\n" +
            "- Search: Phase 1 random stick angles/strengths with fast opposite stick switches and button frames " +
            "(first 1500 iterations of a stage), Phase 2 hill climbing (+-35 window shifts, +-4 single-frame " +
            "fine tune, button-frame toggles). Presets replace the mutation with their strategy: Sign-Dive keeps " +
            "B held and flips the full stick sign at a random frame, then shifts angle/flip blocks; BLJ keeps Z " +
            "held and alternates A phase with random full stick angles; Longjump jitters the stick per frame " +
            "around a random direction with Z before and A from a random jump frame; the RNG Finder cycles " +
            "nine stick directions and A/B/Z masks over frame phases, then mutates single buttons or axes.\n" +
            "- Auto-chaining: after ATTEMPTS_PER_STEP a better segment is replayed up to its best frame, saved " +
            "as new anchor (Luas\\<film>_chain_current.st), appended to Luas\\<film>_best_chain.txt and the " +
            "next stage starts. Auto-chaining off stops after one stage.\n" +
            "- Live status: the Lua writes Luas\\<film>_status.txt (attempts, best value, chain frames); the " +
            "page polls it once per second and shows the current RNG word with its index for the RNG objective.\n" +
            "- Apply current Mario XYZ reads mario_pos.txt written by the SM64 TAS-HUD, fills Target " +
            "X/Y/Z and switches the objective to distance.\n\n" +
            "Replay mode: snapshots the .m64 to Backups\\<MovieName>\\, starts mupen64.exe with --rom ROM --movie MOVIE " +
            "--lua replay.lua; the script turns Read-Only off (movie.set_readonly(false)), loads the chain " +
            "file and feeds the inputs from the start savestate through emu.atinput, then pauses."),

        new("splicer", "M64 PART-REPLACER / SPLICER",
            "Part-Replacer: prefix from movie A plus a frame window from movie B, written as a new playable .m64.",
            "Movie layout: 0x400-byte header, then 4 bytes per input frame starting at 0x400.\n\n" +
            "New file = 0x400-byte header from Movie A + Movie A bytes 0x400..0x400+(InsertAt*4) + " +
            "Movie B bytes 0x400+(From*4)..0x400+((To+1)*4). InsertAt is the start frame in Movie A: " +
            "frames 0..InsertAt-1 are kept, Movie B's window starts at InsertAt (From and To are inclusive).\n\n" +
            "The output is written next to Movie A as <name>_spliced.m64. Header fields are updated: " +
            "0x18 = total input samples (frames), 0x0C = total_frames * 2 VI frames, both 4-byte little-endian. " +
            "Open the result in the M64S tab with Read-Only unchecked to play it to the end and keep recording.\n\n" +
            "2D Run Diff (X / Z): Track A and Track B fields accept a recorded .xyz trajectory (the " +
            "Luas\\<MovieName>_track.xyz written by the TAS-HUD/Ghost, or a sibling <movie>.xyz / " +
            "<movie>_track.xyz) or a .m64 whose companion track is resolved automatically. The canvas draws both " +
            "trails (A cyan, B green) on the shared X/Z bounds with a dashed link between the sampled positions. " +
            "Drag the frame slider or hover near the A trail to snap to the nearest A frame; the readout shows " +
            "A frame and X/Z, delta X/Z and X/Z distance to the closest B sample, B frame and the frame " +
            "difference (negative = A faster, positive = A slower). Track paths persist in manager.json as " +
            "splicer_track_a / splicer_track_b."),

        new("input-editor", "INPUT-EDITOR",
            "Frame-by-frame .m64 piano roll: edit stick and buttons, insert or delete frames, save as a new .m64.",
            "Loads controller frames from byte 0x400, 4 bytes per frame. Byte 0 buttons: 0x80 A, 0x40 B, " +
            "0x20 Z, 0x10 Start, 0x08 D-Up, 0x04 D-Down, 0x02 D-Left, 0x01 D-Right. Byte 1 extra buttons: " +
            "0x20 L, 0x10 R, 0x08 C-Up, 0x04 C-Down, 0x02 C-Left, 0x01 C-Right. Byte 2 stick X signed 8-bit " +
            "-128..127, byte 3 stick Y signed 8-bit -128..127.\n\n" +
            "Edit individual cells, insert empty frames (+1 or +5 delay frames) at the selected row or delete " +
            "selected rows. Save as new .m64 writes the header from the source movie with 0x18 = frame count and " +
            "0x0C = frame count * 2 (VI frames), both 4-byte little-endian. The source movie is never modified; " +
            "an existing output file is backed up under Backups\\<MovieName>\\ before it is replaced, and at most " +
            "15 snapshots are kept per movie.\n\n" +
            "Right-click a frame row and choose \"Ab diesem Frame weiter-rerecorden\" to start the saved movie " +
            "in Read-Only mode, fast-forward exactly to that row's frame (displayed Frame # + 1) and continue " +
            "recording there. The original movie is backed up to Backups\\ and the frame is saved to " +
            "Savestates\\ before recording resumes; earlier frames are kept. Unsaved edits block the action " +
            "until the movie is saved as a new .m64."),

        new("tools", "TOOLS",
            "Direct downloads plus website links: Mupen64 site, BPS patcher, STROOP refactor, WAFEL, camera scripts, brute-force scripts and GUI.",
            "Each download button resolves the current asset and saves it directly into Tools\\<name>; no release page, no manual asset picking. " +
            "Release zips and repository archives are extracted and replace the tool's folder.\n\n" +
            "- Mupen64 Website: opens https://mupen64.com/ in the browser.\n" +
            "- BPS Patcher: opens hack64.net/tools/patcher.php in the browser.\n" +
            "- STROOP Refactor: latest FramePerfection/STROOP release -> Tools\\STROOP-Refactor.\n" +
            "- WAFEL: latest branpk/wafel release -> Tools\\WAFEL.\n" +
            "- Camera Scripts: MikeXander/SM64Scripts archive -> Tools\\CameraScripts.\n" +
            "- Bruteforce Scripts: ap00001111/sm64bruteforcescripts archive -> Tools\\BruteforceScripts.\n" +
            "- Bruteforce GUI: tjk113/sm64-bruteforce-gui release -> Tools\\BruteforceGUI.\n\n" +
            "Detected executables can be started from the same page. Each tool shows its source link below its info."),

        new("docs", "DOCS",
            "Built-in reference plus markdown/text files from GameData\\<game>\\docs.",
            "Built-in topics with source links:\n" +
            "- What is TAS?\n" +
            "- Beginner TASing Guide\n" +
            "- Setting Up Mupen\n" +
            "- Entering in TAS Comp\n" +
            "- Apply BPS Patches\n" +
            "- Bruteforcing Tutorial\n" +
            "- STROOP Documentation\n" +
            "- SM64 Decompilation\n" +
            "- ST File Documentation\n" +
            "- Mupen / STROOP / WAFEL\n\n" +
            "Each topic shows its source link below the text. Drop .md or .txt files into " +
            "GameData\\<game>\\docs and they show up in this list as well."),

        new("files", "FILES",
            "Integrated file explorer for the manager root: browse folders, copy, cut, paste, duplicate, rename, delete and open files.",
            "The list shows folders and files under the manager root; paths outside the root are rejected. " +
            "The path box accepts a root-relative folder (for example Luas or Videos\\.capture) and double-click " +
            "opens folders or launches files with the Windows shell.\n\n" +
            "Copy, Cut and Paste work on the current selection; pasting into the same folder creates a copy " +
            "named \"<name> - Copy\" with an incrementing number when that name is taken. Duplicate creates " +
            "that copy next to the source. Nothing is overwritten: existing names get a unique suffix. " +
            "Rename keeps the item in the same folder and refuses names that already exist.\n\n" +
            "Delete moves the selected items to Backups\\Deleted\\<timestamp>\\ instead of removing them " +
            "permanently. The manager root and Backups\\ itself cannot be renamed or deleted. New folder " +
            "creates a folder in the current directory; Open in Explorer opens the current folder in " +
            "Windows Explorer. Ctrl+C, Ctrl+X, Ctrl+V, Ctrl+D, F2, Delete, Enter and Backspace map to the " +
            "same actions."),

        new("config", "CONFIG",
            "Manager settings in Config\\manager.json, plus the one-time import from a repack folder.",
            "All paths are relative to the manager root except the ROM search directory. " +
            "Import copies from the selected repack folder into Emulator, M64s, Savestates and " +
            "GameData\\swp. It never moves or deletes source files and skips files that already " +
            "exist in the manager root."),
    };

    public static CatalogEntry Get(string id) =>
        Entries.FirstOrDefault(e => e.Id == id) ?? Entries[0];
}
