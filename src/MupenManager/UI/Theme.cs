using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MupenManager.UI;

public sealed class Palette
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required Color Window { get; init; }
    public required Color Surface { get; init; }
    public required Color SurfaceAlt { get; init; }
    public required Color Rail { get; init; }
    public required Color Text { get; init; }
    public required Color Muted { get; init; }
    public required Color Accent { get; init; }
    public required Color AccentText { get; init; }
    public required Color AccentDim { get; init; }
    public required Color Good { get; init; }
    public required Color Bad { get; init; }
    public required Color Border { get; init; }
    public required Color[] Cards { get; init; }
}

public static class Theme
{
    public static readonly IReadOnlyList<Palette> Palettes = new List<Palette>
    {
        new()
        {
            Id = "midnight", DisplayName = "Midnight",
            Window = Color.FromArgb(19, 27, 38), Surface = Color.FromArgb(27, 38, 53), SurfaceAlt = Color.FromArgb(36, 51, 72),
            Rail = Color.FromArgb(15, 22, 32), Text = Color.FromArgb(232, 238, 247), Muted = Color.FromArgb(142, 161, 186),
            Accent = Color.FromArgb(79, 179, 255), AccentText = Color.FromArgb(10, 24, 38), AccentDim = Color.FromArgb(30, 58, 85),
            Good = Color.FromArgb(95, 214, 138), Bad = Color.FromArgb(240, 113, 120), Border = Color.FromArgb(45, 62, 86),
            Cards = new[] { Color.FromArgb(58, 110, 165), Color.FromArgb(90, 95, 184), Color.FromArgb(46, 140, 135), Color.FromArgb(181, 113, 62) },
        },
        new()
        {
            Id = "emerald", DisplayName = "Emerald",
            Window = Color.FromArgb(16, 28, 24), Surface = Color.FromArgb(22, 38, 31), SurfaceAlt = Color.FromArgb(30, 52, 43),
            Rail = Color.FromArgb(12, 22, 19), Text = Color.FromArgb(230, 243, 236), Muted = Color.FromArgb(137, 166, 150),
            Accent = Color.FromArgb(78, 210, 160), AccentText = Color.FromArgb(8, 28, 20), AccentDim = Color.FromArgb(29, 68, 55),
            Good = Color.FromArgb(95, 214, 138), Bad = Color.FromArgb(240, 113, 120), Border = Color.FromArgb(40, 68, 57),
            Cards = new[] { Color.FromArgb(46, 139, 110), Color.FromArgb(61, 127, 166), Color.FromArgb(122, 143, 58), Color.FromArgb(163, 116, 60) },
        },
        new()
        {
            Id = "plum", DisplayName = "Plum",
            Window = Color.FromArgb(23, 18, 33), Surface = Color.FromArgb(33, 26, 47), SurfaceAlt = Color.FromArgb(44, 36, 64),
            Rail = Color.FromArgb(18, 13, 26), Text = Color.FromArgb(238, 233, 249), Muted = Color.FromArgb(156, 144, 181),
            Accent = Color.FromArgb(181, 140, 255), AccentText = Color.FromArgb(22, 12, 40), AccentDim = Color.FromArgb(58, 44, 90),
            Good = Color.FromArgb(110, 214, 159), Bad = Color.FromArgb(240, 113, 133), Border = Color.FromArgb(58, 47, 82),
            Cards = new[] { Color.FromArgb(110, 79, 168), Color.FromArgb(163, 79, 134), Color.FromArgb(63, 111, 168), Color.FromArgb(168, 117, 60) },
        },
        new()
        {
            Id = "sunset", DisplayName = "Sunset",
            Window = Color.FromArgb(29, 22, 20), Surface = Color.FromArgb(42, 31, 27), SurfaceAlt = Color.FromArgb(56, 42, 36),
            Rail = Color.FromArgb(23, 17, 16), Text = Color.FromArgb(246, 236, 230), Muted = Color.FromArgb(176, 154, 141),
            Accent = Color.FromArgb(255, 154, 92), AccentText = Color.FromArgb(40, 18, 6), AccentDim = Color.FromArgb(77, 49, 34),
            Good = Color.FromArgb(134, 208, 128), Bad = Color.FromArgb(244, 115, 115), Border = Color.FromArgb(72, 55, 47),
            Cards = new[] { Color.FromArgb(194, 106, 58), Color.FromArgb(168, 79, 88), Color.FromArgb(122, 107, 58), Color.FromArgb(62, 126, 140) },
        },
        new()
        {
            Id = "light", DisplayName = "Daylight",
            Window = Color.FromArgb(232, 237, 244), Surface = Color.FromArgb(255, 255, 255), SurfaceAlt = Color.FromArgb(241, 245, 249),
            Rail = Color.FromArgb(221, 228, 238), Text = Color.FromArgb(27, 36, 48), Muted = Color.FromArgb(93, 107, 125),
            Accent = Color.FromArgb(47, 128, 237), AccentText = Color.FromArgb(255, 255, 255), AccentDim = Color.FromArgb(214, 230, 251),
            Good = Color.FromArgb(30, 158, 90), Bad = Color.FromArgb(214, 69, 69), Border = Color.FromArgb(201, 212, 226),
            Cards = new[] { Color.FromArgb(74, 143, 214), Color.FromArgb(124, 107, 209), Color.FromArgb(70, 181, 166), Color.FromArgb(224, 139, 71) },
        },
    };

    private static Palette _current = Palettes[0];
    public static Palette Current => _current;

