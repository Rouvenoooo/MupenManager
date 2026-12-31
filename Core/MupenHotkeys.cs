using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MupenManager.Core;

public sealed record HotkeyAction(string Id, string Label, string JsonKey);

/// <summary>
/// One hotkey entry from the modern Mupen64 (mupen64-rr-lua) frontend.hotkeys object.
/// JSON shape: { "alt": bool, "ctrl": bool, "shift": bool,
///               "trigger": { "type": "keycode" | "none" | ..., "value": int } }
/// Key codes are Windows virtual-key codes (VK).
/// </summary>
public sealed class HotkeyBinding
{
    public bool Alt { get; set; }
    public bool Ctrl { get; set; }
    public bool Shift { get; set; }
    public string TriggerType { get; set; } = "keycode";
    public int KeyCode { get; set; }
    public bool Present { get; set; } = true;

    public bool IsBound => TriggerType.Equals("keycode", StringComparison.OrdinalIgnoreCase) && KeyCode != 0;

    public HotkeyBinding Clone() => new()
    {
        Alt = Alt,
        Ctrl = Ctrl,
        Shift = Shift,
        TriggerType = TriggerType,
        KeyCode = KeyCode,
        Present = Present,
    };
}

/// <summary>
/// Reads and edits the hotkeys of the active modern Mupen64 user config
/// (%LOCALAPPDATA%\mupen64-rr-lua\config.json). Only the listed actions are
/// touched on save; every other key in the document is preserved.
/// </summary>
public static class MupenHotkeys
{
    public const string ConfigFileName = "config.json";
    public const string ConfigFolderName = "mupen64-rr-lua";

    public static readonly IReadOnlyList<HotkeyAction> Actions = new List<HotkeyAction>
    {
        new("frame_advance", "Frame Advance", "Mupen64>Emulation>Frame Advance"),
        new("save_state", "Save State (current slot)", "Mupen64>Emulation>Save State>Save Current Slot"),
        new("load_state", "Load State (current slot)", "Mupen64>Emulation>Load State>Load Current Slot"),
        new("fast_forward", "Fast-Forward", "Mupen64>Emulation>Fast-Forward"),
        new("readonly", "Read-Only toggle", "Mupen64>Movie>Read-Only"),
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string DefaultConfigPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ConfigFolderName, ConfigFileName);

    public static bool TryLoad(string path, out Dictionary<string, HotkeyBinding> bindings, out string error)
    {
        bindings = new Dictionary<string, HotkeyBinding>(StringComparer.OrdinalIgnoreCase);
        error = "";
        if (!File.Exists(path))
        {
            error = "Mupen config.json not found: " + path;
            return false;
        }
        JsonObject? hotkeys;
        try
        {
            var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            hotkeys = root?["frontend"]?["hotkeys"] as JsonObject;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            error = "Mupen config.json could not be read: " + ex.Message;
            return false;
        }
        if (hotkeys is null)
        {
            error = "frontend.hotkeys missing in " + path;
            return false;
        }
        foreach (var action in Actions)
            bindings[action.Id] = ReadBinding(hotkeys[action.JsonKey] as JsonObject);
        return true;
    }

