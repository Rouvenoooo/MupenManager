namespace MupenManager.Core;

/// <summary>
/// Watches the movie folders and the capture folder for manual .avi recordings and
/// converts each finished capture to &lt;stem&gt;_720p60.mp4 with the 720p60 export preset.
/// File events only enqueue candidates; a timer converts a file once its size is stable,
/// it is larger than 10 KB and it can be opened for reading.
/// </summary>
public sealed class MovieAutoWatcher : IDisposable
{
    public const string OutputSuffix = "_720p60";
    public const string PresetId = "720p60";
    private const int StableDelayMs = 1800;
    private const int TickMs = 750;

    private sealed class Candidate
    {
        public DateTime LastEventUtc;
        public long LastLength;
    }

    private readonly string _root;
    private readonly Action<string> _log;
    private readonly Action<string, string?> _completed;
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly object _gate = new();
    private readonly Dictionary<string, Candidate> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _converting = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _smallReported = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Threading.Timer _timer;
    private readonly CancellationTokenSource _cts = new();
    private bool _paused;
    private bool _disposed;

    public MovieAutoWatcher(string root, Action<string> log, Action<string, string?> completed)
    {
        _root = root;
        _log = log;
        _completed = completed;
        foreach (var dir in WatchDirs(root))
        {
            try
            {
                Directory.CreateDirectory(dir);
                var watcher = new FileSystemWatcher(dir, "*.avi")
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite |
                                   NotifyFilters.Size | NotifyFilters.CreationTime,
                };
                watcher.Created += (_, e) => Enqueue(e.FullPath);
                watcher.Changed += (_, e) => Enqueue(e.FullPath);
                watcher.Renamed += (_, e) => Enqueue(e.FullPath);
                watcher.Error += (_, e) => _log("Auto-Watch watcher error in " + dir + ": " + e.GetException().Message);
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                _log("Auto-Watch cannot watch " + dir + ": " + ex.Message);
            }
        }
        _timer = new System.Threading.Timer(OnTick, null, TickMs, TickMs);
    }

    /// <summary>Folders monitored for finished .avi recordings.</summary>
    public static IReadOnlyList<string> WatchDirs(string root)
    {
        var list = new List<string>();
        void Add(string path)
        {
            var full = Path.GetFullPath(path);
            if (!list.Contains(full, StringComparer.OrdinalIgnoreCase)) list.Add(full);
        }

        Add(MovieStateStore.MoviesDir(root));
        Add(VideoExport.CaptureDir(root));
        foreach (var extra in new[]
                 {
                     Path.Combine(root, FolderLayout.MoviesDirName),
                     Path.Combine(root, FolderLayout.LegacyMoviesDirName),
                 })
        {
            if (Directory.Exists(extra)) Add(extra);
        }
        return list;
    }

    /// <summary>Output path for a capture: Videos\ folder, same stem, _720p60.mp4 suffix.</summary>
    public static string OutputPathFor(string root, string aviPath)
    {
        var stem = Path.GetFileNameWithoutExtension(aviPath);
        return Path.Combine(VideoExport.VideosDir(root), stem + OutputSuffix + ".mp4");
    }

    /// <summary>Ignores events while a one-click export handles its own capture file.</summary>
    public void Pause()
    {
        lock (_gate)
        {
            _paused = true;
            _pending.Clear();
        }
    }

    public void Resume()
    {
        lock (_gate)
        {
            _paused = false;
        }
    }

    private void Enqueue(string path)
    {
        if (_disposed) return;
        try
        {
            var full = Path.GetFullPath(path);
            if (!full.EndsWith(".avi", StringComparison.OrdinalIgnoreCase)) return;
            long length;
            try { length = new FileInfo(full).Length; }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            lock (_gate)
            {
                if (_paused || _disposed) return;
                _pending[full] = new Candidate { LastEventUtc = DateTime.UtcNow, LastLength = length };
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException or UnauthorizedAccessException)
        {
            // Malformed watcher event path: ignore.
        }
    }

    private void OnTick(object? state)
    {
        if (_disposed) return;
        var now = DateTime.UtcNow;
        List<string>? ready = null;
        lock (_gate)
        {
            if (_paused || _disposed) return;
            foreach (var pair in _pending.ToList())
            {
                var path = pair.Key;
                var candidate = pair.Value;
                if (!File.Exists(path))
                {
                    _pending.Remove(path);
                    continue;
                }
                long length;
                try { length = new FileInfo(path).Length; }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }

                if (length != candidate.LastLength)
                {
                    candidate.LastLength = length;
                    candidate.LastEventUtc = now;
                    continue;
                }
                if ((now - candidate.LastEventUtc).TotalMilliseconds < StableDelayMs) continue;

                if (length <= VideoExport.MinCaptureBytes)
                {
                    if ((now - candidate.LastEventUtc).TotalMilliseconds >= StableDelayMs * 2)
                    {
                        _pending.Remove(path);
                        if (_smallReported.Add(path))
                            _log($"Auto-Watch: skipped {Path.GetFileName(path)} ({length} bytes; not larger than 10 KB).");
                    }
                    continue;
                }

                if (IsFileLocked(path))
                {
                    candidate.LastEventUtc = now;
                    continue;
                }

                _pending.Remove(path);
                ready ??= new List<string>();
                ready.Add(path);
            }
        }

        if (ready is null) return;
        foreach (var path in ready) StartConversion(path);
    }

    private static bool IsFileLocked(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return false;
        }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }

    private void StartConversion(string aviPath)
    {
        lock (_gate)
        {
            if (_paused || _disposed || !_converting.Add(aviPath)) return;
        }

        var output = OutputPathFor(_root, aviPath);
        var token = _cts.Token;
        _ = Task.Run(async () =>
        {
            string? error = null;
            try
            {
                VideoExport.ValidateCaptureSize(aviPath);
                var ffmpeg = VideoExport.FindFfmpeg(_root) ?? await VideoExport.EnsureFfmpegAsync(_root, null, token).ConfigureAwait(false);
                _log($"Auto-Watch: encoding {Path.GetFileName(aviPath)} -> {Path.GetFileName(output)} ...");
                await VideoExport.ConvertAsync(
                    ffmpeg,
                    aviPath,
                    output,
                    18,
                    "medium",
                    PresetId,
                    line => _log("Auto-Watch FFmpeg: " + line),
                    token).ConfigureAwait(false);
                _log("Auto-Watch: saved " + output);
            }
            catch (OperationCanceledException)
            {
                error = "cancelled";
            }
            catch (Exception ex)
            {
                error = ex.Message;
                _log("Auto-Watch failed for " + Path.GetFileName(aviPath) + ": " + ex.Message);
            }
            finally
            {
                lock (_gate)
                {
                    _converting.Remove(aviPath);
                }
            }
            if (!_disposed) _completed(output, error);
        });
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _pending.Clear();
        }
        foreach (var watcher in _watchers)
        {
            try { watcher.EnableRaisingEvents = false; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException) { }
            watcher.Dispose();
        }
        _watchers.Clear();
        try { _cts.Cancel(); }
        catch (ObjectDisposedException) { }
        _timer.Dispose();
        _cts.Dispose();
    }
}
