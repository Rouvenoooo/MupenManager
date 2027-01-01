using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using System.Windows.Forms;

namespace MupenManager.Core;

/// <summary>One saved multi-instance preset: a ROM plus the Lua script(s) started with it.</summary>
public sealed class MultiInstanceSpec
{
    [JsonPropertyName("label")]
    public string Label { get; set; } = "";

    [JsonPropertyName("rom_path")]
    public string RomPath { get; set; } = "";

    /// <summary>One Lua path, or several joined with ';' (Mupen64 1.5.0-8 start_lua separator).</summary>
    [JsonPropertyName("lua_path")]
    public string LuaPath { get; set; } = "";
}

public sealed record MultiLaunchResult(int Pid, string Label, string RomPath, string LuaArgument);

public sealed record RunningMupen(int Pid, string Title, IntPtr WindowHandle);

public enum WindowLayoutMode
{
    Grid,
    SideBySide,
    Stacked,
    Cascade,
}

/// <summary>
/// Starts additional mupen64.exe processes, each with its own ROM and Lua scripts.
/// Every instance reads the same modern host config.json; the command line decides ROM
/// and Lua per instance. Legacy plugin-folder hosts get config.ini applied once, then
/// start with the ROM path like ProcessLauncher.
/// </summary>
public static class MupenMultiLauncher
{
    public static List<string> ResolveLuaPaths(string root, bool nightly, string? raw)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(raw)) return result;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var piece in raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var value = piece.Trim();
            if (value.Length == 0) continue;
            var candidates = Path.IsPathRooted(value)
                ? new[] { value }
                : new[]
                {
                    Path.Combine(FolderLayout.LuasDir(root), value),
                    Path.Combine(FolderLayout.MupenDir(root, nightly), value),
                    Path.Combine(root, value),
                };
            string? found = null;
            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate)) { found = Path.GetFullPath(candidate); break; }
            }
            if (found is null) throw new FileNotFoundException("Lua script not found: " + value, value);
            if (seen.Add(found)) result.Add(found);
        }
        return result;
    }

    public static string? ResolveLuaArgument(string root, ManagerConfig cfg, string? raw)
    {
        var scripts = ResolveLuaPaths(root, cfg.UseNightly, raw);
        if (scripts.Count == 0) return null;
        if (scripts.Any(s => s.Contains(';')))
            throw new InvalidOperationException("Lua script paths must not contain ';' because Mupen uses it as the multi-script separator.");
        return string.Join(";", scripts);
    }

    public static string BuildArguments(bool modern, string romPath, string? luaArgument)
    {
        if (!modern) return FileUtil.Quote(romPath);
        var args = "--rom " + FileUtil.Quote(romPath);
        if (!string.IsNullOrEmpty(luaArgument)) args += " --lua " + FileUtil.Quote(luaArgument);
        return args;
    }

    public static MultiLaunchResult Launch(string root, ManagerConfig cfg, MultiInstanceSpec spec)
    {
        if (string.IsNullOrWhiteSpace(spec.RomPath) || !File.Exists(spec.RomPath))
            throw new FileNotFoundException("ROM not found.", spec.RomPath);
        var exe = FolderLayout.MupenExe(root, cfg.UseNightly);
        if (!File.Exists(exe))
            throw new FileNotFoundException("mupen64.exe not found. Download or import the emulator first.", exe);

        var modern = ProcessLauncher.IsModernHost(root, cfg.UseNightly);
        if (!modern && !string.IsNullOrWhiteSpace(spec.LuaPath))
            throw new InvalidOperationException(
                "Per-instance Lua requires the modern single-folder host (mupen64 1.5.0-8 repack); " +
                "legacy hosts only read lua_script_path from config.ini.");
        if (!modern) ProcessLauncher.ApplyMupenConfig(root, cfg, cfg.UseNightly);
        var lua = modern ? ResolveLuaArgument(root, cfg, spec.LuaPath) : null;
        var arguments = BuildArguments(modern, Path.GetFullPath(spec.RomPath), lua);

        var psi = new ProcessStartInfo
        {
            FileName = exe,
            Arguments = arguments,
            WorkingDirectory = FolderLayout.MupenDir(root, cfg.UseNightly),
            UseShellExecute = false,
        };
        var process = Process.Start(psi) ?? throw new InvalidOperationException("mupen64.exe did not start.");
        var label = spec.Label.Trim();
        if (label.Length == 0) label = Path.GetFileNameWithoutExtension(spec.RomPath);
        return new MultiLaunchResult(process.Id, label, Path.GetFullPath(spec.RomPath), lua ?? "");
    }
}