    /// <summary>
    /// Writes the five action bindings into the config, keeps every other JSON node,
    /// backs up the old file under Backups\ and only replaces the file after the new
    /// document was serialised completely.
    /// </summary>
    public static bool TrySave(
        string root,
        string path,
        IReadOnlyDictionary<string, HotkeyBinding> bindings,
        out string backupPath,
        out string error)
    {
        backupPath = "";
        error = "";
        if (!File.Exists(path))
        {
            error = "Mupen config.json not found: " + path;
            return false;
        }
        JsonObject? rootNode;
        try
        {
            rootNode = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            error = "Mupen config.json could not be read: " + ex.Message;
            return false;
        }
        var hotkeys = rootNode?["frontend"]?["hotkeys"] as JsonObject;
        if (hotkeys is null)
        {
            error = "frontend.hotkeys missing in " + path;
            return false;
        }

        foreach (var action in Actions)
        {
            if (!bindings.TryGetValue(action.Id, out var binding)) continue;
            hotkeys[action.JsonKey] = new JsonObject
            {
                ["alt"] = binding.Alt,
                ["ctrl"] = binding.Ctrl,
                ["shift"] = binding.Shift,
                ["trigger"] = new JsonObject
                {
                    ["type"] = "keycode",
                    ["value"] = binding.IsBound ? binding.KeyCode : 0,
                },
            };
        }

        try
        {
            var json = rootNode!.ToJsonString(WriteOptions);
            backupPath = FolderLayout.BackupPath(root, "mupen-config");
            File.Copy(path, backupPath, overwrite: true);
            FileUtil.WriteAllTextAtomic(path, json);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            error = "Mupen config.json could not be written: " + ex.Message;
            return false;
        }
    }

    private static HotkeyBinding ReadBinding(JsonObject? node)
    {
        if (node is null) return new HotkeyBinding { Present = false, TriggerType = "keycode", KeyCode = 0 };
        var trigger = node["trigger"] as JsonObject;
        var type = ReadString(trigger?["type"]) ?? "";
        var value = ReadInt(trigger?["value"]);
        return new HotkeyBinding
        {
            Alt = ReadBool(node["alt"]),
            Ctrl = ReadBool(node["ctrl"]),
            Shift = ReadBool(node["shift"]),
            TriggerType = type.Length == 0 ? "none" : type,
            KeyCode = value,
            Present = true,
        };
    }

    private static bool ReadBool(JsonNode? node)
    {
        if (node is not JsonValue value) return false;
        try { return value.GetValue<bool>(); }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException) { return false; }
    }

    private static int ReadInt(JsonNode? node)
    {
        if (node is not JsonValue value) return 0;
        try { return value.GetValue<int>(); }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException) { return 0; }
    }

    private static string? ReadString(JsonNode? node)
    {
        if (node is not JsonValue value) return null;
        try { return value.GetValue<string>(); }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException) { return null; }
    }

    public static string Format(HotkeyBinding binding)
    {
        if (!binding.IsBound) return "Unbound";
        var parts = new List<string>(4);
        if (binding.Ctrl) parts.Add("Ctrl");
        if (binding.Alt) parts.Add("Alt");
        if (binding.Shift) parts.Add("Shift");
        parts.Add(KeyName(binding.KeyCode));
        return string.Join("+", parts);
    }

    /// <summary>Readable name for a Windows virtual-key code.</summary>
    public static string KeyName(int vk)
    {
        if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
        if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
        if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
        return vk switch
        {
            0x08 => "Backspace",
            0x09 => "Tab",
            0x0D => "Enter",
            0x13 => "Pause",
            0x14 => "Caps Lock",
            0x1B => "Esc",
            0x20 => "Space",
            0x21 => "Page Up",
            0x22 => "Page Down",
            0x23 => "End",
            0x24 => "Home",
            0x25 => "Left",
            0x26 => "Up",
            0x27 => "Right",
            0x28 => "Down",
            0x2C => "Print Screen",
            0x2D => "Insert",
            0x2E => "Delete",
            0x5B => "LWin",
            0x5C => "RWin",
            0x5D => "Menu",
            0x6A => "Num *",
            0x6B => "Num +",
            0x6D => "Num -",
            0x6E => "Num .",
            0x6F => "Num /",
            0x90 => "Num Lock",
            0x91 => "Scroll Lock",
            0xBA => "OEM ;",
            0xBB => "OEM =",
            0xBC => "OEM ,",
            0xBD => "OEM -",
            0xBE => "OEM .",
            0xBF => "OEM /",
            0xC0 => "OEM `",
            0xDB => "OEM [",
            0xDC => "OEM \\",
            0xDD => "OEM ]",
            0xDE => "OEM '",
            _ => "VK 0x" + vk.ToString("X2"),
        };
    }
}
