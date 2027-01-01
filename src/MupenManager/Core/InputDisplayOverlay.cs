using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace MupenManager.Core;

/// <summary>
/// Builds a burned-in N64 controller HUD as an ASS subtitle file for the MP4 export.
/// Reads the 4-byte input frames from a .m64 (0x400 onward), the rerecord count at 0x10
/// and renders at 30 input frames per second on a 960x720 (4:3) canvas matching the
/// captured TAS Video frames. Ass timings are in centiseconds; frame n covers
/// [n/30, (n+1)/30). Libass scales the canvas to any output resolution, so the same
/// file works with the source and 720p60 presets. Every positioned drawing and text run
/// is its own Dialogue event: libass lays out multiple \pos runs inside one event
/// inline, which shifted shapes and labels against each other.
/// </summary>
public static class InputDisplayOverlay
{
    public const int CanvasWidth = 960;
    public const int CanvasHeight = 720;
    public const double FramesPerSecond = MovieHeaderEditor.FramesPerSecond;
    public const int MaxOverlayFrames = 500_000;
    public const string DefaultStyle = "Overlay";

    private const int PanelX = 10;
    private const int PanelY = 602;
    private const int PanelW = 290;
    private const int PanelH = 108;
    private const int PanelRadius = 10;

    private const int StickX = 48;
    private const int StickY = 657;
    private const int StickRadius = 27;
    private const int StickCross = 19;
    private const int StickReach = 16;
    private const int StickDotOuter = 8;
    private const int StickDotInner = 4;

    private const int AButtonX = 162;
    private const int AButtonY = 650;
    private const int AButtonRadius = 12;
    private const int BButtonX = 130;
    private const int BButtonY = 662;
    private const int BButtonRadius = 10;

    private const int LButtonX = 86;
    private const int LButtonY = 624;
    private const int RButtonX = 254;
    private const int RButtonY = 624;
    private const int SideButtonW = 42;
    private const int SideButtonH = 11;

    private const int ZButtonX = 86;
    private const int ZButtonY = 674;
    private const int ZButtonW = 32;
    private const int ZButtonH = 11;

    private const int StartButtonX = 176;
    private const int StartButtonY = 674;
    private const int StartButtonW = 42;
    private const int StartButtonH = 11;

    private const int CButtonX = 228;
    private const int CButtonY = 654;
    private const int CButtonOffset = 16;
    private const int CButtonRadius = 5;

    private const string BgrPanel = "&H14181D&";
    private const string BgrPanelEdge = "&H3B4450&";
    private const string BgrBase = "&H2B333D&";
    private const string BgrStickRing = "&H39424D&";
    private const string BgrStickInner = "&H0E1319&";
    private const string BgrCross = "&H2C3641&";

    private const string ColorA = "&HFFB040&";
    private const string ColorB = "&H40D860&";
    private const string ColorZ = "&H30A8FF&";
    private const string ColorStart = "&HFFFFFF&";
    private const string ColorLR = "&HFF70D0&";
    private const string ColorC = "&H50E8FF&";
    private const string ColorStickRed = "&H0000F0&";
    private const string ColorStickBlue = "&HFF5040&";
    private const string ColorText = "&HFFFFFF&";
    private const string ColorMuted = "&H9AA7B4&";

    /// <summary>Loads the movie and builds the ASS text. Fails with a readable error for invalid input.</summary>
    public static bool TryBuildFromMovie(string moviePath, out string assText, out int frameCount, out string error)
    {
        assText = "";
        frameCount = 0;
        error = "";
        if (!MovieInputEditor.TryLoad(moviePath, out var file, out var loadError) || file is null)
        {
            error = "Input display: " + loadError;
            return false;
        }
        try
        {
            var rerecord = BinaryPrimitives.ReadUInt32LittleEndian(
                file.Header.AsSpan(MovieHeaderEditor.RerecordCountOffset, 4));
            assText = Build(file.Frames, rerecord);
            frameCount = file.Frames.Count;
            return true;
        }
        catch (InvalidDataException ex)
        {
            error = "Input display: " + ex.Message;
            return false;
        }
    }

