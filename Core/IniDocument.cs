using System.Text;

namespace MupenManager.Core;

/// <summary>
/// Line-preserving INI reader/writer. Updates existing keys in place; unknown
/// lines, comments and ordering survive a save.
/// </summary>
public sealed class IniDocument
{
    private readonly List<string> _lines;

    private IniDocument(List<string> lines) => _lines = lines;

    public static IniDocument Load(string path) =>
        new(File.ReadAllLines(path).ToList());

    public static IniDocument Empty() => new(new List<string>());

    public string? Get(string section, string key)
    {
        var (header, end) = FindSection(section);
        if (header < 0) return null;
        for (var i = header + 1; i < end; i++)
        {
            if (TrySplitKey(_lines[i], out var k, out var v) && k.Equals(key, StringComparison.OrdinalIgnoreCase))
                return v;
        }
        return null;
    }

    public IReadOnlyList<string> GetSections() =>
        _lines.Where(l => l.TrimStart().StartsWith('[') && l.TrimEnd().EndsWith(']'))
              .Select(l => l.Trim()[1..^1]).ToList();

    /// <summary>Sets a key in a section. Adds the key, or the whole section, when missing.</summary>
    public void Set(string section, string key, string value)
    {
        var (header, end) = FindSection(section);
        if (header < 0)
        {
            if (_lines.Count > 0 && _lines[^1].Trim().Length > 0) _lines.Add("");
            _lines.Add($"[{section}]");
            _lines.Add($"{key} = {value}");
            return;
        }

        for (var i = header + 1; i < end; i++)
        {
            if (TrySplitKey(_lines[i], out var k, out _) && k.Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                _lines[i] = $"{key} = {value}";
                return;
            }
        }

        var insertAt = end;
        while (insertAt > header + 1 && _lines[insertAt - 1].Trim().Length == 0) insertAt--;
        _lines.Insert(insertAt, $"{key} = {value}");
    }

    public void Save(string path)
    {
        var text = string.Join("\n", _lines);
        if (!text.EndsWith('\n')) text += "\n";
        FileUtil.WriteAllTextAtomic(path, text);
    }

    private (int header, int end) FindSection(string section)
    {
        for (var i = 0; i < _lines.Count; i++)
        {
            var line = _lines[i].Trim();
            if (!(line.StartsWith('[') && line.EndsWith(']'))) continue;
            if (!line[1..^1].Equals(section, StringComparison.OrdinalIgnoreCase)) continue;
            var end = _lines.Count;
            for (var j = i + 1; j < _lines.Count; j++)
            {
                var t = _lines[j].Trim();
                if (t.StartsWith('[') && t.EndsWith(']')) { end = j; break; }
            }
            return (i, end);
        }
        return (-1, -1);
    }

    private static bool TrySplitKey(string line, out string key, out string value)
    {
        key = value = "";
        var eq = line.IndexOf('=');
        if (eq <= 0) return false;
        var k = line[..eq].Trim();
        if (k.Length == 0 || k.StartsWith(';') || k.StartsWith('#')) return false;
        key = k;
        value = line[(eq + 1)..].Trim();
        return true;
    }
}
