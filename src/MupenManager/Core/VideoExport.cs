using System.Diagnostics;

namespace MupenManager.Core;

public sealed record ExportResult(string Mp4Path, string CapturePath, long Mp4Bytes, string FfmpegPath, bool AudioDropped);

/// <summary>Named render preset for the MP4 export. Null CRF/x264/preset fields fall back to manager settings.</summary>
public sealed record ExportRenderPreset(string Id, string Label, string? VideoFilter, int? Crf, string? X264Preset);

public sealed record CodecPrepResult(bool Success, string Message);

/// <summary>
/// One-click MP4 export: Mupen64 records the .m64 to an AVI through --avi and
/// FFmpeg converts the result to H.264/AAC MP4 (libx264, CRF 18 by default).
/// </summary>
public static class VideoExport
{
    // BtbN FFmpeg-Builds roll the "latest" tag on every build; the asset name is stable.
    // Contains bin\ffmpeg.exe and bin\ffprobe.exe (GPL build, win64).
    public const string FfmpegDownloadUrl =
        "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip";

    // UtVideo YUV420 BT.601 VCM (FourCC 0x30594C55 stored as ASCII "ULY0" in avi.cfg).
    public const string UtVideoFourCc = "ULY0";
    // Captures at or below 10 KB are not valid recordings and must not reach FFmpeg.
    public const int MinCaptureBytes = 10 * 1024;
    public const string DefaultRenderPreset = "source";

    public static readonly IReadOnlyList<ExportRenderPreset> RenderPresets = new[]
    {
        new ExportRenderPreset("source", "Source (config CRF / preset)", null, null, null),
        new ExportRenderPreset("720p60", "720p60 (Standard / Discord)", "scale=-2:720:flags=lanczos,fps=60", 18, "medium"),
    };

    private static readonly string[] AllowedPresets =
    {
        "ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow",
    };

    private static readonly string[] CaptureExtensions = { ".avi", ".mp4", ".mkv", ".mov" };

    public static string VideosDir(string root) => Path.Combine(root, FolderLayout.VideosDirName);

    public static string ExportPath(string root, string moviePath) =>
        Path.Combine(VideosDir(root), Path.GetFileNameWithoutExtension(moviePath) + ".mp4");

    public static int NormalizeCrf(int crf) => Math.Clamp(crf, 0, 51);

    public static string NormalizePreset(string? preset)
    {
        var lower = (preset ?? "").Trim().ToLowerInvariant();
        return AllowedPresets.Contains(lower) ? lower : "medium";
    }

    public static string NormalizeRenderPreset(string? id)
    {
        var lower = (id ?? "").Trim().ToLowerInvariant();
        return RenderPresets.Any(p => p.Id == lower) ? lower : DefaultRenderPreset;
    }

    public static ExportRenderPreset ResolveRenderPreset(string? id)
    {
        var normalized = NormalizeRenderPreset(id);
        return RenderPresets.First(p => p.Id == normalized);
    }

    /// <summary>Throws when the capture is missing or not larger than 10 KB; returns its size in bytes.</summary>
    public static long ValidateCaptureSize(string capturePath)
    {
        if (!File.Exists(capturePath)) throw new FileNotFoundException("Capture file not found.", capturePath);
        var length = new FileInfo(capturePath).Length;
        if (length <= MinCaptureBytes)
            throw new InvalidOperationException(
                $"Capture file is too small ({length} bytes; must be larger than {MinCaptureBytes} bytes / 10 KB). The recording probably failed.");
        return length;
    }

