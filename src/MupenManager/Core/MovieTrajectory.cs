using System.Globalization;

namespace MupenManager.Core;

public sealed record TrajectoryPoint(int Frame, double X, double Y, double Z);

public sealed record TrajectoryTrack(string SourcePath, IReadOnlyList<TrajectoryPoint> Points)
{
    public int MinFrame => Points.Count == 0 ? 0 : Points[0].Frame;
    public int MaxFrame => Points.Count == 0 ? 0 : Points[^1].Frame;
    public int Count => Points.Count;
}

public sealed record RunDiffSample(
    int FrameA,
    TrajectoryPoint PointA,
    int FrameB,
    TrajectoryPoint PointB,
    double DeltaX,
    double DeltaZ,
    double DistanceXZ,
    int FrameDelta)
{
    /// <summary>Negative means run A reaches this X/Z position in fewer frames (A is faster).</summary>
    public bool AFaster => FrameDelta < 0;
    public bool ASlower => FrameDelta > 0;
}

/// <summary>
/// X/Z run comparator for two recorded trajectory tracks (.xyz files written by the SM64
/// TAS-HUD/Ghost: one "frame x y z" line per frame). A .m64 only stores controller inputs,
/// so a movie path resolves to its companion track named by the TAS suite or one placed
/// next to the movie.
/// </summary>
public static class MovieTrajectory
{
    public const int MaxPoints = 2_000_000;

    public static bool TryLoad(string path, out TrajectoryTrack? track, out string error)
    {
        track = null;
        error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                error = "No trajectory track selected.";
                return false;
            }
            var full = Path.GetFullPath(path);
            if (!File.Exists(full))
            {
                error = "Track file not found: " + full;
                return false;
            }
            var info = new FileInfo(full);
            if (info.Length > 256L * 1024 * 1024)
            {
                error = "Track file is larger than 256 MB: " + full;
                return false;
            }
            var byFrame = new SortedDictionary<int, TrajectoryPoint>();
            var lineNo = 0;
            using var reader = new StreamReader(full);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                lineNo++;
                var trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith('#')) continue;
                var parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 4) continue;
                if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var frame) || frame < 0) continue;
                if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
                    !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) ||
                    !double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var z)) continue;
                if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z)) continue;
                byFrame[frame] = new TrajectoryPoint(frame, x, y, z);
                if (byFrame.Count > MaxPoints)
                {
                    error = $"Track has more than {MaxPoints:N0} points: " + full;
                    return false;
                }
            }
            if (byFrame.Count == 0)
            {
                error = "Track contains no valid 'frame x y z' lines: " + full;
                return false;
            }
            track = new TrajectoryTrack(full, byFrame.Values.ToList());
            return true;
        }
        catch (IOException ex)
        {
            error = "Could not read track: " + ex.Message;
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            error = "No access to track: " + ex.Message;
            return false;
        }
    }

    /// <summary>Default LUA track path recorded by the TAS suite for a movie.</summary>
    public static string TrackPathFor(string root, string moviePath) =>
        Path.Combine(root, "Luas", MovieBackupStore.MovieKey(moviePath) + "_track.xyz");

    /// <summary>Looks for a recorded track for a movie: Luas track first, then movie folder.</summary>
    public static string? FindCompanionTrack(string root, string moviePath)
    {
        if (string.IsNullOrWhiteSpace(moviePath)) return null;
        var candidates = new List<string>();
        try
        {
            var full = Path.GetFullPath(moviePath);
            var dir = Path.GetDirectoryName(full) ?? "";
            var stem = Path.GetFileNameWithoutExtension(full);
            candidates.Add(TrackPathFor(root, full));
            if (dir.Length > 0)
            {
                candidates.Add(Path.Combine(dir, stem + ".xyz"));
                candidates.Add(Path.Combine(dir, stem + "_track.xyz"));
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
        return candidates.FirstOrDefault(File.Exists);
    }

    public static bool TryResolveTrack(
        string root,
        string selectedPath,
        out TrajectoryTrack? track,
        out string error)
    {
        track = null;
        error = "";
        var path = (selectedPath ?? "").Trim();
        if (path.Length == 0)
        {
            error = "No trajectory track selected.";
            return false;
        }
        if (path.EndsWith(".m64", StringComparison.OrdinalIgnoreCase))
        {
            var companion = FindCompanionTrack(root, path);
            if (companion is null)
            {
                error = "No recorded .xyz track found for " + Path.GetFileName(path) +
                        ". Play it with TAS-HUD/Ghost enabled to record Luas\\" +
                        MovieBackupStore.MovieKey(path) + "_track.xyz.";
                return false;
            }
            path = companion;
        }
        return TryLoad(path, out track, out error);
    }

    public static TrajectoryPoint PointAtFrame(TrajectoryTrack track, int frame)
    {
        if (track.Points.Count == 0) throw new ArgumentException("Track has no points.", nameof(track));
        var lo = 0;
        var hi = track.Points.Count - 1;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (track.Points[mid].Frame < frame) lo = mid + 1;
            else hi = mid;
        }
        if (lo > 0 && Math.Abs(track.Points[lo - 1].Frame - frame) <= Math.Abs(track.Points[lo].Frame - frame))
            return track.Points[lo - 1];
        return track.Points[lo];
    }

    public static int NearestIndexByXZ(TrajectoryTrack track, double x, double z)
    {
        if (track.Points.Count == 0) return -1;
        var best = 0;
        var bestD = double.PositiveInfinity;
        for (var i = 0; i < track.Points.Count; i++)
        {
            var p = track.Points[i];
            var dx = p.X - x;
            var dz = p.Z - z;
            var d = dx * dx + dz * dz;
            if (d < bestD)
            {
                bestD = d;
                best = i;
            }
        }
        return best;
    }

    /// <summary>
    /// Compares run A at the given frame against the closest X/Z sample of run B.
    /// FrameDelta = FrameA - nearestFrameB: negative means A reaches that position earlier.
    /// </summary>
    public static RunDiffSample CompareAtFrame(TrajectoryTrack a, TrajectoryTrack b, int frameA)
    {
        if (a.Points.Count == 0) throw new ArgumentException("Track A has no points.", nameof(a));
        if (b.Points.Count == 0) throw new ArgumentException("Track B has no points.", nameof(b));
        var pointA = PointAtFrame(a, frameA);
        var nearest = b.Points[0];
        var bestD = double.PositiveInfinity;
        foreach (var p in b.Points)
        {
            var dx = pointA.X - p.X;
            var dz = pointA.Z - p.Z;
            var d = dx * dx + dz * dz;
            if (d < bestD)
            {
                bestD = d;
                nearest = p;
            }
        }
        var deltaX = pointA.X - nearest.X;
        var deltaZ = pointA.Z - nearest.Z;
        return new RunDiffSample(
            pointA.Frame,
            pointA,
            nearest.Frame,
            nearest,
            deltaX,
            deltaZ,
            Math.Sqrt(deltaX * deltaX + deltaZ * deltaZ),
            pointA.Frame - nearest.Frame);
    }

    public static string FormatFrameDelta(int delta) => delta switch
    {
        < 0 => delta.ToString(CultureInfo.InvariantCulture) + " frames (A faster)",
        > 0 => "+" + delta.ToString(CultureInfo.InvariantCulture) + " frames (A slower)",
        _ => "0 frames (even)",
    };
}
