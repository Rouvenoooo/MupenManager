using System.Buffers.Binary;
using System.Text;

namespace MupenManager.Core;

public sealed class BpsException : Exception
{
    public BpsException(string message) : base(message) { }
}

/// <summary>
/// Applies a BPS1 patch to an in-memory source ROM. Layout per the reference
/// implementation (Flips libbps): BPS1 header, source size, target size,
/// metadata size + bytes, instructions, CRC32(source), CRC32(target),
/// CRC32(patch prefix). All numbers are BPS varints.
/// </summary>
public static class BpsPatcher
{
    private const int FooterSize = 12;
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static byte[] Apply(byte[] patch, byte[] source, out string metadata)
    {
        metadata = "";
        if (patch.Length < 19) throw new BpsException("Patch is too small to be a BPS file.");
        if (patch[0] != (byte)'B' || patch[1] != (byte)'P' || patch[2] != (byte)'S' || patch[3] != (byte)'1')
            throw new BpsException("Missing BPS1 signature.");

        var patchEnd = patch.Length - FooterSize;
        var expectedSourceCrc = BinaryPrimitives.ReadUInt32LittleEndian(patch.AsSpan(patch.Length - 12));
        var expectedTargetCrc = BinaryPrimitives.ReadUInt32LittleEndian(patch.AsSpan(patch.Length - 8));
        var expectedPatchCrc = BinaryPrimitives.ReadUInt32LittleEndian(patch.AsSpan(patch.Length - 4));

        if (Crc32(patch, 0, patch.Length - 4) != expectedPatchCrc)
            throw new BpsException("Patch CRC32 mismatch: the BPS file is corrupt.");

        var pos = 4;
        var sourceSize = ReadNumber(patch, patchEnd, ref pos);
        var targetSize = ReadNumber(patch, patchEnd, ref pos);
        var metadataSize = ReadNumber(patch, patchEnd, ref pos);

        if (sourceSize != source.Length)
            throw new BpsException($"Source size mismatch: patch expects {sourceSize} bytes, file has {source.Length}.");
        if (Crc32(source, 0, source.Length) != expectedSourceCrc)
            throw new BpsException("Source CRC32 mismatch: this patch is for a different ROM.");

        if (metadataSize > int.MaxValue || (long)pos + (long)metadataSize > patchEnd)
            throw new BpsException("Metadata length exceeds the patch stream.");
        metadata = Encoding.UTF8.GetString(patch, pos, (int)metadataSize);
        pos += (int)metadataSize;

        if (targetSize > int.MaxValue) throw new BpsException("Target ROM too large.");
        var output = new byte[targetSize];
        var outPos = 0;
        var outRead = 0;
        var srcRead = 0;

        while (pos < patchEnd)
        {
            var instruction = ReadNumber(patch, patchEnd, ref pos);
            var action = (int)(instruction & 3);
            var lengthValue = (instruction >> 2) + 1;
            if (lengthValue > int.MaxValue) throw new BpsException("Instruction length out of range.");
            var length = (int)lengthValue;
            if ((long)outPos + length > output.Length) throw new BpsException("Instruction writes past target size.");

            switch (action)
            {
                case 0: // SourceRead
                    if (outPos + length > source.Length) throw new BpsException("SourceRead past source end.");
                    Buffer.BlockCopy(source, outPos, output, outPos, length);
                    outPos += length;
                    break;

                case 1: // TargetRead
                    if (pos + length > patchEnd) throw new BpsException("TargetRead past patch end.");
                    Buffer.BlockCopy(patch, pos, output, outPos, length);
                    pos += length;
                    outPos += length;
                    break;

                case 2: // SourceCopy
                {
                    var encoded = ReadNumber(patch, patchEnd, ref pos);
                    var distance = encoded >> 1;
                    if (distance > int.MaxValue) throw new BpsException("SourceCopy offset out of range.");
                    srcRead = (encoded & 1) == 0 ? srcRead + (int)distance : srcRead - (int)distance;
                    if (srcRead < 0 || (long)srcRead + length > source.Length) throw new BpsException("SourceCopy outside source.");
                    Buffer.BlockCopy(source, srcRead, output, outPos, length);
                    srcRead += length;
                    outPos += length;
                    break;
                }

                case 3: // TargetCopy
                {
                    var encoded = ReadNumber(patch, patchEnd, ref pos);
                    var distance = encoded >> 1;
                    if (distance > int.MaxValue) throw new BpsException("TargetCopy offset out of range.");
                    outRead = (encoded & 1) == 0 ? outRead + (int)distance : outRead - (int)distance;
                    if (outRead < 0 || outRead >= outPos || (long)outRead + length > output.Length)
                        throw new BpsException("TargetCopy outside written output.");
                    for (var i = 0; i < length; i++) output[outPos + i] = output[outRead + i];
                    outRead += length;
                    outPos += length;
                    break;
                }

                default:
                    throw new BpsException($"Unknown instruction {action}.");
            }
        }

        if (pos != patchEnd) throw new BpsException("Patch stream not consumed exactly.");
        if (outPos != output.Length) throw new BpsException("Output length mismatch.");
        if (Crc32(output, 0, output.Length) != expectedTargetCrc)
            throw new BpsException("Output CRC32 mismatch: patched ROM does not verify.");

        return output;
    }

    /// <summary>Applies a patch file to a ROM file and writes the result. The source ROM is never modified.</summary>
    public static string ApplyToFile(string romPath, string patchPath, string outputPath, out string metadata)
    {
        if (string.Equals(Path.GetFullPath(romPath), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
            throw new BpsException("Output path must differ from the source ROM.");
        var patch = File.ReadAllBytes(patchPath);
        var source = File.ReadAllBytes(romPath);
        var result = Apply(patch, source, out metadata);
        var dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = outputPath + ".tmp";
        File.WriteAllBytes(tmp, result);
        File.Move(tmp, outputPath, overwrite: true);
        return GameLibrary.ComputeSha256(outputPath);
    }

    private static long ReadNumber(byte[] data, int limit, ref int pos)
    {
        long value = 0;
        var shift = 0;
        while (true)
        {
            if (pos >= limit) throw new BpsException("Truncated number in patch.");
            var b = data[pos++];
            long add = b & 0x7F;
            if (shift != 0) add += 1;
            if (shift > 55 && add > 0) throw new BpsException("Number too large for 64-bit.");
            value += add << shift;
            if ((b & 0x80) != 0) return value;
            shift += 7;
            if (shift > 62) throw new BpsException("Varint too long.");
        }
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            var c = i;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        return table;
    }

    private static uint Crc32(byte[] data, int offset, int count)
    {
        var crc = 0xFFFFFFFFu;
        for (var i = 0; i < count; i++)
            crc = CrcTable[(crc ^ data[offset + i]) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }
}
