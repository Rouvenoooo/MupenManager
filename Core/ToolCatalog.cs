namespace MupenManager.Core;

public enum ToolSourceKind
{
    Web,
    GitHubRelease,
    GitHubArchive
}

public sealed record ToolDefinition(
    string Id,
    string Name,
    string TypeLabel,
    string Summary,
    string Usage,
    ToolSourceKind Kind,
    string SourceUrl,
    string Repo,
    string FallbackUrl,
    string FolderName,
    string[] ExeNames,
    string[] RequiredFiles)
{
    public string OpenLabel => Kind != ToolSourceKind.Web ? "Download latest"
        : Id == "bps_patcher" ? "Open patcher"
        : "Open website";
}

/// <summary>Tool list for the Tools category. Download URLs are resolved at click time.</summary>
public static class ToolCatalog
{
    public static readonly IReadOnlyList<ToolDefinition> All = new List<ToolDefinition>
    {
        new(
            Id: "mupen64_site",
            Name: "Mupen64 Website",
            TypeLabel: "Website",
            Summary: "Official Mupen64 Organization site (mupen64.com): releases, repack downloads and docs for Mupen64, SM64 Lua Redux, ugui and STROOP.",
            Usage: "Opens https://mupen64.com/ in the default browser. The Emulator Download category uses the same site's releases " +
                   "page to fetch the newest stable Mupen64 repack; this entry is the direct link to the site itself.",
            Kind: ToolSourceKind.Web,
            SourceUrl: "https://mupen64.com/",
            Repo: "",
            FallbackUrl: "",
            FolderName: "",
            ExeNames: Array.Empty<string>(),
            RequiredFiles: Array.Empty<string>()),

        new(
            Id: "bps_patcher",
            Name: "BPS Patcher",
            TypeLabel: "Web tool",
            Summary: "Online BPS patcher on hack64.net. Patch a .z64 with a .bps file in the browser, nothing to install.",
            Usage: "Opens hack64.net/tools/patcher.php in the default browser. Pick the ROM, pick the BPS patch, press Patch and download the patched ROM. " +
                   "For local patching without a browser use the PATCHES page; it verifies both CRCs before writing.",
            Kind: ToolSourceKind.Web,
            SourceUrl: "https://hack64.net/tools/patcher.php",
            Repo: "",
            FallbackUrl: "",
            FolderName: "",
            ExeNames: Array.Empty<string>(),
            RequiredFiles: Array.Empty<string>()),

        new(
            Id: "stroop_refactor",
            Name: "STROOP Refactor",
            TypeLabel: "GitHub release",
            Summary: "FramePerfection's STROOP refactor. RAM watch and memory editor for Mupen64: object grid, M64 piano roll, map, hacks and TAS helpers.",
            Usage: "Download grabs the latest release zip and extracts it to Tools\\STROOP-Refactor. Start launches STROOP.exe from there. " +
                   "Launch STROOP.exe directly (not from Windows search), connect to the running mupen64.exe and check that the ROM version matches.",
            Kind: ToolSourceKind.GitHubRelease,
            SourceUrl: "https://github.com/FramePerfection/STROOP/releases",
            Repo: "FramePerfection/STROOP",
            FallbackUrl: "https://github.com/FramePerfection/STROOP/releases/download/v0.9.2/STROOP.zip",
            FolderName: "STROOP-Refactor",
            ExeNames: new[] { "STROOP.exe" },
            RequiredFiles: Array.Empty<string>()),

        new(
            Id: "wafel",
            Name: "WAFEL",
            TypeLabel: "GitHub release",
            Summary: "WAFEL TAS framework and brute-force backend. Its Python bindings and unlocked libsm64 DLLs drive the brute-force scripts and GUI.",
            Usage: "Download grabs the latest Windows x64 release zip (about 200 MB) and extracts it to Tools\\WAFEL. Start runs wafel.exe. " +
                   "Select the SM64 ROM once so WAFEL unlocks libsm64\\sm64_<region>.dll; those DLLs are what the Python scripts load.",
            Kind: ToolSourceKind.GitHubRelease,
            SourceUrl: "https://github.com/branpk/wafel/releases",
            Repo: "branpk/wafel",
            FallbackUrl: "https://github.com/branpk/wafel/releases/download/v0.8.5/wafel_0_8_5_win_x64.zip",
            FolderName: "WAFEL",
            ExeNames: new[] { "wafel.exe" },
            RequiredFiles: Array.Empty<string>()),

        new(
            Id: "camera_scripts",
            Name: "Camera Scripts",
            TypeLabel: "GitHub archive",
            Summary: "MikeXander's SM64 TAS scripts. Camera 2.0 custom camera creator/playback and curve-fit camera, RNG brute-forcers, routing scripts.",
            Usage: "Download grabs the repository archive and extracts it to Tools\\CameraScripts with Camera\\1.0 and Camera\\2.0. " +
                   "Load a .lua from there in Mupen via the Lua Script menu (SM64LuaRedux). Scripts that require RNG.lua need it next to the movie.",
            Kind: ToolSourceKind.GitHubArchive,
            SourceUrl: "https://github.com/MikeXander/SM64Scripts",
            Repo: "MikeXander/SM64Scripts",
            FallbackUrl: "https://github.com/MikeXander/SM64Scripts/archive/refs/heads/master.zip",
            FolderName: "CameraScripts",
            ExeNames: Array.Empty<string>(),
            RequiredFiles: new[] { @"Camera\2.0\Config.lua" }),

        new(
            Id: "bruteforce_scripts",
            Name: "Bruteforce Scripts",
            TypeLabel: "GitHub archive",
            Summary: "ap00001111's SM64 brute-force scripts: bruteforce.py, RNG test, coin RNG, walk RNG, resync, setup.py and helper Lua scripts.",
            Usage: "Download grabs the repository archive and extracts it to Tools\\BruteforceScripts. Run setup.py once and give it the WAFEL libsm64 DLL path and thread count. " +
                   "Needs the WAFEL Python bindings plus numpy and psutil. Copy the scripts into a working folder before running them.",
            Kind: ToolSourceKind.GitHubArchive,
            SourceUrl: "https://github.com/ap00001111/sm64bruteforcescripts",
            Repo: "ap00001111/sm64bruteforcescripts",
            FallbackUrl: "https://github.com/ap00001111/sm64bruteforcescripts/archive/refs/heads/main.zip",
            FolderName: "BruteforceScripts",
            ExeNames: Array.Empty<string>(),
            RequiredFiles: new[] { @"scripts\bruteforce.py" }),

        new(
            Id: "bruteforce_gui",
            Name: "Bruteforce GUI",
            TypeLabel: "GitHub release",
            Summary: "tjk113's SM64 Bruteforce GUI. Graphical front end for WAFEL brute-force scripts with fitness weights, targets and conditional options.",
            Usage: "Download grabs the latest release zip and extracts it to Tools\\BruteforceGUI. Start launches SM64BruteforceGUI.exe. " +
                   "Set the libsm64 DLL path and base .m64, then press Ctrl+B to run; output is written next to the input as <name>.bruteforced.m64.",
            Kind: ToolSourceKind.GitHubRelease,
            SourceUrl: "https://github.com/tjk113/sm64-bruteforce-gui/releases",
            Repo: "tjk113/sm64-bruteforce-gui",
            FallbackUrl: "https://github.com/tjk113/sm64-bruteforce-gui/releases/download/v1.0.2/SM64BruteforceGUIv1.0.2.zip",
            FolderName: "BruteforceGUI",
            ExeNames: new[] { "SM64BruteforceGUI.exe" },
            RequiredFiles: Array.Empty<string>()),
    };
}
