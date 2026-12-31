using System.Buffers.Binary;

namespace MupenManager.Core;

/// <summary>One 4-byte .m64 controller input frame starting at 0x400.</summary>
public readonly record struct M64InputFrame(byte Buttons, byte ExtraButtons, sbyte StickX, sbyte StickY)
{
    public static M64InputFrame Empty => new(0, 0, 0, 0);

    public bool A => (Buttons & 0x80) != 0;
    public bool B => (Buttons & 0x40) != 0;
    public bool Z => (Buttons & 0x20) != 0;
    public bool Start => (Buttons & 0x10) != 0;
    public bool DUp => (Buttons & 0x08) != 0;
    public bool DDown => (Buttons & 0x04) != 0;
    public bool DLeft => (Buttons & 0x02) != 0;
    public bool DRight => (Buttons & 0x01) != 0;

    public bool L => (ExtraButtons & 0x20) != 0;
    public bool R => (ExtraButtons & 0x10) != 0;
    public bool CUp => (ExtraButtons & 0x08) != 0;
    public bool CDown => (ExtraButtons & 0x04) != 0;
    public bool CLeft => (ExtraButtons & 0x02) != 0;
    public bool CRight => (ExtraButtons & 0x01) != 0;

    public M64InputFrame WithButton(int index, bool value)
    {
        var b = Buttons;
        var e = ExtraButtons;
        switch (index)
        {
            case 0: b = Toggle(b, 0x80, value); break;
            case 1: b = Toggle(b, 0x40, value); break;
            case 2: b = Toggle(b, 0x20, value); break;
            case 3: b = Toggle(b, 0x10, value); break;
            case 4: b = Toggle(b, 0x08, value); break;
            case 5: b = Toggle(b, 0x04, value); break;
            case 6: b = Toggle(b, 0x02, value); break;
            case 7: b = Toggle(b, 0x01, value); break;
            case 8: e = Toggle(e, 0x20, value); break;
            case 9: e = Toggle(e, 0x10, value); break;
            case 10: e = Toggle(e, 0x08, value); break;
            case 11: e = Toggle(e, 0x04, value); break;
            case 12: e = Toggle(e, 0x02, value); break;
            case 13: e = Toggle(e, 0x01, value); break;
            default: throw new ArgumentOutOfRangeException(nameof(index));
        }
        return this with { Buttons = b, ExtraButtons = e };
    }

    public bool GetButton(int index) => index switch
    {
        0 => A,
        1 => B,
        2 => Z,
        3 => Start,
        4 => DUp,
        5 => DDown,
        6 => DLeft,
        7 => DRight,
        8 => L,
        9 => R,
        10 => CUp,
        11 => CDown,
        12 => CLeft,
        13 => CRight,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    private static byte Toggle(byte source, byte mask, bool value) =>
        value ? (byte)(source | mask) : (byte)(source & ~mask);
}

public sealed record MovieInputFile(string Path, byte[] Header, IReadOnlyList<M64InputFrame> Frames);

/// <summary>
/// Reads, edits and writes the controller frames of a .m64. Header bytes are copied
/// from the source movie and only the frame count (0x18) and VI count (0x0C) are updated.
/// </summary>
public static class MovieInputEditor
{
    public const int HeaderSize = MovieHeaderEditor.HeaderSize;
    public const int FrameSize = MovieHeaderEditor.FrameSize;

    public static readonly string[] ButtonNames =
    {
        "A", "B", "Z", "Start", "D-Up", "D-Down", "D-Left", "D-Right",
        "L", "R", "C-Up", "C-Down", "C-Left", "C-Right",
    };

    public static bool TryLoad(string path, out MovieInputFile? file, out string error)
    {
        file = null;
        error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                error = "No .m64 selected.";
                return false;
            }
            if (!File.Exists(path))
            {
                error = "File not found: " + path;
                return false;
            }
            var data = File.ReadAllBytes(path);
            var count = Validate(data);
            var header = new byte[HeaderSize];
            Array.Copy(data, header, HeaderSize);
            var frames = new List<M64InputFrame>(count);
            for (var i = 0; i < count; i++)
            {
                var o = HeaderSize + i * FrameSize;
                frames.Add(new M64InputFrame(data[o], data[o + 1], (sbyte)data[o + 2], (sbyte)data[o + 3]));
            }
            file = new MovieInputFile(Path.GetFullPath(path), header, frames);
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

    public static byte[] Build(byte[] sourceMovie, IReadOnlyList<M64InputFrame> frames)
    {
        ArgumentNullException.ThrowIfNull(sourceMovie);
        ArgumentNullException.ThrowIfNull(frames);
        Validate(sourceMovie);
        if (frames.Count > (int.MaxValue - HeaderSize) / FrameSize)
            throw new InvalidDataException("Result would be too large for a .m64 file.");
        var output = new byte[HeaderSize + frames.Count * FrameSize];
        Array.Copy(sourceMovie, 0, output, 0, HeaderSize);
        for (var i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            var o = HeaderSize + i * FrameSize;
            output[o] = f.Buttons;
            output[o + 1] = f.ExtraButtons;
            output[o + 2] = unchecked((byte)f.StickX);
            output[o + 3] = unchecked((byte)f.StickY);
        }
        BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(MovieHeaderEditor.InputSamplesOffset, 4), frames.Count);
        BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(MovieHeaderEditor.ViFramesOffset, 4), checked(frames.Count * 2));
        return output;
    }

    public static byte[] SaveAs(string sourcePath, IReadOnlyList<M64InputFrame> frames, string outputPath)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("Output path is missing.", nameof(outputPath));
        var fullSource = Path.GetFullPath(sourcePath);
        var fullOutput = Path.GetFullPath(outputPath);
        if (fullSource.Equals(fullOutput, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Output file must be a new .m64, not the source movie.");
        if (!File.Exists(fullSource)) throw new FileNotFoundException("Source movie not found: " + fullSource, fullSource);
        var sourceBytes = File.ReadAllBytes(fullSource);
        var outputBytes = Build(sourceBytes, frames);
        var dir = Path.GetDirectoryName(fullOutput);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = fullOutput + ".tmp";
        try
        {
            File.WriteAllBytes(tmp, outputBytes);
            File.Move(tmp, fullOutput, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
            throw;
        }
        return outputBytes;
    }

    private static int Validate(byte[] data)
    {
        if (data.Length < HeaderSize)
            throw new InvalidDataException($"File too small for a .m64 header (0x400 bytes): {data.Length} bytes.");
        if (!(data[0] == 0x4D && data[1] == 0x36 && data[2] == 0x34 && data[3] == 0x1A))
            throw new InvalidDataException("Not a valid .m64 file (missing M64\\x1A magic).");
        var frameBytes = data.Length - HeaderSize;
        if (frameBytes % FrameSize != 0)
            throw new InvalidDataException($"Frame data is not divisible by 4 ({frameBytes} bytes after 0x400).");
        return frameBytes / FrameSize;
    }

    public static IReadOnlyList<M64InputFrame> InsertEmpty(IReadOnlyList<M64InputFrame> frames, int index, int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        var list = new List<M64InputFrame>(frames);
        var at = Math.Clamp(index, 0, list.Count);
        for (var i = 0; i < count; i++) list.Insert(at, M64InputFrame.Empty);
        return list;
    }

    public static IReadOnlyList<M64InputFrame> DeleteAt(IReadOnlyList<M64InputFrame> frames, IEnumerable<int> indices)
    {
        var remove = new HashSet<int>(indices.Where(i => i >= 0 && i < frames.Count));
        if (remove.Count == 0) return new List<M64InputFrame>(frames);
        var list = new List<M64InputFrame>(frames.Count - remove.Count);
        for (var i = 0; i < frames.Count; i++)
            if (!remove.Contains(i)) list.Add(frames[i]);
        return list;
    }
}