/// <summary>
/// Enumerates running mupen64 processes and arranges their top-level windows by handle.
/// Layout math is pure (ComputeLayout) so it can be tested without a desktop session.
/// </summary>
public static class MupenWindows
{
    private const int SwRestore = 9;

    [DllImport("user32.dll")]
    private static extern bool MoveWindow(IntPtr hWnd, int x, int y, int width, int height, bool repaint);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private const uint WmClose = 0x0010;

    public static List<RunningMupen> Enumerate()
    {
        var result = new List<RunningMupen>();
        foreach (var process in Process.GetProcessesByName("mupen64"))
        {
            try
            {
                var handle = process.MainWindowHandle;
                var title = handle == IntPtr.Zero ? "" : process.MainWindowTitle;
                result.Add(new RunningMupen(process.Id, title, handle));
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
            }
            finally
            {
                process.Dispose();
            }
        }
        return result.OrderBy(r => r.Pid).ToList();
    }

    public static IReadOnlyList<Rectangle> ComputeLayout(int count, Rectangle area, WindowLayoutMode mode, int gap = 6)
    {
        var slots = new List<Rectangle>();
        if (count <= 0 || area.Width <= 0 || area.Height <= 0) return slots;
        gap = Math.Max(0, gap);
        if (mode == WindowLayoutMode.Cascade)
        {
            var w = Math.Max(200, Math.Min(area.Width, (int)(area.Width * 0.72f)));
            var h = Math.Max(150, Math.Min(area.Height, (int)(area.Height * 0.72f)));
            var spanX = Math.Max(0, area.Width - w);
            var spanY = Math.Max(0, area.Height - h);
            var stepX = count > 1 ? spanX / (count - 1) : 0;
            var stepY = count > 1 ? spanY / (count - 1) : 0;
            for (var i = 0; i < count; i++)
                slots.Add(new Rectangle(area.X + i * stepX, area.Y + i * stepY, w, h));
            return slots;
        }

        int cols;
        int rows;
        switch (mode)
        {
            case WindowLayoutMode.SideBySide:
                cols = count;
                rows = 1;
                break;
            case WindowLayoutMode.Stacked:
                cols = 1;
                rows = count;
                break;
            default:
                cols = (int)Math.Ceiling(Math.Sqrt(count));
                rows = (int)Math.Ceiling(count / (double)cols);
                break;
        }
        var cellW = Math.Max(160, (area.Width - gap * (cols - 1)) / cols);
        var cellH = Math.Max(120, (area.Height - gap * (rows - 1)) / rows);
        for (var i = 0; i < count; i++)
        {
            var col = i % cols;
            var row = i / cols;
            slots.Add(new Rectangle(area.X + col * (cellW + gap), area.Y + row * (cellH + gap), cellW, cellH));
        }
        return slots;
    }

    /// <summary>Moves every valid handle into a layout slot and returns how many windows were placed.</summary>
    public static int Arrange(IReadOnlyList<IntPtr> handles, WindowLayoutMode mode, Rectangle? area = null, int gap = 6)
    {
        var valid = handles.Where(h => h != IntPtr.Zero && IsWindow(h)).ToList();
        if (valid.Count == 0) return 0;
        var work = area ?? (Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720));
        var slots = ComputeLayout(valid.Count, work, mode, gap);
        var applied = 0;
        for (var i = 0; i < valid.Count && i < slots.Count; i++)
        {
            ShowWindow(valid[i], SwRestore);
            if (MoveWindow(valid[i], slots[i].X, slots[i].Y, slots[i].Width, slots[i].Height, true))
                applied++;
        }
        SetForegroundWindow(valid[0]);
        return applied;
    }

    public static bool Focus(IntPtr handle)
    {
        if (handle == IntPtr.Zero || !IsWindow(handle)) return false;
        ShowWindow(handle, SwRestore);
        return SetForegroundWindow(handle);
    }

    public static bool CloseWindow(IntPtr handle)
    {
        if (handle == IntPtr.Zero || !IsWindow(handle)) return false;
        return PostMessage(handle, WmClose, IntPtr.Zero, IntPtr.Zero);
    }
}
