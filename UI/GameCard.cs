using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed class GameCard : Control
{
    private readonly GameEntry _game;
    private readonly Color _cardColor;
    private readonly bool _active;
    private readonly Bitmap? _cover;
    private bool _selected;

    public bool Selected
    {
        get => _selected;
        set { _selected = value; Invalidate(); }
    }

    public GameCard(GameEntry game, string coverPath, int index, bool active, bool selected)
    {
        _game = game;
        var cards = Theme.Current.Cards;
        _cardColor = cards[Math.Abs(index) % cards.Length];
        _active = active;
        _selected = selected;
        _cover = LoadCover(coverPath);
        Size = new Size(204, 232);
        Margin = new Padding(6, 6, 10, 10);
        BackColor = Theme.Bg;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var cardPath = Theme.RoundedPath(rect, 16);

        using (var back = new SolidBrush(Theme.PanelAlt)) g.FillPath(back, cardPath);

        var coverRect = new Rectangle(0, 0, Width - 1, 146);
        var state = g.Save();
        g.SetClip(cardPath);
        if (_cover is not null)
        {
            using (var back = new SolidBrush(Theme.Blend(_cardColor, Color.Black, 0.45f)))
                g.FillRectangle(back, coverRect);
            var scale = Math.Min((float)coverRect.Width / _cover.Width, (float)coverRect.Height / _cover.Height);
            var w = Math.Max(1, (int)Math.Round(_cover.Width * scale));
            var h = Math.Max(1, (int)Math.Round(_cover.Height * scale));
            var dst = new Rectangle(coverRect.X + (coverRect.Width - w) / 2, coverRect.Y + (coverRect.Height - h) / 2, w, h);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(_cover, dst);
        }
        else
        {
            using (var cover = new LinearGradientBrush(coverRect, Theme.Blend(_cardColor, Color.White, 0.10f), Theme.Blend(_cardColor, Color.Black, 0.28f), 45f))
                g.FillRectangle(cover, coverRect);
            using (var glow = new SolidBrush(Color.FromArgb(30, Color.White)))
                g.FillEllipse(glow, Width - 88, -34, 140, 140);
            using (var glow2 = new SolidBrush(Color.FromArgb(20, Color.Black)))
                g.FillEllipse(glow2, -40, 86, 130, 110);
        }
        g.Restore(state);

        if (_cover is null)
        {
            var initials = Initials(_game.Name);
            using var initialsFont = new Font("Segoe UI", 32f, FontStyle.Bold);
            TextRenderer.DrawText(g, initials, initialsFont, new Rectangle(0, 10, Width, 120), Color.FromArgb(238, Color.White),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        var badge = new Rectangle(12, 12, 40, 20);
        using (var badgePath = Theme.RoundedPath(badge, 9))
        using (var badgeBrush = new SolidBrush(Color.FromArgb(150, Color.Black)))
            g.FillPath(badgeBrush, badgePath);
        using (var badgeFont = new Font("Segoe UI", 8f, FontStyle.Bold))
            TextRenderer.DrawText(g, "N64", badgeFont, badge, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        if (_active)
        {
            var pill = new Rectangle(Width - 72, 12, 60, 20);
            using (var pillPath = Theme.RoundedPath(pill, 9))
            using (var pillBrush = new SolidBrush(Theme.Accent))
                g.FillPath(pillBrush, pillPath);
            using var pillFont = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            TextRenderer.DrawText(g, "ACTIVE", pillFont, pill, Theme.Current.AccentText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        var exists = File.Exists(_game.RomPath);
        using (var nameFont = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            TextRenderer.DrawText(g, _game.Name, nameFont, new Rectangle(14, 154, Width - 28, 22), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        var status = exists ? (_game.Sha256.Length > 0 ? "ROM ok · SHA stored" : "ROM ok · SHA not computed") : "ROM missing";
        using (var statusFont = new Font("Segoe UI", 8.5f))
            TextRenderer.DrawText(g, status, statusFont, new Rectangle(14, 178, Width - 28, 18), exists ? Theme.Muted : Theme.Bad,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        using (var hintFont = new Font("Segoe UI", 8f))
            TextRenderer.DrawText(g, "double-click to launch", hintFont, new Rectangle(14, 200, Width - 28, 16), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        if (_selected || _active)
        {
            using var pen = new Pen(Theme.Accent, _selected ? 2.2f : 1.4f);
            g.DrawPath(pen, cardPath);
        }
    }

    private static Bitmap? LoadCover(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            using var stream = File.OpenRead(path);
            using var image = Image.FromStream(stream);
            return new Bitmap(image);
        }
        catch (Exception)
        {
            return null;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cover?.Dispose();
        base.Dispose(disposing);
    }

    private static string Initials(string name)
    {
        var parts = name.Split(new[] { ' ', '_', '-', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return (char.ToUpperInvariant(parts[0][0]).ToString() + char.ToUpperInvariant(parts[1][0]));
        return parts.Length == 1 ? parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant() : "?";
    }
}