    /// <summary>
    /// Forces the UtVideo codec before a capture: avi.cfg gets FourCC ULY0 in the active
    /// host folder and, on modern hosts, config.json gets frontend.encoder_type = 0 (VFW).
    /// config.json is created with only the frontend encoder field when missing. Legacy
    /// config.ini has no codec key; its codec comes from avi.cfg as well.
    /// </summary>
    public static CodecPrepResult PrepareUtVideoForExport(string root, ManagerConfig cfg, string? configJsonPath = null)
    {
        var nightly = cfg.UseNightly;
        var mupenDir = FolderLayout.MupenDir(root, nightly);
        if (!Directory.Exists(mupenDir))
            return new CodecPrepResult(false, "Export codec: Mupen folder missing: " + mupenDir);

        var notes = new List<string>();
        if (!MupenAviConfig.TryWrite(root, mupenDir, UtVideoFourCc, cfg.BackupBeforeWrite, out var backup, out var aviError))
            return new CodecPrepResult(false, "Export codec: avi.cfg write failed: " + aviError);
        notes.Add("avi.cfg FourCC=ULY0 in " + mupenDir);
        if (backup.Length > 0) notes.Add("backups in Backups\\");

        var modern = ProcessLauncher.IsModernHost(root, nightly);
        if (modern)
        {
            var jsonPath = configJsonPath ?? MupenFrontendConfig.DefaultPath;
            if (!MupenFrontendConfig.TryUpdate(
                    root,
                    jsonPath,
                    encoderType: VideoCapture.EncoderVfw,
                    captureMode: null,
                    setVideoPlugin: false,
                    videoPluginPath: "",
                    out _,
                    out var jsonError,
                    createIfMissing: true))
                return new CodecPrepResult(false, "Export codec: config.json update failed: " + jsonError);
            notes.Add("frontend.encoder_type=0 in " + jsonPath);
        }
        else
        {
            var iniPath = FolderLayout.MupenIni(root, nightly);
            notes.Add(File.Exists(iniPath)
                ? "legacy config.ini has no codec key; codec comes from avi.cfg"
                : "legacy host: codec comes from avi.cfg");
        }

        if (!cfg.VideoCaptureCodec.Equals(UtVideoFourCc, StringComparison.OrdinalIgnoreCase))
        {
            cfg.VideoCaptureCodec = UtVideoFourCc;
            cfg.Save(root);
        }
        return new CodecPrepResult(true, "Export codec ready: " + string.Join("; ", notes));
    }

    /// <summary>Directory Mupen captures into; kept inside Videos so source and output stay together.</summary>
    public static string CaptureDir(string root) => Path.Combine(VideosDir(root), ".capture");

    /// <summary>
    /// Returns the AVI path requested from Mupen for a movie and removes stale capture
    /// files with the same stem so a failed earlier run cannot be mistaken for a new one.
    /// </summary>
    public static string CreateCapturePath(string root, string moviePath)
    {
        var dir = CaptureDir(root);
        Directory.CreateDirectory(dir);
        var stem = Path.GetFileNameWithoutExtension(moviePath);
        foreach (var ext in CaptureExtensions)
        {
            var stale = Path.Combine(dir, stem + "-capture" + ext);
            if (File.Exists(stale)) File.Delete(stale);
        }
        return Path.Combine(dir, stem + "-capture.avi");
    }

    /// <summary>
    /// Mupen replaces the capture extension with the encoder's desired extension
    /// (VFW -> .avi, FFmpeg -> .mp4), so look for the actual file next to the requested name.
    /// </summary>
    public static string? ResolveCaptureFile(string requestedPath)
    {
        var stem = Path.Combine(
            Path.GetDirectoryName(requestedPath) ?? "",
            Path.GetFileNameWithoutExtension(requestedPath));
        var candidates = new List<string> { requestedPath };
        foreach (var ext in CaptureExtensions)
        {
            var candidate = stem + ext;
            if (!candidates.Contains(candidate, StringComparer.OrdinalIgnoreCase)) candidates.Add(candidate);
        }
        foreach (var candidate in candidates)
        {
            var info = new FileInfo(candidate);
            if (info.Exists && info.Length > 0) return info.FullName;
        }
        return null;
    }

