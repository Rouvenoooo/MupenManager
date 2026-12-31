using System.Text;

namespace MupenManager.Core;

/// <summary>Lua script library stored in Luas\. All files are plain .lua scripts.</summary>
public static class LuaLibrary
{
    public const string DefaultNewName = "neues_lua";

    public static string ScriptsDir(string root) => FolderLayout.LuasDir(root);

    public static List<string> ListScripts(string root)
    {
        var dir = ScriptsDir(root);
        if (!Directory.Exists(dir)) return new List<string>();
        return Directory.EnumerateFiles(dir, "*.lua", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFullPath)
            .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string SanitizeName(string? desired)
    {
        var name = (desired ?? "").Trim();
        if (name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        name = name.Trim().TrimEnd('.');
        return name.Length == 0 ? DefaultNewName : name;
    }

    /// <summary>Creates a new script under Luas\ without overwriting an existing file.</summary>
    public static string Create(string root, string? desiredName = null)
    {
        var dir = ScriptsDir(root);
        Directory.CreateDirectory(dir);
        var stem = SanitizeName(desiredName);
        var path = Path.Combine(dir, stem + ".lua");
        var n = 2;
        while (File.Exists(path))
        {
            path = Path.Combine(dir, $"{stem}_{n}.lua");
            n++;
        }
        var fileName = Path.GetFileName(path);
        var content =
            $"-- {fileName}\n" +
            "-- Created in MupenManager. Scripts checked in the Lua library run together on Launch.\n\n";
        FileUtil.WriteAllTextAtomic(path, content);
        return Path.GetFullPath(path);
    }

    public static string Read(string path) => File.ReadAllText(path, Encoding.UTF8);

    public static void Save(string path, string text)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Lua script not found.", path);
        FileUtil.WriteAllTextAtomic(path, text.Replace("\r\n", "\n"));
    }

    public static bool Delete(string path)
    {
        if (!File.Exists(path)) return false;
        File.Delete(path);
        return true;
    }

    public static List<string> NormalizeSelection(string root, IEnumerable<string>? paths)
    {
        var result = new List<string>();
        if (paths is null) return result;
        var luas = Path.GetFullPath(ScriptsDir(root)).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in paths)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string full;
            try { full = Path.GetFullPath(raw); }
            catch (Exception) { continue; }
            if (!full.StartsWith(luas, StringComparison.OrdinalIgnoreCase)) continue;
            if (!File.Exists(full)) continue;
            if (seen.Add(full)) result.Add(full);
        }
        return result;
    }
}
