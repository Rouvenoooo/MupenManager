using System.Xml.Linq;

namespace MupenManager.Core;

/// <summary>Read-only view over STROOP's Config\Config.xml.</summary>
public static class StroopConfig
{
    public sealed record EmulatorEntry(string Name, string ProcessName, string RamStart, bool AutoDetect);

    public static string? GetRomVersion(string root)
    {
        var doc = TryLoad(root);
        return doc?.Root?.Element("RomVersion")?.Value.Trim();
    }

    public static string? GetBruteforcerModulesPath(string root)
    {
        var doc = TryLoad(root);
        return doc?.Root?.Element("BruteforcerModulesPath")?.Attribute("path")?.Value;
    }

    public static IReadOnlyList<EmulatorEntry> GetEmulators(string root)
    {
        var doc = TryLoad(root);
        var list = new List<EmulatorEntry>();
        var emulators = doc?.Root?.Element("Emulators");
        if (emulators is null) return list;
        foreach (var e in emulators.Elements("Emulator"))
        {
            list.Add(new EmulatorEntry(
                e.Attribute("name")?.Value ?? "",
                e.Attribute("processName")?.Value ?? "",
                e.Attribute("ramStart")?.Value ?? "",
                string.Equals(e.Attribute("autoDetectRAMStart")?.Value, "true", StringComparison.OrdinalIgnoreCase)));
        }
        return list;
    }

    private static XDocument? TryLoad(string root)
    {
        var path = FolderLayout.StroopConfigXml(root);
        if (!File.Exists(path)) return null;
        try { return XDocument.Load(path); }
        catch { return null; }
    }
}
