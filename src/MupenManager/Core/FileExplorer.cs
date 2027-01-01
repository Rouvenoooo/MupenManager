namespace MupenManager.Core;

public sealed record ExplorerEntry(string FullPath, string Name, bool IsDirectory, long Size, DateTime Modified);

public sealed record ExplorerResult(bool Success, List<string> Paths, List<string> Errors)
{
    public string Summary =>
        Errors.Count == 0
            ? $"{Paths.Count} item(s) processed."
            : $"{Paths.Count} item(s) processed, {Errors.Count} error(s): " + string.Join("; ", Errors);
}

/// <summary>
/// File operations for the explorer page. Every path is resolved and checked against the
/// manager root so the page cannot touch files outside it.
/// </summary>
public static class FileExplorer
{
    public static string NormalizeRoot(string root) =>
        Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    public static bool IsInsideRoot(string root, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        string full;
        try { full = Path.GetFullPath(path); }
        catch (Exception) { return false; }
        var normRoot = NormalizeRoot(root);
        if (full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Equals(normRoot, StringComparison.OrdinalIgnoreCase))
            return true;
        return full.StartsWith(normRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsRoot(string root, string path)
    {
        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Equals(NormalizeRoot(root), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception) { return false; }
    }

    /// <summary>Resolves an absolute or root-relative path; returns null when it escapes the root.</summary>
    public static string? Resolve(string root, string pathOrRelative)
    {
        if (string.IsNullOrWhiteSpace(pathOrRelative)) return null;
        string candidate;
        try
        {
            candidate = Path.IsPathRooted(pathOrRelative)
                ? Path.GetFullPath(pathOrRelative)
                : Path.GetFullPath(Path.Combine(NormalizeRoot(root), pathOrRelative));
        }
        catch (Exception) { return null; }
        return IsInsideRoot(root, candidate) ? candidate : null;
    }

    /// <summary>Path relative to the manager root for display; "." for the root itself.</summary>
    public static string DisplayPath(string root, string path)
    {
        var normRoot = NormalizeRoot(root);
        var full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (full.Equals(normRoot, StringComparison.OrdinalIgnoreCase)) return ".";
        if (full.StartsWith(normRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return full[(normRoot.Length + 1)..];
        return full;
    }

    public static List<ExplorerEntry> List(string root, string dir)
    {
        var list = new List<ExplorerEntry>();
        if (!IsInsideRoot(root, dir) || !Directory.Exists(dir)) return list;
        try
        {
            foreach (var entry in Directory.EnumerateDirectories(dir))
            {
                try
                {
                    var info = new DirectoryInfo(entry);
                    list.Add(new ExplorerEntry(info.FullName, info.Name, true, 0, info.LastWriteTime));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            foreach (var entry in Directory.EnumerateFiles(dir))
            {
                try
                {
                    var info = new FileInfo(entry);
                    list.Add(new ExplorerEntry(info.FullName, info.Name, false, info.Length, info.LastWriteTime));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return list
            .OrderBy(e => e.IsDirectory ? 0 : 1)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static bool TryCreateFolder(string root, string parentDir, string name, out string created, out string error)
    {
        created = "";
        error = "";
        if (!IsInsideRoot(root, parentDir) || !Directory.Exists(parentDir))
        {
            error = "Parent folder is missing or outside the manager root.";
            return false;
        }
        var clean = (name ?? "").Trim();
        if (clean.Length == 0 || clean == "." || clean == ".." ||
            clean.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            error = "Invalid folder name.";
            return false;
        }
        var target = Path.Combine(parentDir, clean);
        if (!IsInsideRoot(root, target))
        {
            error = "Folder is outside the manager root.";
            return false;
        }
        if (Directory.Exists(target) || File.Exists(target))
        {
            error = "An item with that name already exists.";
            return false;
        }
        try
        {
            Directory.CreateDirectory(target);
            created = Path.GetFullPath(target);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
            return false;
        }
    }

    public static string UniqueCopyPath(string directory, string sourceName, bool isDirectory)
    {
        var stem = isDirectory ? sourceName : Path.GetFileNameWithoutExtension(sourceName);
        var ext = isDirectory ? "" : Path.GetExtension(sourceName);
        var candidate = Path.Combine(directory, sourceName);
        if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
        for (var n = 1; n < 10000; n++)
        {
            var suffix = n == 1 ? " - Copy" : $" - Copy ({n})";
            candidate = Path.Combine(directory, stem + suffix + ext);
            if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
        }
        throw new IOException("Could not find a free copy name for " + sourceName);
    }

    /// <summary>
    /// Copies or moves items into destDir. Existing names are not overwritten; the copy gets
    /// " - Copy" / " - Copy (n)". Moving onto the same folder is a no-op and reported as success.
    /// </summary>
    public static ExplorerResult Copy(string root, IEnumerable<string> sources, string destDir, bool move)
    {
        var paths = new List<string>();
        var errors = new List<string>();
        if (!IsInsideRoot(root, destDir) || !Directory.Exists(destDir))
        {
            errors.Add("Destination folder is missing or outside the manager root.");
            return new ExplorerResult(false, paths, errors);
        }
        foreach (var raw in sources)
        {
            if (!IsInsideRoot(root, raw))
            {
                errors.Add("Skipped outside root: " + raw);
                continue;
            }
            var source = Path.GetFullPath(raw);
            var isDir = Directory.Exists(source);
            if (!isDir && !File.Exists(source))
            {
                errors.Add("Missing: " + raw);
                continue;
            }
            if (IsRoot(root, source))
            {
                errors.Add("Cannot copy the manager root itself.");
                continue;
            }
            var sourceParent = Path.GetDirectoryName(source) ?? "";
            if (sourceParent.Equals(Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            {
                if (move)
                {
                    paths.Add(source);
                    continue;
                }
            }
            if (isDir)
            {
                var destFull = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar);
                if (destFull.Equals(source, StringComparison.OrdinalIgnoreCase) ||
                    destFull.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add("Cannot copy a folder into itself: " + Path.GetFileName(source));
                    continue;
                }
            }
            try
            {
                var target = UniqueCopyPath(destDir, Path.GetFileName(source), isDir);
                if (move)
                {
                    if (isDir) Directory.Move(source, target);
                    else File.Move(source, target);
                }
                else
                {
                    if (isDir) CopyDirectory(source, target);
                    else File.Copy(source, target, overwrite: false);
                }
                paths.Add(Path.GetFullPath(target));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(Path.GetFileName(source) + ": " + ex.Message);
            }
        }
        return new ExplorerResult(errors.Count == 0, paths, errors);
    }

    public static ExplorerResult Duplicate(string root, IEnumerable<string> sources)
    {
        var paths = new List<string>();
        var errors = new List<string>();
        foreach (var raw in sources)
        {
            if (!IsInsideRoot(root, raw))
            {
                errors.Add("Skipped outside root: " + raw);
                continue;
            }
            var source = Path.GetFullPath(raw);
            var isDir = Directory.Exists(source);
            if (!isDir && !File.Exists(source))
            {
                errors.Add("Missing: " + raw);
                continue;
            }
            if (IsRoot(root, source))
            {
                errors.Add("Cannot duplicate the manager root itself.");
                continue;
            }
            var parent = Path.GetDirectoryName(source);
            if (string.IsNullOrEmpty(parent))
            {
                errors.Add("No parent folder: " + raw);
                continue;
            }
            try
            {
                var target = UniqueCopyPath(parent, Path.GetFileName(source), isDir);
                if (isDir) CopyDirectory(source, target);
                else File.Copy(source, target, overwrite: false);
                paths.Add(Path.GetFullPath(target));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(Path.GetFileName(source) + ": " + ex.Message);
            }
        }
        return new ExplorerResult(errors.Count == 0, paths, errors);
    }

    public static bool TryRename(string root, string path, string newName, out string renamed, out string error)
    {
        renamed = "";
        error = "";
        if (!IsInsideRoot(root, path) || IsRoot(root, path))
        {
            error = "Cannot rename this item.";
            return false;
        }
        var source = Path.GetFullPath(path);
        var isDir = Directory.Exists(source);
        if (!isDir && !File.Exists(source))
        {
            error = "Item not found.";
            return false;
        }
        var clean = (newName ?? "").Trim();
        if (clean.Length == 0 || clean == "." || clean == ".." ||
            clean.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            error = "Invalid name.";
            return false;
        }
        var parent = Path.GetDirectoryName(source);
        if (string.IsNullOrEmpty(parent))
        {
            error = "Cannot rename this item.";
            return false;
        }
        var target = Path.Combine(parent, clean);
        if (!IsInsideRoot(root, target))
        {
            error = "Target is outside the manager root.";
            return false;
        }
        if (target.Equals(source, StringComparison.OrdinalIgnoreCase))
        {
            renamed = source;
            return true;
        }
        if (File.Exists(target) || Directory.Exists(target))
        {
            error = "An item with that name already exists.";
            return false;
        }
        try
        {
            if (isDir) Directory.Move(source, target);
            else File.Move(source, target);
            renamed = Path.GetFullPath(target);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Moves an item to Backups\Deleted\&lt;timestamp&gt;\ (never deletes permanently).
    /// The manager root and the Backups folder itself cannot be removed.
    /// </summary>
    public static bool TryDelete(string root, string path, out string movedTo, out string error)
    {
        movedTo = "";
        error = "";
        if (!IsInsideRoot(root, path) || IsRoot(root, path))
        {
            error = "Cannot delete this item.";
            return false;
        }
        var source = Path.GetFullPath(path);
        var isDir = Directory.Exists(source);
        if (!isDir && !File.Exists(source))
        {
            error = "Item not found.";
            return false;
        }
        var backups = Path.GetFullPath(Path.Combine(root, FolderLayout.BackupsDirName));
        if (source.TrimEnd(Path.DirectorySeparatorChar).Equals(backups.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
        {
            error = "Cannot delete the Backups folder.";
            return false;
        }
        try
        {
            var trash = Path.Combine(backups, "Deleted", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(trash);
            var target = UniqueCopyPath(trash, Path.GetFileName(source), isDir);
            if (isDir) Directory.Move(source, target);
            else File.Move(source, target);
            movedTo = Path.GetFullPath(target);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex.Message;
            return false;
        }
    }

    private static void CopyDirectory(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);
        foreach (var dir in Directory.EnumerateDirectories(sourceDir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(sourceDir, dir);
            Directory.CreateDirectory(Path.Combine(targetDir, rel));
        }
        foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(sourceDir, file);
            var dest = Path.Combine(targetDir, rel);
            var destDir = Path.GetDirectoryName(dest);
            if (!string.IsNullOrEmpty(destDir)) Directory.CreateDirectory(destDir);
            File.Copy(file, dest, overwrite: false);
        }
    }
}
