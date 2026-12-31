using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private bool _exportBusy;

    /// <summary>
    /// One-click export: Mupen64 plays the movie with --avi (fast-forward, closes at movie
    /// end), then FFmpeg converts the capture to Videos\&lt;movie&gt;.mp4 (libx264, CRF 18).
    /// </summary>
    private async void ExportMovieToMp4(string moviePath)
    {
        if (_exportBusy)
        {
            SetStatus("MP4 export is already running.", Theme.Bad);
            return;
        }
        if (MovieSessionActive)
        {
            SetStatus("A Mupen movie session is still active. Exit it first.", Theme.Bad);
            return;
        }
        if (!File.Exists(moviePath))
        {
            SetStatus("Movie not found: " + moviePath, Theme.Bad);
            return;
        }
        if (!ProcessLauncher.IsModernHost(_root, _cfg.UseNightly))
        {
            SetStatus("MP4 export needs the modern single-folder Mupen64 host (--avi CLI).", Theme.Bad);
            return;
        }
        var rom = MovieLauncher.ResolveRomForMovie(_root, _cfg, _library, moviePath);
        if (rom is null)
        {
            SetStatus("No matching ROM found for " + Path.GetFileName(moviePath) + ".", Theme.Bad);
            return;
        }

        _exportBusy = true;
        var stem = Path.GetFileNameWithoutExtension(moviePath);
        try
        {
            var ffmpeg = VideoExport.FindFfmpeg(_root);
            if (ffmpeg is null)
            {
                SetStatus("FFmpeg not found - downloading the BtbN win64 GPL build into Tools\\ffmpeg ...");
                var progress = new Progress<ToolProgress>(p =>
                {
                    if (IsDisposed) return;
                    if (p.Phase == ToolProgressPhase.Download)
                    {
                        SetStatus(p.Total > 0
                            ? $"FFmpeg download: {p.Bytes / 1048576} / {p.Total / 1048576} MB"
                            : $"FFmpeg download: {p.Bytes / 1048576} MB");
                    }
                    else if (p.Phase == ToolProgressPhase.Extract)
                    {
                        SetStatus("FFmpeg download finished, extracting ...");
                    }
                });
                ffmpeg = await VideoExport.EnsureFfmpegAsync(_root, progress);
            }
            if (IsDisposed) return;

            var capturePath = VideoExport.CreateCapturePath(_root, moviePath);
            var mp4Path = VideoExport.ExportPath(_root, moviePath);
            Directory.CreateDirectory(Path.GetDirectoryName(capturePath)!);
            Directory.CreateDirectory(Path.GetDirectoryName(mp4Path)!);

            SetStatus($"MP4 export: recording {stem} in Mupen64 (AVI capture, fast-forward) ...");
            using (var process = MovieLauncher.LaunchCapture(_root, _cfg, moviePath, rom, capturePath))
            {
                await process.WaitForExitAsync();
            }
            var capture = VideoExport.ResolveCaptureFile(capturePath);
            if (capture is null)
                throw new InvalidOperationException(
                    "Mupen64 did not write a capture file. Check that TAS Video capture works in Mupen and see Emulator\\Mupen64\\stable\\logs\\mupen-*.log.");
            if (IsDisposed) return;

            var crf = VideoExport.NormalizeCrf(_cfg.ExportCrf);
            var preset = VideoExport.NormalizePreset(_cfg.ExportPreset);
            SetStatus($"MP4 export: converting {Path.GetFileName(capture)} with FFmpeg (libx264, crf {crf}, preset {preset}) ...");
            var result = await VideoExport.ConvertAsync(
                ffmpeg,
                capture,
                mp4Path,
                crf,
                preset,
                line =>
                {
                    try
                    {
                        if (!IsDisposed && IsHandleCreated)
                            BeginInvoke(() => SetStatus("FFmpeg: " + line));
                    }
                    catch (InvalidOperationException) { }
                });
            VideoExport.CleanupCapture(_root, capture);
            if (!IsDisposed)
            {
                var sizeMb = result.Mp4Bytes / 1048576.0;
                SetStatus(
                    $"MP4 export complete: {result.Mp4Path} ({sizeMb:0.00} MB, crf {crf}, preset {preset}" +
                    (result.AudioDropped ? ", no audio" : "") + ")",
                    Theme.Good);
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                SetStatus("MP4 export failed: " + ex.Message, Theme.Bad);
                MessageBox.Show(this, ex.Message, "MP4 export failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            _exportBusy = false;
        }
    }
}
