using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MupenManager.Core;

public sealed class GameEntry
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("rom_path")] public string RomPath { get; set; } = "";
    [JsonPropertyName("version")] public string Version { get; set; } = "";
    [JsonPropertyName("sha256")] public string Sha256 { get; set; } = "";
    [JsonPropertyName("notes")] public string Notes { get; set; } = "";
}

public sealed class GameLibrary
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private static readonly string[] RomExtensions = { ".z64", ".n64", ".v64" };

    private readonly string _root;
    public List<GameEntry> Games { get; } = new();

    public GameLibrary(string root) => _root = root;

    public void Load()
    {
        Games.Clear();
        var gamesDir = Path.Combine(_root, FolderLayout.GamesDirName);
        if (!Directory.Exists(gamesDir)) return;
        foreach (var dir in Directory.EnumerateDirectories(gamesDir).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            var json = Path.Combine(dir, "game.json");
            if (!File.Exists(json)) continue;
            try
            {
                var entry = JsonSerializer.Deserialize<GameEntry>(File.ReadAllText(json), JsonOptions);
                if (entry is not null && entry.Id.Length > 0) Games.Add(entry);
            }
            catch (JsonException)
            {
                // A broken game.json is skipped, not rewritten.
            }
        }
    }

    public GameEntry? Find(string id) =>
        Games.FirstOrDefault(g => g.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public GameEntry? FindByRomPath(string romPath)
    {
        var full = Path.GetFullPath(romPath);
        return Games.FirstOrDefault(g => string.Equals(g.RomPath, full, StringComparison.OrdinalIgnoreCase));
    }

    public static IEnumerable<string> ListRoms(string dir)
    {
        if (!Directory.Exists(dir)) yield break;
        foreach (var f in Directory.EnumerateFiles(dir).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var ext = Path.GetExtension(f);
            if (RomExtensions.Any(e => e.Equals(ext, StringComparison.OrdinalIgnoreCase))) yield return f;
        }
    }

    public int ScanRomDirectory(string dir)
    {
        var added = 0;
        foreach (var rom in ListRoms(dir))
        {
            if (FindByRomPath(rom) is not null) continue;
            AddFromRom(rom);
            added++;
        }
        return added;
    }

    public GameEntry AddFromRom(string romPath)
    {
        var full = Path.GetFullPath(romPath);
        var existing = FindByRomPath(full);
        if (existing is not null) return existing;

        var name = Path.GetFileNameWithoutExtension(full);
        var id = UniqueId(Slug(name));
        var entry = new GameEntry
        {
            Id = id,
            Name = name,
            RomPath = full,
        };
        Directory.CreateDirectory(FolderLayout.GameDir(_root, id));
        FolderLayout.EnsureGameData(_root, id);
        Games.Add(entry);
        Save(entry);
        return entry;
    }

    public void Save(GameEntry entry)
    {
        var dir = FolderLayout.GameDir(_root, entry.Id);
        Directory.CreateDirectory(dir);
        FileUtil.WriteAllTextAtomic(Path.Combine(dir, "game.json"), JsonSerializer.Serialize(entry, JsonOptions));
    }

    public void Remove(GameEntry entry)
    {
        var dir = FolderLayout.GameDir(_root, entry.Id);
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        Games.Remove(entry);
    }

    public string ComputeAndStoreHash(GameEntry entry)
    {
        var hash = ComputeSha256(entry.RomPath);
        entry.Sha256 = hash;
        Save(entry);
        return hash;
    }

    public static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public static string Slug(string name)
    {
        var sb = new StringBuilder();
        var lastDash = true;
        foreach (var ch in name.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
                lastDash = false;
            }
            else if (!lastDash)
            {
                sb.Append('-');
                lastDash = true;
            }
        }
        var s = sb.ToString().Trim('-');
        return s.Length == 0 ? "game" : s;
    }

    private string UniqueId(string slug)
    {
        if (Find(slug) is null) return slug;
        for (var i = 2; ; i++)
        {
            var candidate = $"{slug}-{i}";
            if (Find(candidate) is null) return candidate;
        }
    }
}
