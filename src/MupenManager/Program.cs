using System.Runtime.InteropServices;
using System.Windows.Forms;
using MupenManager.Core;
using MupenManager.UI;

namespace MupenManager;

internal static class Program
{
    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    [STAThread]
    private static int Main(string[] args)
    {
        string? rootArg = null;
        string? importArg = null;
        var help = false;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--root" when i + 1 < args.Length:
                    rootArg = args[++i];
                    break;
                case "--import" when i + 1 < args.Length:
                    importArg = args[++i];
                    break;
                case "--help":
                case "-h":
                    help = true;
                    break;
            }
        }

        if (help || importArg is not null)
        {
            AttachConsole(-1);
            if (help)
            {
                Console.WriteLine("MupenManager [--root <manager root>] [--import <repack folder>]");
                return 0;
            }
            return RunImport(importArg!, rootArg);
        }

        var rootDir = ResolveRoot(rootArg);
        FolderLayout.Ensure(rootDir);
        var startupCfg = ManagerConfig.Load(rootDir);
        ApplicationConfiguration.Initialize();
        var lightTheme = string.Equals(startupCfg.ThemeId, "light", StringComparison.OrdinalIgnoreCase);
#pragma warning disable WFO5001
        Application.SetColorMode(lightTheme ? SystemColorMode.Classic : SystemColorMode.Dark);
#pragma warning restore WFO5001
        Application.Run(new MainForm(rootDir));
        return 0;
    }

    public static string ResolveRoot(string? arg)
    {
        if (!string.IsNullOrWhiteSpace(arg)) return Path.GetFullPath(arg);
        var env = Environment.GetEnvironmentVariable("MUPENMANAGER_ROOT");
        if (string.IsNullOrWhiteSpace(env)) env = Environment.GetEnvironmentVariable("N64MANAGER_ROOT");
        if (string.IsNullOrWhiteSpace(env)) env = Environment.GetEnvironmentVariable("TASMANAGER_ROOT");
        if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);
        return AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
    }

    private static int RunImport(string source, string? rootArg)
    {
        var root = ResolveRoot(rootArg);
        try
        {
            FolderLayout.Ensure(root);
            var cfg = ManagerConfig.Load(root);
            var report = Importer.ImportRepack(source, root);
            Console.WriteLine($"Copied {report.Copied}, skipped {report.Skipped}");
            foreach (var note in report.Notes) Console.WriteLine("  " + note);

            cfg.LastImportSource = Path.GetFullPath(source);
            cfg.Save(root);

            var lib = new GameLibrary(root);
            lib.Load();
            var added = lib.ScanRomDirectory(cfg.RomSearchDirectory);
            Console.WriteLine($"Library: {lib.Games.Count} game(s), {added} added from {cfg.RomSearchDirectory}");
            var coverResults = CoverArt.FetchMissingAsync(root, lib.Games).GetAwaiter().GetResult();
            var localCovers = coverResults.Count(r => r.Outcome == CoverOutcome.Local);
            var covers = coverResults.Count(r => r.Outcome == CoverOutcome.Downloaded);
            var noMatch = coverResults.Count(r => r.Outcome == CoverOutcome.NoMatch);
            var failedCovers = coverResults.Count(r => r.Outcome == CoverOutcome.Failed);
            if (coverResults.Count > 0)
                Console.WriteLine($"Covers: {localCovers} local, {covers} downloaded, {noMatch} no match, {failedCovers} failed");
            Console.WriteLine("Root: " + root);
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERROR: " + ex.Message);
            return 1;
        }
    }
}
