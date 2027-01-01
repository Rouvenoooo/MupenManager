using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MupenManager.UI;

public sealed record TutorialStep(
    string Title,
    string Body,
    Action? Enter = null,
    Func<Control?[]>? Targets = null);

/// <summary>
/// Dimming overlay with a cut-out highlight around the current target, an arrow and a
/// callout bubble. The window region excludes the target so the underlying control stays
/// visible; mouse messages landing on the hole are swallowed by an IMessageFilter so the
/// tutorial cannot be bypassed accidentally while it is running.
/// </summary>
public sealed class TutorialOverlay : Control, IMessageFilter
{
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_MBUTTONDOWN = 0x0207;
    private const int WM_MBUTTONUP = 0x0208;
    private const int WM_MOUSEWHEEL = 0x020A;
    private const int WM_MOUSEHWHEEL = 0x020E;

    private readonly IReadOnlyList<TutorialStep> _steps;
    private readonly Button _skipButton;
    private readonly Button _prevButton;
    private readonly Button _nextButton;
    private readonly Font _titleFont = new("Segoe UI", 11f, FontStyle.Bold);
    private readonly Font _bodyFont = new("Segoe UI", 9.5f);
    private readonly Font _smallFont = new("Segoe UI", 8.5f);

    private int _index;
    private bool _active;
    private Rectangle _targetRect;
    private Rectangle _bubbleRect;
    private Rectangle _titleRect;
    private Rectangle _bodyRect;
    private Rectangle _stepRect;

    public event Action<bool>? Finished;

    public int StepCount => _steps.Count;
    public int CurrentStep => _index;

    public TutorialOverlay(IReadOnlyList<TutorialStep> steps)
    {
        _steps = steps;
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable, true);
        TabStop = false;
        BackColor = Theme.Window;

        _skipButton = MakeButton("Skip", primary: false);
        _skipButton.Name = "tutorialSkip";
        _skipButton.Click += (_, _) => Finish(skipped: true);

        _prevButton = MakeButton("Back", primary: false);
        _prevButton.Name = "tutorialPrev";
        _prevButton.Click += (_, _) =>
        {
            if (_index > 0) GoTo(_index - 1, enter: true);
        };

        _nextButton = MakeButton("Next", primary: true);
        _nextButton.Name = "tutorialNext";
        _nextButton.Click += (_, _) =>
        {
            if (_index >= _steps.Count - 1) Finish(skipped: false);
            else GoTo(_index + 1, enter: true);
        };

