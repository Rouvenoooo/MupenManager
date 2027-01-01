namespace MupenManager.Core;

/// <summary>
/// One SM64 trick preset for the integrated bruteforcer. Values are starting points;
/// the user can still change objective, window, attempts and allowed buttons afterwards.
/// </summary>
public sealed record BruteforcePreset(
    string Id,
    string Label,
    string Description,
    BruteforceObjective Objective,
    int FromFrame,
    int ToFrame,
    int AttemptsPerStep,
    bool AntiBonk,
    bool AllowA,
    bool AllowB,
    bool AllowZ,
    bool AutoChain);

/// <summary>
/// Preset catalogue for the SM64 bruteforcer. Each preset pairs a search objective with
/// the matching mutation strategy in the generated Lua (TRICK_PRESET is written into the
/// script header and read by mutate_inputs).
/// </summary>
public static class BruteforcePresets
{
    public const string CustomId = "custom";
    public const string SignDiveId = "sign_dive";
    public const string BljId = "blj";
    public const string LongjumpId = "longjump";
    public const string RngFinderId = "rng_finder";

    public static readonly IReadOnlyList<BruteforcePreset> All = new List<BruteforcePreset>
    {
        new(
            CustomId,
            "Custom (manual settings)",
            "Keep the objective, buttons, frame window and attempt count exactly as selected below.",
            BruteforceObjective.HSpeed,
            0,
            15,
            3500,
            AntiBonk: true,
            AllowA: false,
            AllowB: true,
            AllowZ: false,
            AutoChain: true),
        new(
            SignDiveId,
            "Sign-Dive Speed-Chain",
            "B held, full stick angle, optional sign flip mid-window; maximizes |hSpeed| and chains the best segment.",
            BruteforceObjective.HSpeed,
            0,
            15,
            3500,
            AntiBonk: true,
            AllowA: false,
            AllowB: true,
            AllowZ: false,
            AutoChain: true),
        new(
            BljId,
            "BLJ Rhythm Optimizer",
            "Z held and A alternated with a random full stick angle; maximizes negative hSpeed (backwards long jump) using the NegHSpeed objective.",
            BruteforceObjective.NegHSpeed,
            0,
            15,
            3500,
            AntiBonk: true,
            AllowA: true,
            AllowB: false,
            AllowZ: true,
            AutoChain: true),
        new(
            LongjumpId,
            "Longjump / Run-Up Optimizer",
            "Z + A with a fine stick jitter; maximizes horizontal X/Z distance from the segment start.",
            BruteforceObjective.LongjumpDistance,
            0,
            15,
            3500,
            AntiBonk: true,
            AllowA: true,
            AllowB: false,
            AllowZ: true,
            AutoChain: true),
        new(
            RngFinderId,
            "Loading-Screen RNG Finder (0x8038EEE0)",
            "Loading-screen RNG finder: exact match on memory.readword(0x8038EEE0) for a target index 0..65113; scans button and stick combinations and stops on the hit frame.",
            BruteforceObjective.RngIndex,
            0,
            30,
            5000,
            AntiBonk: true,
            AllowA: true,
            AllowB: true,
            AllowZ: true,
            AutoChain: true),
    };

    public static BruteforcePreset? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        var normalized = id.Trim();
        return All.FirstOrDefault(p => p.Id.Equals(normalized, StringComparison.OrdinalIgnoreCase));
    }

    public static string NormalizeId(string? id) => Find(id)?.Id ?? CustomId;

    public static string LabelFor(string? id) => Find(id)?.Label ?? All[0].Label;
}
