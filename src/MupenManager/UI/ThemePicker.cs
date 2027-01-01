using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MupenManager.UI;

public sealed class ThemePickerDialog : Form
{
    private sealed class Swatch : Control
    {
        private readonly Palette _p;
        public string ThemeId => _p.Id;
        public bool Selected { get; set; }

        public Swatch(Palette p)
        {
            _p = p;
            Size = new Size(180, 124);
            Margin = new Padding(5);
            BackColor = Theme.Palettes[0].Rail;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Theme.RoundedPath(rect, 16))
            {
                var state = g.Save();
                g.SetClip(path);
                using (var bg = new SolidBrush(_p.Surface)) g.FillRectangle(bg, 0, 0, Width, Height);
                using (var rail = new SolidBrush(_p.Rail)) g.FillRectangle(rail, 0, 0, 30, Height);
                using (var acc = new SolidBrush(_p.Accent)) g.FillEllipse(acc, 9, 12, 12, 12);
                using (var acc2 = new SolidBrush(_p.AccentDim)) g.FillEllipse(acc2, 9, 40, 12, 12);
                using (var bar = new SolidBrush(_p.SurfaceAlt)) g.FillRectangle(bar, 44, 16, Width - 62, 16);
                for (var i = 0; i < _p.Cards.Length; i++)
                {
                    using var dot = new SolidBrush(_p.Cards[i]);
                    g.FillEllipse(dot, 44 + i * 26, 46, 18, 18);
                }
                g.Restore(state);
                using var border = new Pen(Selected ? _p.Accent : _p.Border, Selected ? 2.2f : 1f);
                g.DrawPath(border, path);
            }
            using var nameFont = new Font("Segoe UI", 10f, FontStyle.Bold);
            TextRenderer.DrawText(g, _p.DisplayName, nameFont, new Rectangle(44, 78, Width - 52, 24), _p.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            if (Selected)
            {
                using var f = new Font("Segoe UI", 8f, FontStyle.Bold);
                TextRenderer.DrawText(g, "SELECTED", f, new Rectangle(44, 100, Width - 52, 16), _p.Accent,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            }
        }
    }

    public string SelectedThemeId { get; private set; }
    private readonly List<Swatch> _swatches = new();

    public ThemePickerDialog(string currentId, bool allowCancel)
    {
        var initial = Theme.Palettes.FirstOrDefault(p => p.Id.Equals(currentId, StringComparison.OrdinalIgnoreCase)) ?? Theme.Palettes[0];
        SelectedThemeId = initial.Id;

        Text = allowCancel ? "Theme" : "Choose your theme";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(600, 410);
        BackColor = Theme.Palettes[0].Rail;
        ForeColor = Color.FromArgb(232, 238, 247);

        var title = new Label
        {
            Text = allowCancel ? "Pick a look" : "First start: pick a look",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = Color.FromArgb(232, 238, 247),
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(20, 14),
        };
        var sub = new Label
        {
            Text = "You can switch anytime with the Theme button.",
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(150, 164, 184),
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(22, 44),
        };
        var flow = new FlowLayoutPanel
        {
            Location = new Point(14, 74),
            Size = new Size(572, 264),
            BackColor = Color.Transparent,
            WrapContents = true,
        };
        foreach (var p in Theme.Palettes)
        {
            var id = p.Id;
            var swatch = new Swatch(p) { Selected = p.Id == initial.Id };
            swatch.Click += (_, _) => Select(id);
            _swatches.Add(swatch);
            flow.Controls.Add(swatch);
        }

        var ok = Theme.Button("Continue", primary: true, onClick: (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        });
        ok.Location = new Point(494, 356);
        ok.Size = new Size(92, 34);

        Controls.Add(title);
        Controls.Add(sub);
        Controls.Add(flow);
        Controls.Add(ok);
        if (allowCancel)
        {
            var cancel = Theme.Button("Cancel", onClick: (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            });
            cancel.Location = new Point(396, 356);
            cancel.Size = new Size(88, 34);
            Controls.Add(cancel);
        }
        AcceptButton = ok;
    }

    private void Select(string id)
    {
        SelectedThemeId = id;
        foreach (var s in _swatches)
        {
            s.Selected = s.ThemeId == id;
            s.Invalidate();
        }
    }
}
