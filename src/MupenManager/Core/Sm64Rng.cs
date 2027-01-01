using System.Text;

namespace MupenManager.Core;

/// <summary>
/// SM64 USA RNG value and RNG-index mapping.
/// Address 0x8038EEE0 is read as a 16-bit word for the HUD (memory.readword) per ticket.
/// The index table is the authoritative mapping shipped by SM64LuaRedux:
/// Emulator\Mupen64\stable\SM64LuaRedux\src\core\RNG.lua (rng_to_index, 65,536 entries;
/// indices 0..65113 reachable, 422 values unreachable). The 16-bit LCG formula
/// (rng * 0x41C64E6D + 0x3039) &amp; 0xFFFF does not reproduce this table (only 2 of
/// 65,113 consecutive entries match), so the table is used instead of that formula.
/// </summary>
public static class Sm64Rng
{
    public const uint DefaultRngAddress = 0x8038EEE0;
    public const int MinIndex = 0;
    public const int MaxIndex = 65113;
    public const int Unreachable = -1;

    private static readonly int[] Inverse = BuildInverse();
    private static readonly Lazy<string> LuaTable = new(BuildLuaTable, LazyThreadSafetyMode.ExecutionAndPublication);

    private static int[] BuildInverse()
    {
        var data = Sm64RngData.RngToIndex;
        var max = 0;
        for (var value = 0; value < data.Length; value++)
            if (data[value] > max) max = data[value];
        var inverse = new int[max + 1];
        Array.Fill(inverse, Unreachable);
        for (var value = 0; value < data.Length; value++)
        {
            var index = data[value];
            if (index >= 0) inverse[index] = value;
        }
        return inverse;
    }

    private static string BuildLuaTable()
    {
        var data = Sm64RngData.RngToIndex;
        var sb = new StringBuilder(data.Length * 6);
        sb.Append("local RNG_TO_INDEX = {\n");
        for (var i = 0; i < data.Length; i += 24)
        {
            sb.Append("    ");
            var end = Math.Min(data.Length, i + 24);
            for (var j = i; j < end; j++)
            {
                if (j > i) sb.Append(',');
                sb.Append(data[j]);
            }
            sb.Append(",\n");
        }
        sb.Append("}\n");
        return sb.ToString();
    }

    /// <summary>Lua literal block declaring RNG_TO_INDEX (1-based: value v is at index v + 1).</summary>
    public static string LuaLookupTable => LuaTable.Value;

    /// <summary>Returns the RNG index 0..65113 for a 16-bit RNG value, or -1 when unreachable.</summary>
    public static int IndexOf(int rngValue)
    {
        if (rngValue < 0 || rngValue > 0xFFFF) return Unreachable;
        return Sm64RngData.RngToIndex[rngValue];
    }

    /// <summary>Returns the 16-bit RNG value for a valid index, or -1 when the index is out of range.</summary>
    public static int ValueOf(int index)
    {
        if (index < MinIndex || index > MaxIndex) return Unreachable;
        return Inverse[index];
    }

    public static bool IsReachable(int rngValue) => IndexOf(rngValue) >= 0;

    public static string FormatIndex(int rngValue)
    {
        var index = IndexOf(rngValue);
        return index < 0 ? "unreachable" : index.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