    /// <summary>Builds the complete ASS document for the given frames and rerecord count.</summary>
    public static string Build(IReadOnlyList<M64InputFrame> frames, uint rerecordCount)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0) throw new InvalidDataException("Movie contains no input frames to overlay.");
        if (frames.Count > MaxOverlayFrames)
            throw new InvalidDataException($"Movie has {frames.Count} frames; the input overlay is limited to {MaxOverlayFrames} frames.");

        var total = frames.Count;
        var startTime = AssTime(0);
        var totalTime = AssTime(total / FramesPerSecond);
        var sb = new StringBuilder(1024 + total * 320);
        sb.AppendLine("[Script Info]");
        sb.AppendLine("; Generated by MupenManager: N64 input display + frame counter");
        sb.AppendLine("ScriptType: v4.00+");
        sb.AppendLine(Invariant($"PlayResX: {CanvasWidth}"));
        sb.AppendLine(Invariant($"PlayResY: {CanvasHeight}"));
        sb.AppendLine("WrapStyle: 2");
        sb.AppendLine("ScaledBorderAndShadow: yes");
        sb.AppendLine("YCbCr Matrix: TV.709");
        sb.AppendLine();
        sb.AppendLine("[V4+ Styles]");
        sb.AppendLine("Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding");
        sb.AppendLine("Style: Overlay,Consolas,14,&H00FFFFFF,&H00FFFFFF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,0,0,7,0,0,0,1");
        sb.AppendLine();
        sb.AppendLine("[Events]");
        sb.AppendLine("Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text");

        // Layer 0: semi-transparent panel (edge + fill).
        EmitDrawing(sb, 0, startTime, totalTime,
            RoundRect(PanelX - 1, PanelY - 1, PanelW + 2, PanelH + 2, PanelRadius + 1), BgrPanelEdge, "80");
        EmitDrawing(sb, 0, startTime, totalTime,
            RoundRect(PanelX, PanelY, PanelW, PanelH, PanelRadius), BgrPanel, "30");

        // Layer 1/2: static stick base and dim button shapes.
        EmitDrawing(sb, 1, startTime, totalTime, Circle(StickX, StickY, StickRadius), BgrStickRing, "10");
        EmitDrawing(sb, 2, startTime, totalTime, Circle(StickX, StickY, StickRadius - 3), BgrStickInner, "10");
        EmitDrawing(sb, 2, startTime, totalTime,
            Rect(StickX - StickCross, StickY - 1, StickCross * 2, 2) + " " +
            Rect(StickX - 1, StickY - StickCross, 2, StickCross * 2), BgrCross, "20");
        EmitDrawing(sb, 2, startTime, totalTime, AllButtonShapes(), BgrBase, "08");

        // Layer 4: static captions and button labels, one positioned event each.
        EmitText(sb, 4, startTime, totalTime, 7, PanelX + 8, PanelY + 5, 10, false, ColorMuted, "20",
            Invariant($"N64 INPUT  Rerecord: {rerecordCount.ToString(CultureInfo.InvariantCulture)}"));
        EmitText(sb, 4, startTime, totalTime, 5, LButtonX + SideButtonW / 2, LButtonY + SideButtonH / 2, 8, true, ColorText, "30", "L");
        EmitText(sb, 4, startTime, totalTime, 5, RButtonX + SideButtonW / 2, RButtonY + SideButtonH / 2, 8, true, ColorText, "30", "R");
        EmitText(sb, 4, startTime, totalTime, 5, ZButtonX + ZButtonW / 2, ZButtonY + ZButtonH / 2, 8, true, ColorText, "30", "Z");
        EmitText(sb, 4, startTime, totalTime, 5, StartButtonX + StartButtonW / 2, StartButtonY + StartButtonH / 2, 6, true, ColorText, "30", "START");
        EmitText(sb, 4, startTime, totalTime, 5, AButtonX, AButtonY, 9, true, ColorText, "30", "A");
        EmitText(sb, 4, startTime, totalTime, 5, BButtonX, BButtonY, 8, true, ColorText, "30", "B");

        // Dynamic input shapes: emit only when the visual state changes.
        var stateStart = 0;
        var stateSignature = StateKey(frames[0]);
        for (var i = 1; i < total; i++)
        {
            var sig = StateKey(frames[i]);
            if (sig == stateSignature) continue;
            EmitDynamic(sb, AssTime(stateStart / FramesPerSecond), AssTime(i / FramesPerSecond), frames[stateStart]);
            stateStart = i;
            stateSignature = sig;
        }
        EmitDynamic(sb, AssTime(stateStart / FramesPerSecond), totalTime, frames[stateStart]);

        // Layer 5: per-frame counter and exact stick values.
        for (var i = 0; i < total; i++)
        {
            var start = AssTime(i / FramesPerSecond);
            var end = AssTime((i + 1) / FramesPerSecond);
            var f = frames[i];
            EmitText(sb, 5, start, end, 9, PanelX + PanelW - 8, PanelY + 5, 11, true, ColorText, "00",
                Invariant($"Frame: {i + 1} / {total}"));
            EmitText(sb, 5, start, end, 3, PanelX + PanelW - 8, PanelY + PanelH - 6, 10, true, ColorText, "00",
                Invariant($"X: {FormatStick(f.StickX)}  Y: {FormatStick(f.StickY)}"));
        }
        return sb.ToString();
    }

    private static string FormatStick(sbyte value)
    {
        var v = (int)value;
        return (v >= 0 ? "+" : "-") + Math.Abs(v).ToString("000", CultureInfo.InvariantCulture);
    }

    private static string StateKey(M64InputFrame f) =>
        $"{f.Buttons}|{f.ExtraButtons}|{f.StickX}|{f.StickY}";

    private static void EmitDrawing(StringBuilder sb, int layer, string start, string end, string path, string color, string alpha)
    {
        var tags = Invariant($@"{{\an7\pos(0,0)\p1\bord0\shad0\1c{color}\1a&H{alpha}&}}");
        sb.Append("Dialogue: ").Append(layer).Append(',').Append(start).Append(',').Append(end)
            .Append(",Overlay,,0,0,0,,").Append(tags).Append(path).Append(@"{\p0}").AppendLine();
    }

    private static void EmitText(StringBuilder sb, int layer, string start, string end, int alignment, int x, int y,
        int size, bool bold, string color, string alpha, string text)
    {
        var tags = Invariant($@"{{\an{alignment}\pos({x},{y})\fnConsolas\fs{size}\b{(bold ? 1 : 0)}\c{color}\1a&H{alpha}&}}");
        sb.Append("Dialogue: ").Append(layer).Append(',').Append(start).Append(',').Append(end)
            .Append(",Overlay,,0,0,0,,").Append(tags).Append(text).AppendLine();
    }

    private static string AllButtonShapes()
    {
        var sb = new StringBuilder();
        sb.Append(RoundRect(LButtonX, LButtonY, SideButtonW, SideButtonH, 3)).Append(' ');
        sb.Append(RoundRect(RButtonX, RButtonY, SideButtonW, SideButtonH, 3)).Append(' ');
        sb.Append(RoundRect(ZButtonX, ZButtonY, ZButtonW, ZButtonH, 3)).Append(' ');
        sb.Append(RoundRect(StartButtonX, StartButtonY, StartButtonW, StartButtonH, 3)).Append(' ');
        sb.Append(Circle(AButtonX, AButtonY, AButtonRadius)).Append(' ');
        sb.Append(Circle(BButtonX, BButtonY, BButtonRadius)).Append(' ');
        sb.Append(Circle(CButtonX, CButtonY - CButtonOffset, CButtonRadius)).Append(' ');
        sb.Append(Circle(CButtonX, CButtonY + CButtonOffset, CButtonRadius)).Append(' ');
        sb.Append(Circle(CButtonX - CButtonOffset, CButtonY, CButtonRadius)).Append(' ');
        sb.Append(Circle(CButtonX + CButtonOffset, CButtonY, CButtonRadius));
        return sb.ToString();
    }

    private static void EmitDynamic(StringBuilder sb, string start, string end, M64InputFrame f)
    {
        if (f.A) EmitDrawing(sb, 3, start, end, Circle(AButtonX, AButtonY, AButtonRadius), ColorA, "0C");
        if (f.B) EmitDrawing(sb, 3, start, end, Circle(BButtonX, BButtonY, BButtonRadius), ColorB, "0C");
        if (f.Z) EmitDrawing(sb, 3, start, end, RoundRect(ZButtonX, ZButtonY, ZButtonW, ZButtonH, 3), ColorZ, "0C");
        if (f.Start)
            EmitDrawing(sb, 3, start, end, RoundRect(StartButtonX, StartButtonY, StartButtonW, StartButtonH, 3), ColorStart, "0C");
        if (f.L) EmitDrawing(sb, 3, start, end, RoundRect(LButtonX, LButtonY, SideButtonW, SideButtonH, 3), ColorLR, "0C");
        if (f.R) EmitDrawing(sb, 3, start, end, RoundRect(RButtonX, RButtonY, SideButtonW, SideButtonH, 3), ColorLR, "0C");
        if (f.CUp) EmitDrawing(sb, 3, start, end, Circle(CButtonX, CButtonY - CButtonOffset, CButtonRadius), ColorC, "0C");
        if (f.CDown) EmitDrawing(sb, 3, start, end, Circle(CButtonX, CButtonY + CButtonOffset, CButtonRadius), ColorC, "0C");
        if (f.CLeft) EmitDrawing(sb, 3, start, end, Circle(CButtonX - CButtonOffset, CButtonY, CButtonRadius), ColorC, "0C");
        if (f.CRight) EmitDrawing(sb, 3, start, end, Circle(CButtonX + CButtonOffset, CButtonY, CButtonRadius), ColorC, "0C");

        // Red outer ring + blue core stick dot; Y is up in N64 input, down on the ASS canvas.
        var dx = (int)Math.Round(StickX + f.StickX / 127.0 * StickReach);
        var dy = (int)Math.Round(StickY - f.StickY / 127.0 * StickReach);
        EmitDrawing(sb, 3, start, end, Circle(dx, dy, StickDotOuter), ColorStickRed, "0C");
        EmitDrawing(sb, 4, start, end, Circle(dx, dy, StickDotInner), ColorStickBlue, "0C");
    }

    private static string Invariant(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>ASS timestamp H:MM:SS.cc from seconds rounded to the nearest centisecond.</summary>
    public static string AssTime(double seconds)
    {
        var cs = (int)Math.Round(Math.Max(0, seconds) * 100.0);
        var h = cs / 360000;
        var m = cs / 6000 % 60;
        var s = cs / 100 % 60;
        var c = cs % 100;
        return string.Create(CultureInfo.InvariantCulture, $"{h}:{m:00}:{s:00}.{c:00}");
    }

    private static string Rect(int x, int y, int w, int h) =>
        string.Create(CultureInfo.InvariantCulture, $"m {x} {y} l {x + w} {y} {x + w} {y + h} {x} {y + h}");

    private static string RoundRect(int x, int y, int w, int h, int r)
    {
        r = Math.Max(0, Math.Min(r, Math.Min(w, h) / 2));
        if (r == 0) return Rect(x, y, w, h);
        var k = (int)Math.Round(r * 0.5522847498);
        return string.Create(CultureInfo.InvariantCulture,
            $"m {x + r} {y} l {x + w - r} {y} " +
            $"b {x + w - r + k} {y} {x + w} {y + r - k} {x + w} {y + r} " +
            $"l {x + w} {y + h - r} " +
            $"b {x + w} {y + h - r + k} {x + w - r + k} {y + h} {x + w - r} {y + h} " +
            $"l {x + r} {y + h} " +
            $"b {x + r - k} {y + h} {x} {y + h - r + k} {x} {y + h - r} " +
            $"l {x} {y + r} " +
            $"b {x} {y + r - k} {x + r - k} {y} {x + r} {y}");
    }

    private static string Circle(int cx, int cy, int r)
    {
        var k = (int)Math.Round(r * 0.5522847498);
        return string.Create(CultureInfo.InvariantCulture,
            $"m {cx + r} {cy} " +
            $"b {cx + r} {cy + k} {cx + k} {cy + r} {cx} {cy + r} " +
            $"b {cx - k} {cy + r} {cx - r} {cy + k} {cx - r} {cy} " +
            $"b {cx - r} {cy - k} {cx - k} {cy - r} {cx} {cy - r} " +
            $"b {cx + k} {cy - r} {cx + r} {cy - k} {cx + r} {cy}");
    }
}
