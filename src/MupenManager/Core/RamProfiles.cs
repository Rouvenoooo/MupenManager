using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MupenManager.Core;

/// <summary>RAM addresses used by the SM64 TAS HUD. Defaults match vanilla SM64 US.</summary>
public sealed class RamAddressProfile
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("rom_path")]
    public string RomPath { get; set; } = "";

    [JsonPropertyName("h_speed")]
    public uint HSpeed { get; set; } = 0x8033B1C4;

    [JsonPropertyName("y_speed")]
    public uint YSpeed { get; set; } = 0x8033B1C8;

    [JsonPropertyName("x_pos")]
    public uint X { get; set; } = 0x8033B1AC;

    [JsonPropertyName("y_pos")]
    public uint Y { get; set; } = 0x8033B1B0;

    [JsonPropertyName("z_pos")]
    public uint Z { get; set; } = 0x8033B1B4;

    [JsonPropertyName("facing_yaw")]
    public uint FacingYaw { get; set; } = 0x8033B19E;

    [JsonPropertyName("action")]
    public uint Action { get; set; } = 0x8033B17C;

    // [runtime VA 0x8038EEE0 | SM64 US | ticket 2026-12-31 + SM64LuaRedux RNG (16-bit word read) | not live-verified here]
    [JsonPropertyName("rng")]
    public uint Rng { get; set; } = Sm64Rng.DefaultRngAddress;

    public static RamAddressProfile Default() => new()
    {
        Name = "Vanilla SM64 US",
    };

    public RamAddressProfile Clone() => new()
    {
        Name = Name,
        RomPath = RomPath,
        HSpeed = HSpeed,
        YSpeed = YSpeed,
        X = X,
        Y = Y,
        Z = Z,
        FacingYaw = FacingYaw,
        Action = Action,
        Rng = Rng,
    };
}

public static class RamProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static string StorePath(string root) =>
        Path.Combine(ManagerConfig.ConfigDirectory(root), "ram_profiles.json");

    public static List<RamAddressProfile> Load(string root)
    {
        var path = StorePath(root);
        if (!File.Exists(path)) return new List<RamAddressProfile> { RamAddressProfile.Default() };
        try
        {
            var list = JsonSerializer.Deserialize<List<RamAddressProfile>>(File.ReadAllText(path), JsonOptions);
            if (list is null || list.Count == 0) return new List<RamAddressProfile> { RamAddressProfile.Default() };
            foreach (var p in list)
            {
                if (string.IsNullOrWhiteSpace(p.Name)) p.Name = "Custom";
            }
            return list;
        }
        catch (JsonException)
        {
            return new List<RamAddressProfile> { RamAddressProfile.Default() };
        }
        catch (IOException)
        {
            return new List<RamAddressProfile> { RamAddressProfile.Default() };
        }
    }

    public static void Save(string root, IEnumerable<RamAddressProfile> profiles)
    {
        Directory.CreateDirectory(ManagerConfig.ConfigDirectory(root));
        FileUtil.WriteAllTextAtomic(StorePath(root), JsonSerializer.Serialize(profiles.ToList(), JsonOptions));
    }

    public static RamAddressProfile Resolve(string root, string? preferredName, string? romPath)
    {
        var profiles = Load(root);
        if (!string.IsNullOrWhiteSpace(romPath))
        {
            string full;
            try { full = Path.GetFullPath(romPath); }
            catch (Exception) { full = romPath; }
            var byRom = profiles.FirstOrDefault(p =>
                p.RomPath.Length > 0 && p.RomPath.Equals(full, StringComparison.OrdinalIgnoreCase));
            if (byRom is not null) return byRom.Clone();
        }
        if (!string.IsNullOrWhiteSpace(preferredName))
        {
            var byName = profiles.FirstOrDefault(p =>
                p.Name.Equals(preferredName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (byName is not null) return byName.Clone();
        }
        return profiles.FirstOrDefault(p => p.Name.Equals("Vanilla SM64 US", StringComparison.OrdinalIgnoreCase))?.Clone()
               ?? RamAddressProfile.Default();
    }

    public static bool TryParseAddress(string? text, out uint value)
    {
        value = 0;
        var s = (text ?? "").Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s[2..];
        if (s.Length == 0 || s.Length > 8) return false;
        return uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }
}
