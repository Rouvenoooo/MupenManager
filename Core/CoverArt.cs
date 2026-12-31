using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace MupenManager.Core;

public enum CoverOutcome
{
    Downloaded,
    AlreadyPresent,
    NoMatch,
    Failed,
    Local,
}

public sealed record CoverResult(
    string GameId,
    string GameName,
    CoverOutcome Outcome,
    string? ThumbnailName,
    string? Error);

public sealed record CoverMatch(string ThumbnailName, string DownloadUrl);

public sealed class CoverIndexEntry
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("url")] public string Url { get; set; } = "";
}

public sealed class CoverIndex
{
    [JsonPropertyName("fetched_utc")] public DateTimeOffset FetchedUtc { get; set; }
    [JsonPropertyName("thumbnails")] public List<CoverIndexEntry> Thumbnails { get; set; } = new();
}

public sealed class PackEntry
{
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("aliases")] public List<string> Aliases { get; set; } = new();
    [JsonPropertyName("file")] public string File { get; set; } = "";
    [JsonPropertyName("source_page")] public string SourcePage { get; set; } = "";
    [JsonPropertyName("source_image")] public string SourceImage { get; set; } = "";
}

public sealed class PackCatalog
{
    [JsonPropertyName("schema")] public int Schema { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("source")] public string Source { get; set; } = "";
    [JsonPropertyName("entries")] public List<PackEntry> Entries { get; set; } = new();
}

/// <summary>
/// Box art for library games. Local sources win: the bundled mod pack
/// (Covers\pack\catalog.json + PNGs), then Covers\custom\*.png and a PNG
/// sidecar next to the ROM. Everything else falls back to online box art from
/// the libretro thumbnails repository for Nintendo 64 (Named_Boxarts); its
/// list is cached in Covers\thumbnails.json and refreshed weekly. The chosen
/// cover is copied to Games\&lt;id&gt;\cover.png.
/// </summary>
public static class CoverArt
{
    public const string Repo = "libretro-thumbnails/Nintendo_-_Nintendo_64";
    public const string SourceUrl = "https://github.com/libretro-thumbnails/Nintendo_-_Nintendo_64";
    public const string ThumbnailFolder = "Named_Boxarts";
    public const string RawBaseUrl = "https://raw.githubusercontent.com/libretro-thumbnails/Nintendo_-_Nintendo_64/master/Named_Boxarts/";
    public const string TreeUrl = "https://api.github.com/repos/libretro-thumbnails/Nintendo_-_Nintendo_64/git/trees/master?recursive=1";
    public const string IndexFileName = "thumbnails.json";
    public const string PackCatalogFileName = "catalog.json";

    private const int CacheDays = 7;
    private const int MaxCoverBytes = 16 * 1024 * 1024;

    private static readonly HttpClient Http = CreateClient();
    private static readonly Regex RevisionRx = new(
        @"^(?:rev(?:ision)?\s*(\d+)|v(\d+(?:\.\d+)?))",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex TrailingVersionRx = new(
        @"(?:\s*[-–—]\s*)?v(?:er(?:sion)?\.?)?\s*\d+(?:\.\d+)*[a-z]?\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly string[] Regions =
    {
        "usa", "europe", "japan", "australia", "world", "korea", "china", "taiwan",
        "brazil", "canada", "france", "germany", "spain", "italy", "netherlands",
    };

    private static readonly string[] Editions =
    {
        "demo", "proto", "prototype", "beta", "kiosk", "debug", "virtual console",
        "gamecube", "shindou", "lodgenet", "competition", "magazine", "rental",
        "sample", "promo", "test", "manual", "unlicensed", "aftermarket", "wii", "alpha",
    };

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(20),
        };
        var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MupenManager/0.4");
        return client;
    }

    public static string IndexPath(string root) =>
        Path.Combine(root, FolderLayout.CoversDirName, IndexFileName);

    public static string CoverPath(string root, string gameId) =>
        FolderLayout.GameCover(root, gameId);

    public static bool IsPng(ReadOnlySpan<byte> data) =>
        data.Length > 8 &&
        data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47 &&
        data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A;

