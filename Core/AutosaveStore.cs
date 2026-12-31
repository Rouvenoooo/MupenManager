namespace MupenManager.Core;

/// <summary>
/// Auto-saves written by the generated Lua timer live strictly under
/// Autosaves\&lt;MovieName&gt;\ and never in Savestates\.
/// </summary>
public static class AutosaveStore
{
    public const int SlotCount = 5;

    public static string MovieDir(string root, string moviePath) =>
        Path.Combine(FolderLayout.AutosavesDir(root), MovieBackupStore.MovieKey(moviePath));

    public static string SlotPath(string dir, int slot) =>
        Path.Combine(dir, $"autosave_{slot}.st");

    public static IReadOnlyList<string> List(string root, string moviePath)
    {
        var dir = MovieDir(root, moviePath);
        if (!Directory.Exists(dir)) return Array.Empty<string>();
        return Directory.EnumerateFiles(dir, "autosave_*.st")
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string? FindMovieForState(string root, string statePath)
    {
        if (string.IsNullOrWhiteSpace(statePath)) return null;
        var full = Path.GetFullPath(statePath);
        var autosaveRoot = Path.GetFullPath(FolderLayout.AutosavesDir(root));
        var prefix = autosaveRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                     Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        var relative = full[prefix.Length..];
        var separator = relative.IndexOfAny(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar });
        if (separator <= 0) return null;
        var key = relative[..separator];
        var moviesDir = MovieStateStore.MoviesDir(root);
        if (!Directory.Exists(moviesDir)) return null;
        foreach (var movie in Directory.EnumerateFiles(moviesDir, "*.m64")
                     .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            if (MovieBackupStore.MovieKey(movie).Equals(key, StringComparison.OrdinalIgnoreCase))
                return movie;
        }
        return null;
    }
}
