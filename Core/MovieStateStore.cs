namespace MupenManager.Core;

/// <summary>
/// Separates movies (*.m64) from savestates (*.st / *.savestate) and links states to
/// movies by file name. Movies live in FolderLayout.MoviesDir(root), states in Savestates.
/// </summary>
public static class MovieStateStore
{
    private static readonly string[] StateExtensions = { ".st", ".savestate" };

    public static bool IsStateFile(string path)
    {
        var ext = Path.GetExtension(path);
        return StateExtensions.Any(e => e.Equals(ext, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsMovieFile(string path) =>
        Path.GetExtension(path).Equals(".m64", StringComparison.OrdinalIgnoreCase);

    public static string MoviesDir(string root) => FolderLayout.MoviesDir(root);

    public static string StatesDir(string root) => FolderLayout.SavestatesDir(root);

    /// <summary>
    /// True when the state belongs to the movie: same stem, or the movie stem followed by
    /// a separator and more text ("movie.st", "movie 1.st", "movie - anchor.st").
    /// </summary>
    public static bool MatchesMovie(string stateFileName, string movieFileName)
    {
        var stateStem = Path.GetFileNameWithoutExtension(stateFileName);
        var movieStem = Path.GetFileNameWithoutExtension(movieFileName);
        if (movieStem.Length == 0) return false;
        if (stateStem.Equals(movieStem, StringComparison.OrdinalIgnoreCase)) return true;
        if (stateStem.Length <= movieStem.Length) return false;
        if (!stateStem.StartsWith(movieStem, StringComparison.OrdinalIgnoreCase)) return false;
        var next = stateStem[movieStem.Length];
        return next is ' ' or '_' or '-' or '.' or '(' or '[' or '+';
    }

    public static IReadOnlyList<string> LinkedStates(string root, string moviePath)
    {
        var dir = StatesDir(root);
        if (!Directory.Exists(dir)) return Array.Empty<string>();
        var movieName = Path.GetFileName(moviePath);
        return Directory.EnumerateFiles(dir)
            .Where(f => IsStateFile(f) && MatchesMovie(Path.GetFileName(f), movieName))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string? FindMovieForState(string root, string statePath)
    {
        var autoMovie = AutosaveStore.FindMovieForState(root, statePath);
        if (autoMovie is not null) return autoMovie;
        var dir = MoviesDir(root);
        if (!Directory.Exists(dir)) return null;
        var stateName = Path.GetFileName(statePath);
        string? best = null;
        var bestLen = -1;
        foreach (var movie in Directory.EnumerateFiles(dir, "*.m64"))
        {
            if (!MatchesMovie(stateName, Path.GetFileName(movie))) continue;
            var len = Path.GetFileNameWithoutExtension(movie).Length;
            if (len > bestLen)
            {
                bestLen = len;
                best = movie;
            }
        }
        return best;
    }

    /// <summary>
    /// Moves every state file from the movie folder into Savestates. Identical copies are
    /// dropped; a newer copy replaces the old state after backing it up; an older copy is
    /// kept in Backups instead of overwriting a newer state.
    /// </summary>
    public static IReadOnlyList<string> Sweep(string root)
    {
        var notes = new List<string>();
        var moviesDir = MoviesDir(root);
        var statesDir = StatesDir(root);
        Directory.CreateDirectory(statesDir);
        if (!Directory.Exists(moviesDir)) return notes;

        foreach (var source in Directory.EnumerateFiles(moviesDir).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList())
        {
            if (!IsStateFile(source)) continue;
            var name = Path.GetFileName(source);
            var target = Path.Combine(statesDir, name);
            try
            {
                if (!File.Exists(target))
                {
                    File.Move(source, target);
                    notes.Add($"{name}: moved to Savestates");
                    continue;
                }

                var src = new FileInfo(source);
                var dst = new FileInfo(target);
                if (src.Length == dst.Length && src.LastWriteTimeUtc == dst.LastWriteTimeUtc)
                {
                    File.Delete(source);
                    continue;
                }
                if (src.LastWriteTimeUtc >= dst.LastWriteTimeUtc)
                {
                    var backup = FolderLayout.BackupPath(root, "savestate-" + Path.GetFileNameWithoutExtension(name));
                    File.Copy(target, backup, overwrite: true);
                    File.Move(source, target, overwrite: true);
                    notes.Add($"{name}: updated Savestates (old copy backed up)");
                }
                else
                {
                    var backup = FolderLayout.BackupPath(root, "savestate-old-" + Path.GetFileNameWithoutExtension(name));
                    File.Move(source, backup);
                    notes.Add($"{name}: older copy kept in Backups");
                }
            }
            catch (IOException ex)
            {
                notes.Add($"{name}: skipped ({ex.Message})");
            }
            catch (UnauthorizedAccessException ex)
            {
                notes.Add($"{name}: skipped ({ex.Message})");
            }
        }
        return notes;
    }

    /// <summary>Copies linked states next to the movie so Mupen can find them during a session.</summary>
    public static IReadOnlyList<string> CopyStatesForSession(string root, string moviePath)
    {
        var copied = new List<string>();
        var moviesDir = Path.GetDirectoryName(moviePath);
        if (string.IsNullOrEmpty(moviesDir)) return copied;
        Directory.CreateDirectory(moviesDir);
        foreach (var state in LinkedStates(root, moviePath))
        {
            var target = Path.Combine(moviesDir, Path.GetFileName(state));
            if (Path.GetFullPath(target).Equals(Path.GetFullPath(state), StringComparison.OrdinalIgnoreCase))
                continue;
            try
            {
                File.Copy(state, target, overwrite: true);
                File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(state));
                copied.Add(Path.GetFileName(state));
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
        return copied;
    }

    /// <summary>Copies one state into the movie folder for a temporary --st launch.</summary>
    public static string PrepareStateForSession(string root, string statePath)
    {
        var moviesDir = MoviesDir(root);
        Directory.CreateDirectory(moviesDir);
        var target = Path.Combine(moviesDir, Path.GetFileName(statePath));
        if (Path.GetFullPath(target).Equals(Path.GetFullPath(statePath), StringComparison.OrdinalIgnoreCase))
            return target;
        File.Copy(statePath, target, overwrite: true);
        File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(statePath));
        return target;
    }
}

/// <summary>
/// Watches the movie and savestate folders and sweeps states out of the movie folder.
/// Disabled while a movie session is active so Mupen can create and update states there.
/// </summary>
public sealed class StateFolderWatcher : IDisposable
{
    private readonly string _root;
    private readonly FileSystemWatcher? _movies;
    private readonly FileSystemWatcher? _states;
    private readonly System.Threading.Timer _timer;
    private volatile bool _enabled = true;
    private int _disposed;

    public event Action<IReadOnlyList<string>>? Changed;

    public StateFolderWatcher(string root)
    {
        _root = root;
        _movies = MakeWatcher(MovieStateStore.MoviesDir(root));
        _states = MakeWatcher(MovieStateStore.StatesDir(root));
        _timer = new System.Threading.Timer(OnTimer, null, Timeout.Infinite, Timeout.Infinite);
    }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            if (value) Schedule();
        }
    }

    private FileSystemWatcher? MakeWatcher(string dir)
    {
        if (!Directory.Exists(dir)) return null;
        var w = new FileSystemWatcher(dir)
        {
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
            EnableRaisingEvents = true,
        };
        w.Created += OnFsEvent;
        w.Changed += OnFsEvent;
        w.Deleted += OnFsEvent;
        w.Renamed += OnFsRenamed;
        w.Error += (_, _) => Schedule();
        return w;
    }

    private void OnFsEvent(object sender, FileSystemEventArgs e) => Schedule();

    private void OnFsRenamed(object sender, RenamedEventArgs e) => Schedule();

    private void Schedule()
    {
        if (!_enabled || Volatile.Read(ref _disposed) != 0) return;
        try { _timer.Change(700, Timeout.Infinite); }
        catch (ObjectDisposedException) { }
    }

    private void OnTimer(object? state)
    {
        if (!_enabled || Volatile.Read(ref _disposed) != 0) return;
        IReadOnlyList<string> notes;
        try { notes = MovieStateStore.Sweep(_root); }
        catch (Exception ex) { notes = new[] { "sweep failed: " + ex.Message }; }
        Changed?.Invoke(notes);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _movies?.Dispose();
        _states?.Dispose();
        _timer.Dispose();
    }
}
