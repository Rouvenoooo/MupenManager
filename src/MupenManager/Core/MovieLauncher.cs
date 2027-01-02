using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace MupenManager.Core;

public sealed record M64Header(string RomName, byte[] CrcBytes);

public sealed class RomIdentity
{
    public required string Path { get; init; }
    public required string InternalName { get; init; }
    public required byte[] HeaderCrcBytes { get; init; }
    public required uint ComputedCrc { get; init; }
    public required bool HasComputedCrc { get; init; }

    public bool MatchesCrc(byte[] m64Crc)
    {
        if (m64Crc.Length < 4) return false;
        if (HeaderCrcBytes.Length == 4 &&
            HeaderCrcBytes[0] == m64Crc[0] && HeaderCrcBytes[1] == m64Crc[1] &&
            HeaderCrcBytes[2] == m64Crc[2] && HeaderCrcBytes[3] == m64Crc[3])
            return true;
        if (!HasComputedCrc) return false;
        // M64 headers store the CRC big-endian; accept little-endian too.
        return (m64Crc[0] == (byte)(ComputedCrc >> 24) && m64Crc[1] == (byte)(ComputedCrc >> 16) &&
                m64Crc[2] == (byte)(ComputedCrc >> 8) && m64Crc[3] == (byte)ComputedCrc) ||
               (m64Crc[0] == (byte)ComputedCrc && m64Crc[1] == (byte)(ComputedCrc >> 8) &&
                m64Crc[2] == (byte)(ComputedCrc >> 16) && m64Crc[3] == (byte)(ComputedCrc >> 24));
    }
}