    /// <summary>
    /// Resolves covers for every game in the list that has no cover.png yet.
    /// Local sources are tried first (pack, custom folder, ROM sidecar); only
    /// games without a local cover reach the online libretro index. Never throws
    /// for individual read, download or match failures; they are returned as
    /// Failed/NoMatch results. Cancellation rethrows OperationCanceledException.
    /// </summary>
    public static async Task<IReadOnlyList<CoverResult>> FetchMissingAsync(
        string root,
        IReadOnlyList<GameEntry> games,
        IProgress<CoverResult>? progress = null,
        CancellationToken ct = default)
    {
        var results = new List<CoverResult>();
        var missing = new List<GameEntry>();
        foreach (var game in games)
        {
            if (game.Id.Length == 0) continue;
            if (File.Exists(CoverPath(root, game.Id))) continue;
            missing.Add(game);
        }
        if (missing.Count == 0) return results;

        var pack = LoadPackCatalog(root);
        var online = new List<GameEntry>();
        foreach (var game in missing)
        {
            ct.ThrowIfCancellationRequested();
            var localPath = FindLocalCover(root, game, pack);
            if (localPath is not null)
            {
                var local = await TryApplyLocalCoverAsync(root, game, localPath, ct).ConfigureAwait(false);
                if (local is not null)
                {
                    results.Add(local);
                    progress?.Report(local);
                    continue;
                }
            }
            online.Add(game);
        }
        if (online.Count == 0) return results;

        CoverIndex? index;
        try
        {
            index = await LoadIndexAsync(root, forceRefresh: false, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            index = null;
        }

        if (index is null || index.Thumbnails.Count == 0)
        {
            foreach (var game in online)
            {
                var failed = new CoverResult(game.Id, game.Name, CoverOutcome.Failed, null, "thumbnail index unavailable");
                results.Add(failed);
                progress?.Report(failed);
            }
            return results;
        }

        foreach (var game in online)
        {
            ct.ThrowIfCancellationRequested();
            var result = await EnsureCoverAsync(root, game, index, ct).ConfigureAwait(false);
            results.Add(result);
            progress?.Report(result);
        }
        return results;
    }

    public static string PackCatalogPath(string root) =>
        Path.Combine(FolderLayout.CoversPackDir(root), PackCatalogFileName);

    public static PackCatalog LoadPackCatalog(string root)
    {
        var empty = new PackCatalog();
        var path = PackCatalogPath(root);
        if (!File.Exists(path)) return empty;
        try
        {
            var catalog = JsonSerializer.Deserialize<PackCatalog>(File.ReadAllText(path), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
            });
            if (catalog is null || catalog.Entries is null) return empty;
            catalog.Entries.RemoveAll(e => !IsValidPackEntry(e));
            return catalog;
        }
        catch (Exception)
        {
            return empty;
        }
    }

    private static bool IsValidPackEntry(PackEntry entry)
    {
        if (entry.Title is null || entry.Title.Length == 0) return false;
        if (entry.File is null || entry.File.Length == 0) return false;
        if (Path.IsPathRooted(entry.File)) return false;
        if (entry.File.Contains('/') || entry.File.Contains('\\')) return false;
        return entry.File.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
    }

    public static PackEntry? FindPackEntry(PackCatalog catalog, string gameName)
    {
        if (catalog.Entries.Count == 0) return null;
        var gameKeys = new HashSet<string>(LocalTitleKeys(gameName), StringComparer.Ordinal);
        if (gameKeys.Count == 0) return null;
        foreach (var entry in catalog.Entries)
        {
            if (EntryMatches(entry.Title, gameKeys)) return entry;
            if (entry.Aliases is null) continue;
            foreach (var alias in entry.Aliases)
            {
                if (EntryMatches(alias, gameKeys)) return entry;
            }
        }
        return null;
    }

    private static bool EntryMatches(string candidate, HashSet<string> gameKeys)
    {
        foreach (var key in LocalTitleKeys(candidate))
        {
            if (gameKeys.Contains(key)) return true;
        }
        return false;
    }

