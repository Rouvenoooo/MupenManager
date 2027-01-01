using System.Diagnostics;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private string _explorerDir = "";
    private readonly List<string> _explorerClipboard = new();
    private bool _explorerCut;

    private Control BuildExplorerPage()
    {
        var (page, toolbar, body) = MakePage();
        if (_explorerDir.Length == 0 || !Directory.Exists(_explorerDir) || !FileExplorer.IsInsideRoot(_root, _explorerDir))
            _explorerDir = FileExplorer.NormalizeRoot(_root);

        var pathBox = new TextBox
        {
            Name = "explorerPath",
            Text = FileExplorer.DisplayPath(_root, _explorerDir),
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9.5f),
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 6, 4),
        };
        var pathLabel = Theme.Label("Path", Theme.Muted, size: 8.5f);
        pathLabel.Dock = DockStyle.Left;
        pathLabel.AutoSize = false;
        pathLabel.Width = 44;
        pathLabel.TextAlign = ContentAlignment.MiddleLeft;

        var goButton = Theme.Button("Go", primary: false);
        goButton.Name = "explorerGo";
        goButton.Dock = DockStyle.Right;
        goButton.Margin = new Padding(0, 2, 0, 2);

        var pathRow = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = Theme.Bg, Padding = new Padding(0, 0, 0, 4) };
        var pathLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        pathLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 46));
        pathLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));
        pathLayout.Controls.Add(pathLabel, 0, 0);
        pathLayout.Controls.Add(pathBox, 1, 0);
        pathLayout.Controls.Add(goButton, 2, 0);
        pathRow.Controls.Add(pathLayout);

        var list = Theme.List();
        list.Name = "explorerList";
        list.MultiSelect = true;
        list.Dock = DockStyle.Fill;
        AddColumn(list, "Name", 360);
        AddColumn(list, "Type", 90);
        AddColumn(list, "Size", 100);
        AddColumn(list, "Modified", 150);

        var status = Theme.Label("", Theme.Muted, size: 8.5f);
        status.Name = "explorerStatus";
        status.AutoSize = false;
        status.Dock = DockStyle.Bottom;
        status.Height = 24;
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.AutoEllipsis = true;
        status.Padding = new Padding(2, 0, 0, 0);

        void SetExplorerStatus(string text, bool bad = false)
        {
            if (status.IsDisposed) return;
            status.Text = text;
            status.ForeColor = bad ? Theme.Bad : Theme.Muted;
            SetStatus("Files: " + text, bad ? Theme.Bad : null);
        }

        void FillList()
        {
            if (list.IsDisposed) return;
            if (!Directory.Exists(_explorerDir) || !FileExplorer.IsInsideRoot(_root, _explorerDir))
                _explorerDir = FileExplorer.NormalizeRoot(_root);
            var entries = FileExplorer.List(_root, _explorerDir);
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var entry in entries)
            {
                var item = new ListViewItem(entry.IsDirectory ? entry.Name + Path.DirectorySeparatorChar : entry.Name) { Tag = entry };
                item.SubItems.Add(entry.IsDirectory ? "Folder" : FileKind(entry.Name));
                item.SubItems.Add(entry.IsDirectory ? "" : FormatSize(entry.Size));
                item.SubItems.Add(entry.Modified.ToString("yyyy-MM-dd HH:mm"));
                list.Items.Add(item);
            }
            list.EndUpdate();
            if (!pathBox.IsDisposed) pathBox.Text = FileExplorer.DisplayPath(_root, _explorerDir);
            var selected = list.SelectedItems.Count;
            SetExplorerStatus($"{entries.Count} item(s)  |  .\\{FileExplorer.DisplayPath(_root, _explorerDir).Replace("/", "\\")}" +
                              (selected > 0 ? $"  |  {selected} selected" : "") +
                              (_explorerClipboard.Count > 0 ? $"  |  clipboard: {_explorerClipboard.Count} ({(_explorerCut ? "cut" : "copy")})" : ""));
        }

        void Navigate(string pathText)
        {
            var resolved = FileExplorer.Resolve(_root, pathText);
            if (resolved is null)
            {
                SetExplorerStatus("Path is outside the manager root: " + pathText, bad: true);
                return;
            }
            if (!Directory.Exists(resolved))
            {
                SetExplorerStatus("Folder not found: " + pathText, bad: true);
                return;
            }
            _explorerDir = resolved;
            FillList();
        }

        string[] SelectedPaths() => list.SelectedItems.Cast<ListViewItem>()
            .Select(i => (i.Tag as ExplorerEntry)?.FullPath)
            .Where(p => !string.IsNullOrEmpty(p))
            .Select(p => p!)
            .ToArray();

        void CopySelected(bool cut)
        {
            var sel = SelectedPaths();
            if (sel.Length == 0)
            {
                SetExplorerStatus("Select one or more items first.", bad: true);
                return;
            }
            _explorerClipboard.Clear();
            _explorerClipboard.AddRange(sel);
            _explorerCut = cut;
            FillList();
            SetExplorerStatus($"{(cut ? "Cut" : "Copied")} {sel.Length} item(s).");
        }

        void PasteClipboard()
        {
            if (_explorerClipboard.Count == 0)
            {
                SetExplorerStatus("Clipboard is empty.", bad: true);
                return;
            }
            var result = FileExplorer.Copy(_root, _explorerClipboard, _explorerDir, _explorerCut);
            if (_explorerCut && result.Errors.Count == 0) _explorerClipboard.Clear();
            FillList();
            var text = _explorerCut ? "Moved " : "Pasted ";
            SetExplorerStatus(result.Errors.Count == 0
                ? $"{text}{result.Paths.Count} item(s)."
                : $"{text}{result.Paths.Count} item(s), {result.Errors.Count} error(s): " + string.Join("; ", result.Errors), result.Errors.Count > 0);
        }

        void DuplicateSelected()
        {
            var sel = SelectedPaths();
            if (sel.Length == 0)
            {
                SetExplorerStatus("Select one or more items first.", bad: true);
                return;
            }
            var result = FileExplorer.Duplicate(_root, sel);
            FillList();
            SetExplorerStatus(result.Errors.Count == 0
                ? $"Duplicated {result.Paths.Count} item(s)."
                : $"Duplicated {result.Paths.Count} item(s), {result.Errors.Count} error(s): " + string.Join("; ", result.Errors), result.Errors.Count > 0);
        }

        void DeleteSelected()
        {
            var sel = SelectedPaths();
            if (sel.Length == 0)
            {
                SetExplorerStatus("Select one or more items first.", bad: true);
                return;
            }
            var confirm = MessageBox.Show(
                this,
                $"Move {sel.Length} item(s) to Backups\\Deleted?\n\n" + string.Join("\n", sel.Select(Path.GetFileName)),
                "Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;
            var moved = 0;
            var errors = new List<string>();
            foreach (var path in sel)
            {
                if (FileExplorer.TryDelete(_root, path, out _, out var error)) moved++;
                else errors.Add(Path.GetFileName(path) + ": " + error);
            }
            FillList();
            SetExplorerStatus(errors.Count == 0
                ? $"Moved {moved} item(s) to Backups\\Deleted."
                : $"Moved {moved} item(s), {errors.Count} error(s): " + string.Join("; ", errors), errors.Count > 0);
        }

        void RenameSelected()
        {
            var sel = SelectedPaths();
            if (sel.Length != 1)
            {
                SetExplorerStatus("Select exactly one item to rename.", bad: true);
                return;
            }
            var currentName = Path.GetFileName(sel[0]);
            var input = InputPrompt.Show(this, "Rename", "New name:", currentName, "Rename");
            if (input is null) return;
            if (input.Trim() == currentName) return;
            if (FileExplorer.TryRename(_root, sel[0], input, out var renamed, out var error))
            {
                FillList();
                SetExplorerStatus("Renamed to " + Path.GetFileName(renamed) + ".");
            }
            else
            {
                SetExplorerStatus("Rename failed: " + error, bad: true);
            }
        }

        void NewFolder()
        {
            var input = InputPrompt.Show(this, "New folder", "Folder name:", "", "Create");
            if (string.IsNullOrWhiteSpace(input)) return;
            if (FileExplorer.TryCreateFolder(_root, _explorerDir, input, out var created, out var error))
            {
                FillList();
                SetExplorerStatus("Created " + Path.GetFileName(created) + "\\.");
            }
            else
            {
                SetExplorerStatus("New folder failed: " + error, bad: true);
            }
        }

        void OpenSelected()
        {
            var sel = SelectedPaths();
            if (sel.Length == 0) return;
            var target = sel[0];
            try
            {
                if (Directory.Exists(target))
                {
                    Navigate(target);
                }
                else if (File.Exists(target))
                {
                    Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                SetExplorerStatus("Open failed: " + ex.Message, bad: true);
            }
        }

        void Up()
        {
            if (FileExplorer.IsRoot(_root, _explorerDir)) return;
            var parent = Directory.GetParent(_explorerDir);
            if (parent is null || !FileExplorer.IsInsideRoot(_root, parent.FullName))
                _explorerDir = FileExplorer.NormalizeRoot(_root);
            else
                _explorerDir = Path.GetFullPath(parent.FullName);
            FillList();
        }

        Button AddToolButton(string text, string name, Action action, bool primary = false)
        {
            var button = Theme.Button(text, primary: primary, onClick: (_, _) => action());
            button.Name = name;
            toolbar.Controls.Add(button);
            return button;
        }

        AddToolButton("Up", "explorerUp", Up);
        AddToolButton("Refresh", "explorerRefresh", FillList);
        AddToolButton("New folder", "explorerNewFolder", NewFolder);
        AddToolButton("Copy", "explorerCopy", () => CopySelected(cut: false));
        AddToolButton("Cut", "explorerCut", () => CopySelected(cut: true));
        AddToolButton("Paste", "explorerPaste", PasteClipboard);
        AddToolButton("Duplicate", "explorerDuplicate", DuplicateSelected);
        AddToolButton("Rename", "explorerRename", RenameSelected);
        AddToolButton("Delete", "explorerDelete", DeleteSelected);
        AddToolButton("Open in Explorer", "explorerOpenFolder", () =>
        {
            try { OpenFolder(_explorerDir); }
            catch (Exception ex) { SetExplorerStatus("Open in Explorer failed: " + ex.Message, bad: true); }
        });

        goButton.Click += (_, _) => Navigate(pathBox.Text.Trim());
        pathBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                Navigate(pathBox.Text.Trim());
            }
        };
        list.DoubleClick += (_, _) => OpenSelected();
        list.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.C) { e.Handled = true; e.SuppressKeyPress = true; CopySelected(cut: false); }
            else if (e.Control && e.KeyCode == Keys.X) { e.Handled = true; e.SuppressKeyPress = true; CopySelected(cut: true); }
            else if (e.Control && e.KeyCode == Keys.V) { e.Handled = true; e.SuppressKeyPress = true; PasteClipboard(); }
            else if (e.Control && e.KeyCode == Keys.D) { e.Handled = true; e.SuppressKeyPress = true; DuplicateSelected(); }
            else if (e.KeyCode == Keys.Delete) { e.Handled = true; e.SuppressKeyPress = true; DeleteSelected(); }
            else if (e.KeyCode == Keys.F2) { e.Handled = true; e.SuppressKeyPress = true; RenameSelected(); }
            else if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; OpenSelected(); }
            else if (e.KeyCode == Keys.Back) { e.Handled = true; e.SuppressKeyPress = true; Up(); }
        };

        body.Controls.Add(list);
        body.Controls.Add(status);
        body.Controls.Add(pathRow);
        FillList();
        return page;
    }

    private static string FileKind(string name)
    {
        var ext = Path.GetExtension(name);
        return ext.Length > 1 ? ext[1..].ToUpperInvariant() + " file" : "File";
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return bytes + " B";
        if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
        if (bytes < 1024L * 1024 * 1024) return (bytes / (1024.0 * 1024)).ToString("0.0") + " MB";
        return (bytes / (1024.0 * 1024 * 1024)).ToString("0.00") + " GB";
    }
}
