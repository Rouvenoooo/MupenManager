using System.Text.Json;
using System.Text.Json.Serialization;

namespace MupenManager.Core;

public sealed class ManagerConfig
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    [JsonPropertyName("rom_search_directory")]
    public string RomSearchDirectory { get; set; } = @"D:\Roms\N64";

    [JsonPropertyName("active_game_id")]
    public string ActiveGameId { get; set; } = "";

    [JsonPropertyName("active_lua_script")]
    public string ActiveLuaScript { get; set; } = "";

    // Multiple library scripts started together on Launch. Replaces ActiveLuaScript when non-empty.
    [JsonPropertyName("active_lua_scripts")]
    public List<string> ActiveLuaScripts { get; set; } = new();

    [JsonPropertyName("use_nightly")]
    public bool UseNightly { get; set; }

    [JsonPropertyName("launch_stroop")]
    public bool LaunchStroop { get; set; } = true;

    [JsonPropertyName("backup_before_write")]
    public bool BackupBeforeWrite { get; set; } = true;

    [JsonPropertyName("theme")]
    public string ThemeId { get; set; } = "";

    [JsonPropertyName("last_import_source")]
    public string LastImportSource { get; set; } = "";

    [JsonPropertyName("movie_readonly")]
    public bool MovieReadOnly { get; set; } = true;

    [JsonPropertyName("bruteforce_start_state")]
    public string BruteforceStartState { get; set; } = "";

    [JsonPropertyName("bruteforce_movie")]
    public string BruteforceMovie { get; set; } = "";

    [JsonPropertyName("bruteforce_objective")]
    public int BruteforceObjective { get; set; }

    [JsonPropertyName("bruteforce_target_rng_index")]
    public int BruteforceTargetRngIndex { get; set; }

    [JsonPropertyName("bruteforce_preset")]
    public string BruteforcePreset { get; set; } = "custom";

    [JsonPropertyName("splicer_movie_a")]
    public string SplicerMovieA { get; set; } = "";

    [JsonPropertyName("splicer_movie_b")]
    public string SplicerMovieB { get; set; } = "";

    [JsonPropertyName("splicer_track_a")]
    public string SplicerTrackA { get; set; } = "";

    [JsonPropertyName("splicer_track_b")]
    public string SplicerTrackB { get; set; } = "";

    [JsonPropertyName("splicer_insert_frame_a")]
    public int SplicerInsertFrameA { get; set; }

    [JsonPropertyName("splicer_from_frame_b")]
    public int SplicerFromFrameB { get; set; }

    [JsonPropertyName("splicer_to_frame_b")]
    public int SplicerToFrameB { get; set; }

    [JsonPropertyName("input_editor_movie")]
    public string InputEditorMovie { get; set; } = "";

    [JsonPropertyName("tas_hud_enabled")]
    public bool TasHudEnabled { get; set; }

    [JsonPropertyName("tas_ghost_path")]
    public string TasGhostPath { get; set; } = "";

    [JsonPropertyName("tas_ghost_movie")]
    public string TasGhostMovie { get; set; } = "";

    [JsonPropertyName("tas_ghost_track")]
    public string TasGhostTrack { get; set; } = "";

    [JsonPropertyName("tas_ram_profile_name")]
    public string TasRamProfileName { get; set; } = "";

    [JsonPropertyName("tas_fast_forward_enabled")]
    public bool TasFastForwardEnabled { get; set; }

    [JsonPropertyName("tas_fast_forward_frame")]
    public int TasFastForwardFrame { get; set; }

    [JsonPropertyName("tas_auto_save_enabled")]
    public bool TasAutoSaveEnabled { get; set; }

    [JsonPropertyName("tas_auto_save_minutes")]
    public int TasAutoSaveMinutes { get; set; } = 2;

    [JsonPropertyName("export_crf")]
    public int ExportCrf { get; set; } = 18;

    [JsonPropertyName("export_preset")]
    public string ExportPreset { get; set; } = "medium";

    [JsonPropertyName("export_render_preset")]
    public string ExportRenderPreset { get; set; } = "source";

    [JsonPropertyName("auto_watch_encode")]
    public bool AutoWatchEncode { get; set; }

    [JsonPropertyName("export_burn_input_overlay")]
    public bool ExportBurnInputOverlay { get; set; }

    [JsonPropertyName("tutorial_completed")]
    public bool TutorialCompleted { get; set; }

    [JsonPropertyName("video_capture_codec")]
    public string VideoCaptureCodec { get; set; } = "";

    [JsonPropertyName("multi_mupen_instances")]
    public List<MultiInstanceSpec> MultiInstances { get; set; } = new();

    public static string ConfigDirectory(string root) => Path.Combine(root, "Config");

    public static string ConfigPath(string root) => Path.Combine(ConfigDirectory(root), "manager.json");

    public static ManagerConfig Load(string root)
    {
        var path = ConfigPath(root);
        if (!File.Exists(path))
        {
            var fresh = new ManagerConfig();
            fresh.Save(root);
            return fresh;
        }

        try
        {
            var cfg = JsonSerializer.Deserialize<ManagerConfig>(File.ReadAllText(path), JsonOptions) ?? new ManagerConfig();
            return cfg;
        }
        catch (JsonException)
        {
            var backup = path + ".broken";
            File.Copy(path, backup, overwrite: true);
            var fresh = new ManagerConfig();
            fresh.Save(root);
            return fresh;
        }
    }

    public void Save(string root)
    {
        Directory.CreateDirectory(ConfigDirectory(root));
        FileUtil.WriteAllTextAtomic(ConfigPath(root), JsonSerializer.Serialize(this, JsonOptions));
    }
}

public static class FileUtil
{
    public static void WriteAllTextAtomic(string path, string text)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text, new System.Text.UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }

    public static string Timestamp() => DateTime.Now.ToString("yyyyMMdd-HHmmss");

    public static string Quote(string arg) => "\"" + arg.Replace("\"", "\\\"") + "\"";
}
