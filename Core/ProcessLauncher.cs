using System.Diagnostics;

namespace MupenManager.Core;

public sealed record LaunchResult(int MupenPid, int? StroopPid, string? LuaScript);

public static class ProcessLauncher
{
    /// <summary>
    /// Resolves the Lua scripts passed to Mupen. ActiveLuaScripts (library multi-selection) wins
    /// when it contains at least one existing file; otherwise ActiveLuaScript (absolute, relative
    /// to the manager root, the Luas folder or the Mupen directory); otherwise SM64LuaRedux.
    /// </summary>
    public static List<string> ResolveActiveScripts(string root, ManagerConfig cfg, bool nightly)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            var value = raw.Trim();
            var candidates = Path.IsPathRooted(value)
                ? new[] { value }
                : new[]
                {
                    Path.Combine(FolderLayout.LuasDir(root), value),
                    Path.Combine(FolderLayout.MupenDir(root, nightly), value),
                    Path.Combine(root, value),
                };
            foreach (var candidate in candidates)
            {
                if (!File.Exists(candidate)) continue;
                var full = Path.GetFullPath(candidate);
                if (seen.Add(full)) result.Add(full);
                return;
            }
        }

        if (cfg.ActiveLuaScripts is not null)
            foreach (var script in cfg.ActiveLuaScripts) Add(script);
        if (result.Count == 0) Add(cfg.ActiveLuaScript);
        if (result.Count == 0)
        {
            var fallback = FolderLayout.ReduxScript(root, nightly);
            if (File.Exists(fallback)) result.Add(Path.GetFullPath(fallback));
        }
        return result;
    }

    /// <summary>First active script, kept for callers that need a single display path.</summary>
    public static string? ResolveActiveScript(string root, ManagerConfig cfg, bool nightly) =>
        ResolveActiveScripts(root, cfg, nightly).FirstOrDefault();

    /// <summary>
    /// Mupen64 1.5.0-8 start_lua splits --lua on ';' and loads each entry as a Lua script
    /// (src/Views.Win32/components/CLI.cpp). Paths must not contain ';'.
    /// </summary>
    public static string? ResolveLuaArgument(string root, ManagerConfig cfg, bool nightly)
    {
        var scripts = ResolveActiveScripts(root, cfg, nightly);
        if (scripts.Count == 0) return null;
        if (scripts.Any(s => s.Contains(';')))
            throw new InvalidOperationException("Lua script paths must not contain ';' because Mupen uses it as the multi-script separator.");
        return string.Join(";", scripts);
    }

    /// <summary>
    /// True for the single-folder Mupen64 1.5.0-8 repack (and any host without a populated
    /// legacy plugin folder or config.ini): takes --rom/--lua on the command line. An empty
    /// plugin folder is shipped by the repack and does not make a host legacy.
    /// </summary>
    public static bool IsModernHost(string root, bool nightly)
    {
        if (!File.Exists(FolderLayout.MupenExe(root, nightly))) return false;
        var pluginDir = FolderLayout.MupenPluginDir(root, nightly);
        if (!Directory.Exists(pluginDir)) return true;
        if (!File.Exists(FolderLayout.MupenIni(root, nightly))) return true;
        try
        {
            return !Directory.EnumerateFileSystemEntries(pluginDir).Any();
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>
    /// Writes machine-specific paths into the chosen host's config.ini before launch.
    /// Legacy plugin-folder hosts get the ini rewrite; single-folder repacks and hosts
    /// without config.ini keep their own settings and are left untouched.
    /// Returns the Lua script path that was written (or null).
    /// </summary>
    public static string? ApplyMupenConfig(string root, ManagerConfig cfg, bool nightly)
    {
        var iniPath = FolderLayout.MupenIni(root, nightly);
        if (IsModernHost(root, nightly) || !File.Exists(iniPath))
            return ResolveActiveScript(root, cfg, nightly);

        if (cfg.BackupBeforeWrite)
            File.Copy(iniPath, FolderLayout.BackupPath(root, "mupen-config"), overwrite: true);

        var script = ResolveActiveScript(root, cfg, nightly);
        var pluginDir = FolderLayout.MupenPluginDir(root, nightly);

        var ini = IniDocument.Load(iniPath);
        ini.Set("config", "rom_directory", cfg.RomSearchDirectory);
        ini.Set("config", "plugins_directory", @".\plugin\");
        ini.Set("config", "selected_video_plugin", Path.Combine(pluginDir, "TASVideo.dll"));
        ini.Set("config", "selected_audio_plugin", Path.Combine(pluginDir, "TASAudio.dll"));
        ini.Set("config", "selected_input_plugin", Path.Combine(pluginDir, "TASInput.dll"));
        ini.Set("config", "selected_rsp_plugin", Path.Combine(pluginDir, "TASRSP.dll"));
        ini.Set("config", "lua_script_path", script ?? "");
        ini.Save(iniPath);
        return script;
    }

    public static LaunchResult Launch(string root, ManagerConfig cfg, GameEntry game)
    {
        if (!File.Exists(game.RomPath))
            throw new FileNotFoundException("ROM not found.", game.RomPath);
        var exe = FolderLayout.MupenExe(root, cfg.UseNightly);
        if (!File.Exists(exe))
            throw new FileNotFoundException("mupen64.exe not found. Import the emulator first.", exe);

        ApplyMupenConfig(root, cfg, cfg.UseNightly);
        string? script = null;
        if (IsModernHost(root, cfg.UseNightly))
        {
            script = ResolveLuaArgument(root, cfg, cfg.UseNightly);
        }
        var arguments = IsModernHost(root, cfg.UseNightly)
            ? "--rom " + FileUtil.Quote(game.RomPath) + (script is not null ? " --lua " + FileUtil.Quote(script) : "")
            : FileUtil.Quote(game.RomPath);

        var psi = new ProcessStartInfo
        {
            FileName = exe,
            Arguments = arguments,
            WorkingDirectory = FolderLayout.MupenDir(root, cfg.UseNightly),
            UseShellExecute = false,
        };
        var mupen = Process.Start(psi) ?? throw new InvalidOperationException("mupen64.exe did not start.");

        int? stroopPid = null;
        if (cfg.LaunchStroop) stroopPid = StartStroop(root);

        return new LaunchResult(mupen.Id, stroopPid, script);
    }

    public static int? StartStroop(string root)
    {
        var exe = FolderLayout.StroopExe(root);
        if (!File.Exists(exe)) return null;
        var psi = new ProcessStartInfo
        {
            FileName = exe,
            WorkingDirectory = FolderLayout.StroopDir(root),
            UseShellExecute = false,
        };
        return Process.Start(psi)?.Id;
    }
}
