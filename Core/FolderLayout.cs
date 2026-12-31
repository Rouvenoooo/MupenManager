namespace MupenManager.Core;

public static class FolderLayout
{
    public const string GamesDirName = "Games";
    public const string GameDataDirName = "GameData";
    public const string ToolsDirName = "Tools";
    public const string CoversDirName = "Covers";
    public const string CoversPackDirName = "pack";
    public const string CoversCustomDirName = "custom";
    public const string MoviesDirName = "M64s";
    public const string LegacyMoviesDirName = "Movies";
    public const string SavestatesDirName = "Savestates";
    public const string AutosavesDirName = "Autosaves";
    public const string BackupsDirName = "Backups";
    public const string LuasDirName = "Luas";
    public const string VideosDirName = "Videos";
    public const string MupenStableRel = @"Emulator\Mupen64\stable";
    public const string MupenNightlyRel = @"Emulator\Mupen64\nightly";
    public const string StroopRel = @"Emulator\STROOP";

    public static void Ensure(string root)
    {
        var dirs = new[]
        {
            Path.Combine(root, "Config"),
            Path.Combine(root, GamesDirName),
            Path.Combine(root, GameDataDirName),
            Path.Combine(root, ToolsDirName),
            Path.Combine(root, CoversDirName),
            CoversCustomDir(root),
            Path.Combine(root, MupenStableRel),
            Path.Combine(root, MupenNightlyRel),
            Path.Combine(root, StroopRel),
            MoviesDir(root),
            Path.Combine(root, SavestatesDirName),
            Path.Combine(root, AutosavesDirName),
            Path.Combine(root, BackupsDirName),
            Path.Combine(root, LuasDirName),
            Path.Combine(root, VideosDirName),
        };
        foreach (var d in dirs) Directory.CreateDirectory(d);
    }

    /// <summary>
    /// Movie folder. Older manager builds used "Movies"; if that folder exists and "M64s"
    /// does not, it is kept so existing movies are not split across two folders.
    /// </summary>
    public static string MoviesDir(string root)
    {
        var current = Path.Combine(root, MoviesDirName);
        if (Directory.Exists(current)) return current;
        var legacy = Path.Combine(root, LegacyMoviesDirName);
        if (Directory.Exists(legacy)) return legacy;
        return current;
    }

    public static string SavestatesDir(string root) => Path.Combine(root, SavestatesDirName);

    public static string AutosavesDir(string root) => Path.Combine(root, AutosavesDirName);

    public static string LuasDir(string root) => Path.Combine(root, LuasDirName);

    public static string VideosDir(string root) => Path.Combine(root, VideosDirName);

    public static string MarioPosPath(string root) => Path.Combine(root, "mario_pos.txt");

    public static string MupenDir(string root, bool nightly) =>
        Path.Combine(root, nightly ? MupenNightlyRel : MupenStableRel);

    public static string MupenExe(string root, bool nightly) =>
        Path.Combine(MupenDir(root, nightly), "mupen64.exe");

    public static string MupenIni(string root, bool nightly) =>
        Path.Combine(MupenDir(root, nightly), "config.ini");

    public static string MupenPluginDir(string root, bool nightly) =>
        Path.Combine(MupenDir(root, nightly), "plugin");

    public static string ReduxDir(string root, bool nightly) =>
        Path.Combine(MupenDir(root, nightly), "SM64LuaRedux");

    public static string ReduxScript(string root, bool nightly) =>
        Path.Combine(ReduxDir(root, nightly), "src", "SM64Lua.lua");

    public static string ToolsDir(string root) => Path.Combine(root, ToolsDirName);

    public static string StroopDir(string root) => Path.Combine(root, StroopRel);

    public static string StroopExe(string root) => Path.Combine(StroopDir(root), "STROOP.exe");

    public static string StroopConfigXml(string root) => Path.Combine(StroopDir(root), "Config", "Config.xml");

    public static string StroopScriptsXml(string root) => Path.Combine(StroopDir(root), "Config", "Scripts.xml");

    public static string GameDir(string root, string gameId) => Path.Combine(root, GamesDirName, gameId);

    public static string GameCover(string root, string gameId) =>
        Path.Combine(GameDir(root, gameId), "cover.png");

    public static string CoversPackDir(string root) =>
        Path.Combine(root, CoversDirName, CoversPackDirName);

    public static string CoversCustomDir(string root) =>
        Path.Combine(root, CoversDirName, CoversCustomDirName);

    public static string GameDataDir(string root, string gameId) => Path.Combine(root, GameDataDirName, gameId);

    public static string GameDataSubDir(string root, string gameId, string sub) =>
        Path.Combine(GameDataDir(root, gameId), sub);

    public static void EnsureGameData(string root, string gameId)
    {
        foreach (var sub in new[] { "profiles", "patches", "scripts", "memory", "docs" })
            Directory.CreateDirectory(GameDataSubDir(root, gameId, sub));
    }

    public static string BackupPath(string root, string label)
    {
        var dir = Path.Combine(root, BackupsDirName);
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, $"{label}-{FileUtil.Timestamp()}.bak");
    }
}
