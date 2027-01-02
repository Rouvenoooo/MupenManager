using System.Diagnostics;
using System.Runtime.InteropServices;
using MupenManager.Core;

namespace MupenManager.UI;

/// <summary>
/// Small always-on-top panel shown while a movie runs in Read-Only mode.
/// Button or global F9 writes the session trigger file; the Lua starter script
/// backs up the movie, saves a savestate and continues recording from that frame.
/// </summary>
public sealed class RerecordOverlayForm : Form
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 0x4D52;
    private const uint VkF9 = 0x78;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

    private readonly LiveRerecordSession _session;
    private readonly Process _process;
    private readonly Label _statusLabel;
    private readonly Button _triggerButton;
    private readonly System.Windows.Forms.Timer _timer;
    private bool _hotkeyRegistered;
    private bool _positionedToMupen;
    private bool _done;
    private bool _statusHandled;

    public RerecordOverlayForm(LiveRerecordSession session, Process process)
    {
        _session = session;
        _process = process;

        Text = "MupenManager – Live Rerecord";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        BackColor = Theme.PanelAlt;
        ForeColor = Theme.Text;
        ClientSize = new Size(438, 118);
        Padding = new Padding(10, 8, 10, 8);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.PanelAlt,
            Margin = Padding.Empty,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

        _statusLabel = new Label
        {
            Name = "rerecordStatusLabel",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.Text,
            BackColor = Theme.PanelAlt,
            AutoEllipsis = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4),
            Text = session.TargetFrame > 0
                ? $"Fast-Forward bis Frame {session.TargetFrame} – Rerecord startet automatisch."
                : "Read-Only aktiv – F9 oder Button: Rerecord ab aktuellem Frame.",
        };

        _triggerButton = Theme.Button("Ab hier rerecorden (Backup + Savestate)", primary: true, onClick: (_, _) => TriggerRerecord());
        _triggerButton.Name = "rerecordNowButton";
        _triggerButton.Dock = DockStyle.Fill;
        _triggerButton.Enabled = session.TargetFrame <= 0;
        _triggerButton.Margin = new Padding(0);

        layout.Controls.Add(_statusLabel, 0, 0);
        layout.Controls.Add(_triggerButton, 0, 1);
        Controls.Add(layout);

        _timer = new System.Windows.Forms.Timer { Interval = 150 };
        _timer.Tick += (_, _) => Poll();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int wsExNoActivate = 0x08000000;
            const int wsExToolWindow = 0x00000080;
            var cp = base.CreateParams;
            cp.ExStyle |= wsExNoActivate | wsExToolWindow;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _hotkeyRegistered = RegisterHotKey(Handle, HotkeyId, 0, VkF9);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (_hotkeyRegistered)
        {
            UnregisterHotKey(Handle, HotkeyId);
            _hotkeyRegistered = false;
        }
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && m.WParam.ToInt64() == HotkeyId)
        {
            TriggerRerecord();
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Reposition();
        _timer.Start();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        base.OnFormClosed(e);
    }

    private void Reposition()
    {
        var screen = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        var x = screen.Right - Width - 12;
        var y = screen.Top + 12;
        try
        {
            if (!_process.HasExited && _process.MainWindowHandle != IntPtr.Zero &&
                GetWindowRect(_process.MainWindowHandle, out var rect))
            {
                var width = rect.Right - rect.Left;
                var height = rect.Bottom - rect.Top;
                if (width >= 200 && height >= 120)
                {
                    x = rect.Right - Width - 12;
                    y = rect.Top + 12;
                    _positionedToMupen = true;
                }
            }
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        var bounds = Screen.FromPoint(new Point(x + Width / 2, y + Height / 2)).WorkingArea;
        x = Math.Clamp(x, bounds.Left, Math.Max(bounds.Left, bounds.Right - Width));
        y = Math.Clamp(y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - Height));
        Location = new Point(x, y);
    }

    private void TriggerRerecord()
    {
        if (_done || IsDisposed) return;
        if (_session.TargetFrame > 0) return;
        try
        {
            _statusHandled = false;
            _session.RequestTrigger();
            _triggerButton.Enabled = false;
            _statusLabel.ForeColor = Theme.Accent;
            _statusLabel.Text = "Rerecord angefordert – warte auf Frame…";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _triggerButton.Enabled = true;
            _statusLabel.ForeColor = Theme.Bad;
            _statusLabel.Text = "Rerecord-Trigger fehlgeschlagen: " + ex.Message;
        }
    }

    private void Poll()
    {
        try
        {
            if (_process.HasExited)
            {
                Close();
                return;
            }
        }
        catch (InvalidOperationException)
        {
            Close();
            return;
        }

        if (!_positionedToMupen)
        {
            Reposition();
            if (_positionedToMupen) return;
        }

        if (_statusHandled || _done) return;
        var status = _session.ReadStatus();
        if (status is null) return;
        _statusHandled = true;

        if (!status.Success)
        {
            _statusLabel.ForeColor = Theme.Bad;
            _statusLabel.Text = "Rerecord fehlgeschlagen: " + status.Message;
            if (_session.TargetFrame <= 0) _triggerButton.Enabled = true;
            return;
        }

        var backupOk = status.BackupPath.Length > 0 && File.Exists(status.BackupPath);
        var stateOk = status.SavestatePath.Length > 0 && File.Exists(status.SavestatePath);
        if (!backupOk || !stateOk)
        {
            _statusLabel.ForeColor = Theme.Bad;
            _statusLabel.Text = "Rerecord gemeldet, aber Backup oder Savestate fehlt auf der Platte.";
            if (_session.TargetFrame <= 0) _triggerButton.Enabled = true;
            return;
        }

        _done = true;
        _triggerButton.Visible = false;
        _statusLabel.ForeColor = Theme.Good;
        _statusLabel.Text =
            $"Bereit ab Frame {status.Frame} – vorherige Frames erhalten, Backup & Savestate gespeichert!";
        Text = "MupenManager – Rerecord bereit";
    }
}
