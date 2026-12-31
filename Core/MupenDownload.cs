using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MupenManager.Core;

public sealed record MupenChannel(
    string Id,
    string Name,
    string Summary,
    string Branch,
    bool Nightly);

/// <summary>Mupen64 repack channels published on mupen64.com.</summary>
public static class MupenCatalog
{
    public const string SiteUrl = "https://mupen64.com/";
    public const string ReleasesUrl = "https://mupen64.com/releases";
    public const string Repo = "mupen64/repack";

    public static readonly IReadOnlyList<MupenChannel> Channels = new List<MupenChannel>
    {
        new(
            Id: "stable",
            Name: "Stable",
            Summary: "Latest stable Mupen64 repack for Windows x64 as linked on mupen64.com/releases: mupen64.exe, runtime DLLs and SM64LuaRedux.",
            Branch: "stable-windows-x64",
            Nightly: false),
        new(
            Id: "nightly",
            Name: "Nightly",
            Summary: "Latest nightly Mupen64 repack for Windows x64 from the mupen64/repack nightly-windows-x64 branch: mupen64.exe, runtime DLLs and SM64LuaRedux.",
            Branch: "nightly-windows-x64",
            Nightly: true),
    };
}

/// <summary>
/// Resolves and downloads the latest Mupen64 repack for a channel at click time.
/// Stable follows the Windows x64 repack link on mupen64.com/releases; nightly follows
/// the tip of the nightly-windows-x64 branch of mupen64/repack.
/// </summary>
public static class MupenInstaller
{
    private static readonly HttpClient Http = CreateClient();
    private static readonly Regex RepackArchiveRx = new(
        @"https://github\.com/mupen64/repack/archive/refs/heads/[A-Za-z0-9._-]+\.zip",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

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

    public static string InstallDir(string root, MupenChannel channel) =>
        FolderLayout.MupenDir(root, channel.Nightly);

    public static string ExecutablePath(string root, MupenChannel channel) =>
        FolderLayout.MupenExe(root, channel.Nightly);

    public static bool IsInstalled(string root, MupenChannel channel) =>
        File.Exists(FolderLayout.MupenExe(root, channel.Nightly)) &&
        File.Exists(FolderLayout.ReduxScript(root, channel.Nightly));

    public static string BranchArchiveUrl(MupenChannel channel) =>
        $"https://github.com/{MupenCatalog.Repo}/archive/refs/heads/{channel.Branch}.zip";

    public static async Task<ToolRelease> ResolveAsync(MupenChannel channel, CancellationToken ct = default)
    {
        var fallback = BranchArchiveUrl(channel);
        try
        {
            return channel.Nightly
                ? await ResolveNightlyAsync(channel, fallback, ct).ConfigureAwait(false)
                : await ResolveStableAsync(channel, fallback, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return new ToolRelease(fallback, channel.Branch + " branch build");
        }
    }

    private static async Task<ToolRelease> ResolveStableAsync(MupenChannel channel, string fallback, CancellationToken ct)
    {
        var url = fallback;
        var label = channel.Branch + " branch build";

        // The most recent "Download 64-bit for Windows" button on the releases page points at the current stable repack zip.
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            using var req = new HttpRequestMessage(HttpMethod.Get, MupenCatalog.ReleasesUrl);
            using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            var html = await resp.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            var match = RepackArchiveRx.Match(html);
            if (match.Success) url = match.Value;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Keep the branch archive fallback.
        }

        // Version label from the newest mupen64-rr-lua release listed on the same page.
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/mupen64/mupen64-rr-lua/releases/latest");
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            await using var stream = await resp.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("tag_name", out var tagEl) &&
                tagEl.GetString() is { Length: > 0 } tag)
            {
                label = $"Mupen64 {tag} stable";
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Keep the branch label.
        }

        return new ToolRelease(url, label);
    }

    private static async Task<ToolRelease> ResolveNightlyAsync(MupenChannel channel, string fallback, CancellationToken ct)
    {
        var label = channel.Branch + " branch build";
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{MupenCatalog.Repo}/branches/{channel.Branch}");
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            await using var stream = await resp.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("commit", out var commit) &&
                commit.TryGetProperty("sha", out var shaEl) &&
                shaEl.GetString() is { Length: >= 8 } sha)
            {
                var date = "";
                if (commit.TryGetProperty("commit", out var inner) &&
                    inner.TryGetProperty("committer", out var committer) &&
                    committer.TryGetProperty("date", out var dateEl) &&
                    dateEl.GetString() is { Length: >= 10 } stamp)
                {
                    date = stamp[..10];
                }
                label = $"{channel.Branch} @ {sha[..8]}" + (date.Length > 0 ? $" ({date})" : "");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Keep the branch label.
        }

        return new ToolRelease(fallback, label);
    }

    public static async Task<ToolInstallResult> InstallAsync(
        MupenChannel channel,
        string root,
        IProgress<ToolProgress>? progress = null,
        CancellationToken ct = default)
    {
        progress?.Report(new ToolProgress(ToolProgressPhase.Resolve, 0, 0));
        var release = await ResolveAsync(channel, ct).ConfigureAwait(false);
        var finalDir = InstallDir(root, channel);
        return await ToolInstaller.InstallArchiveAsync(
            release.DownloadUrl,
            release.Label,
            finalDir,
            progress,
            ct,
            preserveRelativeFiles: new[] { "config.ini" }).ConfigureAwait(false);
    }
}
