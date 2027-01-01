using System.Diagnostics;
using System.Net;
using System.Text.Json;

namespace MupenManager.Core;

public sealed record UtVideoRelease(string Tag, string AssetName, string DownloadUrl);

/// <summary>
/// Resolves the current UtVideo Codec Suite Windows installer from GitHub
/// (umezawatakeshi/utvideo, asset "utvideo-&lt;version&gt;-win.exe", Inno Setup), downloads it
/// and runs it elevated and silent (/SILENT /SUPPRESSMSGBOXES /NORESTART).
/// </summary>
public static class UtVideoInstaller
{
    public const string Repo = "umezawatakeshi/utvideo";
    public const string InstallerArguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(30),
        };
        var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MupenManager/0.4");
        return client;
    }

    /// <summary>Prefers the "*-win.exe" installer over zip/log/src assets.</summary>
    public static UtVideoRelease? PickInstallerAsset(string tag, IEnumerable<(string Name, string Url)> assets)
    {
        var list = assets.ToList();
        var best = list.FirstOrDefault(a =>
            a.Name.EndsWith("-win.exe", StringComparison.OrdinalIgnoreCase) && a.Url.Length > 0);
        if (best.Name is null)
            best = list.FirstOrDefault(a =>
                a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                a.Name.Contains("win", StringComparison.OrdinalIgnoreCase) && a.Url.Length > 0);
        if (best.Name is null || best.Url.Length == 0) return null;
        return new UtVideoRelease(tag, best.Name, best.Url);
    }

    public static async Task<UtVideoRelease> ResolveLatestAsync(CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repo}/releases/latest");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);
        var root = doc.RootElement;
        var tag = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? "" : "";
        var assets = new List<(string Name, string Url)>();
        if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetsEl.EnumerateArray())
            {
                if (asset.ValueKind != JsonValueKind.Object) continue;
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
                if (name.Length > 0 && url.Length > 0) assets.Add((name, url));
            }
        }
        return PickInstallerAsset(tag, assets)
               ?? throw new InvalidDataException("UtVideo: no Windows installer (*-win.exe) found in the current release.");
    }

    public static async Task<string> InstallLatestAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        progress?.Report("UtVideo: resolving latest version…");
        var release = await ResolveLatestAsync(ct).ConfigureAwait(false);
        var tmp = Path.Combine(Path.GetTempPath(), $"MupenManager-utvideo-{Guid.NewGuid():N}.exe");
        try
        {
            progress?.Report($"Downloading {release.AssetName} ({release.Tag})…");
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeout.CancelAfter(TimeSpan.FromMinutes(10));
                using var req = new HttpRequestMessage(HttpMethod.Get, release.DownloadUrl);
                using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                    throw new HttpRequestException($"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase} from {release.DownloadUrl}");
                await using var input = await resp.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                await using var output = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, useAsync: true);
                await input.CopyToAsync(output, timeout.Token).ConfigureAwait(false);
                await output.FlushAsync(timeout.Token).ConfigureAwait(false);
            }

            progress?.Report("Starting UtVideo installer (confirm UAC)…");
            var psi = new ProcessStartInfo
            {
                FileName = tmp,
                Arguments = InstallerArguments,
                UseShellExecute = true,
                Verb = "runas",
            };
            using var process = Process.Start(psi)
                                ?? throw new InvalidOperationException("UtVideo installer could not be started.");
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
            if (process.ExitCode != 0 && process.ExitCode != 3010)
                throw new InvalidOperationException("UtVideo installer exited with code " + process.ExitCode + ".");
            return release.Tag.Length > 0 ? release.Tag : release.AssetName;
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
