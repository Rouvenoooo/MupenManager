using System.Diagnostics;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private sealed record DocItem(string Title, string Source, string? FilePath, string Text, string Link);

    private static readonly Dictionary<string, string> BuiltInDocLinks = new(StringComparer.Ordinal)
    {
        ["What is TAS?"] = "https://www.youtube.com/watch?v=Ietk1-Wb7oY",
        ["Beginner TASing Guide"] = "https://www.youtube.com/watch?v=GVQW_GuOKQg",
        ["Setting Up Mupen"] = "https://youtu.be/-pVxKjygfLU",
        ["Entering in TAS Comp"] = "https://youtu.be/devyZm5JFrA",
        ["Apply BPS Patches"] = "https://youtu.be/zOyAizMBNLw",
        ["Bruteforcing Tutorial"] = "https://youtu.be/oo90QiOUcHc",
        ["STROOP Documentation"] = "https://stroop.sm64.us/",
        ["SM64 Decompilation"] = "https://github.com/n64decomp/sm64",
        ["ST File Documentation"] = "https://github.com/Eddio0141/Mupen64-ST-file-format",
        ["Mupen / STROOP / WAFEL"] = "https://mupen64.com/",
    };

    private static readonly (string Title, string Text)[] BuiltInDocs =
    {
        ("What is TAS?",
            "A tool-assisted speedrun (TAS) is a pre-recorded sequence of controller inputs that completes a task in a game as fast as possible. Unlike a live speedrun it is built and polished over time, like a painting.\n\n" +
            "HOW IT WORKS\n" +
            "- The author writes a sequence of button presses and the emulator replays it frame by frame.\n" +
            "- Only the inputs are stored; the game itself is not modified. On a real console the same sequence can be fed into the controller port for console verification.\n" +
            "- A TAS file is easy to share and anyone with the same emulator and ROM can verify it.\n\n" +
            "CORE TOOLS\n" +
            "- Emulation: records, stores and plays back the input sequence. A console cannot do that by itself.\n" +
            "- Save states: snapshots of the game at a point in time. Load one to undo a mistake or try another route.\n" +
            "- Speed control and frame advance: slow the game down and advance one frame at a time, the smallest unit the game registers.\n" +
            "- Memory watch: read exact values such as horizontal speed, RNG, position or loaded objects, then use them to optimize inputs.\n\n" +
            "OTHER TOOLS\n" +
            "Input editors (piano roll), input plugins with exact stick coordinates, scripts, brute-force search over a small input range, and memory editors for testing theoretical states. All tools belong to the creation process only: a TAS played back just follows its recorded inputs.\n\n" +
            "WHY PEOPLE MAKE TASES\n" +
            "- Fun and problem solving.\n" +
            "- Chasing the perfect speedrun; anyone can open and inspect the input file.\n" +
            "- Discoveries that later help real-time speedrunners (glitches, setups, skips).\n" +
            "- Learning how the game engine actually works.\n" +
            "- Competitions: SM64 TAS competitions have run since 2009 and annually since 2015.\n\n" +
            "COMMON MISCONCEPTIONS\n" +
            "- Not cheating: TAS and real-time runs are separate categories. Emulator leaderboards apply stricter rules to keep real-time runs honest.\n" +
            "- Timing rules differ. TASvideos timing starts at console power-on and ends at the final required input; real-time timing usually starts at New Game or first control. Clean SRAM requirements can make a TAS slower on paper.\n" +
            "- A TAS is not mathematically perfect; better solutions are found regularly.\n" +
            "- A TAS is not made by an AI or by brute-forcing everything. Brute force explodes exponentially: 12 input combinations per frame at 30 fps becomes 1,728 after 0.1 s and about 237 nonillion after 1 s. Brute force only helps in short, tightly scoped situations."),

        ("Beginner TASing Guide",
            "STARTER SETUP\n" +
            "- You need the emulator, the TAS Input plugin, STROOP and a Super Mario 64 ROM (or a hack of it).\n" +
            "- Put the TAS Input plugin into the emulator's plugin folder.\n" +
            "- Options > Settings: select the TAS Input plugin, pick a video plugin, add your ROM directory under Directories so ROMs appear in the list.\n" +
            "- Options > Settings > Hotkeys: set at least Frame Advance and Toggle Read Only mode. Bind save/load state keys as you like.\n" +
            "- Start Mupen and the ROM. Start STROOP, connect it to the Mupen process, check Options so the ROM version matches yours, then mostly use the Mario tab.\n\n" +
            "RECORDING A MOVIE\n" +
            "- Pause at the starting point. Utilities > Movie > Start Movie Recording.\n" +
            "- Choose a name and start from Snapshot (or from Start for a full run), then OK.\n" +
            "- The bottom display shows a frame counter in brackets and a VI counter.\n" +
            "- Frame Advance steps exactly one frame per key press.\n" +
            "- TAS Input window: left-click a button box to toggle and hold the button; right-click a box to make the button alternate on/off every other frame (spam). Clear releases everything. Click or drag the stick area for analog input, right-click makes the stick follow the mouse, or type exact coordinates.\n\n" +
            "SAVE STATES\n" +
            "- Nine slots are available. Save often and use a new slot each time while work is in progress.\n" +
            "- Loading a state rolls back both the game and the recording; inputs after that state disappear from the recording.\n" +
            "- During playback use Read Only mode and save states as breakpoints. Toggle Read Only with its hotkey; the status bar at the bottom shows the current mode.\n\n" +
            "TIMING\n" +
            "- For the real run time use the VI count: VI / 60 = seconds at 60 Hz. The frame counter is not real time.\n\n" +
            "STOPPING AND PLAYBACK\n" +
            "- Mupen often cuts a few frames at the end of a recording. Add a few extra input frames before stopping.\n" +
            "- Utilities > Movie > Stop Movie Recording.\n" +
            "- Utilities > Movie > Start Movie Playback, tick Open read only, open the .m64, unpause. Frame Advance, save states and the input display all work during playback.\n" +
            "- Stop playback with Utilities > Movie > Stop Movie Playback.\n\n" +
            "MOVIE + ST FILE\n" +
            "- A movie started from a snapshot needs a matching .st file with the same base name in the same folder. Mupen loads that state first and then replays the inputs.\n" +
            "- When sharing a snapshot-started movie, share both the .m64 and the .st. A From Start movie needs no initial .st.\n\n" +
            "SAFE VERSIONING AND BRANCHING\n" +
            "- Copy the .m64 and add a dot suffix: myTAS.v2.m64. Mupen only reads the name before the first dot, so the copy still finds myTAS.st. Do not duplicate the .st.\n" +
            "- To branch: open the movie in Read Only, play to the branch frame, save a state in a new slot.\n" +
            "- Toggle to Read Write mode, load that state, continue playing with new inputs. The old prefix is kept, the new input replaces everything after the branch.\n" +
            "- Never load states from before the branch or from another movie; use only new states made in this session.\n" +
            "- Add padding frames at the end, then stop recording.\n\n" +
            "USING STROOP FOR TESTING\n" +
            "- STROOP shows live values such as H speed, position and angles.\n" +
            "- Double-click a value to override it for testing (for example H speed 300 to see if a door clip is possible).\n" +
            "- Overrides are not recorded in the .m64; only controller inputs are. Use the override to find the value you need, then reproduce it with real inputs."),

        ("Setting Up Mupen",
            "GETTING STARTED\n" +
            "- Use the Mupen64 TAS repack instead of a random build. Extract it; the repack folder contains the executables, plugins, SM64LuaRedux and config.ini.\n" +
            "- The repack ships three executables: the standard version, one that can record console resets, and one that splits recordings at 2 GB. Use the standard one for normal TAS work.\n" +
            "- You need a Super Mario 64 ROM, preferably the US version: .z64, .n64 or .v64. It is not an .exe.\n\n" +
            "OPTIONS > SETTINGS\n" +
            "- Video plugin: pick one whose results you like. Avoid plugins that add a frame of input delay or break run packs; the video uses a Direct3D8 plugin for recording TASes.\n" +
            "- Audio, RSP and input plugins: match the repack defaults. Keep TAS Input - it is the only input plugin built for TASing.\n" +
            "- Input config: click Configure and bind controller buttons and stick directions to keyboard keys or a controller.\n" +
            "- Directories: point the ROM directory at the folder holding your ROMs.\n\n" +
            "HOTKEYS\n" +
            "- Fast-forward: removes the speed cap.\n" +
            "- Speed up / slow down: change emulation speed.\n" +
            "- Frame advance: advances exactly one frame per press.\n" +
            "- Pause / resume: toggles emulation.\n" +
            "- Screenshot: saves the current image.\n" +
            "- The upper half holds shortcuts for emulator features; the lower half holds save/load state slots. Bind the ones you use before starting.\n\n" +
            "LOADING AND INPUT\n" +
            "- File > Load ROM, or drag and drop the ROM onto the Mupen window.\n" +
            "- The TAS Input window opens at the top left. Click a box to press and hold that button; right-click to toggle it on and off every other frame.\n" +
            "- Joystick: click or drag inside the square for analog values, right-click to make the stick follow the mouse, type exact X/Y coordinates top right, fine-tune with the +/- buttons, and use the axis sliders to scale keyboard tilt.\n" +
            "- Practice frame advance and save states before recording anything serious."),

        ("Entering in TAS Comp",
            "WHAT YOU NEED\n" +
            "- The Mupen64 TAS repack, a Super Mario 64 ROM and the starting state (.st) for the current task.\n" +
            "- The SM64 TAS Competition runs on Discord. Tasks change over time; read the current task post for rules, start state and deadline.\n\n" +
            "SETUP\n" +
            "- Run mupen64.exe from the repack. Options > Settings: configure input bindings and hotkeys for frame advance, save/load states and movie recording.\n" +
            "- Drag the ROM onto the Mupen window to start it.\n" +
            "- Use the TAS Input window for frame-exact button and stick input; keyboard or controller input also works.\n" +
            "- Load the task state by dragging its .st file onto Mupen. You start exactly where the task begins.\n" +
            "- Typical repack hotkeys used in the video: backslash = frame advance, Pause/Break = pause/unpause, Shift+F1..F8 = save state slot, F1..F8 = load state slot. Check your own config.ini.\n\n" +
            "OPTIONAL: INPUT DIRECTION LUA\n" +
            "- Lua Script > New Instance, browse to InputDirectionDev.lua in the repack folder, Run.\n" +
            "- It shows Mario's position, speed and input info, and adds buttons for setting exact angles (0, quarter turns, and so on).\n\n" +
            "RECORDING A RUN\n" +
            "- Save states: save a frame that lies inside your movie into each slot you use, so accidental loads cannot step outside the movie.\n" +
            "- Ctrl+Shift+R (or File > Start Movie Recording): name the file, choose to start from the loaded state, start recording.\n" +
            "- A recording indicator appears at the bottom left together with the frame number. If it disappears, recording has stopped.\n" +
            "- Advance frame by frame or unpause to play in real time while recording.\n" +
            "- Ctrl+Shift+S stops recording. The .m64 is saved.\n\n" +
            "EDITING AND BRANCHING\n" +
            "- Ctrl+Shift+P opens playback (or drag the .m64 onto Mupen).\n" +
            "- Tick Open read only if you only want to watch or test.\n" +
            "- To branch: play to the frame where you want to change the route, save a new state, then load that state. Recording continues from that frame with your new inputs.\n" +
            "- Loading states from other movies or from outside the current movie's timeline can corrupt the frame counter and desync the movie. Only load states saved inside the movie you are editing.\n\n" +
            "SUBMITTING\n" +
            "- On the TAS Competition Discord, message the TaskCompBot with your .m64 and the matching .st.\n" +
            "- The bot stores both files, times the run and checks it against the task rules. It replies with timing and validity.\n" +
            "- After the deadline there is a reveal stream showing all submissions.\n" +
            "- Old example tasks: Task 2 (Whomp's Fortress) kill four Bob-ombs and grab the fortress top star; Task 3 (Lethal Lava Land) start at low health and grab the star, optional red coins heal."),

        ("Apply BPS Patches",
            "WHAT A PATCH NEEDS\n" +
            "- Three things: a ROM, a .bps patch and (for the online patcher shown in the video) an internet connection.\n" +
            "- The ROM must be the US version with the .z64 extension for the common SM64 patches.\n\n" +
            "FROM THE VIDEO (ONLINE PATCHER)\n" +
            "- Open the patcher link from the video description.\n" +
            "- Select the ROM you want to patch, select the patch, press Patch.\n" +
            "- The patched ROM downloads; run it in Mupen.\n\n" +
            "IN THIS MANAGER\n" +
            "- Open PATCHES, choose the source ROM (library entry or Browse), choose the .bps file and an output path, then Apply patch.\n" +
            "- The source ROM is never written to. The patched ROM is written to the output path and added to the library with its SHA-256.\n" +
            "- By default the output lands next to the source as <name>.patched.z64.\n" +
            "- Per-game patches belong in GameData\\<game>\\patches.\n" +
            "- Every patched file is verified before writing: BPS1 magic, patch CRC32, source size, source CRC32, instruction bounds, target size and target CRC32. A mismatch aborts before output is created.\n" +
            "- Keep the patch file with the game; BPS verifies the source ROM by CRC32, so keep the unpatched source ROM as well."),

        ("Bruteforcing Tutorial",
            "WHAT IT DOES\n" +
            "- Brute forcing makes small random changes to the controller input (mainly the joystick), simulates each variant in WAFEL and keeps the result with the best score.\n" +
            "- The loop: perturb input, reload state, simulate to the end frame, score, keep best.\n\n" +
            "SETUP\n" +
            "- Download WAFEL from its GitHub, run WAFEL.exe and select your ROM. It generates the lib\\sm64*.dll library files.\n" +
            "- Install the WAFEL Python bindings for a supported Python version (video: 3.7-3.9): python -m pip install --find-links <wafel-bindings-folder> --upgrade wafel\n" +
            "- Install numpy and psutil. Optional: numba and cuda-python for the GPU coin brute force script.\n" +
            "- Run setup.py from the brute-force scripts: enter the DLL path and default thread count. It writes the paths, thread count and DLL into every script.\n" +
            "- State reloading is memory-bound; the video uses 6 threads rather than all cores. Tune it yourself.\n" +
            "- Copy the scripts into your working directory before running them.\n\n" +
            "RUNNING A BASIC BRUTE FORCE\n" +
            "- Open BruteForce.py and fill in the top section: start/end frame, input .m64, output .m64 and the From Start .m64 used for syncing.\n" +
            "- A state-loaded m64 needs a sync file and sync frame instead (see below).\n" +
            "- Random perturbation options: probability that the joystick changes on a frame and how large the change can be, plus simulated annealing. Buttons and frame counts are not changed automatically.\n" +
            "- Weights: score terms for X, Y, Z position, H speed, velocity, face angle (pitch, yaw, roll) and coins. H speed usually outweighs position.\n" +
            "- Targets: aim for a specific value, e.g. star coordinates, scored by negative squared distance.\n" +
            "- Bounds: reject a result if a value falls outside a range.\n" +
            "- Target action: require a specific Mario action on the end frame, e.g. rolling out.\n" +
            "- Edit the check function (valid result) and scoring function directly in the script for custom conditions.\n" +
            "- Run the script; Ctrl+C stops the search, then choose output to write the best .m64. Padding frames are appended so the movie does not end immediately. Verify the output in Mupen.\n\n" +
            "STATE-LOADED MOVIES\n" +
            "- Use the state-load sync script to build an .m64 that starts from a savestate; provide the From Start source and the target frame number.\n" +
            "- If something must already be active at the state (a switch, an RNG index), add it in the sync state-loaded hook. Helper functions in sm64_tools set RNG index, wing cap switch and similar state.\n" +
            "- A helper script can generate a savestate for every frame of a From Start movie, so you can pick a sync point before the star select.\n\n" +
            "TIPS FROM THE EXAMPLES\n" +
            "- Deep Freeze slide roll-out: optimize H speed, angle and X position over a jump + roll-out segment with a target action.\n" +
            "- Big Boo Haunt reds: optimize star-grab height to save a frame. If one success metric stalls, change the metric (bound height and approach the star horizontally instead).\n" +
            "- RNG testing: set the RNG index before the event you care about, run to the end and check the outcome for every index. Other RNG consumers can desync the run; set the index back after the section under test.\n" +
            "- Coin optimization: rng_grab saves coin positions for every RNG index, then the coin brute-force script simulates collection against that data. CUDA offloads collision checks and is much faster; CPU-only falls to a few thousand FPS or less.\n" +
            "- RNG manipulation by movement: spawning dust increments the RNG index by 4. Walking below 16 H speed avoids dust. A script generates all high/low magnitude walk combinations and outputs their RNG values.\n" +
            "- Resync script: rewrite the rest of a TAS after new camera inputs or an earlier improvement. Give start/end frame, old input, new input with new camera and output. It can get stuck on very precise or low-magnitude inputs; then retas the section by hand.\n\n" +
            "ADVICE\n" +
            "Learn the script format and write your own checks. Brute forcing speeds up optimization when you keep the search window short and the score function continuous."),

        ("STROOP Documentation",
            "WHAT STROOP IS\n" +
            "STROOP (Super Mario 64 Technical Runtime Observer and Object Processor) is a RAM watch and memory editor for Super Mario 64 running in Mupen64. It reads and writes the emulator's memory live. The PDF manual at the link covers version 1.0.5 in 127 pages.\n\n" +
            "BUILDS AND LAUNCH\n" +
            "- Original STROOP (Pannenkoek and others) has the fullest feature set. FramePerfection's 2021 refactor is faster and uses less memory but drops some rarely used features.\n" +
            "- Windows only (WinForms). On Linux use the refactored build under WINE; on macOS use a VM.\n" +
            "- Latest download: github.com/SM64-TAS-ABC/STROOP/releases/download/vDev/STROOP.zip\n" +
            "- Run STROOP.exe directly from Explorer; launching from the Windows search menu can fail. Antivirus may flag it as a false positive.\n" +
            "- Mupen64 is the expected emulator (not Mupen64Plus). STROOP looks for a process named mupen64.exe; if it is missing, rename the versioned exe to mupen64.exe and click Refresh.\n\n" +
            "MAIN MENU\n" +
            "- Refresh lists running emulators. Connect attaches to the selected one. Refresh & Connect does both.\n" +
            "- Open Savestate opens .st / .savestate / .st1-.st9 and lets you read/edit memory without an emulator running.\n" +
            "- Bypass enters STROOP with no connection; only non-game features work.\n\n" +
            "RAM START FIX (empty or corrupt values)\n" +
            "- In Mupen open Utilities or Help > Show RAM start / Core Information. Copy the value or the whole config line.\n" +
            "- Open STROOP's Config\\Config.xml and replace the ramStart value, and make sure processName matches the exe name.\n" +
            "- 64-bit Mupen: if ramStart looks like 0x000000014..., strip the first 8 digits and put a leading 0 in front of the remaining 32-bit value.\n" +
            "- Save, restart STROOP and check live values on File Select (values stay empty on the title screen).\n\n" +
            "TOP BAR AND TABS\n" +
            "- Disconnect detaches; FPS and the attached process are shown next to it.\n" +
            "- Tabs are categories; the left/right arrows reorder tabs, + adds hidden tabs, Ctrl+click hides a tab.\n" +
            "- Version dropdown selects the game version (US, JP, EU, SH); leave it on automatic unless needed.\n" +
            "- Write protection dropdown can be set to Read Only to prevent accidental edits.\n" +
            "- Buttons hide/show left/right panels and top/bottom panels; hold a number key for multi-panel tabs.\n" +
            "- Lock icon manages per-variable locks (write protection). Gear opens settings.\n\n" +
            "USEFUL FUNCTIONS\n" +
            "- Right-click the version number: Open mapping / Clear mapping loads a .map for ROM hacks; Inject Hitbox View Code shows collision/hitbox geometry (do not record TASes with it, it can desync); Free Movement Action enables the debug fly state; Everything in File completes the save; Save as Savestate writes the current memory to an .st file; Download Latest STROOP Release; Copy Download Link.\n" +
            "- Variables: double-click a value to edit it; invalid edits flash red. Double-click a variable name to see its class, type, memory structure and offset. The Y axis is vertical, and SM64 uses 65536 angle units per full rotation.\n" +
            "- Object grid: shows every loaded object slot, color-coded by processing category, with icons for selection, marking and relations to Mario/camera. Click an object to open it in the Object tab; Ctrl/Shift multi-select.\n" +
            "- M64 tab: full piano roll editor for .m64 files - edit X/Y stick values and buttons per frame, copy ranges, and edit header fields (start type, VI count, rerecords, author, description, ROM name, CRC32).\n" +
            "- TAS tab: self/point position and angle helpers, store/take position and angle, goto vertex, 3D position controllers, position-angle type variables, schedules.\n" +
            "- Map tab: top-down and orthographic map view of the current area with collision, objects, trackers, custom trackers, parallel-universe view and zoom/rotate controls. The largest tab.\n" +
            "- Options tab: yaw display signed/unsigned, value formatting, index start, offset goto/retrieve, PU controller and more.\n" +
            "- Hacks tab: game patches. Requires Mupen CPU core set to Pure Interpreter; save a state with the hack active, then you can switch back to the dynamic recompiler and load that state. Includes PU visibility, Camera 45 degrees, Camera control, Quarter frame info and TAS-specific patches. Pick the U or J patch matching your ROM or the game can crash.\n" +
            "- Cam hack tab: free camera modes (fixed, watch object, follow object). Needs Camera control enabled or a pre-hacked ROM/savestate.\n" +
            "- Other built-in tabs: Object, Mario, HUD, Camera, Triangles, File, Actions, Input, Water, Miscellaneous, Custom, Memory, PU, Area, Model, Gfx, Debug, Q frames, Var hack, Coin, Disassembly, Testing, Snow, Main save, Painting, Sound, Search, Cells, Music, Script, Warp."),

        ("SM64 Decompilation",
            "WHAT IT IS\n" +
            "A matching decompilation of Super Mario 64 for Japan (jp), North America (us), Europe (eu), Shindou (sh) and iQue Player (cn). It provides the full C source, named structs, object layouts and matching builds for reading engine behavior and memory layouts.\n\n" +
            "MATCHING ROMS\n" +
            "- jp: SHA1 8a20a5c83d6ceb0f0506cfc9fa20d8f438cafe51\n" +
            "- us: SHA1 9bef1128717f958171a4afac3ed78ee2bb4e86ce\n" +
            "- eu: SHA1 4ac5721683d0e0b6bbb561b58a71740845dceea9\n" +
            "- sh: SHA1 3f319ae697533a255a1003d09202379d78d5a2e0\n" +
            "- cn: SHA1 2e1db2780985a1f068077dc0444b685f39cd90ec\n\n" +
            "BUILDING (WINDOWS -> WSL)\n" +
            "- Install WSL (Debian/Ubuntu), then: sudo apt install -y binutils-mips-linux-gnu build-essential git pkgconf python3\n" +
            "- Clone inside Linux: git clone https://github.com/n64decomp/sm64.git\n" +
            "- Place the ROM at ./baserom.<VERSION>.z64 (us/jp/eu/sh/cn).\n" +
            "- Run make (defaults to us) or make VERSION=<v> -j4. Output lands in build/.\n" +
            "- Keep the repo path under 255 characters or the build fails.\n" +
            "- Other platforms: macOS with Homebrew and GNU make (gmake), or Docker (docker build -t sm64 ., then docker run sm64 make VERSION=us -j4).\n" +
            "- Useful options: COMPARE=0 skips the ROM hash comparison; NON_MATCHING=1 uses equivalent C for non-matching parts.\n\n" +
            "SOURCE LAYOUT\n" +
            "actors (behaviors, geo layouts, display lists), levels (scripts, geo, display lists), src/game (behaviors and game code), src/engine, src/audio, src/menu, asm, include, lib (SDK), rsp, sound, data, text, textures, tools, build.\n\n" +
            "TAS USE\n" +
            "- Use it as the reference for addresses and field meanings in RAM watch and STROOP views.\n" +
            "- Addresses are version-specific. STROOP's Config.xml selects the ROM version and stores mappings in Mappings\\. Never carry an address from one version to another without checking the mapping."),

        ("ST File Documentation",
            "WHAT IT IS\n" +
            "The documented binary layout of Mupen64 savestates (.st). Used by STROOP's Open Savestate and by TAS tooling; savestates are gzip-compressed, and all fields are 4-byte aligned little-endian.\n\n" +
            "HEADER\n" +
            "- 0x0 (32 bytes): MD5 hash of the current ROM\n" +
            "- 0x20: RDRAM registers (40 bytes)\n" +
            "- 0x48: MI registers (36)\n" +
            "- 0x6C: PI registers (52)\n" +
            "- 0xA0: SP registers (52)\n" +
            "- 0xD4: RSP register (8)\n" +
            "- 0xDC: SI registers (16)\n" +
            "- 0xEC: VI registers (60)\n" +
            "- 0x128: RI registers (32)\n" +
            "- 0x148: AI registers (40)\n" +
            "- 0x170: DPC registers (48)\n" +
            "- 0x1A0: DPS registers (16)\n\n" +
            "MEMORY\n" +
            "- 0x1B0: RDRAM (8,388,608 bytes = 8 MB)\n" +
            "- 0x8001B0: SP DMEM (4,096)\n" +
            "- 0x8011B0: SP IMEM (4,096)\n" +
            "- 0x8021B0: PIF RAM (64)\n" +
            "- 0x8021F0: flashram uses flag, mode, status (8), erase offset, write pointer\n" +
            "- 0x802208: TLB LUT R (1 MB)\n" +
            "- 0x902208: TLB LUT W (1 MB)\n" +
            "- 0xA02208: LLBit (4), CPU registers (256), MMU registers (256), lo (8), hi (8), FPU registers (256), FCR0 (4), FCR31 (4), TLB E (1,664)\n" +
            "- 0xA02BA4: PC, next interrupt, next VI, VI field\n\n" +
            "EVENT QUEUE AND MOVIE DATA\n" +
            "- 0xA02BB4: EventQueue. Entries are 4-byte aligned and end at 0xFFFFFFFF; usually 36 bytes, but scan for the sentinel.\n" +
            "- After the queue: flag whether this ST is for a movie (4 bytes).\n" +
            "- Movie section: freeze size (4), then the movie freeze buffer: UID, input frame count, VI frame count, length samples, and 4 * (length samples + 1) bytes of input data.\n" +
            "- Video section (optional): identifier 0x53435200, width, height, then width*height*3 bytes of RGB video buffer. Savestates without it end at the identifier position.\n\n" +
            "USE\n" +
            "- A state is only valid for the build and ROM it was saved from; the stored ROM hash detects mismatches.\n" +
            "- STROOP can open a .st without an emulator, read and edit its memory, and save the result back to .st."),

        ("Mupen / STROOP / WAFEL",
            "Mupen64 (repack): the TAS host. Frame stepping, savestates, movie recording, input playback, Lua scripting.\n\n" +
            "STROOP: external .NET tool that attaches to the mupen64 process and reads/writes RAM. Tabs include Object, Mario, HUD, Map, Ghost, Triangles, Water, File, Camera, Hacks, M64, Input, Misc, Custom, QFrames and Bruteforce.\n\n" +
            "WAFEL: a scripting language and Python library for Mupen64 TASing, used for input and memory automation and by the brute-force scripts. Camera scripts, hacks (.hck) and STROOP .src64 scripts live in the STROOP install and its Resources folder.\n\n" +
            "Direct downloads and source links for the BPS Patcher, STROOP Refactor, WAFEL, Camera Scripts, Bruteforce Scripts and Bruteforce GUI are in the Tools category; " +
            "the Mupen64 Website entry there opens https://mupen64.com/. The newest stable or nightly Mupen64 repack is downloaded directly from mupen64.com in the Emulator Download category."),
    };

    private Control BuildPatchesPage()
    {
        var (page, toolbar, body) = MakePage();

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 160,
            ColumnCount = 3,
            RowCount = 4,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (var r = 0; r < 4; r++) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

        var romCombo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDown,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            Font = new Font("Consolas", 9.5f),
            Margin = new Padding(0, 4, 8, 4),
        };
        foreach (var g in _library.Games)
            if (File.Exists(g.RomPath)) romCombo.Items.Add(g.RomPath);

        var patchBox = Theme.TextBox("");
        patchBox.Dock = DockStyle.Fill;
        patchBox.Margin = new Padding(0, 4, 8, 4);
        var outBox = Theme.TextBox("");
        outBox.Dock = DockStyle.Fill;
        outBox.Margin = new Padding(0, 4, 8, 4);

        void SuggestOutput()
        {
            var rom = romCombo.Text.Trim();
            if (rom.Length == 0) return;
            var dir = Path.GetDirectoryName(rom) ?? _root;
            var name = Path.GetFileNameWithoutExtension(rom);
            var ext = Path.GetExtension(rom);
            if (ext.Length == 0) ext = ".z64";
            outBox.Text = Path.Combine(dir, name + ".patched" + ext);
        }

        romCombo.TextChanged += (_, _) =>
        {
            var current = outBox.Text.Trim();
            if (current.Length == 0 || Path.GetFileName(current).Contains(".patched")) SuggestOutput();
        };
        romCombo.SelectedIndexChanged += (_, _) => SuggestOutput();

        var btnRom = Theme.Button("ROM…", onClick: (_, _) =>
        {
            using var dlg = new OpenFileDialog { Title = "Source ROM", Filter = "N64 ROMs|*.z64;*.n64;*.v64|All files|*.*" };
            if (dlg.ShowDialog(this) == DialogResult.OK) romCombo.Text = dlg.FileName;
        });
        var btnPatch = Theme.Button("BPS…", onClick: (_, _) =>
        {
            using var dlg = new OpenFileDialog { Title = "BPS patch", Filter = "BPS patch|*.bps|All files|*.*" };
            if (dlg.ShowDialog(this) == DialogResult.OK) patchBox.Text = dlg.FileName;
        });
        var btnOut = Theme.Button("Output…", onClick: (_, _) =>
        {
            using var dlg = new SaveFileDialog { Title = "Patched ROM output", Filter = "N64 ROM|*.z64|All files|*.*" };
            var rom = romCombo.Text.Trim();
            if (rom.Length > 0)
            {
                dlg.InitialDirectory = Path.GetDirectoryName(rom) ?? _root;
                var ext = Path.GetExtension(rom);
                if (ext.Length == 0) ext = ".z64";
                dlg.FileName = Path.GetFileNameWithoutExtension(rom) + ".patched" + ext;
            }
            if (dlg.ShowDialog(this) == DialogResult.OK) outBox.Text = dlg.FileName;
        });
        var btnApply = Theme.Button("Apply patch", primary: true, onClick: (_, _) =>
            ApplyBps(romCombo.Text, patchBox.Text, outBox.Text));

        void AddRow(int row, string label, Control field, Control button)
        {
            var lbl = new Label
            {
                Text = label,
                ForeColor = Theme.Muted,
                BackColor = Theme.Bg,
                Font = new Font("Segoe UI", 9f),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0, 0, 8, 0),
            };
            grid.Controls.Add(lbl, 0, row);
            grid.Controls.Add(field, 1, row);
            grid.Controls.Add(button, 2, row);
        }

        AddRow(0, "ROM", romCombo, btnRom);
        AddRow(1, "BPS", patchBox, btnPatch);
        AddRow(2, "Output", outBox, btnOut);

        var hint = new Label
        {
            Text = "Writes a new file. Source ROM is never modified.",
            ForeColor = Theme.Muted,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 9f),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        AddRow(3, "", hint, btnApply);

        var game = ActiveGame();
        var patchDir = game is null ? "" : FolderLayout.GameDataSubDir(_root, game.Id, "patches");
        var patchLabel = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Theme.Muted,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 9f),
            TextAlign = ContentAlignment.MiddleLeft,
        };
        var patchList = Theme.List();
        AddColumn(patchList, "Patch file", 300);
        AddColumn(patchList, "Size KB", 100);
        AddColumn(patchList, "Path", 380);

        var patchCount = 0;
        if (patchDir.Length > 0 && Directory.Exists(patchDir))
        {
            foreach (var f in Directory.EnumerateFiles(patchDir, "*.bps").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var fi = new FileInfo(f);
                var item = new ListViewItem(Path.GetFileName(f)) { Tag = f };
                item.SubItems.Add((fi.Length / 1024).ToString());
                item.SubItems.Add(f);
                patchList.Items.Add(item);
                patchCount++;
            }
        }
        patchLabel.Text = game is null
            ? "No active game. Per-game patches live in GameData\\<game>\\patches."
            : $"GameData\\{game.Id}\\patches  ({patchCount} BPS file(s)) — double-click fills the BPS field";
        patchList.DoubleClick += (_, _) =>
        {
            if (patchList.SelectedItems.Count > 0 && patchList.SelectedItems[0].Tag is string p) patchBox.Text = p;
        };

        var listGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 8, 0, 0),
        };
        listGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        listGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        listGrid.Controls.Add(patchLabel, 0, 0);
        listGrid.Controls.Add(patchList, 0, 1);

        body.Controls.Add(listGrid);
        body.Controls.Add(grid);
        return page;
    }

    private void ApplyBps(string romText, string patchText, string outText)
    {
        var rom = romText.Trim();
        var patch = patchText.Trim();
        var output = outText.Trim();
        if (rom.Length == 0 || patch.Length == 0 || output.Length == 0)
        {
            SetStatus("ROM, BPS patch and output path are required.", Theme.Bad);
            return;
        }
        if (!File.Exists(rom)) { SetStatus("ROM not found: " + rom, Theme.Bad); return; }
        if (!File.Exists(patch)) { SetStatus("BPS patch not found: " + patch, Theme.Bad); return; }
        try
        {
            RunBusy(() =>
            {
                var sha = BpsPatcher.ApplyToFile(rom, patch, output, out var metadata);
                var g = _library.AddFromRom(output);
                g.Sha256 = sha;
                _library.Save(g);
                var meta = metadata.Trim();
                if (meta.Length > 40) meta = meta[..40] + "…";
                SetStatus($"Patched -> {output}  sha256 {sha[..16]}…  library entry {g.Id}" +
                          (meta.Length > 0 ? $"  metadata: {meta}" : ""), Theme.Good);
            });
        }
        catch (Exception ex)
        {
            SetStatus("BPS failed: " + ex.Message, Theme.Bad);
            MessageBox.Show(this, ex.Message, "BPS failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private Control BuildScriptsPage()
    {
        var (page, toolbar, body) = MakePage();
        var luasDir = LuaLibrary.ScriptsDir(_root);
        Directory.CreateDirectory(luasDir);

        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 44));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 56));

        // ---- top: library list (Luas\*.lua) with checkboxes ----
        var topPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Margin = new Padding(0, 0, 0, 6) };
        var activeLabel = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 30,
            ForeColor = Theme.Accent,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 9f),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Padding = new Padding(2, 0, 0, 0),
            Name = "luaActiveLabel",
        };
        var listHeader = Theme.Label("Lua library (Luas\\) - checked scripts are loaded together on Launch (Mupen --lua a;b;c)", Theme.Muted, size: 8.5f);
        listHeader.Dock = DockStyle.Top;
        listHeader.Height = 22;
        listHeader.TextAlign = ContentAlignment.MiddleLeft;

        var list = Theme.List();
        list.Name = "luaLibraryList";
        list.CheckBoxes = true;
        list.MultiSelect = false;
        AddColumn(list, "Script", 230);
        AddColumn(list, "Active", 60);
        AddColumn(list, "Size KB", 70);
        AddColumn(list, "Modified", 130);
        AddColumn(list, "Path", 520);
        topPanel.Controls.Add(list);
        topPanel.Controls.Add(listHeader);
        topPanel.Controls.Add(activeLabel);

        // ---- bottom: inline editor ----
        var editorPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Margin = new Padding(0, 4, 0, 0) };
        var editorBar = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = Theme.Bg };
        var editorLabel = Theme.Label("No script selected", Theme.Muted, bold: true, size: 9f);
        editorLabel.Name = "luaEditorLabel";
        editorLabel.Dock = DockStyle.Fill;
        editorLabel.TextAlign = ContentAlignment.MiddleLeft;
        editorLabel.AutoEllipsis = true;
        var saveButton = Theme.Button("Save script", primary: true);
        saveButton.Name = "luaSaveScript";
        saveButton.Dock = DockStyle.Right;
        saveButton.Margin = Padding.Empty;
        editorBar.Controls.Add(editorLabel);
        editorBar.Controls.Add(saveButton);

        var editor = Theme.TextBox("", multiline: true);
        editor.Name = "luaEditor";
        editor.Dock = DockStyle.Fill;
        editor.AcceptsReturn = true;
        editor.AcceptsTab = true;
        editor.ScrollBars = ScrollBars.Both;
        editor.WordWrap = false;
        editor.Font = new Font("Consolas", 9.5f);
        editor.MaxLength = 0;
        editor.Enabled = false;
        editorPanel.Controls.Add(editor);
        editorPanel.Controls.Add(editorBar);

        split.Controls.Add(topPanel, 0, 0);
        split.Controls.Add(editorPanel, 0, 1);

        var loading = false;
        var dirty = false;
        string? currentPath = null;

        void UpdateEditorHeader()
        {
            if (currentPath is null)
            {
                editorLabel.Text = "No script selected";
                editorLabel.ForeColor = Theme.Muted;
            }
            else
            {
                editorLabel.Text = (dirty ? "* " : "") + Path.GetFileName(currentPath) + "   " + Path.GetDirectoryName(currentPath);
                editorLabel.ForeColor = dirty ? Theme.Accent : Theme.Text;
            }
            saveButton.Enabled = currentPath is not null;
        }

        void SetDirty(bool value)
        {
            dirty = value;
            UpdateEditorHeader();
        }

        List<string> CheckedPaths()
        {
            var checkedRaw = new List<string>();
            foreach (ListViewItem item in list.CheckedItems)
                if (item.Tag is string p) checkedRaw.Add(p);
            return LuaLibrary.NormalizeSelection(_root, checkedRaw);
        }

        HashSet<string> ActiveFromConfig()
        {
            var raw = new List<string>();
            if (_cfg.ActiveLuaScripts is not null) raw.AddRange(_cfg.ActiveLuaScripts);
            if (!string.IsNullOrWhiteSpace(_cfg.ActiveLuaScript)) raw.Add(_cfg.ActiveLuaScript);
            return new HashSet<string>(LuaLibrary.NormalizeSelection(_root, raw), StringComparer.OrdinalIgnoreCase);
        }

        void UpdateActiveLabel()
        {
            var selected = CheckedPaths();
            if (selected.Count == 0)
            {
                var resolved = ProcessLauncher.ResolveActiveScript(_root, _cfg, _cfg.UseNightly);
                activeLabel.Text = "Launch Lua: no library script checked -> " +
                                   (resolved is null ? "(none)" : Path.GetFileName(resolved) + "  (" + resolved + ")");
            }
            else
            {
                activeLabel.Text = $"Launch Lua ({selected.Count}): " + string.Join("; ", selected.Select(p => Path.GetFileName(p)));
            }
        }

        void LoadEditor(string? path)
        {
            loading = true;
            try
            {
                if (path is null || !File.Exists(path))
                {
                    currentPath = null;
                    editor.Text = "";
                    editor.Enabled = false;
                    dirty = false;
                    UpdateEditorHeader();
                    return;
                }
                currentPath = path;
                editor.Text = LuaLibrary.Read(path);
                editor.Enabled = true;
                editor.SelectionStart = 0;
                editor.SelectionLength = 0;
                dirty = false;
                UpdateEditorHeader();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                currentPath = null;
                editor.Text = "";
                editor.Enabled = false;
                dirty = false;
                UpdateEditorHeader();
                SetStatus("Lua read failed: " + ex.Message, Theme.Bad);
            }
            finally
            {
                loading = false;
            }
        }

        void RefreshList(string? selectPath = null)
        {
            selectPath ??= currentPath;
            var active = ActiveFromConfig();
            loading = true;
            try
            {
                list.BeginUpdate();
                list.Items.Clear();
                foreach (var path in LuaLibrary.ListScripts(_root))
                {
                    var fi = new FileInfo(path);
                    var isActive = active.Contains(path);
                    var item = new ListViewItem(Path.GetFileName(path)) { Tag = path, Checked = isActive };
                    item.SubItems.Add(isActive ? "yes" : "");
                    item.SubItems.Add(Math.Max(1, (fi.Length + 1023) / 1024).ToString());
                    item.SubItems.Add(fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                    item.SubItems.Add(path);
                    list.Items.Add(item);
                }
                list.EndUpdate();
            }
            finally
            {
                loading = false;
            }

            ListViewItem? target = null;
            foreach (ListViewItem item in list.Items)
            {
                if (item.Tag is string p && selectPath is not null && p.Equals(selectPath, StringComparison.OrdinalIgnoreCase))
                {
                    target = item;
                    break;
                }
            }
            target ??= list.Items.Count > 0 ? list.Items[0] : null;
            loading = true;
            try
            {
                if (target is not null)
                {
                    target.Selected = true;
                    target.Focused = true;
                    target.EnsureVisible();
                }
            }
            finally
            {
                loading = false;
            }
            LoadEditor(target?.Tag as string);
            UpdateActiveLabel();
        }

        void SaveCurrent()
        {
            if (currentPath is null)
            {
                SetStatus("No Lua script selected.", Theme.Bad);
                return;
            }
            try
            {
                LuaLibrary.Save(currentPath, editor.Text);
                dirty = false;
                UpdateEditorHeader();
                SetStatus("Lua saved: " + Path.GetFileName(currentPath), Theme.Good);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                SetStatus("Lua save failed: " + ex.Message, Theme.Bad);
            }
        }

        list.ItemChecked += (_, e) =>
        {
            if (loading || e.Item?.Tag is not string) return;
            var checkedNow = CheckedPaths();
            _cfg.ActiveLuaScripts = checkedNow;
            _cfg.ActiveLuaScript = "";
            _cfg.Save(_root);
            var item = e.Item;
            if (item.SubItems.Count > 1) item.SubItems[1].Text = item.Checked ? "yes" : "";
            UpdateActiveLabel();
            SetStatus(
                "Launch Lua scripts: " + (checkedNow.Count == 0 ? "none checked -> SM64LuaRedux default" : string.Join("; ", checkedNow.Select(Path.GetFileName))),
                Theme.Good);
            if (item.Tag is string p && currentPath is not null && p.Equals(currentPath, StringComparison.OrdinalIgnoreCase))
                SetDirty(dirty);
        };

        list.SelectedIndexChanged += (_, _) =>
        {
            if (loading || list.SelectedItems.Count == 0) return;
            if (list.SelectedItems[0].Tag is string path && path.Equals(currentPath, StringComparison.OrdinalIgnoreCase)) return;
            LoadEditor(list.SelectedItems[0].Tag as string);
        };

        editor.TextChanged += (_, _) =>
        {
            if (!loading && currentPath is not null && !dirty) SetDirty(true);
        };
        editor.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.S)
            {
                SaveCurrent();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        };
        saveButton.Click += (_, _) => SaveCurrent();

        toolbar.Controls.Add(Theme.Button("Neues Lua erstellen", primary: true, onClick: (_, _) =>
        {
            try
            {
                var created = LuaLibrary.Create(_root);
                RefreshList(created);
                SetStatus("Created " + Path.GetFileName(created) + " in Luas\\ - check it to run on Launch, Ctrl+S saves.", Theme.Good);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                SetStatus("Create Lua failed: " + ex.Message, Theme.Bad);
            }
        }));
        toolbar.Controls.Add(Theme.Button("Reload", onClick: (_, _) =>
        {
            RefreshList();
            SetStatus("Lua library: " + list.Items.Count + " script(s) in " + luasDir);
        }));
        toolbar.Controls.Add(Theme.Button("Delete script", onClick: (_, _) =>
        {
            if (currentPath is null)
            {
                SetStatus("No Lua script selected.", Theme.Bad);
                return;
            }
            var fileName = Path.GetFileName(currentPath);
            var answer = MessageBox.Show(
                this,
                "Delete " + fileName + " from Luas?",
                "Delete Lua script",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;
            try
            {
                LuaLibrary.Delete(currentPath);
                _cfg.ActiveLuaScripts = (_cfg.ActiveLuaScripts ?? new List<string>())
                    .Where(p => !string.Equals(Path.GetFullPath(p), Path.GetFullPath(currentPath), StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (!string.IsNullOrWhiteSpace(_cfg.ActiveLuaScript) &&
                    Path.IsPathRooted(_cfg.ActiveLuaScript) &&
                    string.Equals(Path.GetFullPath(_cfg.ActiveLuaScript), Path.GetFullPath(currentPath), StringComparison.OrdinalIgnoreCase))
                    _cfg.ActiveLuaScript = "";
                _cfg.Save(_root);
                currentPath = null;
                RefreshList();
                SetStatus("Deleted Luas\\" + fileName, Theme.Good);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                SetStatus("Delete Lua failed: " + ex.Message, Theme.Bad);
            }
        }));
        toolbar.Controls.Add(Theme.Button("Reveal selected", onClick: (_, _) =>
        {
            if (currentPath is not null && File.Exists(currentPath)) RevealFile(currentPath);
        }));
        toolbar.Controls.Add(Theme.Button("Open Luas folder", onClick: (_, _) => OpenFolder(luasDir)));
        toolbar.Controls.Add(Theme.Button("Open Redux folder", onClick: (_, _) => OpenFolder(FolderLayout.ReduxDir(_root, _cfg.UseNightly))));

        body.Controls.Add(split);
        RefreshList();
        return page;
    }

    private Control BuildBruteforcePage()
    {
        var (page, toolbar, body) = MakePage();
        var rel = StroopConfig.GetBruteforcerModulesPath(_root) ?? "Bruteforcers";
        var modulesDir = Path.IsPathRooted(rel) ? rel : Path.Combine(FolderLayout.StroopDir(_root), rel);

        var pathLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = Theme.Muted,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 9f),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };
        var list = Theme.List();
        AddColumn(list, "Module", 320);
        AddColumn(list, "Size KB", 110);
        AddColumn(list, "Modified", 170);

        void RefreshList()
        {
            list.BeginUpdate();
            list.Items.Clear();
            if (Directory.Exists(modulesDir))
            {
                foreach (var f in Directory.EnumerateFiles(modulesDir).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    var fi = new FileInfo(f);
                    var item = new ListViewItem(Path.GetFileName(f)) { Tag = f };
                    item.SubItems.Add((fi.Length / 1024).ToString());
                    item.SubItems.Add(fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                    list.Items.Add(item);
                }
            }
            list.EndUpdate();
            pathLabel.Text = Directory.Exists(modulesDir)
                ? $"BruteforcerModulesPath: {modulesDir}  ({list.Items.Count} file(s)) — bruteforcing runs in STROOP's Bruteforce tab"
                : $"BruteforcerModulesPath: {modulesDir}  (folder missing — create it or fix Config.xml)";
        }

        RefreshList();
        list.DoubleClick += (_, _) =>
        {
            if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is string p) RevealFile(p);
        };

        toolbar.Controls.Add(Theme.Button("Start STROOP", primary: true, onClick: (_, _) =>
        {
            var pid = ProcessLauncher.StartStroop(_root);
            if (pid is null) SetStatus("STROOP.exe not found: " + FolderLayout.StroopExe(_root), Theme.Bad);
            else SetStatus($"Started STROOP, PID {pid}", Theme.Good);
        }));
        toolbar.Controls.Add(Theme.Button("Open STROOP folder", onClick: (_, _) => OpenFolder(FolderLayout.StroopDir(_root))));
        toolbar.Controls.Add(Theme.Button("Open modules folder", onClick: (_, _) => OpenFolder(modulesDir)));
        toolbar.Controls.Add(Theme.Button("Refresh", onClick: (_, _) =>
        {
            RefreshList();
            SetStatus("Bruteforce modules: " + list.Items.Count + " file(s)");
        }));

        body.Controls.Add(list);
        body.Controls.Add(pathLabel);
        return page;
    }

    private Control BuildDocsPage()
    {
        var (page, toolbar, body) = MakePage();
        var docs = new List<DocItem>();
        foreach (var (title, text) in BuiltInDocs)
            docs.Add(new DocItem(title, "built-in", null, text, BuiltInDocLinks.GetValueOrDefault(title, "")));

        var game = ActiveGame();
        var docsDir = game is null ? "" : FolderLayout.GameDataSubDir(_root, game.Id, "docs");
        if (docsDir.Length > 0 && Directory.Exists(docsDir))
        {
            foreach (var pattern in new[] { "*.md", "*.txt" })
            {
                foreach (var f in Directory.EnumerateFiles(docsDir, pattern).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    try { docs.Add(new DocItem(Path.GetFileName(f), "game docs", f, File.ReadAllText(f), "")); }
                    catch (IOException) { }
                }
            }
        }

        var list = Theme.List();
        AddColumn(list, "Document", 190);
        AddColumn(list, "Source", 80);
        list.Dock = DockStyle.Fill;

        var viewer = Theme.TextBox("", multiline: true, readOnly: true);
        viewer.Dock = DockStyle.Fill;
        viewer.Font = new Font("Segoe UI", 10f);
        viewer.WordWrap = true;
        viewer.ScrollBars = ScrollBars.Vertical;

        var linkLabel = new LinkLabel
        {
            AutoSize = true,
            BackColor = Theme.Bg,
            LinkColor = Theme.Accent,
            ActiveLinkColor = Theme.Accent,
            VisitedLinkColor = Theme.Accent,
            LinkBehavior = LinkBehavior.HoverUnderline,
            Font = new Font("Segoe UI", 9.5f),
            Margin = new Padding(0, 8, 0, 0),
            Text = "Link: —",
        };
        linkLabel.LinkClicked += (_, _) =>
        {
            if (linkLabel.Tag is not string url || url.Length == 0) return;
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                SetStatus("Unsupported link: " + url, Theme.Bad);
                return;
            }
            try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
            catch (Exception) { SetStatus("Could not open link.", Theme.Bad); }
        };

        void ShowDoc(DocItem d)
        {
            viewer.Text = d.Text.Replace("\r\n", "\n").Replace("\n", "\r\n");
            linkLabel.Tag = d.Link;
            if (d.Link.Length > 0)
            {
                linkLabel.Text = "Link: " + d.Link;
                linkLabel.Links.Clear();
                linkLabel.Links.Add(6, d.Link.Length, d.Link);
            }
            else
            {
                linkLabel.Text = "Link: —";
                linkLabel.Links.Clear();
            }
        }

        foreach (var d in docs)
        {
            var item = new ListViewItem(d.Title) { Tag = d };
            item.SubItems.Add(d.Source);
            list.Items.Add(item);
        }
        list.SelectedIndexChanged += (_, _) =>
        {
            if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is DocItem d) ShowDoc(d);
        };
        if (list.Items.Count > 0)
        {
            list.Items[0].Selected = true;
            if (list.Items[0].Tag is DocItem first) ShowDoc(first);
        }

        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.Controls.Add(viewer, 0, 0);
        right.Controls.Add(linkLabel, 0, 1);

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 1,
            ColumnCount = 2,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        list.Margin = new Padding(0, 0, 10, 0);
        grid.Controls.Add(list, 0, 0);
        grid.Controls.Add(right, 1, 0);
        body.Controls.Add(grid);

        return page;
    }

    private Control BuildConfigPage()
    {
        var (page, toolbar, body) = MakePage();
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 16,
            AutoScroll = true,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (var r = 0; r < 16; r++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var row = 0;
        void AddInfo(string label, string value)
        {
            var l = Theme.Label(label, Theme.Muted);
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            var v = new TextBox
            {
                Text = value,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Bg,
                ForeColor = Theme.Text,
                Font = new Font("Consolas", 9.5f),
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 0, 4),
            };
            grid.Controls.Add(l, 0, row);
            grid.Controls.Add(v, 1, row);
            grid.SetColumnSpan(v, 2);
            row++;
        }

        AddInfo("Root", _root);
        AddInfo("Config file", ManagerConfig.ConfigPath(_root));

        var romDir = Theme.TextBox(_cfg.RomSearchDirectory);
        romDir.Dock = DockStyle.Fill;
        romDir.Margin = new Padding(0, 4, 8, 4);
        var btnBrowse = Theme.Button("Browse…", onClick: (_, _) =>
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "ROM search directory",
                SelectedPath = Directory.Exists(romDir.Text) ? romDir.Text : _root,
            };
            if (dlg.ShowDialog(this) == DialogResult.OK) romDir.Text = dlg.SelectedPath;
        });
        var romLabel = Theme.Label("ROM search dir", Theme.Muted);
        romLabel.Dock = DockStyle.Fill;
        romLabel.TextAlign = ContentAlignment.MiddleLeft;
        grid.Controls.Add(romLabel, 0, row);
        grid.Controls.Add(romDir, 1, row);
        grid.Controls.Add(btnBrowse, 2, row);
        row++;

        var useNightly = Theme.Check("Use nightly host", _cfg.UseNightly);
        var launchStroop = Theme.Check("Start STROOP together with Mupen", _cfg.LaunchStroop);
        var backup = Theme.Check("Backup config.ini before the manager rewrites it", _cfg.BackupBeforeWrite);
        foreach (CheckBox chk in new[] { useNightly, launchStroop, backup })
        {
            grid.Controls.Add(chk, 1, row);
            grid.SetColumnSpan(chk, 2);
            row++;
        }

        AddInfo("Active game", string.IsNullOrEmpty(_cfg.ActiveGameId)
            ? "(none)"
            : _cfg.ActiveGameId + " — " + (ActiveGame()?.Name ?? "missing"));
        var activeLua = ProcessLauncher.ResolveActiveScripts(_root, _cfg, _cfg.UseNightly);
        AddInfo("Active Lua scripts", activeLua.Count == 0 ? "(none)" : string.Join("; ", activeLua.Select(Path.GetFileName)));
        AddInfo("Last import", string.IsNullOrEmpty(_cfg.LastImportSource) ? "(none)" : _cfg.LastImportSource);

        toolbar.Controls.Add(Theme.Button("Save", primary: true, onClick: (_, _) =>
        {
            _cfg.RomSearchDirectory = romDir.Text.Trim();
            _cfg.UseNightly = useNightly.Checked;
            _cfg.LaunchStroop = launchStroop.Checked;
            _cfg.BackupBeforeWrite = backup.Checked;
            _cfg.Save(_root);
            SetStatus("Saved Config\\manager.json", Theme.Good);
        }));
        toolbar.Controls.Add(Theme.Button("Reload", onClick: (_, _) => SelectCategory("config")));
        toolbar.Controls.Add(Theme.Button("Import from repack folder…", onClick: (_, _) => ImportFromRepackDialog()));
        toolbar.Controls.Add(Theme.Button("Open root folder", onClick: (_, _) => OpenFolder(_root)));

        body.Controls.Add(grid);
        return page;
    }

    private void ImportFromRepackDialog()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "Select the repack-main folder (contains STROOP-0.6.4, m64, repack-main\\repack-main)",
            ShowNewFolderButton = false,
        };
        if (Directory.Exists(_cfg.LastImportSource)) dlg.SelectedPath = _cfg.LastImportSource;
        else if (Directory.Exists(@"D:\emulator\repack-main")) dlg.SelectedPath = @"D:\emulator\repack-main";
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var src = dlg.SelectedPath;
        var answer = MessageBox.Show(this,
            $"Copy emulator, STROOP, movies and savestates from\n{src}\n\ninto\n{_root}\n\n" +
            "Existing files in the manager root are skipped. The source folder is not changed.",
            "Import", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
        if (answer != DialogResult.OK) return;

        try
        {
            RunBusy(() =>
            {
                var report = Importer.ImportRepack(src, _root);
                _cfg.LastImportSource = src;
                _cfg.Save(_root);
                var added = _library.ScanRomDirectory(_cfg.RomSearchDirectory);
                SetStatus($"Import: copied {report.Copied}, skipped {report.Skipped}; library {_library.Games.Count} game(s), {added} added", Theme.Good);
            });
            SelectCategory("config");
        }
        catch (Exception ex)
        {
            SetStatus("Import failed: " + ex.Message, Theme.Bad);
            MessageBox.Show(this, ex.Message, "Import failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
