using System.Buffers.Binary;
using System.Text;

namespace MupenManager.Core;

public sealed record MovieFileInfo(int FrameCount, string RomName, byte[] CrcBytes, long FileSize)
{
    public bool SameRomAs(MovieFileInfo other) =>
        string.Equals(RomName, other.RomName, StringComparison.Ordinal) &&
        CrcBytes.AsSpan().SequenceEqual(other.CrcBytes);
}

public sealed record SpliceSummary(
    int SourceAFrames,
    int InsertAtFrameA,
    int SourceBFrames,
    int FromFrameB,
    int ToFrameB,
    int KeptFrames,
    int InsertedFrames,
    int TotalFrames,
    int ViFrames);

public sealed record SpliceResult(byte[] Bytes, SpliceSummary Summary);

/// <summary>
/// Builds a new .m64 from a prefix of movie A and an inclusive frame window of
/// movie B. Layout: 0x400-byte header from A, then 4-byte input frames starting
/// at 0x400. Header input samples (0x18) and VI frames (0x0C) are rewritten as
/// little-endian 32-bit values.
/// </summary>
public static class MovieSplicer
{
    public const int HeaderSize = 0x400;
    public const int FrameSize = 4;
    public const int ViFramesOffset = 0x0C;
    public const int InputSamplesOffset = 0x18;
    public const int RomNameOffset = 0xC4;
    public const int RomNameLength = 32;
    public const int RomCrcOffset = 0xE4;
    public const int RomCrcLength = 4;

    private static ReadOnlySpan<byte> Magic => new byte[] { 0x4D, 0x36, 0x34, 0x1A };

    public static string DefaultOutputPath(string movieAPath)
    {
        var full = Path.GetFullPath(movieAPath);
        var dir = Path.GetDirectoryName(full) ?? "";
        var stem = Path.GetFileNameWithoutExtension(full);
        return Path.Combine(dir, stem + "_spliced.m64");
    }