/// <summary>Reads movie headers, identifies the matching ROM and starts Mupen with a movie or state.</summary>
public static class MovieLauncher
{
    private static readonly ConcurrentDictionary<string, RomIdentity?> IdentityCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            var c = i;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        return table;
    }

    private static uint Crc32(byte[] data, int offset, int count)
    {
        var crc = 0xFFFFFFFFu;
        var end = offset + count;
        for (var i = offset; i < end; i++)
            crc = CrcTable[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    public static M64Header? TryReadM64Header(string moviePath)
    {
        try
        {
            using var fs = new FileStream(moviePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < 0xE8) return null;
            var buf = new byte[0xE8];
            var read = 0;
            while (read < buf.Length)
            {
                var n = fs.Read(buf, read, buf.Length - read);
                if (n <= 0) return null;
                read += n;
            }
            if (!(buf[0] == 0x4D && buf[1] == 0x36 && buf[2] == 0x34 && buf[3] == 0x1A)) return null;
            var name = Encoding.ASCII.GetString(buf, 0xC4, 32).TrimEnd('\0', ' ');
            var crc = new[] { buf[0xE4], buf[0xE5], buf[0xE6], buf[0xE7] };
            return new M64Header(name, crc);
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    public static RomIdentity? GetRomIdentity(string romPath)
    {
        var info = new FileInfo(romPath);
        if (!info.Exists) return null;
        var key = $"{info.FullName}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
        return IdentityCache.GetOrAdd(key, _ => ReadRomIdentity(romPath));
    }

    private static RomIdentity? ReadRomIdentity(string romPath)
    {
        try
        {
            using var fs = new FileStream(romPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < 0x40) return null;
            var header = new byte[0x40];
            var got = 0;
            while (got < header.Length)
            {
                var n = fs.Read(header, got, header.Length - got);
                if (n <= 0) return null;
                got += n;
            }

            var order = ByteOrder(header);
            var nameBytes = Normalize(header, 0x20, 20, order);
            var crcBytes = Normalize(header, 0x10, 4, order);
            var internalName = Encoding.ASCII.GetString(nameBytes).TrimEnd('\0', ' ');

            var crcLen = 0x101000;
            if (fs.Length < crcLen) crcLen = (int)Math.Min(fs.Length, 0x101000);
            var data = new byte[crcLen];
            fs.Position = 0;
            var read = 0;
            while (read < data.Length)
            {
                var n = fs.Read(data, read, data.Length - read);
                if (n <= 0) break;
                read += n;
            }
            var hasComputed = read >= 0x101000;
            uint computed = 0;
            if (hasComputed)
            {
                NormalizeInPlace(data, 0, 0x101000, order);
                computed = Crc32(data, 0x1000, 0x101000 - 0x1000);
            }

            return new RomIdentity
            {
                Path = Path.GetFullPath(romPath),
                InternalName = internalName,
                HeaderCrcBytes = crcBytes,
                ComputedCrc = computed,
                HasComputedCrc = hasComputed,
            };
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private static int ByteOrder(byte[] h)
    {
        // z64: 80 37 12 40, v64: 37 80 40 12, n64: 40 12 37 80
        if (h[0] == 0x80 && h[1] == 0x37 && h[2] == 0x12 && h[3] == 0x40) return 0;
        if (h[0] == 0x37 && h[1] == 0x80 && h[2] == 0x40 && h[3] == 0x12) return 1;
        if (h[0] == 0x40 && h[1] == 0x12 && h[2] == 0x37 && h[3] == 0x80) return 2;
        return 0;
    }

    private static byte[] Normalize(byte[] buf, int offset, int count, int order)
    {
        var result = new byte[count];
        Array.Copy(buf, offset, result, 0, count);
        NormalizeInPlace(result, 0, count, order);
        return result;
    }

    private static void NormalizeInPlace(byte[] buf, int offset, int count, int order)
    {
        if (order == 1)
        {
            for (var i = offset; i + 1 < offset + count; i += 2)
                (buf[i], buf[i + 1]) = (buf[i + 1], buf[i]);
        }
        else if (order == 2)
        {
            for (var i = offset; i + 3 < offset + count; i += 4)
            {
                (buf[i], buf[i + 3]) = (buf[i + 3], buf[i]);
                (buf[i + 1], buf[i + 2]) = (buf[i + 2], buf[i + 1]);
            }
        }
    }

    public static IReadOnlyList<string> CandidateRoms(ManagerConfig cfg, GameLibrary library)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<string>();
        foreach (var g in library.Games)
        {
            if (g.RomPath.Length == 0 || !File.Exists(g.RomPath)) continue;
            var full = Path.GetFullPath(g.RomPath);
            if (seen.Add(full)) list.Add(full);
        }
        foreach (var rom in GameLibrary.ListRoms(cfg.RomSearchDirectory))
        {
            var full = Path.GetFullPath(rom);
            if (seen.Add(full)) list.Add(full);
        }
        return list;
    }

    public static string? MatchRom(string moviePath, IEnumerable<string> romPaths, string? preferredRomPath = null)
    {
        var header = TryReadM64Header(moviePath);
        if (header is null) return null;
        string? best = null;
        var bestScore = 0;
        var m64Stem = GameLibrary.Slug(header.RomName);
        foreach (var rom in romPaths)
        {
            var id = GetRomIdentity(rom);
            if (id is null) continue;
            var crc = id.MatchesCrc(header.CrcBytes);
            var name = id.InternalName.Length > 0 &&
                       id.InternalName.Equals(header.RomName, StringComparison.OrdinalIgnoreCase);
            if (!crc && !name) continue;
            var score = (crc ? 100 : 0) + (name ? 40 : 0);
            if (crc && name) score += 10;
            if (name && m64Stem.Length > 0 && GameLibrary.Slug(Path.GetFileNameWithoutExtension(rom)).StartsWith(m64Stem, StringComparison.Ordinal))
                score += 5;
            if (!string.IsNullOrEmpty(preferredRomPath) &&
                Path.GetFullPath(rom).Equals(Path.GetFullPath(preferredRomPath), StringComparison.OrdinalIgnoreCase))
                score += 3;
            if (score > bestScore || (score == bestScore && best is not null &&
                                      string.CompareOrdinal(Path.GetFileName(rom), Path.GetFileName(best)) < 0))
            {
                bestScore = score;
                best = Path.GetFullPath(rom);
            }
        }
        return best;
    }

    public static string? ResolveRomForMovie(string root, ManagerConfig cfg, GameLibrary library, string moviePath)
    {
        var preferred = library.Find(cfg.ActiveGameId)?.RomPath ?? "";
        var match = MatchRom(moviePath, CandidateRoms(cfg, library), preferred);
        if (match is not null) return match;
        var active = library.Find(cfg.ActiveGameId);
        return active is not null && File.Exists(active.RomPath) ? active.RomPath : null;
    }

    public static string? ResolveRomForState(string root, ManagerConfig cfg, GameLibrary library, string statePath)
    {
        var movie = MovieStateStore.FindMovieForState(root, statePath);
        if (movie is not null)
        {
            var matched = ResolveRomForMovie(root, cfg, library, movie);
            if (matched is not null) return matched;
        }
        var active = library.Find(cfg.ActiveGameId);
        return active is not null && File.Exists(active.RomPath) ? active.RomPath : null;
    }

    public static string StatePreparingLua(string statePath) =>
        "savestate.loadfile(" + LuaQuote(statePath) + ")\n";

    public static string MovieEditLoaderLua(string moviePath) =>
        "-- Generated by MupenManager: open movie in edit mode (read-only off).\n" +
        "movie.play(" + LuaQuote(moviePath) + ")\n" +
        "movie.set_readonly(false)\n";

    public static string LuaQuote(string value) =>
        "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";

    private static string LuaDir(string root) => Path.Combine(root, "Luas");

    public static Process StartMupen(string root, ManagerConfig cfg, string arguments)
    {
        var exe = FolderLayout.MupenExe(root, cfg.UseNightly);
        if (!File.Exists(exe))
            throw new FileNotFoundException("mupen64.exe not found. Download or import the emulator first.", exe);
        ProcessLauncher.ApplyMupenConfig(root, cfg, cfg.UseNightly);
        var psi = new ProcessStartInfo
        {
            FileName = exe,
            Arguments = arguments,
            WorkingDirectory = FolderLayout.MupenDir(root, cfg.UseNightly),
            UseShellExecute = false,
        };
        return Process.Start(psi) ?? throw new InvalidOperationException("mupen64.exe did not start.");
    }

    public static Process LaunchWithScript(string root, ManagerConfig cfg, string romPath, string luaPath)
    {
        if (!File.Exists(romPath)) throw new FileNotFoundException("ROM not found.", romPath);
        if (!File.Exists(luaPath)) throw new FileNotFoundException("Lua script not found.", luaPath);
        return StartMupen(root, cfg, "--rom " + FileUtil.Quote(romPath) + " --lua " + FileUtil.Quote(luaPath));
    }

    public static TasRunOptions BuildRunOptions(string root, ManagerConfig cfg, string moviePath, string romPath, bool readOnly)
    {
        var profile = RamProfileStore.Resolve(root, cfg.TasRamProfileName, romPath);
        var ghostMovie = cfg.TasGhostMovie.Trim();
        if (ghostMovie.Length > 0 && !File.Exists(ghostMovie)) ghostMovie = "";
        var ghostTrack = cfg.TasGhostTrack.Trim();
        if (ghostTrack.Length == 0 && ghostMovie.Length > 0 &&
            Path.GetExtension(ghostMovie).Equals(".xyz", StringComparison.OrdinalIgnoreCase) && File.Exists(ghostMovie))
        {
            ghostTrack = ghostMovie;
            ghostMovie = "";
        }
        if (ghostTrack.Length > 0 && !File.Exists(ghostTrack)) ghostTrack = "";
        if (ghostTrack.Length == 0 && ghostMovie.Length > 0)
        {
            var companion = Path.ChangeExtension(ghostMovie, ".xyz");
            if (File.Exists(companion)) ghostTrack = companion;
        }
        var ghostTotalFrames = 0;
        if (ghostMovie.Length > 0 && MovieHeaderEditor.TryRead(ghostMovie, out var ghostInfo, out _) && ghostInfo is not null)
            ghostTotalFrames = ghostInfo.FileFrameCount;
        var ghostEnabled = ghostTrack.Length > 0 || ghostTotalFrames > 0;

        var luas = LuaDir(root);
        Directory.CreateDirectory(luas);
        var trackPath = Path.Combine(luas, MovieBackupStore.MovieKey(moviePath) + "_track.xyz");
        if (ghostTrack.Length > 0 &&
            Path.GetFullPath(ghostTrack).Equals(Path.GetFullPath(trackPath), StringComparison.OrdinalIgnoreCase))
            trackPath = Path.Combine(luas, MovieBackupStore.MovieKey(moviePath) + "_track_current.xyz");
        var recordTrack = cfg.TasHudEnabled || ghostEnabled;

        var autoSaveEnabled = cfg.TasAutoSaveEnabled && !readOnly;
        var autoSaveDir = AutosaveStore.MovieDir(root, moviePath);
        if (autoSaveEnabled) Directory.CreateDirectory(autoSaveDir);

        return new TasRunOptions(
            HudEnabled: cfg.TasHudEnabled,
            Profile: profile,
            GhostEnabled: ghostEnabled,
            GhostTrackEnabled: ghostTrack.Length > 0,
            GhostTrackPath: ghostTrack,
            GhostTotalFrames: ghostTotalFrames,
            RecordTrack: recordTrack,
            TrackFilePath: trackPath,
            FastForwardEnabled: cfg.TasFastForwardEnabled && cfg.TasFastForwardFrame > 0,
            FastForwardFrame: Math.Max(0, cfg.TasFastForwardFrame),
            AutoSaveEnabled: autoSaveEnabled,
            AutoSaveMinutes: Math.Max(1, cfg.TasAutoSaveMinutes),
            AutoSaveDir: autoSaveDir,
            MarioPosPath: FolderLayout.MarioPosPath(root));
    }

    public static Process LaunchMovie(
        string root,
        ManagerConfig cfg,
        string moviePath,
        string romPath,
        bool readOnly,
        LiveRerecordSession? rerecord = null)
    {
        if (!File.Exists(moviePath)) throw new FileNotFoundException("Movie not found.", moviePath);
        if (!File.Exists(romPath)) throw new FileNotFoundException("ROM not found.", romPath);
        moviePath = Path.GetFullPath(moviePath);
        romPath = Path.GetFullPath(romPath);

        var options = BuildRunOptions(root, cfg, moviePath, romPath, readOnly);
        if (rerecord is not null) options = options with { Rerecord = rerecord.ToLuaOptions() };
        var needsScript = !readOnly || options.HudEnabled || options.GhostEnabled ||
                          options.FastForwardEnabled || options.AutoSaveEnabled || (options.Rerecord is not null);
        string arguments;
        if (!needsScript)
        {
            arguments = "--rom " + FileUtil.Quote(romPath) + " --movie " + FileUtil.Quote(moviePath);
        }
        else
        {
            if (!readOnly) MovieBackupStore.CreateSnapshot(root, moviePath, "edit");
            var loaderDir = LuaDir(root);
            Directory.CreateDirectory(loaderDir);
            var loader = Path.Combine(loaderDir, readOnly ? "_movie_tas.lua" : "_movie_edit.lua");
            FileUtil.WriteAllTextAtomic(loader, TasSuiteLua.Generate(moviePath, readOnly, options));
            arguments = "--rom " + FileUtil.Quote(romPath) + " --lua " + FileUtil.Quote(loader);
        }
        return StartMupen(root, cfg, arguments);
    }

    public static Process LaunchReplay(string root, ManagerConfig cfg, string moviePath, string romPath, string replayLuaPath)
    {
        if (!File.Exists(moviePath)) throw new FileNotFoundException("Movie not found.", moviePath);
        if (!File.Exists(romPath)) throw new FileNotFoundException("ROM not found.", romPath);
        if (!File.Exists(replayLuaPath)) throw new FileNotFoundException("Replay Lua script not found.", replayLuaPath);

        MovieBackupStore.CreateSnapshot(root, moviePath, "replay");
        var arguments = "--rom " + FileUtil.Quote(romPath) +
                        " --movie " + FileUtil.Quote(moviePath) +
                        " --lua " + FileUtil.Quote(replayLuaPath);
        return StartMupen(root, cfg, arguments);
    }

    /// <summary>
    /// Mupen64 1.5.0-8 CLI flags for an AVI capture of a movie (src/Views.Win32/components/CLI.cpp):
    /// --rom is the ROM, --movie the .m64, --avi starts the capture configured in the active
    /// Mupen config and forces fast-forward plus close-on-movie-end.
    /// </summary>
    public static string BuildCaptureArguments(string romPath, string moviePath, string capturePath) =>
        "--rom " + FileUtil.Quote(romPath) +
        " --movie " + FileUtil.Quote(moviePath) +
        " --avi " + FileUtil.Quote(capturePath) +
        " --close-on-movie-end";

    public static Process LaunchCapture(string root, ManagerConfig cfg, string moviePath, string romPath, string capturePath)
    {
        if (!File.Exists(moviePath)) throw new FileNotFoundException("Movie not found.", moviePath);
        if (!File.Exists(romPath)) throw new FileNotFoundException("ROM not found.", romPath);
        if (!ProcessLauncher.IsModernHost(root, cfg.UseNightly))
            throw new InvalidOperationException("AVI capture via --avi requires the modern single-folder Mupen64 host.");
        var dir = Path.GetDirectoryName(capturePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        return StartMupen(root, cfg, BuildCaptureArguments(romPath, moviePath, capturePath));
    }

    public static Process LaunchState(string root, ManagerConfig cfg, string statePath, string romPath)
    {
        if (!File.Exists(statePath)) throw new FileNotFoundException("Savestate not found.", statePath);
        if (!File.Exists(romPath)) throw new FileNotFoundException("ROM not found.", romPath);
        var temp = MovieStateStore.PrepareStateForSession(root, statePath);
        var arguments = "--rom " + FileUtil.Quote(romPath) + " --st " + FileUtil.Quote(temp);
        return StartMupen(root, cfg, arguments);
    }
}
