using System.Globalization;

namespace MupenManager.Core;

public readonly record struct MarioPosition(double X, double Y, double Z);

/// <summary>Reads the mario_pos.txt file written every input frame by the TAS HUD Lua.</summary>
public static class MarioPosFile
{
    public static string Format(MarioPosition p) =>
        string.Format(CultureInfo.InvariantCulture, "X={0:0.######}\nY={1:0.######}\nZ={2:0.######}\n", p.X, p.Y, p.Z);

    public static bool TryRead(string path, out MarioPosition position, out string error)
    {
        position = default;
        error = "";
        double? x = null, y = null, z = null;
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                error = "mario_pos.txt not found. Start Mupen with the SM64 TAS HUD enabled first.";
                return false;
            }
            foreach (var raw in File.ReadLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var idx = line.IndexOf('=');
                if (idx > 0)
                {
                    var key = line[..idx].Trim().ToUpperInvariant();
                    if (!double.TryParse(line[(idx + 1)..].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                        continue;
                    if (!double.IsFinite(v)) continue;
                    if (key == "X") x = v;
                    else if (key == "Y") y = v;
                    else if (key == "Z") z = v;
                }
                else
                {
                    var parts = line.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 3 &&
                        double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var px) &&
                        double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var py) &&
                        double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var pz) &&
                        double.IsFinite(px) && double.IsFinite(py) && double.IsFinite(pz))
                    {
                        x = px;
                        y = py;
                        z = pz;
                    }
                }
            }
        }
        catch (IOException ex)
        {
            error = "Could not read mario_pos.txt: " + ex.Message;
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            error = "No access to mario_pos.txt: " + ex.Message;
            return false;
        }
        if (x is null || y is null || z is null)
        {
            error = "mario_pos.txt does not contain X, Y and Z yet.";
            return false;
        }
        position = new MarioPosition(x.Value, y.Value, z.Value);
        return true;
    }
}
