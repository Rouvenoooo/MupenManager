using System.IO.Compression;
using System.Net;
using System.Text.Json;

namespace MupenManager.Core;

public static class ToolProgressPhase
{
    public const string Resolve = "resolve";
    public const string Download = "download";
    public const string Extract = "extract";
    public const string Install = "install";
}

public sealed record ToolRelease(string DownloadUrl, string Label);

public sealed record ToolProgress(string Phase, long Bytes, long Total);

public sealed record ToolInstallResult(ToolRelease Release, string InstallDir, int FileCount);

/// <summary>
/// Resolves the current GitHub release asset or repository archive at click time,
/// downloads it directly and replaces Tools\&lt;name&gt; with the extracted contents.
/// </summary>
public static class ToolInstaller
{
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

    public static string InstallDir(string root, ToolDefinition tool) =>
        tool.FolderName.Length == 0
            ? FolderLayout.ToolsDir(root)
            : Path.Combine(FolderLayout.ToolsDir(root), tool.FolderName);

    public static string? FindExecutable(string root, ToolDefinition tool)
    {
        if (tool.ExeNames.Length == 0) return null;
        var dir = InstallDir(root, tool);
        if (!Directory.Exists(dir)) return null;
        List<string> files;
        try
        {
            files = Directory.EnumerateFiles(dir, "*.exe", SearchOption.AllDirectories).ToList();
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }

        foreach (var name in tool.ExeNames)
        {
            var match = files.FirstOrDefault(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match;
        }
        return null;
    }

    public static bool IsInstalled(string root, ToolDefinition tool)
    {
        if (tool.Kind == ToolSourceKind.Web || tool.FolderName.Length == 0) return false;
        var dir = InstallDir(root, tool);
        if (!Directory.Exists(dir)) return false;
        try
        {
            if (tool.ExeNames.Length > 0) return FindExecutable(root, tool) is not null;
            if (tool.RequiredFiles.Length == 0) return Directory.EnumerateFileSystemEntries(dir).Any();
            foreach (var rel in tool.RequiredFiles)
                if (!File.Exists(Path.Combine(dir, rel))) return false;
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    public static async Task<ToolRelease> ResolveAsync(ToolDefinition tool, CancellationToken ct = default)
    {
        if (tool.Kind == ToolSourceKind.Web)
            throw new InvalidOperationException("Web tools open in the browser and have no download.");

        try
        {
            return tool.Kind == ToolSourceKind.GitHubRelease
                ? await ResolveLatestReleaseAsync(tool, ct).ConfigureAwait(false)
                : await ResolveArchiveAsync(tool, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception) when (tool.FallbackUrl.Length > 0)
        {
            var name = tool.FallbackUrl[(tool.FallbackUrl.LastIndexOf('/') + 1)..];
            return new ToolRelease(tool.FallbackUrl, "fallback direct download / " + name);
        }
    }

    private static HttpRequestMessage CreateApiRequest(string url)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        return req;
    }

    private static async Task<ToolRelease> ResolveLatestReleaseAsync(ToolDefinition tool, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using var req = CreateApiRequest($"https://api.github.com/repos/{tool.Repo}/releases/latest");
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);

        var root = doc.RootElement;
        var tag = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? "" : "";
        var bestUrl = "";
        var bestName = "";
        var bestScore = -1;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.ValueKind != JsonValueKind.Object) continue;
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
                if (name.Length == 0 || url.Length == 0) continue;

                var lower = name.ToLowerInvariant();
                var score = lower.EndsWith(".zip") ? 1 : 0;
                if (score == 1 && lower.Contains("win") && lower.Contains("64")) score = 3;
                else if (score == 1 && (lower.Contains("win") || lower.Contains("x64"))) score = 2;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestName = name;
                    bestUrl = url;
                }
            }
        }
        if (bestUrl.Length == 0)
            throw new InvalidDataException("Latest release has no downloadable asset.");
        return new ToolRelease(bestUrl, tag.Length > 0 ? $"{tag} / {bestName}" : bestName);
    }

    private static async Task<ToolRelease> ResolveArchiveAsync(ToolDefinition tool, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using var req = CreateApiRequest($"https://api.github.com/repos/{tool.Repo}");
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);

        var root = doc.RootElement;
        var branch = root.TryGetProperty("default_branch", out var b) ? b.GetString() ?? "" : "";
        if (branch.Length == 0)
            throw new InvalidDataException("Repository has no default branch.");
        var url = $"https://github.com/{tool.Repo}/archive/refs/heads/{Uri.EscapeDataString(branch)}.zip";
        return new ToolRelease(url, $"{branch} archive");
    }

    public static async Task<ToolInstallResult> InstallAsync(
        ToolDefinition tool,
        string root,
        IProgress<ToolProgress>? progress = null,
        CancellationToken ct = default)
    {
        if (tool.Kind == ToolSourceKind.Web || tool.FolderName.Length == 0)
            throw new InvalidOperationException("Web tools are opened in the browser, not downloaded.");

        progress?.Report(new ToolProgress(ToolProgressPhase.Resolve, 0, 0));
        var release = await ResolveAsync(tool, ct).ConfigureAwait(false);
        var finalDir = Path.Combine(FolderLayout.ToolsDir(root), tool.FolderName);
        return await InstallArchiveAsync(release.DownloadUrl, release.Label, finalDir, progress, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Downloads a zip archive, extracts it into a staging folder next to finalDir,
    /// flattens a single top-level folder and replaces finalDir. Files listed in
    /// preserveRelativeFiles are copied from the old finalDir into the new one.
    /// </summary>
    public static async Task<ToolInstallResult> InstallArchiveAsync(
        string downloadUrl,
        string label,
        string finalDir,
        IProgress<ToolProgress>? progress = null,
        CancellationToken ct = default,
        string[]? preserveRelativeFiles = null)
    {
        finalDir = Path.GetFullPath(finalDir);
        var parent = Path.GetDirectoryName(finalDir) ?? throw new InvalidOperationException("Install folder has no parent: " + finalDir);
        Directory.CreateDirectory(parent);
        var name = Path.GetFileName(finalDir);
        var tmpZip = Path.Combine(Path.GetTempPath(), $"MupenManager-{name}-{Guid.NewGuid():N}.zip");
        var staging = Path.Combine(parent, $".staging-{name}-{Guid.NewGuid():N}");
        var backup = Path.Combine(parent, $".backup-{name}-{Guid.NewGuid():N}");
        var movedOld = false;

        try
        {
            await DownloadToFileAsync(downloadUrl, tmpZip, progress, ct).ConfigureAwait(false);

            progress?.Report(new ToolProgress(ToolProgressPhase.Extract, 0, 0));
            Directory.CreateDirectory(staging);
            ZipFile.ExtractToDirectory(tmpZip, staging);

            var entries = Directory.GetFileSystemEntries(staging).ToList();
            if (entries.Count == 0)
                throw new InvalidDataException("Downloaded archive is empty.");

            TryDeleteFile(tmpZip);
            var flattened = entries.Count == 1 && Directory.Exists(entries[0]);

            if (preserveRelativeFiles is { Length: > 0 } && Directory.Exists(finalDir))
            {
                var preserveRoot = flattened ? entries[0] : staging;
                foreach (var rel in preserveRelativeFiles)
                {
                    var srcFile = Path.Combine(finalDir, rel);
                    if (!File.Exists(srcFile)) continue;
                    var dstFile = Path.Combine(preserveRoot, rel);
                    var dstParent = Path.GetDirectoryName(dstFile);
                    if (!string.IsNullOrEmpty(dstParent)) Directory.CreateDirectory(dstParent);
                    File.Copy(srcFile, dstFile, overwrite: true);
                }
            }

            progress?.Report(new ToolProgress(ToolProgressPhase.Install, 0, 0));

            if (Directory.Exists(finalDir))
            {
                Directory.Move(finalDir, backup);
                movedOld = true;
            }

            if (flattened)
            {
                Directory.Move(entries[0], finalDir);
            }
            else
            {
                Directory.CreateDirectory(finalDir);
                foreach (var entry in entries)
                {
                    var target = Path.Combine(finalDir, Path.GetFileName(entry));
                    if (Directory.Exists(entry)) Directory.Move(entry, target);
                    else File.Move(entry, target);
                }
            }

            var fileCount = Directory.EnumerateFiles(finalDir, "*", SearchOption.AllDirectories).Count();
            if (movedOld && Directory.Exists(backup)) Directory.Delete(backup, true);
            movedOld = false;
            return new ToolInstallResult(new ToolRelease(downloadUrl, label), finalDir, fileCount);
        }
        catch
        {
            if (movedOld)
            {
                try
                {
                    if (Directory.Exists(finalDir)) Directory.Delete(finalDir, true);
                    if (Directory.Exists(backup)) Directory.Move(backup, finalDir);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            throw;
        }
        finally
        {
            TryDeleteFile(tmpZip);
            TryDeleteDirectory(staging);
            if (!movedOld) TryDeleteDirectory(backup);
        }
    }

    private static async Task DownloadToFileAsync(
        string url,
        string path,
        IProgress<ToolProgress>? progress,
        CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(30));
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase} from {url}");

        var total = resp.Content.Headers.ContentLength ?? -1;
        progress?.Report(new ToolProgress(ToolProgressPhase.Download, 0, total));

        await using var input = await resp.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, useAsync: true);
        var buffer = new byte[131072];
        long received = 0;
        var lastReport = Environment.TickCount64;
        int read;
        while ((read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), timeout.Token).ConfigureAwait(false)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), timeout.Token).ConfigureAwait(false);
            received += read;
            var now = Environment.TickCount64;
            if (now - lastReport >= 200)
            {
                progress?.Report(new ToolProgress(ToolProgressPhase.Download, received, total));
                lastReport = now;
            }
        }
        await output.FlushAsync(timeout.Token).ConfigureAwait(false);
        progress?.Report(new ToolProgress(ToolProgressPhase.Download, received, total));
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