    /// <summary>
    /// Finds a local cover for a game. Order: bundled pack catalog, custom
    /// cover by game id (Covers\custom\&lt;id&gt;.png), custom cover whose file
    /// name matches the title, then a PNG sidecar next to the ROM.
    /// </summary>
    public static string? FindLocalCover(string root, GameEntry game, PackCatalog? pack = null)
    {
        if (game.Name.Length > 0)
        {
            pack ??= LoadPackCatalog(root);
            var entry = FindPackEntry(pack, game.Name);
            if (entry is not null)
            {
                var packPath = Path.Combine(FolderLayout.CoversPackDir(root), entry.File);
                if (File.Exists(packPath)) return packPath;
            }
        }

        var customDir = FolderLayout.CoversCustomDir(root);
        if (game.Id.Length > 0)
        {
            var byId = Path.Combine(customDir, game.Id + ".png");
            if (File.Exists(byId)) return byId;
        }

        if (Directory.Exists(customDir))
        {
            var keys = new HashSet<string>(LocalTitleKeys(game.Name), StringComparer.Ordinal);
            if (keys.Count > 0)
            {
                try
                {
                    foreach (var file in Directory.EnumerateFiles(customDir, "*.png").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                    {
                        var stem = Path.GetFileNameWithoutExtension(file);
                        if (LocalTitleKeys(stem).Any(keys.Contains)) return file;
                    }
                }
                catch (Exception)
                {
                    // An unreadable custom folder is skipped; online lookup still runs.
                }
            }
        }

        if (game.RomPath.Length > 0)
        {
            var sidecar = Path.ChangeExtension(game.RomPath, ".png");
            if (File.Exists(sidecar)) return sidecar;
        }
        return null;
    }

    private static async Task<CoverResult?> TryApplyLocalCoverAsync(
        string root,
        GameEntry game,
        string localPath,
        CancellationToken ct)
    {
        try
        {
            var bytes = await File.ReadAllBytesAsync(localPath, ct).ConfigureAwait(false);
            if (!IsPng(bytes)) return null;
            await WriteCoverAtomicAsync(CoverPath(root, game.Id), bytes, ct).ConfigureAwait(false);
            return new CoverResult(game.Id, game.Name, CoverOutcome.Local, LocalCoverLabel(root, localPath), null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string LocalCoverLabel(string root, string localPath)
    {
        try
        {
            var packDir = Path.GetFullPath(FolderLayout.CoversPackDir(root))
                .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(localPath);
            if (full.StartsWith(packDir, StringComparison.OrdinalIgnoreCase)) return "local pack";
        }
        catch (Exception)
        {
            // Fall through to the generic label.
        }
        return "local cover";
    }

    private static async Task WriteCoverAtomicAsync(string coverPath, byte[] bytes, CancellationToken ct)
    {
        var dir = Path.GetDirectoryName(coverPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = coverPath + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(tmp, bytes, ct).ConfigureAwait(false);
            File.Move(tmp, coverPath, overwrite: true);
        }
        catch (Exception)
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { /* best effort */ }
            throw;
        }
    }

    public static async Task<CoverIndex?> LoadIndexAsync(string root, bool forceRefresh, CancellationToken ct = default)
    {
        var cachePath = IndexPath(root);
        var cached = TryReadCache(cachePath);
        if (!forceRefresh && cached is { Thumbnails.Count: > 0 } &&
            DateTimeOffset.UtcNow - cached.FetchedUtc < TimeSpan.FromDays(CacheDays))
        {
            return cached;
        }

        try
        {
            var fetched = await FetchIndexAsync(ct).ConfigureAwait(false);
            if (fetched.Thumbnails.Count > 0)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
                    var json = JsonSerializer.Serialize(fetched, new JsonSerializerOptions { WriteIndented = false });
                    FileUtil.WriteAllTextAtomic(cachePath, json);
                }
                catch (Exception)
                {
                    // A cache write failure does not invalidate the fetched list.
                }
                return fetched;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Fall through to stale cache below.
        }

        return cached is { Thumbnails.Count: > 0 } ? cached : null;
    }

    private static CoverIndex? TryReadCache(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var index = JsonSerializer.Deserialize<CoverIndex>(File.ReadAllText(path), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
            });
            if (index is null || index.Thumbnails.Count == 0) return null;
            index.Thumbnails.RemoveAll(e => e.Name.Length == 0 || e.Url.Length == 0);
            return index.Thumbnails.Count == 0 ? null : index;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static async Task<CoverIndex> FetchIndexAsync(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var req = new HttpRequestMessage(HttpMethod.Get, TreeUrl);
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);

        var index = new CoverIndex { FetchedUtc = DateTimeOffset.UtcNow };
        if (doc.RootElement.ValueKind != JsonValueKind.Object ||
            !doc.RootElement.TryGetProperty("tree", out var tree) ||
            tree.ValueKind != JsonValueKind.Array)
        {
            return index;
        }

        var prefix = ThumbnailFolder + "/";
        foreach (var item in tree.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            if (!item.TryGetProperty("type", out var typeEl) || typeEl.GetString() != "blob") continue;
            if (!item.TryGetProperty("path", out var pathEl) || pathEl.GetString() is not { Length: > 0 } path) continue;
            if (!path.StartsWith(prefix, StringComparison.Ordinal)) continue;
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
            var name = path[prefix.Length..^4];
            if (name.Length == 0) continue;
            index.Thumbnails.Add(new CoverIndexEntry
            {
                Name = name,
                Url = RawBaseUrl + Uri.EscapeDataString(name + ".png"),
            });
        }
        return index;
    }

    private static async Task<CoverResult> EnsureCoverAsync(
        string root,
        GameEntry game,
        CoverIndex index,
        CancellationToken ct)
    {
        var coverPath = CoverPath(root, game.Id);
        if (File.Exists(coverPath))
            return new CoverResult(game.Id, game.Name, CoverOutcome.AlreadyPresent, null, null);

        var match = FindMatch(index, game.Name);
        if (match is null)
            return new CoverResult(game.Id, game.Name, CoverOutcome.NoMatch, null, null);

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var bytes = await DownloadBytesAsync(match.DownloadUrl, timeout.Token).ConfigureAwait(false);
            if (!IsPng(bytes))
                return new CoverResult(game.Id, game.Name, CoverOutcome.Failed, match.ThumbnailName, "response is not a PNG");

            await WriteCoverAtomicAsync(coverPath, bytes, ct).ConfigureAwait(false);
            return new CoverResult(game.Id, game.Name, CoverOutcome.Downloaded, match.ThumbnailName, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new CoverResult(game.Id, game.Name, CoverOutcome.Failed, match.ThumbnailName, ex.Message);
        }
    }

    private static async Task<byte[]> DownloadBytesAsync(string url, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        if (resp.Content.Headers.ContentLength is long length && length > MaxCoverBytes)
            throw new InvalidDataException($"Cover image is too large ({length} bytes).");
        var bytes = await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        if (bytes.Length > MaxCoverBytes)
            throw new InvalidDataException($"Cover image is too large ({bytes.Length} bytes).");
        return bytes;
    }

    /// <summary>
    /// Finds the best box art entry for a game name. Exact name wins; otherwise
    /// titles are compared with brackets, punctuation, word order and "The"
    /// placement ignored, and candidates are ranked by region and release edition.
    /// </summary>
    public static CoverMatch? FindMatch(CoverIndex index, string gameName)
    {
        var name = StripRomExtension(gameName.Trim());
        if (name.Length == 0) return null;

        CoverIndexEntry? exact = null;
        foreach (var entry in index.Thumbnails)
        {
            if (entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                exact = entry;
                break;
            }
        }
        if (exact is not null)
            return new CoverMatch(exact.Name, exact.Url);

        var (gameBase, gameTags) = SplitTags(name);
        var gameKey = TitleKey(gameBase);
        if (gameKey.Length == 0) return null;

        CoverIndexEntry? best = null;
        var bestScore = int.MinValue;
        foreach (var entry in index.Thumbnails)
        {
            var (candBase, candTags) = SplitTags(entry.Name);
            if (!string.Equals(TitleKey(candBase), gameKey, StringComparison.Ordinal)) continue;
            var score = Score(candTags, gameTags);
            if (score > bestScore ||
                (score == bestScore && best is not null && string.CompareOrdinal(entry.Name, best.Name) < 0))
            {
                best = entry;
                bestScore = score;
            }
        }
        return best is null ? null : new CoverMatch(best.Name, best.Url);
    }

    private static string StripRomExtension(string name)
    {
        foreach (var ext in new[] { ".z64", ".n64", ".v64" })
        {
            if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                return name[..^ext.Length];
        }
        return name;
    }

    private static int Score(List<string> candTags, List<string> gameTags)
    {
        var score = 0;
        var candRegions = RegionsOf(candTags);
        var gameRegions = RegionsOf(gameTags);
        if (gameRegions.Count > 0)
        {
            if (candRegions.Any(gameRegions.Contains)) score += 1000;
            else if (candRegions.Count == 0) score += 200;
        }
        else
        {
            if (candRegions.Contains("usa")) score += 500;
            else if (candRegions.Contains("europe")) score += 400;
            else if (candRegions.Contains("world")) score += 380;
            else if (candRegions.Contains("japan")) score += 300;
            else if (candRegions.Count == 0) score += 250;
            else score += 100;
        }

        foreach (var edition in Editions)
        {
            var candHas = candTags.Any(t => t.Contains(edition, StringComparison.Ordinal));
            if (!candHas) continue;
            var gameHas = gameTags.Any(t => t.Contains(edition, StringComparison.Ordinal));
            if (!gameHas) score -= 800;
        }

        score -= (int)Math.Round(RevisionRank(candTags) * 60);
        score -= candTags.Count * 5;
        return score;
    }

    private static List<string> RegionsOf(List<string> tags)
    {
        var found = new List<string>();
        foreach (var tag in tags)
        {
            foreach (var region in Regions)
            {
                if (tag.Contains(region, StringComparison.Ordinal) && !found.Contains(region))
                    found.Add(region);
            }
        }
        return found;
    }

    private static double RevisionRank(List<string> tags)
    {
        foreach (var tag in tags)
        {
            var m = RevisionRx.Match(tag.Trim());
            if (!m.Success) continue;
            if (m.Groups[1].Success && double.TryParse(m.Groups[1].Value, out var rev)) return rev;
            if (m.Groups[2].Success && double.TryParse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture, out var version)) return version;
        }
        return 0;
    }

