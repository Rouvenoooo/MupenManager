using System.Windows.Forms;

namespace MupenManager.UI;

/// <summary>
/// Read-only text box that turns the next key press into a hotkey binding.
/// Backspace clears the binding; modifier-only presses are ignored.
/// </summary>
public sealed class HotkeyCaptureBox : TextBox
{
    public event Action<int, Keys>? HotkeyCaptured;

    public HotkeyCaptureBox()
    {
        ReadOnly = true;
        ShortcutsEnabled = false;
        TabStop = true;
        BackColor = Theme.PanelAlt;
        ForeColor = Theme.Text;
        BorderStyle = BorderStyle.FixedSingle;
        Font = new Font("Consolas", 9.5f);
        TextAlign = HorizontalAlignment.Left;
    }

    protected override bool IsInputKey(Keys keyData) => true;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var key = e.KeyCode & Keys.KeyCode;
        var modifiers = e.Modifiers & (Keys.Control | Keys.Shift | Keys.Alt);
        e.Handled = true;
        e.SuppressKeyPress = true;

        if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)
            return;
        if (key == Keys.Escape && modifiers == Keys.None)
            return;
        if (key == Keys.Back && modifiers == Keys.None)
        {
            HotkeyCaptured?.Invoke(0, Keys.None);
            return;
        }
        if (key == Keys.None) return;
        HotkeyCaptured?.Invoke((int)key, modifiers);
    }
}
