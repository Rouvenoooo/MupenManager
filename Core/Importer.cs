namespace MupenManager.Core;

public sealed class ImportReport
{
    public int Copied { get; set; }
    public int Skipped { get; set; }
    public List<string> Notes { get; } = new();
}

/// <summary>
/// Copies an existing repack folder into the manager layout. Never moves and
/// never deletes anything in the source folder.
/// </summary>
public static class Importer
{
    public static ImportReport ImportRepack(string sourceRoot, string managerRoot, bool overwrite = false)
    {
        if (!Directory.Exists(sourceRoot))
            throw new DirectoryNotFoundException("Source folder not found: " + sourceRoot);

        FolderLayout.Ensure(managerRoot);

        var report = new ImportReport();
        var src = Path.GetFullPath(sourceRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var stable = FindDir(src, new[] { @"repack-main\repack-main\stable", @"repack-main\stable", "stable" });
        var nightly = FindDir(src, new[] { @"repack-main\repack-main\nightly", @"repack-main\nightly", "nightly" });
        var stroop = FindDir(src, new[] { "STROOP-0.6.4", "STROOP" });
        var m64 = FindDir(src, new[] { "m64" });
        var swp = FindDir(src, new[] { "swp" });

        if (stable is not null)
        {
            CopyDir(stable, FolderLayout.MupenDir(managerRoot, nightly: false), overwrite, report);
            report.Notes.Add("stable: " + stable);
        }
        else report.Notes.Add("stable: not found in source");

        if (nightly is not null)
        {
            CopyDir(nightly, FolderLayout.MupenDir(managerRoot, nightly: true), overwrite, report);
            report.Notes.Add("nightly: " + nightly);
        }
        else report.Notes.Add("nightly: not found in source");

        if (stroop is not null)
        {
            CopyDir(stroop, FolderLayout.StroopDir(managerRoot), overwrite, report);
            report.Notes.Add("stroop: " + stroop);
        }
        else report.Notes.Add("stroop: not found in source");

        if (m64 is not null)
        {
            foreach (var file in Directory.EnumerateFiles(m64))
            {
                var ext = Path.GetExtension(file);
                if (ext.Equals(".m64", StringComparison.OrdinalIgnoreCase))
                    CopyFile(file, Path.Combine(FolderLayout.MoviesDir(managerRoot), Path.GetFileName(file)), overwrite, report);
                else if (ext.Equals(".st", StringComparison.OrdinalIgnoreCase))
                    CopyFile(file, Path.Combine(managerRoot, FolderLayout.SavestatesDirName, Path.GetFileName(file)), overwrite, report);
            }
            report.Notes.Add("movies/savestates: " + m64);
        }
        else report.Notes.Add("m64: not found in source");

        foreach (var file in Directory.EnumerateFiles(src, "*.st"))
            CopyFile(file, Path.Combine(managerRoot, FolderLayout.SavestatesDirName, Path.GetFileName(file)), overwrite, report);

        if (swp is not null)
        {
            CopyDir(swp, Path.Combine(managerRoot, FolderLayout.GameDataDirName, "swp"), overwrite, report);
            report.Notes.Add("swp: " + swp);
        }

        return report;
    }

    private static string? FindDir(string src, string[] candidates)
    {
        foreach (var rel in candidates)
        {
            var p = Path.Combine(src, rel.Replace('\\', Path.DirectorySeparatorChar));
            if (Directory.Exists(p)) return p;
        }
        return null;
    }

    private static void CopyDir(string from, string to, bool overwrite, ImportReport report)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(from, dir);
            Directory.CreateDirectory(Path.Combine(to, rel));
        }
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(from, file);
            CopyFile(file, Path.Combine(to, rel), overwrite, report);
        }
    }

    private static void CopyFile(string from, string to, bool overwrite, ImportReport report)
    {
        if (File.Exists(to) && !overwrite)
        {
            report.Skipped++;
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.Copy(from, to, overwrite: true);
        report.Copied++;
    }
}