    private static (string BaseTitle, List<string> Tags) SplitTags(string name)
    {
        var tags = new List<string>();
        var sb = new StringBuilder();
        var i = 0;
        while (i < name.Length)
        {
            var c = name[i];
            if (c == '(' || c == '[')
            {
                var close = c == '(' ? ')' : ']';
                var depth = 1;
                var j = i + 1;
                while (j < name.Length && depth > 0)
                {
                    if (name[j] == c) depth++;
                    else if (name[j] == close) depth--;
                    j++;
                }
                if (depth == 0)
                {
                    var inner = name.Substring(i + 1, j - i - 2).Trim();
                    if (inner.Length > 0) tags.Add(inner.ToLowerInvariant());
                    i = j;
                    continue;
                }
            }
            sb.Append(c);
            i++;
        }
        return (sb.ToString().Trim(), tags);
    }

    /// <summary>
    /// Order- and punctuation-insensitive title key: apostrophes dropped,
    /// "&amp;" read as "and", all other separators collapsed and the remaining
    /// lowercase tokens sorted, so "Legend of Zelda, The - Ocarina of Time"
    /// and "The Legend of Zelda - Ocarina of Time" produce the same key.
    /// </summary>
    public static string TitleKey(string title)
    {
        var sb = new StringBuilder(title.Length + 8);
        foreach (var ch in title.Normalize(NormalizationForm.FormC))
        {
            var c = char.ToLowerInvariant(ch);
            if (c == '\'' || c == '\u2019') continue;
            if (c == '&')
            {
                sb.Append(" and ");
                continue;
            }
            sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
        }
        var tokens = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Array.Sort(tokens, StringComparer.Ordinal);
        return string.Join(' ', tokens);
    }