    /// <summary>Finds ffmpeg.exe under Tools\ffmpeg (installed or portable) or on PATH.</summary>
    public static string? FindFfmpeg(string root)
    {
        var toolsDir = FolderLayout.ToolsDir(root);
        var local = Path.Combine(toolsDir, "ffmpeg");
        if (Directory.Exists(local))
        {
            try
            {
                var hit = Directory.EnumerateFiles(local, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault();
                if (hit is not null) return Path.GetFullPath(hit);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        var pathVar = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var raw in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var dir = raw.Trim().Trim('"');
                if (dir.Length == 0) continue;
                var candidate = Path.Combine(dir, "ffmpeg.exe");
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException) { }
        }
        return null;
    }

    /// <summary>Returns an existing ffmpeg.exe or downloads the BtbN win64 GPL build into Tools\ffmpeg.</summary>
    public static async Task<string> EnsureFfmpegAsync(string root, IProgress<ToolProgress>? progress = null, CancellationToken ct = default)
    {
        var existing = FindFfmpeg(root);
        if (existing is not null) return existing;
        var targetDir = Path.Combine(FolderLayout.ToolsDir(root), "ffmpeg");
        await ToolInstaller.InstallArchiveAsync(
            FfmpegDownloadUrl,
            "BtbN FFmpeg-Builds latest win64 GPL",
            targetDir,
            progress,
            ct).ConfigureAwait(false);
        return FindFfmpeg(root) ?? throw new FileNotFoundException("ffmpeg.exe was not found after extracting the FFmpeg archive.", targetDir);
    }

    /// <summary>Video filter chain: render preset filter first, then the optional burned-in ass overlay.</summary>
    public static string BuildVideoFilter(ExportRenderPreset render, string? overlayAssFile)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(render.VideoFilter)) parts.Add(render.VideoFilter!);
        if (!string.IsNullOrWhiteSpace(overlayAssFile)) parts.Add("ass=" + overlayAssFile!.Trim());
        return string.Join(",", parts);
    }

    /// <summary>FFmpeg arguments for the final MP4 (H.264 + AAC, faststart for Discord/YouTube).</summary>
    public static string[] BuildFfmpegArguments(string input, string output, int crf, string? preset, bool withAudio) =>
        BuildFfmpegArguments(input, output, crf, preset, withAudio, DefaultRenderPreset, null);

    public static string[] BuildFfmpegArguments(string input, string output, int crf, string? preset, bool withAudio, string? renderPreset) =>
        BuildFfmpegArguments(input, output, crf, preset, withAudio, renderPreset, null);

    /// <summary>
    /// Builds FFmpeg arguments. overlayAssFile is a file name relative to FFmpeg's working
    /// directory (ConvertAsync copies the generated ASS next to the output), so no Windows
    /// drive-colon escaping is needed in the filter chain. The ass filter runs after the render
    /// preset filter so it lands on the scaled output canvas.
    /// </summary>
    public static string[] BuildFfmpegArguments(
        string input, string output, int crf, string? preset, bool withAudio, string? renderPreset, string? overlayAssFile)
    {
        var render = ResolveRenderPreset(renderPreset);
        var useCrf = NormalizeCrf(render.Crf ?? crf);
        var x264Preset = NormalizePreset(render.X264Preset ?? preset);
        var filter = BuildVideoFilter(render, overlayAssFile);
        var args = new List<string>
        {
            "-y", "-hide_banner", "-loglevel", "warning",
            "-i", input,
        };
        if (filter.Length > 0)
        {
            args.Add("-vf");
            args.Add(filter);
        }
        args.Add("-c:v");
        args.Add("libx264");
        args.Add("-preset");
        args.Add(x264Preset);
        args.Add("-crf");
        args.Add(useCrf.ToString(System.Globalization.CultureInfo.InvariantCulture));
        args.Add("-pix_fmt");
        args.Add("yuv420p");
        if (withAudio)
        {
            args.Add("-c:a");
            args.Add("aac");
            args.Add("-b:a");
            args.Add("192k");
        }
        else
        {
            args.Add("-an");
        }
        args.Add("-movflags");
        args.Add("+faststart");
        args.Add(output);
        return args.ToArray();
    }

    /// <summary>
    /// Converts capturePath to mp4Path. Encodes into a temporary .exporting.mp4 first so a
    /// failed conversion never destroys an existing MP4. If the AAC mux fails, retries once
    /// with -an (video-only) and reports AudioDropped. Captures at or below 10 KB are
    /// rejected before FFmpeg starts.
    /// </summary>
    public static async Task<ExportResult> ConvertAsync(
        string ffmpegPath,
        string capturePath,
        string mp4Path,
        int crf,
        string? preset,
        string? renderPreset = null,
        Action<string>? log = null,
        CancellationToken ct = default,
        string? overlayAssPath = null)
    {
        ValidateCaptureSize(capturePath);
        if (!File.Exists(ffmpegPath)) throw new FileNotFoundException("ffmpeg.exe not found.", ffmpegPath);
        if (!string.IsNullOrWhiteSpace(overlayAssPath) && !File.Exists(overlayAssPath))
            throw new FileNotFoundException("Input overlay ASS file not found.", overlayAssPath);

        var outDir = Path.GetDirectoryName(Path.GetFullPath(mp4Path)) ?? throw new InvalidOperationException("Export path has no folder.");
        Directory.CreateDirectory(outDir);
        var working = Path.Combine(outDir, Path.GetFileNameWithoutExtension(mp4Path) + ".exporting.mp4");
        if (File.Exists(working)) File.Delete(working);
        string? overlayWorking = null;
        string? overlayName = null;
        if (!string.IsNullOrWhiteSpace(overlayAssPath))
        {
            overlayName = ".mm-overlay-" + Guid.NewGuid().ToString("N") + ".ass";
            overlayWorking = Path.Combine(outDir, overlayName);
            File.Copy(overlayAssPath!, overlayWorking, overwrite: true);
        }

        try
        {
            var first = await RunFfmpegAsync(ffmpegPath, BuildFfmpegArguments(capturePath, working, crf, preset, withAudio: true, renderPreset, overlayName), log, ct, outDir).ConfigureAwait(false);
            var audioDropped = false;
            if (first.ExitCode != 0)
            {
                log?.Invoke("AAC pass failed, retrying without audio.");
                if (File.Exists(working)) File.Delete(working);
                var second = await RunFfmpegAsync(ffmpegPath, BuildFfmpegArguments(capturePath, working, crf, preset, withAudio: false, renderPreset, overlayName), log, ct, outDir).ConfigureAwait(false);
                if (second.ExitCode != 0)
                    throw new InvalidOperationException("FFmpeg failed (exit " + second.ExitCode + "): " + second.Tail);
                audioDropped = true;
            }
            if (!File.Exists(working) || new FileInfo(working).Length == 0)
                throw new InvalidOperationException("FFmpeg finished without writing " + working);
            File.Move(working, mp4Path, overwrite: true);
            return new ExportResult(mp4Path, capturePath, new FileInfo(mp4Path).Length, ffmpegPath, audioDropped);
        }
        catch
        {
            try { if (File.Exists(working)) File.Delete(working); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            throw;
        }
        finally
        {
            if (overlayWorking is not null)
            {
                try { if (File.Exists(overlayWorking)) File.Delete(overlayWorking); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    private static async Task<(int ExitCode, string Tail)> RunFfmpegAsync(
        string ffmpegPath,
        string[] arguments,
        Action<string>? log,
        CancellationToken ct,
        string? workingDirectory = null)
    {
        var psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        };
        if (!string.IsNullOrEmpty(workingDirectory)) psi.WorkingDirectory = workingDirectory;
        foreach (var arg in arguments) psi.ArgumentList.Add(arg);

        using var process = new Process { StartInfo = psi };
        var tail = new Queue<string>();
        void Enqueue(string? line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            tail.Enqueue(line.Trim());
            while (tail.Count > 12) tail.Dequeue();
            log?.Invoke(line.Trim());
        }
        process.OutputDataReceived += (_, e) => Enqueue(e.Data);
        process.ErrorDataReceived += (_, e) => Enqueue(e.Data);
        if (!process.Start()) throw new InvalidOperationException("FFmpeg did not start.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try
        {
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            throw;
        }
        return (process.ExitCode, string.Join(" | ", tail));
    }

    /// <summary>Removes the capture file after a successful conversion and drops the empty capture folder.</summary>
    public static void CleanupCapture(string root, string capturePath)
    {
        try { if (File.Exists(capturePath)) File.Delete(capturePath); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        try
        {
            var dir = CaptureDir(root);
            if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

}
