using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private TutorialOverlay? _tutorialOverlay;

    private void StartTutorial()
    {
        if (_tutorialOverlay is not null) return;
        var overlay = new TutorialOverlay(BuildTutorialSteps())
        {
            Dock = DockStyle.Fill,
            Name = "tutorialOverlay",
        };
        overlay.Finished += skipped => EndTutorial(overlay, skipped);
        _tutorialOverlay = overlay;
        Controls.Add(overlay);
        overlay.BringToFront();
        overlay.Start();
    }

    private void EndTutorial(TutorialOverlay overlay, bool skipped)
    {
        if (!ReferenceEquals(_tutorialOverlay, overlay)) return;
        _tutorialOverlay = null;
        _cfg.TutorialCompleted = true;
        _cfg.Save(_root);
        SetStatus(skipped ? "Tutorial skipped." : "Tutorial completed.", Theme.Good);

        void Cleanup()
        {
            if (Controls.Contains(overlay)) Controls.Remove(overlay);
            overlay.Dispose();
        }

        if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)Cleanup);
        else Cleanup();
    }

    private IReadOnlyList<TutorialStep> BuildTutorialSteps()
    {
        Control? InPage(string name) =>
            _pageHost.Controls.Find(name, true).OfType<Control>().FirstOrDefault();

        return new List<TutorialStep>
        {
            new(
                "Navigation / Sidebar",
                "The sidebar on the left reaches every section: Library, Instances, Emulator, Download, M64s, Savestates, " +
                "Bruteforcer, Splicer, Input-Editor, Scripts, Bruteforce, Patches, Tools, Docs, Files and Config. One click " +
                "switches the page and the active entry is highlighted. The header shows the page summary; the ? button " +
                "in the top bar restarts this tour at any time.",
                null,
                () => new Control?[] { _rail }),
            new(
                "Emulator Download",
                "Download the Mupen64 host here: pick Stable or Nightly in the list, then \"Download latest\". " +
                "\"Use for launch\" sets the host that the top-right Launch button starts, \"Start Mupen\" starts " +
                "mupen64.exe directly and \"Open folder\" opens the installation folder.",
                () => SelectCategory("download"),
                () => new Control?[] { InPage("downloadButtons") }),
            new(
                "Library & Launch",
                "\"Scan ROM folder\" finds N64 ROMs in the configured folder, \"Add ROM\" adds a single file and " +
                "\"Download covers\" fetches missing cover art. Double-click a game card or press \"Launch\" to start " +
                "the active game in Mupen64 with the checked Lua scripts.",
                () => SelectCategory("library"),
                () => new Control?[] { InPage("pageToolbar") }),
            new(
                "Emulator & Video Capture",
                "This page shows the active host, applies config.ini for legacy hosts, edits the five Mupen hotkeys " +
                "and manages the VfW codec. \"Video Capture Codec\" stores the handler FourCC in avi.cfg and VFW mode " +
                "in config.json; \"Install UtVideo Codec (x64)\" installs UtVideo and \"Set Capture-Safe Plugin\" selects " +
                "the built-in TAS Video or a compatible external video plugin. MP4 exports always force UtVideo ULY0 " +
                "before recording.",
                () => SelectCategory("emulator"),
                () => new Control?[] { InPage("videoCapturePanel") }),
            new(
                "M64s, Export & Auto-Watch",
                "The movie list matches the right ROM automatically from the .m64 header. \"Read-Only\" protects the " +
                "movie when opening; auto fast-forward to frame X and the 2-minute autosave (5 slots) live in the " +
                "\"TAS Start\" tab. \"Export as MP4\" records through Mupen's AVI capture and converts with FFmpeg: pick " +
                "\"Source\" or \"720p60 (Standard / Discord)\" in the preset list, captures of 10 KB or less are rejected. " +
                "\"Burn in N64 Input Display & Frame-Counter\" draws a compact bottom-left HUD with the stick circle, " +
                "lit A/B/Z/Start/L/R/C shapes, X/Y values, frame counter and rerecord count into the exported MP4. " +
                "\"Auto-Watch & Encode (.avi -> 720p60 MP4)\" converts every manual .avi recording in M64s\\, Movies\\ " +
                "and Videos\\.capture to Videos\\<name>_720p60.mp4 as soon as Mupen finishes writing it.",
                () => SelectCategory("movies"),
                () => new Control?[] { InPage("pageToolbar") }),
            new(
                "Savestates",
                "Every .st and .savestate in Savestates\\ is listed with the movie it belongs to by name. Double-click " +
                "copies the state temporarily next to the movie and starts Mupen64 with --rom ROM --st STATE; when " +
                "Mupen exits the state is moved back into Savestates\\.",
                () => SelectCategory("savestates"),
                () => new Control?[] { InPage("pageToolbar") }),
            new(
                "Bruteforcer",
                "Pick start savestate and target movie, then set the frame window FROM_FRAME to TO_FRAME: before it " +
                "the state runs unchanged, only these frames are mutated. Anti-Bonk filters crashes, auto-chaining " +
                "appends better segments; \"Inject record into .m64 (Replay mode)\" feeds the chain into the movie. " +
                "The \"SM64 Trick-Presets\" list fills the setup for Sign-Dive Speed-Chain, BLJ Rhythm Optimizer, " +
                "Longjump / Run-Up Optimizer and Loading-Screen RNG Finder (0x8038EEE0, target index 0..65113); " +
                "manual edits switch the preset back to Custom.",
                () => SelectCategory("bruteforcer"),
                () => new Control?[] { InPage("pageToolbar") }),
            new(
                "Splicer",
                "Build a new movie from the prefix of Movie A (frames 0..InsertAt-1) and the inclusive frame range " +
                "From..To of Movie B. The result is written next to Movie A as <name>_spliced.m64 with frames and VI " +
                "counts updated in the header. Existing movies are snapshotted to Backups\\ before writing; " +
                "\"Open in Mupen (Read-Only off)\" launches the result in edit mode. The 2D Run Diff canvas compares " +
                "Track A and Track B (.xyz or .m64 with a companion track): X/Z trails, hover/frame slider, position " +
                "delta and frame difference.",
                () => SelectCategory("splicer"),
                () => new Control?[] { InPage("pageToolbar") }),
            new(
                "Input-Editor",
                "Load a .m64 to edit every input frame as a row: Frame #, Stick X/Y and the 14 button checkboxes. " +
                "Double-click or press Space/F2 to edit a cell. Insert neutral frames before the selected row or " +
                "delete selected rows; \"Save as new .m64\" writes a new file with header 0x18 = frame count and " +
                "0x0C = frame count * 2, snapshotting an existing output to Backups\\ first.",
                () => SelectCategory("input-editor"),
                () => new Control?[] { InPage("pageToolbar") }),
            new(
                "Scripts, Tools, Files & Config",
                "The remaining sidebar tabs: Scripts manages Luas\\*.lua with checkbox selection, inline editor and " +
                "Create new Lua; Patches applies BPS patches to a copy of a ROM; Bruteforce lists STROOP modules; Tools " +
                "downloads helper tools; Docs holds the built-in reference; Files browses the manager root (copy, cut, " +
                "paste, duplicate, rename, delete to Backups\\Deleted, shortcuts); Instances launches several Mupen64 " +
                "windows with per-instance ROM/Lua and arranges them; Config saves manager settings and imports a " +
                "repack folder.",
                () => SelectCategory("files"),
                () => new Control?[] { InPage("pageToolbar") }),
        };
    }
}