    public static void Apply(string? id)
    {
        _current = Palettes.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ?? Palettes[0];
    }

    public static Color Bg => _current.Surface;
    public static Color Window => _current.Window;
    public static Color Panel => _current.Surface;
    public static Color PanelAlt => _current.SurfaceAlt;
    public static Color Rail => _current.Rail;
    public static Color Border => _current.Border;
    public static Color Text => _current.Text;
    public static Color Muted => _current.Muted;
    public static Color Accent => _current.Accent;
    public static Color AccentDim => _current.AccentDim;
    public static Color Good => _current.Good;
    public static Color Bad => _current.Bad;

    public static Button Button(string text, bool primary = false, EventHandler? onClick = null)
    {
        var font = new Font("Segoe UI", 9f, primary ? FontStyle.Bold : FontStyle.Regular);
        var b = new RoundedButton
        {
            Text = text,
            Primary = primary,
            Font = font,
            Height = 32,
            Width = TextRenderer.MeasureText(text, font).Width + 28,
            Margin = new Padding(0, 0, 8, 0),
        };
        if (onClick is not null) b.Click += onClick;
        return b;
    }

    public static Label Label(string text, Color? color = null, bool bold = false, float size = 9.5f) => new()
    {
        Text = text,
        ForeColor = color ?? Text,
        AutoSize = true,
        BackColor = Color.Transparent,
        Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
    };

    public static TextBox TextBox(string text, bool multiline = false, bool readOnly = false) => new()
    {
        Text = text,
        BackColor = PanelAlt,
        ForeColor = Text,
        BorderStyle = BorderStyle.FixedSingle,
        Multiline = multiline,
        ReadOnly = readOnly,
        Font = new Font("Consolas", 9.5f),
    };

    public static ListView List() => new()
    {
        View = View.Details,
        FullRowSelect = true,
        HideSelection = false,
        MultiSelect = false,
        BackColor = PanelAlt,
        ForeColor = Text,
        BorderStyle = BorderStyle.None,
        Font = new Font("Segoe UI", 9.5f),
        Dock = DockStyle.Fill,
    };

    public static FlowLayoutPanel Toolbar() => new()
    {
        Dock = DockStyle.Top,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.LeftToRight,
        WrapContents = true,
        BackColor = Bg,
        Padding = new Padding(0, 0, 0, 10),
    };

    public static CheckBox Check(string text, bool value) => new()
    {
        Text = text,
        Checked = value,
        AutoSize = true,
        ForeColor = Text,
        BackColor = Bg,
        Font = new Font("Segoe UI", 9.5f),
        Margin = new Padding(0, 4, 0, 4),
    };

    public static GraphicsPath RoundedPath(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Max(1, Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)));
        var arc = new Rectangle(rect.Location, new Size(diameter, diameter));
        path.AddArc(arc, 180, 90);
        arc.X = rect.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = rect.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = rect.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Color Blend(Color a, Color b, float amount)
    {
        amount = Math.Clamp(amount, 0f, 1f);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * amount),
            (int)(a.R + (b.R - a.R) * amount),
            (int)(a.G + (b.G - a.G) * amount),
            (int)(a.B + (b.B - a.B) * amount));
    }
}

public sealed class RoundedPanel : Panel
{
    private int _cornerRadius = 16;

    public int CornerRadius
    {
        get => _cornerRadius;
        set { _cornerRadius = value; UpdateRegion(); }
    }

    public RoundedPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        UpdateRegion();
    }

    private void UpdateRegion()
    {
        if (Width <= 0 || Height <= 0) return;
        using var path = Theme.RoundedPath(new Rectangle(0, 0, Width, Height), CornerRadius);
        Region?.Dispose();
        Region = new Region(path);
    }
}

public sealed class RoundedButton : Button
{
    private bool _hover;

    public int CornerRadius { get; set; } = 10;
    public bool Primary { get; set; }

    public RoundedButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        using (var backdrop = new SolidBrush(BackColor))
            g.FillRectangle(backdrop, ClientRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var fill = Primary ? Theme.Accent : Theme.PanelAlt;
        if (_hover && Enabled) fill = Theme.Blend(fill, Theme.Text, 0.12f);
        if (!Enabled) fill = Theme.Blend(fill, Theme.Panel, 0.55f);
        using (var brush = new SolidBrush(fill))
        using (var path = Theme.RoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius))
            g.FillPath(brush, path);
        var fg = Primary ? Theme.Current.AccentText : Theme.Text;
        if (!Enabled) fg = Theme.Blend(fg, fill, 0.55f);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

public sealed class RailButton : Control
{
    private bool _hover;

    public string Glyph { get; set; } = "";
    public Image? Icon { get; set; }
    public bool Selected { get; set; }

    public RailButton()
    {
        Size = new Size(44, 44);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var backRect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (Selected || _hover)
        {
            using var brush = new SolidBrush(Selected ? Theme.AccentDim : Theme.PanelAlt);
            using var path = Theme.RoundedPath(backRect, 12);
            g.FillPath(brush, path);
        }
        if (Icon is not null)
        {
            var size = Math.Max(8, Math.Min(30, Math.Min(Width, Height) - 10));
            var rect = new Rectangle((Width - size) / 2, (Height - size) / 2, size, size);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(Icon, rect);
            return;
        }
        using var font = new Font("Segoe MDL2 Assets", 15f);
        TextRenderer.DrawText(g, Glyph, font, ClientRectangle, Selected ? Theme.Accent : Theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Icon?.Dispose();
        base.Dispose(disposing);
    }
}
