namespace MupenManager.UI;

/// <summary>Small modal single-line text prompt used by new folder and rename.</summary>
public sealed class InputPrompt : Form
{
    private readonly TextBox _box;
    private readonly Button _ok;

    public string Value => _box.Text;

    public InputPrompt(string title, string prompt, string initial, string okText = "OK")
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = new Font("Segoe UI", 9.5f);
        ClientSize = new Size(430, 148);

        var label = Theme.Label(prompt, Theme.Muted, size: 9f);
        label.Location = new Point(16, 14);
        label.MaximumSize = new Size(398, 0);

        _box = new TextBox
        {
            Text = initial,
            Location = new Point(16, 48),
            Width = 398,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 10f),
        };
        _box.SelectAll();

        _ok = Theme.Button(okText, primary: true);
        _ok.Location = new Point(252, 98);
        _ok.DialogResult = DialogResult.OK;
        var cancel = Theme.Button("Cancel");
        cancel.Location = new Point(346, 98);
        cancel.DialogResult = DialogResult.Cancel;

        Controls.Add(label);
        Controls.Add(_box);
        Controls.Add(_ok);
        Controls.Add(cancel);
        AcceptButton = _ok;
        CancelButton = cancel;
        Shown += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }

    public static string? Show(Form owner, string title, string prompt, string initial, string okText = "OK")
    {
        using var dialog = new InputPrompt(title, prompt, initial, okText);
        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Value : null;
    }
}
