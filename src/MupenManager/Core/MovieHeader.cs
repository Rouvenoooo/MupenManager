using System.Buffers.Binary;
using System.Text;

namespace MupenManager.Core;

public sealed record MovieHeaderInfo(
    int HeaderFrameCount,
    int FileFrameCount,
    uint RerecordCount,
    string Author,
    string Description,
    string RomName,
    int ViFrames)
{
    public double DurationSeconds => HeaderFrameCount / MovieHeaderEditor.FramesPerSecond;
}

/// <summary>
/// Reads and edits the .m64 header only. Frame bytes from 0x400 onward are preserved
/// byte-for-byte. Layout per the M64 format: 0x0C VI frames, 0x10 rerecord count
/// (4-byte LE), 0x18 input samples (4-byte LE), 0x222 author (222 bytes UTF-8),
/// 0x300 description (256 bytes UTF-8). The 4 bytes at 0x14 are VI/s, controller
/// count, extended version and flags, not the rerecord count.
/// </summary>
public static class MovieHeaderEditor
{
    public const int HeaderSize = 0x400;
    public const int FrameSize = 4;
    public const int ViFramesOffset = 0x0C;
    public const int RerecordCountOffset = 0x10;
    public const int InputSamplesOffset = 0x18;
    public const int RomNameOffset = 0xC4;
    public const int RomNameLength = 32;
    public const int AuthorOffset = 0x222;
    public const int AuthorLength = 222;
    public const int DescriptionOffset = 0x300;
    public const int DescriptionLength = 256;
    public const double FramesPerSecond = 30.0;

    private static ReadOnlySpan<byte> Magic => new byte[] { 0x4D, 0x36, 0x34, 0x1A };
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static bool TryRead(string path, out MovieHeaderInfo? info, out string error)
    {
        info = null;
        error = "";
        try
        {
            info = Read(path);
            return true;
        }
        catch (InvalidDataException ex)
        {
            error = ex.Message;
            return false;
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

    public static MovieHeaderInfo Read(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new InvalidDataException("No movie selected.");
        if (!File.Exists(path)) throw new FileNotFoundException("Movie not found: " + path, path);
        var data = File.ReadAllBytes(path);
        var frames = Validate(data, "Movie");
        return Parse(data, frames);
    }

    public static MovieHeaderInfo Save(
        string path,
        string author,
        string description,
        uint rerecordCount,
        int frameCount,
        string? backupRoot = null)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new InvalidDataException("No movie selected.");
        var full = Path.GetFullPath(path);
        if (!File.Exists(full)) throw new FileNotFoundException("Movie not found: " + full, full);
        var data = File.ReadAllBytes(full);
        var actualFrames = Validate(data, "Movie");
        if (frameCount < 0 || frameCount > actualFrames)
            throw new InvalidDataException($"Frame count must be between 0 and {actualFrames} (file contains {actualFrames} frames).");

        var authorBytes = EncodeField(author, AuthorLength, "Author");
        var descriptionBytes = EncodeField(description, DescriptionLength, "Description");

        var updated = (byte[])data.Clone();
        Array.Clear(updated, AuthorOffset, AuthorLength);
        Array.Copy(authorBytes, 0, updated, AuthorOffset, authorBytes.Length);
        Array.Clear(updated, DescriptionOffset, DescriptionLength);
        Array.Copy(descriptionBytes, 0, updated, DescriptionOffset, descriptionBytes.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(updated.AsSpan(RerecordCountOffset, 4), rerecordCount);
        BinaryPrimitives.WriteInt32LittleEndian(updated.AsSpan(InputSamplesOffset, 4), frameCount);
        BinaryPrimitives.WriteInt32LittleEndian(updated.AsSpan(ViFramesOffset, 4), checked(frameCount * 2));

        if (backupRoot is not null)
            MovieBackupStore.CreateSnapshot(backupRoot, full, "header");

        var tmp = full + ".tmp";
        try
        {
            File.WriteAllBytes(tmp, updated);
            File.Move(tmp, full, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
            throw;
        }
        return Parse(updated, actualFrames);
    }

    private static byte[] EncodeField(string? value, int maxBytes, string label)
    {
        value ??= "";
        if (value.IndexOf('\0') >= 0)
            throw new InvalidDataException(label + " must not contain NUL characters.");
        byte[] bytes;
        try
        {
            bytes = StrictUtf8.GetBytes(value);
        }
        catch (EncoderFallbackException)
        {
            throw new InvalidDataException(label + " contains invalid UTF-16 text.");
        }
        if (bytes.Length > maxBytes)
            throw new InvalidDataException($"{label} is too long: {bytes.Length} UTF-8 bytes (maximum {maxBytes}).");
        return bytes;
    }

    private static MovieHeaderInfo Parse(byte[] data, int actualFrames)
    {
        var viFrames = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(ViFramesOffset, 4));
        var rerecord = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(RerecordCountOffset, 4));
        var headerFrames = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(InputSamplesOffset, 4));
        if (headerFrames < 0)
            throw new InvalidDataException("Header frame count at 0x18 is negative.");
        var romName = Encoding.ASCII.GetString(data, RomNameOffset, RomNameLength).TrimEnd('\0', ' ');
        return new MovieHeaderInfo(
            headerFrames,
            actualFrames,
            rerecord,
            ReadFixedUtf8(data, AuthorOffset, AuthorLength),
            ReadFixedUtf8(data, DescriptionOffset, DescriptionLength),
            romName,
            viFrames);
    }

    private static string ReadFixedUtf8(byte[] data, int offset, int length)
    {
        var span = data.AsSpan(offset, length);
        var zero = span.IndexOf((byte)0);
        if (zero >= 0) span = span[..zero];
        return Encoding.UTF8.GetString(span);
    }

    private static int Validate(byte[] data, string label)
    {
        if (data.Length < HeaderSize)
            throw new InvalidDataException($"{label}: file too small for a .m64 header (0x400 bytes): {data.Length} bytes.");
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
}