    /// <summary>
    /// Reads only the header and file length. Never throws for missing or
    /// malformed files; returns false with a user-facing error message.
    /// </summary>
    public static bool TryInspect(string path, out MovieFileInfo? info, out string error)
    {
        info = null;
        error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                error = "No movie selected.";
                return false;
            }
            if (!File.Exists(path))
            {
                error = "File not found: " + path;
                return false;
            }

            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < HeaderSize)
            {
                error = $"File too small for a .m64 header (0x400 bytes): {fs.Length} bytes.";
                return false;
            }
            var header = new byte[HeaderSize];
            var read = 0;
            while (read < header.Length)
            {
                var n = fs.Read(header, read, header.Length - read);
                if (n <= 0)
                {
                    error = "Header could not be read completely.";
                    return false;
                }
                read += n;
            }
            if (!header.AsSpan(0, 4).SequenceEqual(Magic))
            {
                error = "Not a valid .m64 file (missing M64\\x1A magic).";
                return false;
            }
            var frameBytes = fs.Length - HeaderSize;
            if (frameBytes % FrameSize != 0)
            {
                error = $"Frame data is not divisible by 4 ({frameBytes} bytes after 0x400).";
                return false;
            }
            var frameCountLong = frameBytes / FrameSize;
            if (frameCountLong > int.MaxValue)
            {
                error = "Movie contains more frames than the splicer can address.";
                return false;
            }

            var name = Encoding.ASCII.GetString(header, RomNameOffset, RomNameLength).TrimEnd('\0', ' ');
            var crc = new byte[RomCrcLength];
            Array.Copy(header, RomCrcOffset, crc, 0, RomCrcLength);
            info = new MovieFileInfo((int)frameCountLong, name, crc, fs.Length);
            return true;
        }
        catch (IOException ex)
        {
            error = "Could not read file: " + ex.Message;
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            error = "No access to file: " + ex.Message;
            return false;
        }
    }

    public static byte[] Splice(
        byte[] movieA,
        int insertAtFrameA,
        byte[] movieB,
        int fromFrameB,
        int toFrameB,
        out SpliceSummary summary)
    {
        ArgumentNullException.ThrowIfNull(movieA);
        ArgumentNullException.ThrowIfNull(movieB);

        var framesA = ValidateBuffer(movieA, "Movie A");
        var framesB = ValidateBuffer(movieB, "Movie B");
        ValidateRanges(framesA, insertAtFrameA, framesB, fromFrameB, toFrameB);

        var keptFrames = insertAtFrameA;
        var insertedFrames = toFrameB - fromFrameB + 1;
        var totalFrames = checked(keptFrames + insertedFrames);
        if (totalFrames > (int.MaxValue - HeaderSize) / FrameSize)
            throw new InvalidDataException("Result would be too large for a .m64 file.");

        var keptBytes = keptFrames * FrameSize;
        var insertedBytes = insertedFrames * FrameSize;
        var output = new byte[HeaderSize + keptBytes + insertedBytes];

        Array.Copy(movieA, 0, output, 0, HeaderSize);
        Array.Copy(movieA, HeaderSize, output, HeaderSize, keptBytes);
        Array.Copy(movieB, HeaderSize + fromFrameB * FrameSize, output, HeaderSize + keptBytes, insertedBytes);

        BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(InputSamplesOffset, 4), totalFrames);
        BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(ViFramesOffset, 4), checked(totalFrames * 2));

        summary = new SpliceSummary(
            framesA,
            insertAtFrameA,
            framesB,
            fromFrameB,
            toFrameB,
            keptFrames,
            insertedFrames,
            totalFrames,
            totalFrames * 2);
        return output;
    }

    public static SpliceResult SpliceFiles(
        string movieAPath,
        int insertAtFrameA,
        string movieBPath,
        int fromFrameB,
        int toFrameB,
        string outputPath)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("Output path is missing.", nameof(outputPath));

        var fullA = Path.GetFullPath(movieAPath);
        var fullB = Path.GetFullPath(movieBPath);
        var fullOut = Path.GetFullPath(outputPath);
        if (string.Equals(fullOut, fullA, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(fullOut, fullB, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Output file must not be the same as Movie A or Movie B.");

        var bytesA = ReadMovieBytes(fullA);
        var bytesB = ReadMovieBytes(fullB);
        var output = Splice(bytesA, insertAtFrameA, bytesB, fromFrameB, toFrameB, out var summary);

        var dir = Path.GetDirectoryName(fullOut);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = fullOut + ".tmp";
        try
        {
            File.WriteAllBytes(tmp, output);
            File.Move(tmp, fullOut, overwrite: true);
        }
        catch (Exception)
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { /* best effort */ }
            throw;
        }
        return new SpliceResult(output, summary);
    }

    private static byte[] ReadMovieBytes(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Movie not found: " + path, path);
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (fs.Length > int.MaxValue) throw new InvalidDataException("Movie is too large: " + path);
        var data = new byte[(int)fs.Length];
        var read = 0;
        while (read < data.Length)
        {
            var n = fs.Read(data, read, data.Length - read);
            if (n <= 0) throw new IOException("Movie could not be read completely: " + path);
            read += n;
        }
        return data;
    }

    private static int ValidateBuffer(byte[] data, string label)
    {
        if (data.Length < HeaderSize)
            throw new InvalidDataException($"{label}: file too small for a .m64 header (0x400 bytes).");
        if (!data.AsSpan(0, 4).SequenceEqual(Magic))
            throw new InvalidDataException($"{label}: not a valid .m64 file (missing M64\\x1A magic).");
        var frameBytes = data.Length - HeaderSize;
        if (frameBytes % FrameSize != 0)
            throw new InvalidDataException($"{label}: frame data is not divisible by 4 ({frameBytes} bytes after 0x400).");
        var frames = frameBytes / FrameSize;
        if (frames > (int.MaxValue - HeaderSize) / FrameSize)
            throw new InvalidDataException($"{label}: too many frames.");
        return frames;
    }

    private static void ValidateRanges(int framesA, int insertAtFrameA, int framesB, int fromFrameB, int toFrameB)
    {
        if (insertAtFrameA < 0 || insertAtFrameA > framesA)
            throw new InvalidDataException(
                $"Insert frame must be between 0 and {framesA} (Movie A has {framesA} frames).");
        if (framesB == 0)
            throw new InvalidDataException("Movie B contains no input frames.");
        if (fromFrameB < 0 || fromFrameB >= framesB)
            throw new InvalidDataException(
                $"From frame must be between 0 and {framesB - 1} (Movie B has {framesB} frames).");
        if (toFrameB < fromFrameB || toFrameB >= framesB)
            throw new InvalidDataException(
                $"To frame must be between {fromFrameB} and {framesB - 1} (Movie B has {framesB} frames).");
    }
}