        Controls.Add(_skipButton);
        Controls.Add(_prevButton);
        Controls.Add(_nextButton);
    }

    private static Button MakeButton(string text, bool primary)
    {
        var button = Theme.Button(text, primary);
        button.BackColor = Theme.Panel;
        button.Height = 30;
        button.Width = TextRenderer.MeasureText(text, button.Font).Width + 24;
        return button;
    }

    public void Start()
    {
        if (_steps.Count == 0) return;
        _active = true;
        Application.AddMessageFilter(this);
        GoTo(0, enter: true);
        Focus();
    }

    private void GoTo(int index, bool enter)
    {
        if (index < 0 || index >= _steps.Count) return;
        _index = index;
        if (enter) _steps[index].Enter?.Invoke();

        _prevButton.Enabled = index > 0;
        _nextButton.Text = index == _steps.Count - 1 ? "Finish" : "Next";
        _nextButton.Width = TextRenderer.MeasureText(_nextButton.Text, _nextButton.Font).Width + 28;

        FindForm()?.PerformLayout();
        RefreshLayout();
        Invalidate();

        var expected = index;
        if (IsHandleCreated && !IsDisposed)
        {
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed || !_active || _index != expected) return;
                FindForm()?.PerformLayout();
                RefreshLayout();
                Invalidate();
            }));
        }
    }

    private void Finish(bool skipped)
    {
        if (!_active) return;
        _active = false;
        Application.RemoveMessageFilter(this);
        _skipButton.Enabled = false;
        _prevButton.Enabled = false;
        _nextButton.Enabled = false;
        Visible = false;
        Finished?.Invoke(skipped);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_active && _steps.Count > 0 && _index >= 0 && _index < _steps.Count)
        {
            RefreshLayout();
            Invalidate();
        }
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        base.OnMouseDown(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_active)
        {
            if (keyData == Keys.Escape)
            {
                Finish(skipped: true);
                return true;
            }
            if (keyData == Keys.Right && _index < _steps.Count - 1)
            {
                GoTo(_index + 1, enter: true);
                return true;
            }
            if (keyData == Keys.Left && _index > 0)
            {
                GoTo(_index - 1, enter: true);
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void RefreshLayout()
    {
        if (IsDisposed) return;
        var target = ResolveTargetRect();
        _targetRect = target;
        UpdateWindowRegion(target);
        ComputeBubble(target);
        Invalidate();
    }

    private void UpdateWindowRegion(Rectangle hole)
    {
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        var region = new Region(ClientRectangle);
        var clipped = hole.IsEmpty ? Rectangle.Empty : Rectangle.Intersect(hole, ClientRectangle);
        if (!clipped.IsEmpty) region.Exclude(clipped);
        Region = region;
    }

    private Rectangle ResolveTargetRect()
    {
        if (_index < 0 || _index >= _steps.Count) return Rectangle.Empty;
        var targets = _steps[_index].Targets?.Invoke();
        if (targets is null || targets.Length == 0) return Rectangle.Empty;
        Rectangle? union = null;
        foreach (var control in targets)
        {
            if (control is null || control.IsDisposed || !control.Visible) continue;
            if (control.Width <= 0 || control.Height <= 0) continue;
            var screen = control.RectangleToScreen(control.ClientRectangle);
            var topLeft = PointToClient(screen.Location);
            var rect = Rectangle.Intersect(new Rectangle(topLeft, screen.Size), ClientRectangle);
            if (rect.Width <= 0 || rect.Height <= 0) continue;
            union = union is null ? rect : Rectangle.Union(union.Value, rect);
        }
        return union ?? Rectangle.Empty;
    }

    private static int Clamp(int value, int min, int max) => max < min ? min : Math.Clamp(value, min, max);

    private void ComputeBubble(Rectangle target)
    {
        var width = ClientSize.Width;
        var height = ClientSize.Height;
        if (width <= 0 || height <= 0 || _index < 0 || _index >= _steps.Count)
        {
            _bubbleRect = Rectangle.Empty;
            return;
        }

        const int pad = 18;
        const int gap = 18;
        const int edge = 12;
        const int btnH = 30;
        const int btnGap = 8;
        var bw = Math.Min(430, Math.Max(340, width - 80));
        var textWidth = bw - 2 * pad;
        var titleWidth = Math.Max(80, textWidth - 56);
        var flags = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        var step = _steps[_index];
        var titleH = TextRenderer.MeasureText(step.Title, _titleFont, new Size(titleWidth, int.MaxValue), flags).Height;
        var bodyH = TextRenderer.MeasureText(step.Body, _bodyFont, new Size(textWidth, int.MaxValue), flags).Height;
        var bh = pad + titleH + 8 + bodyH + 16 + btnH + pad;

        int x;
        int y;
        if (target.IsEmpty)
        {
            x = Math.Max(edge, (width - bw) / 2);
            y = Math.Max(edge, (height - bh) / 2);
        }
        else if (target.Right + gap + bw <= width - edge)
        {
            x = target.Right + gap;
            y = Clamp(target.Top + (target.Height - bh) / 2, edge, height - bh - edge);
        }
        else if (target.Left - gap - bw >= edge)
        {
            x = target.Left - gap - bw;
            y = Clamp(target.Top + (target.Height - bh) / 2, edge, height - bh - edge);
        }
        else if (target.Bottom + gap + bh <= height - edge)
        {
            x = Clamp(target.Left + (target.Width - bw) / 2, edge, width - bw - edge);
            y = target.Bottom + gap;
        }
        else if (target.Top - gap - bh >= edge)
        {
            x = Clamp(target.Left + (target.Width - bw) / 2, edge, width - bw - edge);
            y = target.Top - gap - bh;
        }
        else
        {
            // None of the four sides fits the bubble completely. Clamp each candidate into
            // the client area and keep the one that covers the target the least.
            var candidates = new[]
            {
                new Rectangle(
                    Clamp(target.Right + gap, edge, Math.Max(edge, width - bw - edge)),
                    Clamp(target.Top + (target.Height - bh) / 2, edge, Math.Max(edge, height - bh - edge)),
                    bw, bh),
                new Rectangle(
                    Clamp(target.Left - gap - bw, edge, Math.Max(edge, width - bw - edge)),
                    Clamp(target.Top + (target.Height - bh) / 2, edge, Math.Max(edge, height - bh - edge)),
                    bw, bh),
                new Rectangle(
                    Clamp(target.Left + (target.Width - bw) / 2, edge, Math.Max(edge, width - bw - edge)),
                    Clamp(target.Bottom + gap, edge, Math.Max(edge, height - bh - edge)),
                    bw, bh),
                new Rectangle(
                    Clamp(target.Left + (target.Width - bw) / 2, edge, Math.Max(edge, width - bw - edge)),
                    Clamp(target.Top - gap - bh, edge, Math.Max(edge, height - bh - edge)),
                    bw, bh),
            };
            var chosen = candidates[0];
            long bestOverlap = long.MaxValue;
            foreach (var candidate in candidates)
            {
                var overlap = Rectangle.Intersect(candidate, target);
                var area = overlap.IsEmpty ? 0L : (long)overlap.Width * overlap.Height;
                if (area < bestOverlap)
                {
                    bestOverlap = area;
                    chosen = candidate;
                }
            }
            x = chosen.X;
            y = chosen.Y;
        }

        _bubbleRect = new Rectangle(x, y, bw, bh);
        _titleRect = new Rectangle(x + pad, y + pad, titleWidth, titleH);
        _stepRect = new Rectangle(x + bw - pad - 52, y + pad, 52, 18);
        _bodyRect = new Rectangle(x + pad, y + pad + titleH + 8, textWidth, bodyH);

        var btnY = y + bh - pad - btnH;
        _skipButton.Bounds = new Rectangle(x + pad, btnY, _skipButton.Width, btnH);
        _nextButton.Bounds = new Rectangle(x + bw - pad - _nextButton.Width, btnY, _nextButton.Width, btnH);
        _prevButton.Bounds = new Rectangle(_nextButton.Left - btnGap - _prevButton.Width, btnY, _prevButton.Width, btnH);
    }

    private static PointF BoundaryPoint(RectangleF rect, PointF toward)
    {
        var cx = rect.Left + rect.Width / 2f;
        var cy = rect.Top + rect.Height / 2f;
        var dx = toward.X - cx;
        var dy = toward.Y - cy;
        if (Math.Abs(dx) < 0.0001f && Math.Abs(dy) < 0.0001f) return new PointF(cx, cy);
        var t = float.PositiveInfinity;
        if (dx > 0.0001f) t = Math.Min(t, (rect.Right - cx) / dx);
        else if (dx < -0.0001f) t = Math.Min(t, (rect.Left - cx) / dx);
        if (dy > 0.0001f) t = Math.Min(t, (rect.Bottom - cy) / dy);
        else if (dy < -0.0001f) t = Math.Min(t, (rect.Top - cy) / dy);
        if (float.IsInfinity(t)) return new PointF(cx, cy);
        t = Math.Clamp(t, 0f, 1f);
        return new PointF(cx + dx * t, cy + dy * t);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var full = ClientRectangle;
        if (full.Width <= 0 || full.Height <= 0) return;

        using (var dim = new SolidBrush(Color.FromArgb(168, 4, 8, 16)))
            g.FillRectangle(dim, full);

        if (_index < 0 || _index >= _steps.Count) return;

        if (!_targetRect.IsEmpty)
        {
            var borderRect = Rectangle.Inflate(_targetRect, 3, 3);
            using var glow = new Pen(Color.FromArgb(90, Theme.Accent), 6f);
            using var border = new Pen(Theme.Accent, 2f);
            using var path = Theme.RoundedPath(borderRect, 12);
            g.DrawPath(glow, path);
            g.DrawPath(border, path);
        }

        if (_bubbleRect.IsEmpty) return;

        if (!_targetRect.IsEmpty)
        {
            var bubbleF = new RectangleF(_bubbleRect.X, _bubbleRect.Y, _bubbleRect.Width, _bubbleRect.Height);
            var highlightF = new RectangleF(_targetRect.X - 3, _targetRect.Y - 3, _targetRect.Width + 6, _targetRect.Height + 6);
            var bubbleCenter = new PointF(bubbleF.X + bubbleF.Width / 2f, bubbleF.Y + bubbleF.Height / 2f);
            var targetCenter = new PointF(highlightF.X + highlightF.Width / 2f, highlightF.Y + highlightF.Height / 2f);
            var start = BoundaryPoint(bubbleF, targetCenter);
            var tip = BoundaryPoint(highlightF, bubbleCenter);
            var dx = tip.X - start.X;
            var dy = tip.Y - start.Y;
            var len = MathF.Sqrt(dx * dx + dy * dy);
            if (len > 1f)
            {
                var ux = dx / len;
                var uy = dy / len;
                const float arrowLen = 13f;
                const float arrowHalf = 7f;
                var lineEnd = new PointF(tip.X - ux * arrowLen * 0.7f, tip.Y - uy * arrowLen * 0.7f);
                using (var arrowPen = new Pen(Theme.Accent, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Flat })
                    g.DrawLine(arrowPen, start, lineEnd);
                var basePt = new PointF(tip.X - ux * arrowLen, tip.Y - uy * arrowLen);
                var px = -uy;
                var py = ux;
                var p1 = new PointF(basePt.X + px * arrowHalf, basePt.Y + py * arrowHalf);
                var p2 = new PointF(basePt.X - px * arrowHalf, basePt.Y - py * arrowHalf);
                using var arrowBrush = new SolidBrush(Theme.Accent);
                g.FillPolygon(arrowBrush, new[] { tip, p1, p2 });
            }
        }

        var shadowRect = _bubbleRect;
        shadowRect.Offset(0, 5);
        using (var shadow = new SolidBrush(Color.FromArgb(80, 0, 0, 0)))
        using (var shadowPath = Theme.RoundedPath(shadowRect, 16))
            g.FillPath(shadow, shadowPath);
        using (var fill = new SolidBrush(Theme.Panel))
        using (var path = Theme.RoundedPath(_bubbleRect, 16))
            g.FillPath(fill, path);
        using (var border = new Pen(Theme.Accent, 1.5f))
        using (var path = Theme.RoundedPath(_bubbleRect, 16))
            g.DrawPath(border, path);

        var step = _steps[_index];
        TextRenderer.DrawText(g, step.Title, _titleFont, _titleRect, Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, $"{_index + 1} / {_steps.Count}", _smallFont, _stepRect, Theme.Muted,
            TextFormatFlags.Right | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, step.Body, _bodyFont, _bodyRect, Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
    }

    public bool PreFilterMessage(ref Message m)
    {
        if (!_active || IsDisposed || _targetRect.IsEmpty) return false;
        switch (m.Msg)
        {
            case WM_LBUTTONDOWN:
            case WM_LBUTTONUP:
            case WM_LBUTTONDBLCLK:
            case WM_RBUTTONDOWN:
            case WM_RBUTTONUP:
            case WM_MBUTTONDOWN:
            case WM_MBUTTONUP:
            case WM_MOUSEWHEEL:
            case WM_MOUSEHWHEEL:
                var screenRect = RectangleToScreen(_targetRect);
                if (screenRect.Contains(Cursor.Position))
                {
                    var target = Control.FromHandle(m.HWnd);
                    if (!IsWithinOverlay(target)) return true;
                }
                break;
        }
        return false;
    }

    private bool IsWithinOverlay(Control? control)
    {
        while (control is not null)
        {
            if (ReferenceEquals(control, this)) return true;
            control = control.Parent;
        }
        return false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Application.RemoveMessageFilter(this);
            _titleFont.Dispose();
            _bodyFont.Dispose();
            _smallFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
