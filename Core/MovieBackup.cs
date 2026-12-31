using System.Text;

namespace MupenManager.Core;

/// <summary>
/// Time-machine snapshots for .m64 files. Each movie gets its own folder under
/// Backups\&lt;MovieName&gt;\ and keeps only the newest 15 snapshots.
/// </summary>
public static class MovieBackupStore
{
    public const int MaxPerMovie = 15;

    public static string MovieKey(string moviePath)
    {
        var stem = Path.GetFileNameWithoutExtension(moviePath);
        if (string.IsNullOrWhiteSpace(stem)) stem = "movie";
        var sb = new StringBuilder(stem.Length);
        var invalid = Path.GetInvalidFileNameChars();
        foreach (var c in stem)
            sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
        var cleaned = sb.ToString().Trim().TrimEnd('.');
        return cleaned.Length == 0 ? "movie" : cleaned;
    }

    public static string MovieDir(string root, string moviePath) =>
        Path.Combine(root, FolderLayout.BackupsDirName, MovieKey(moviePath));

    public static string? CreateSnapshot(string root, string moviePath, string reason = "")
    {
        if (string.IsNullOrWhiteSpace(moviePath)) return null;
        var full = Path.GetFullPath(moviePath);
        if (!File.Exists(full)) return null;

        var dir = MovieDir(root, full);
        Directory.CreateDirectory(dir);
        var stem = MovieKey(full);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        var tag = SanitizeReason(reason);
        var suffix = tag.Length > 0 ? "-" + tag : "";
        var candidate = Path.Combine(dir, $"{stem}-{stamp}{suffix}.m64");
        var n = 1;
        while (File.Exists(candidate))
            candidate = Path.Combine(dir, $"{stem}-{stamp}{suffix}-{n++}.m64");

        var tmp = candidate + ".tmp";
        try
        {
            File.Copy(full, tmp, overwrite: true);
            File.SetLastWriteTimeUtc(tmp, DateTime.UtcNow);
            File.Move(tmp, candidate);
            File.SetLastWriteTimeUtc(candidate, DateTime.UtcNow);
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
            throw;
        }
        Prune(dir, MaxPerMovie);
        return candidate;
    }

    public static IReadOnlyList<string> ListSnapshots(string root, string moviePath)
    {
        var dir = MovieDir(root, moviePath);
        if (!Directory.Exists(dir)) return Array.Empty<string>();
        return Directory.EnumerateFiles(dir, "*.m64")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ThenByDescending(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static void Prune(string dir, int maxToKeep = MaxPerMovie)
    {
        if (maxToKeep < 1) maxToKeep = 1;
        if (!Directory.Exists(dir)) return;
        var keep = Directory.EnumerateFiles(dir, "*.m64")
            .Select(f => new FileInfo(f))
            .OrderByDescending(fi => fi.LastWriteTimeUtc)
            .ThenByDescending(fi => fi.Name, StringComparer.OrdinalIgnoreCase)
            .Take(maxToKeep)
            .Select(fi => fi.FullName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(dir, "*.m64").ToList())
        {
            if (keep.Contains(file)) continue;
            try { File.Delete(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static string SanitizeReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return "";
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(reason.Length);
        foreach (var c in reason.Trim())
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_') sb.Append(c);
            else if (c is ' ' or '.') sb.Append('-');
        }
        return sb.ToString().Trim('-');
    }
}
