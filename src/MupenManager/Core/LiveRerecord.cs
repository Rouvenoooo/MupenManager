using System.Text;

namespace MupenManager.Core;

public sealed record LiveRerecordLuaOptions(
    string TriggerFile,
    string StatusFile,
    string BackupDir,
    string SavestateDir,
    string MovieKey,
    int TargetFrame);

public sealed record LiveRerecordStatus(
    bool Success,
    int Frame,
    string BackupPath,
    string SavestatePath,
    string Message);

/// <summary>
/// File handshake between the WinForms overlay and the generated Mupen Lua script.
/// The overlay writes a trigger flag in a per-session temp folder; the script writes
/// backup + savestate, switches the movie to recording and answers with a status file.
/// </summary>
public sealed class LiveRerecordSession : IDisposable
{
    public const string TriggerFileName = "rerecord.trigger";
    public const string StatusFileName = "rerecord.status";

    private int _disposed;

    private LiveRerecordSession(string root, string moviePath, string movieKey, string tempDir, int targetFrame)
    {
        Root = root;
        MoviePath = moviePath;
        MovieKey = movieKey;
        TempDir = tempDir;
        TargetFrame = targetFrame;
        TriggerPath = Path.Combine(tempDir, TriggerFileName);
        StatusPath = Path.Combine(tempDir, StatusFileName);
        BackupDir = Path.Combine(root, FolderLayout.BackupsDirName);
        SavestateDir = FolderLayout.SavestatesDir(root);
    }

    public string Root { get; }
    public string MoviePath { get; }
    public string MovieKey { get; }
    public string TempDir { get; }
    public string TriggerPath { get; }
    public string StatusPath { get; }
    public string BackupDir { get; }
    public string SavestateDir { get; }

    /// <summary>1-based editor frame for automatic fast-forward + rerecord; 0 means manual only.</summary>
    public int TargetFrame { get; }

    public static LiveRerecordSession Create(string root, string moviePath, int targetFrame = 0)
    {
        if (string.IsNullOrWhiteSpace(moviePath)) throw new ArgumentException("Movie path is required.", nameof(moviePath));
        var full = Path.GetFullPath(moviePath);
        var key = MovieBackupStore.MovieKey(full);
        var tempDir = Path.Combine(Path.GetTempPath(), "MupenManager", "rerecord", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        Directory.CreateDirectory(Path.Combine(root, FolderLayout.BackupsDirName));
        Directory.CreateDirectory(FolderLayout.SavestatesDir(root));
        return new LiveRerecordSession(root, full, key, tempDir, Math.Max(0, targetFrame));
    }

    public string BackupPathFor(int frame, string timestamp) =>
        Path.Combine(BackupDir, $"{MovieKey}_before_rerecord_f{frame}_{timestamp}.m64");

    public string SavestatePathFor(int frame) =>
        Path.Combine(SavestateDir, $"{MovieKey}_rerecord_f{frame}.st");

    public LiveRerecordLuaOptions ToLuaOptions() =>
        new(TriggerPath, StatusPath, BackupDir, SavestateDir, MovieKey, TargetFrame);

    public void RequestTrigger()
    {
        if (Volatile.Read(ref _disposed) != 0) return;
        try
        {
            if (File.Exists(StatusPath)) File.Delete(StatusPath);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        Directory.CreateDirectory(TempDir);
        FileUtil.WriteAllTextAtomic(TriggerPath, "trigger\n");
    }

    public LiveRerecordStatus? ReadStatus()
    {
        if (Volatile.Read(ref _disposed) != 0) return null;
        string text;
        try
        {
            if (!File.Exists(StatusPath)) return null;
            using var fs = new FileStream(StatusPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(fs, Encoding.UTF8);
            text = reader.ReadToEnd();
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }

        if (text.Length == 0) return null;
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var kind = lines[0].Trim();
        if (kind.Length == 0) return null;

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Length == 0) continue;
            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            values[line[..eq].Trim()] = line[(eq + 1)..];
        }

        if (kind.Equals("OK", StringComparison.OrdinalIgnoreCase))
        {
            if (!values.TryGetValue("FRAME", out var frameText) || !int.TryParse(frameText, out var frame)) return null;
            values.TryGetValue("BACKUP", out var backup);
            values.TryGetValue("STATE", out var state);
            return new LiveRerecordStatus(true, frame, backup ?? "", state ?? "", "");
        }
        if (kind.Equals("ERR", StringComparison.OrdinalIgnoreCase))
        {
            values.TryGetValue("MESSAGE", out var message);
            return new LiveRerecordStatus(false, 0, "", "", message ?? "Unbekannter Fehler");
        }
        return null;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try
        {
            if (Directory.Exists(TempDir)) Directory.Delete(TempDir, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
