using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace MupenManager.Core;

/// <summary>One 64-bit Video-for-Windows codec registered under Drivers32\vidc.*.</summary>
public sealed record VfwCodec(string FourCc, string DisplayName, string Driver);

public static class VfwCodecs
{
    public const string UncompressedFourCc = "DIB ";
    public const string UncompressedDisplay = "Uncompressed (Full Frames) [DIB ]";

    private static readonly Dictionary<string, string> DriverNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["utv_vcm.dll"] = "UtVideo Codec Suite",
        ["x264vfw64.dll"] = "x264vfw",
        ["rtvcvfw64.dll"] = "RTV Codec",
        ["frapsv64.dll"] = "Fraps",
        ["msvidc32.dll"] = "Microsoft Video 1",
        ["msrle32.dll"] = "Microsoft RLE",
        ["msyuv.dll"] = "Microsoft YUV",
        ["iyuv_32.dll"] = "Intel IYUV",
        ["tsbyuv.dll"] = "Toshiba YUV",
    };

    /// <summary>
    /// Enumerates the 64-bit VfW codecs from
    /// HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Drivers32 (vidc.*),
    /// with "Uncompressed (Full Frames)" first. 32-bit-only codecs in WOW6432Node are
    /// intentionally ignored because 64-bit Mupen cannot load them.
    /// </summary>
    public static IReadOnlyList<VfwCodec> Enumerate()
    {
        var list = new List<VfwCodec> { new(UncompressedFourCc, UncompressedDisplay, "") };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { UncompressedFourCc };
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Drivers32", writable: false);
            if (key is not null)
            {
                foreach (var valueName in key.GetValueNames())
                {
                    if (!valueName.StartsWith("vidc.", StringComparison.OrdinalIgnoreCase)) continue;
                    var fourCc = valueName[5..].Trim();
                    if (fourCc.Length == 0 || fourCc.Length > 4) continue;
                    if (fourCc.Length < 4) fourCc = fourCc.PadRight(4);
                    if (!IsPrintableFourCc(fourCc)) continue;
                    if (!seen.Add(fourCc)) continue;

                    var driver = key.GetValue(valueName) as string ?? "";
                    driver = driver.Trim().Trim('"');
                    var fileName = Path.GetFileName(driver);
                    var display = FriendlyName(fileName) is { Length: > 0 } friendly
                        ? $"{friendly} [{fourCc}]"
                        : fileName.Length > 0 ? $"{fourCc} ({fileName})" : fourCc;
                    list.Add(new VfwCodec(fourCc, display, driver));
                }
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            // Registry unreadable: Uncompressed stays available and the UI shows the error via status.
        }
        return list
            .OrderBy(c => c.FourCc == UncompressedFourCc ? 0 : 1)
            .ThenBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static VfwCodec? Find(IEnumerable<VfwCodec> codecs, string? fourCc)
    {
        if (string.IsNullOrWhiteSpace(fourCc)) return null;
        var value = fourCc.Trim();
        if (value.Length < 4) value = value.PadRight(4);
        return codecs.FirstOrDefault(c => c.FourCc.Equals(value, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsPrintableFourCc(string fourCc) =>
        fourCc.Length == 4 && fourCc.All(ch => ch >= 0x20 && ch <= 0x7E);

    private static string FriendlyName(string fileName)
    {
        if (fileName.Length == 0) return "";
        if (DriverNames.TryGetValue(fileName, out var known)) return known;
        return Path.GetFileNameWithoutExtension(fileName);
    }
}

/// <summary>
/// Mupen64 1.5.0-8 WinVFWEncoder stores the VFW codec in "avi.cfg" in the host's
/// working directory (winvfwencoder.cpp save_options/load_options):
/// a raw 56-byte AVICOMPRESSOPTIONS struct (x64 layout) followed by cbParms bytes.
/// Offsets: 0 fccType, 4 fccHandler, 8 dwKeyFrameEvery, 12 dwQuality,
/// 16 dwBytesPerSecond, 20 dwFlags, 24 lpFormat, 32 cbFormat, 40 lpParms,
/// 48 cbParms, 52 dwInterleaveEvery. cbParms=0 lets the codec use its defaults.
/// </summary>
public static class MupenAviConfig
{
    public const string FileName = "avi.cfg";
    public const int OptionsSize = 56;
    private const int FccHandlerOffset = 4;
    private const int DwFlagsOffset = 20;
    private const int DwInterleaveEveryOffset = 52;
    private const int AvicompressfInterleave = 0x8;

    public static string PathFor(string mupenDir) => Path.Combine(mupenDir, FileName);

    /// <summary>FourCC currently stored in avi.cfg, or "" when missing or unreadable.</summary>
    public static string ReadFourCc(string mupenDir)
    {
        var path = PathFor(mupenDir);
        try
        {
            if (!File.Exists(path)) return "";
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length < FccHandlerOffset + 4) return "";
            var fourCc = Encoding.ASCII.GetString(bytes, FccHandlerOffset, 4).TrimEnd('\0');
            return VfwCodecs.IsPrintableFourCc(fourCc) ? fourCc : "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    /// <summary>Builds a 56-byte AVICOMPRESSOPTIONS block selecting only the handler.</summary>
    public static byte[] Build(string fourCc)
    {
        if (!VfwCodecs.IsPrintableFourCc(fourCc))
            throw new ArgumentException("VfW codec FourCC must be 4 printable ASCII characters.", nameof(fourCc));
        var bytes = new byte[OptionsSize];
        Encoding.ASCII.GetBytes(fourCc, 0, 4, bytes, FccHandlerOffset);
        WriteInt32(bytes, DwFlagsOffset, AvicompressfInterleave);
        WriteInt32(bytes, DwInterleaveEveryOffset, 0);
        return bytes;
    }

    public static bool TryWrite(string root, string mupenDir, string fourCc, bool backup, out string backupPath, out string error)
    {
        backupPath = "";
        error = "";
        if (!Directory.Exists(mupenDir))
        {
            error = "Mupen folder missing: " + mupenDir;
            return false;
        }
        if (!VfwCodecs.IsPrintableFourCc(fourCc))
        {
            error = "Invalid FourCC: " + fourCc;
            return false;
        }
        var path = PathFor(mupenDir);
        try
        {
            if (backup && File.Exists(path))
            {
                backupPath = FolderLayout.BackupPath(root, "mupen-avi");
                File.Copy(path, backupPath, overwrite: true);
            }
            var tmp = path + ".tmp";
            File.WriteAllBytes(tmp, Build(fourCc));
            File.Move(tmp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = "avi.cfg could not be written: " + ex.Message;
            return false;
        }
    }

    private static void WriteInt32(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value & 0xFF);
        buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
        buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
    }
}

public sealed record MupenCaptureConfig(int EncoderType, int CaptureMode, string SelectedVideoPlugin);

/// <summary>
/// Reads and edits the capture fields of the modern Mupen64 frontend config
/// (%LOCALAPPDATA%\mupen64-rr-lua\config.json, src/Common.Views/Config.cpp):
/// frontend.encoder_type (0 = VFW, 1 = FFmpeg), frontend.capture_mode
/// (0 plugin read_video, 1 window, 2 desktop, 3 plugin + Lua hybrid) and
/// frontend.selected_video_plugin ("" = built-in TAS Video plugin).
/// Every other JSON node is preserved. Mupen rewrites this file on exit, so it
/// must not be running while saving.
/// </summary>
public static class MupenFrontendConfig
{
    public static string DefaultPath => MupenHotkeys.DefaultConfigPath;

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static bool TryRead(string path, out MupenCaptureConfig? capture, out string error)
    {
        capture = null;
        error = "";
        if (!File.Exists(path))
        {
            error = "Mupen config.json not found: " + path;
            return false;
        }
        try
        {
            var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            var frontend = root?["frontend"] as JsonObject;
            if (frontend is null)
            {
                error = "frontend missing in " + path;
                return false;
            }
            capture = new MupenCaptureConfig(
                ReadInt(frontend["encoder_type"], 1),
                ReadInt(frontend["capture_mode"], 3),
                ReadString(frontend["selected_video_plugin"]));
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            error = "Mupen config.json could not be read: " + ex.Message;
            return false;
        }
    }

    public static bool TryUpdate(
        string root,
        string path,
        int? encoderType,
        int? captureMode,
        bool setVideoPlugin,
        string videoPluginPath,
        out string backupPath,
        out string error,
        bool createIfMissing = false)
    {
        backupPath = "";
        error = "";
        var existed = File.Exists(path);
        if (!existed && !createIfMissing)
        {
            error = "Mupen config.json not found: " + path + ". Start Mupen once so it creates the file.";
            return false;
        }
        JsonObject? rootNode = null;
        if (existed)
        {
            try
            {
                rootNode = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                error = "Mupen config.json could not be read: " + ex.Message;
                return false;
            }
            if (rootNode is null)
            {
                error = "Mupen config.json is not a JSON object: " + path;
                return false;
            }
        }
        rootNode ??= new JsonObject();
        var frontend = rootNode["frontend"] as JsonObject;
        if (frontend is null)
        {
            frontend = new JsonObject();
            rootNode["frontend"] = frontend;
        }
        if (encoderType is not null) frontend["encoder_type"] = encoderType.Value;
        if (captureMode is not null) frontend["capture_mode"] = captureMode.Value;
        if (setVideoPlugin) frontend["selected_video_plugin"] = videoPluginPath;

        try
        {
            var json = rootNode.ToJsonString(WriteOptions);
            if (existed)
            {
                backupPath = FolderLayout.BackupPath(root, "mupen-config");
                File.Copy(path, backupPath, overwrite: true);
            }
            FileUtil.WriteAllTextAtomic(path, json);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            error = "Mupen config.json could not be written: " + ex.Message;
            return false;
        }
    }

    private static int ReadInt(JsonNode? node, int fallback)
    {
        if (node is not JsonValue value) return fallback;
        try { return value.GetValue<int>(); }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException) { return fallback; }
    }

    private static string ReadString(JsonNode? node)
    {
        if (node is not JsonValue value) return "";
        try { return value.GetValue<string>() ?? ""; }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException) { return ""; }
    }
}

public sealed record CapturePluginResult(bool Success, bool Builtin, string PluginPath, string Message);

/// <summary>
/// Picks the capture-safe video plugin for the active host:
/// modern single-folder Mupen (config.json): built-in TAS Video (empty selected_video_plugin,
/// capture_mode 3) unless a compatible external Rice/Jabo plugin sits in plugin\;
/// legacy plugin-folder Mupen (config.ini): Rice Video, Jabo or TASVideo.dll from plugin\.
/// </summary>
public static class CaptureSafePlugin
{
    public const int CaptureModeHybrid = 3;

    private static readonly string[] ExternalPatterns = { "Rice*.dll", "Jabo*.dll" };
    private static readonly string[] LegacyPatterns = { "Rice*.dll", "Jabo*.dll", "TASVideo.dll" };

    public static string? FindExternalPlugin(string pluginDir) => FindByPatterns(pluginDir, ExternalPatterns);

    public static string? FindLegacyPlugin(string pluginDir) => FindByPatterns(pluginDir, LegacyPatterns);

    public static CapturePluginResult Apply(string root, ManagerConfig cfg, string? configJsonPath = null)
    {
        var nightly = cfg.UseNightly;
        var dir = FolderLayout.MupenDir(root, nightly);
        if (!Directory.Exists(dir))
            return new CapturePluginResult(false, false, "", "Mupen folder missing: " + dir);
        var pluginDir = FolderLayout.MupenPluginDir(root, nightly);

        if (ProcessLauncher.IsModernHost(root, nightly))
        {
            var jsonPath = configJsonPath ?? MupenFrontendConfig.DefaultPath;
            var external = FindExternalPlugin(pluginDir);
            var selected = external ?? "";
            if (!MupenFrontendConfig.TryUpdate(
                    root,
                    jsonPath,
                    encoderType: null,
                    captureMode: CaptureModeHybrid,
                    setVideoPlugin: true,
                    videoPluginPath: selected,
                    out _,
                    out var error))
            {
                return new CapturePluginResult(false, false, "", "Capture-Safe Plugin: " + error);
            }
            if (external is null)
            {
                return new CapturePluginResult(
                    true,
                    true,
                    "",
                    "Capture-Safe: Built-in TAS Video active (selected_video_plugin empty, capture_mode=3) in " + jsonPath);
            }
            return new CapturePluginResult(
                true,
                false,
                external,
                "Capture-Safe Plugin: " + Path.GetFileName(external) + " set (capture_mode=3) in " + jsonPath);
        }

        var iniPath = FolderLayout.MupenIni(root, nightly);
        if (!File.Exists(iniPath))
            return new CapturePluginResult(false, false, "", "config.ini missing: " + iniPath);
        var plugin = FindLegacyPlugin(pluginDir);
        if (plugin is null)
        {
            return new CapturePluginResult(
                false,
                false,
                "",
                "No compatible video plugin (Rice, Jabo, TASVideo.dll) in " + pluginDir);
        }
        try
        {
            if (cfg.BackupBeforeWrite)
                File.Copy(iniPath, FolderLayout.BackupPath(root, "mupen-config"), overwrite: true);
            var ini = IniDocument.Load(iniPath);
            ini.Set("config", "selected_video_plugin", plugin);
            ini.Save(iniPath);
            return new CapturePluginResult(
                true,
                false,
                plugin,
                "Capture-Safe Plugin: " + Path.GetFileName(plugin) + " -> config.ini selected_video_plugin");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new CapturePluginResult(false, false, "", "config.ini could not be written: " + ex.Message);
        }
    }

    private static string? FindByPatterns(string pluginDir, string[] patterns)
    {
        if (!Directory.Exists(pluginDir)) return null;
        foreach (var pattern in patterns)
        {
            try
            {
                var match = Directory.EnumerateFiles(pluginDir, pattern, SearchOption.TopDirectoryOnly)
                    .Where(f => Path.GetExtension(f).Equals(".dll", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
                if (match is not null) return Path.GetFullPath(match);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Keep looking with the next pattern.
            }
        }
        return null;
    }
}

/// <summary>Applies the selected VfW codec to the active Mupen host immediately.</summary>
public static class VideoCapture
{
    public const int EncoderVfw = 0;
    public const int EncoderFfmpeg = 1;

    /// <summary>avi.cfg FourCC in the active host, else the last manager selection, else Uncompressed.</summary>
    public static string EffectiveFourCc(string root, ManagerConfig cfg, bool nightly)
    {
        var stored = MupenAviConfig.ReadFourCc(FolderLayout.MupenDir(root, nightly));
        if (stored.Length == 4) return stored;
        var selected = cfg.VideoCaptureCodec.Trim();
        if (selected.Length == 4 && VfwCodecs.IsPrintableFourCc(selected)) return selected;
        return VfwCodecs.UncompressedFourCc;
    }

    public static bool TryApplyCodec(
        string root,
        ManagerConfig cfg,
        VfwCodec codec,
        out string message,
        string? configJsonPath = null)
    {
        var nightly = cfg.UseNightly;
        var dir = FolderLayout.MupenDir(root, nightly);
        if (!Directory.Exists(dir))
        {
            message = "Mupen folder missing: " + dir;
            return false;
        }

        var modern = ProcessLauncher.IsModernHost(root, nightly);
        if (modern)
        {
            var jsonPath = configJsonPath ?? MupenFrontendConfig.DefaultPath;
            if (!MupenFrontendConfig.TryUpdate(
                    root,
                    jsonPath,
                    encoderType: EncoderVfw,
                    captureMode: null,
                    setVideoPlugin: false,
                    videoPluginPath: "",
                    out _,
                    out var jsonError))
            {
                message = jsonError;
                return false;
            }
        }

        if (!MupenAviConfig.TryWrite(root, dir, codec.FourCc, cfg.BackupBeforeWrite, out var backup, out var aviError))
        {
            message = aviError;
            return false;
        }

        cfg.VideoCaptureCodec = codec.FourCc;
        cfg.Save(root);
        message = $"Codec {codec.FourCc} ({codec.DisplayName}) set: encoder_type=0 (VFW), avi.cfg in {dir}" +
                  (backup.Length > 0 ? ", backup " + Path.GetFileName(backup) : "") +
                  (modern ? "" : " (legacy host: config.ini unchanged)");
        return true;
    }
}