    /// <summary>
    /// Keys used for local cover matching. On top of TitleKey it also ignores
    /// bracketed tags (region, revision, edition) and a trailing version token
    /// such as "v1.1" or "v1.0.2". Only exact key equality produces a match.
    /// </summary>
    public static IReadOnlyList<string> LocalTitleKeys(string name)
    {
        var keys = new List<string>();
        if (string.IsNullOrWhiteSpace(name)) return keys;
        var raw = StripRomExtension(name.Trim());
        if (raw.Length == 0) return keys;

        void Add(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var key = TitleKey(value);
            if (key.Length > 0 && !keys.Contains(key)) keys.Add(key);
        }

        Add(raw);
        var noVersion = StripTrailingVersion(raw);
        Add(noVersion);
        var (baseTitle, _) = SplitTags(raw);
        Add(baseTitle);
        Add(StripTrailingVersion(baseTitle));
        Add(StripTrailingVersion(noVersion));
        return keys;
    }

    private static string StripTrailingVersion(string value)
    {
        var current = value;
        for (var i = 0; i < 2; i++)
        {
            var next = TrailingVersionRx.Replace(current, "").Trim().TrimEnd('-', '–', '—', ':', ',').Trim();
            if (next.Length == 0 || next == current) break;
            current = next;
        }
        return current;
    }
}
