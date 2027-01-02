using System.Globalization;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private Control BuildInputEditorPage()
    {
        var (page, toolbar, body) = MakePage();
        var moviesDir = MovieStateStore.MoviesDir(_root);
        Directory.CreateDirectory(moviesDir);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var top = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Margin = new Padding(0, 0, 0, 8) };
        var pathBox = new TextBox
        {
            ReadOnly = true,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9f),
            Dock = DockStyle.Top,
            Height = 26,
            Text = "",
        };
        pathBox.Name = "inputEditorPath";
        var infoLabel = Theme.Label("No movie loaded — open a .m64 to edit its input frames.", Theme.Muted, size: 8.5f);
        infoLabel.Name = "inputEditorInfo";
        infoLabel.Dock = DockStyle.Bottom;
        infoLabel.Height = 24;
        infoLabel.AutoSize = false;
        infoLabel.TextAlign = ContentAlignment.MiddleLeft;
        infoLabel.AutoEllipsis = true;
        top.Controls.Add(infoLabel);
        top.Controls.Add(pathBox);

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            VirtualMode = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AllowUserToOrderColumns = false,
            RowHeadersVisible = false,
            MultiSelect = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            BackgroundColor = Theme.PanelAlt,
            GridColor = Theme.Border,
            BorderStyle = BorderStyle.FixedSingle,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            EnableHeadersVisualStyles = false,
            ColumnHeadersHeight = 28,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            RowTemplate = { Height = 22 },
            ShowCellErrors = true,
            ShowRowErrors = false,
            ShowEditingIcon = false,
            Margin = Padding.Empty,
            Enabled = false,
        };
        grid.Name = "inputEditorGrid";

        var cellFont = new Font("Consolas", 9f);
        grid.DefaultCellStyle.BackColor = Theme.PanelAlt;
        grid.DefaultCellStyle.ForeColor = Theme.Text;
        grid.DefaultCellStyle.SelectionBackColor = Theme.AccentDim;
        grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
        grid.DefaultCellStyle.Font = cellFont;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.Blend(Theme.PanelAlt, Theme.Bg, 0.35f);
        grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Rail;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Rail;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Text;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        var frameColumn = new DataGridViewTextBoxColumn
        {
            HeaderText = "Frame #",
            Name = "frameNumber",
            ReadOnly = true,
            Width = 66,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight },
        };
        var stickXColumn = new DataGridViewTextBoxColumn
        {
            HeaderText = "Stick X",
            Name = "stickX",
            Width = 64,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight },
        };
        var stickYColumn = new DataGridViewTextBoxColumn
        {
            HeaderText = "Stick Y",
            Name = "stickY",
            Width = 64,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight },
        };
        grid.Columns.Add(frameColumn);
        grid.Columns.Add(stickXColumn);
        grid.Columns.Add(stickYColumn);
        for (var i = 0; i < MovieInputEditor.ButtonNames.Length; i++)
        {
            grid.Columns.Add(new DataGridViewCheckBoxColumn
            {
                HeaderText = MovieInputEditor.ButtonNames[i],
                Name = "button" + i,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 40,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                ValueType = typeof(bool),
            });
        }

        var hint = Theme.Label(
            "Frames start at byte 0x400, 4 bytes each: byte 0 buttons (0x80 A, 0x40 B, 0x20 Z, 0x10 Start, " +
            "0x08 D-Up, 0x04 D-Down, 0x02 D-Left, 0x01 D-Right), byte 1 extra buttons (0x20 L, 0x10 R, " +
            "0x08 C-Up, 0x04 C-Down, 0x02 C-Left, 0x01 C-Right), byte 2 Stick X (-128..127), byte 3 Stick Y " +
            "(-128..127). Double-click or press Space to edit a cell. Insert adds neutral frames before the " +
            "selected row, Delete removes the selected rows. Saving writes a new .m64 and updates " +
            "0x18 = frame count and 0x0C = frame count * 2 (VI frames).",
            Theme.Muted, size: 8.5f);
        hint.Name = "inputEditorHint";
        hint.AutoSize = true;
        hint.MaximumSize = new Size(860, 0);
        hint.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        hint.TextAlign = ContentAlignment.MiddleLeft;
        hint.Padding = new Padding(0, 4, 0, 2);
        hint.Margin = new Padding(0, 4, 0, 0);
        layout.Resize += (_, _) =>
        {
            if (hint.IsDisposed) return;
            var width = Math.Max(240, layout.ClientSize.Width - 4);
            if (hint.MaximumSize.Width != width)
            {
                hint.MaximumSize = new Size(width, 0);
                layout.PerformLayout();
            }
        };

        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(grid, 0, 1);
        layout.Controls.Add(hint, 0, 2);
        body.Controls.Add(layout);

        string sourcePath = "";
        byte[]? sourceHeader = null;
        var frames = new List<M64InputFrame>();
        var dirty = false;
        var syncing = false;
        var lastInsertCount = 1;

        void SetDirty(bool value)
        {
            dirty = value;
            if (sourcePath.Length == 0)
            {
                infoLabel.ForeColor = Theme.Muted;
                return;
            }
            infoLabel.ForeColor = dirty ? Theme.Accent : Theme.Muted;
        }

        void RefreshInfo()
        {
            if (sourcePath.Length == 0)
            {
                infoLabel.Text = "No movie loaded — open a .m64 to edit its input frames.";
                infoLabel.ForeColor = Theme.Muted;
                return;
            }
            if (!MovieHeaderEditor.TryRead(sourcePath, out var header, out _) || header is null)
            {
                infoLabel.Text = $"{Path.GetFileName(sourcePath)} — {frames.Count:N0} frame(s)" +
                                 (dirty ? "  |  modified, not saved" : "");
                infoLabel.ForeColor = dirty ? Theme.Accent : Theme.Muted;
                return;
            }
            infoLabel.Text =
                $"{Path.GetFileName(sourcePath)} — {frames.Count:N0} frames, {frames.Count * 4L:N0} input bytes  |  " +
                $"Header 0x18: {header.HeaderFrameCount:N0}, 0x0C (VI): {header.ViFrames:N0}, " +
                $"rerecords: {header.RerecordCount:N0}" + (dirty ? "  |  modified, not saved" : "");
            infoLabel.ForeColor = dirty ? Theme.Accent : Theme.Muted;
        }

        void RefreshGrid(int selectRow = -1)
        {
            syncing = true;
            try
            {
                grid.RowCount = frames.Count;
                grid.Invalidate();
                grid.Enabled = sourcePath.Length > 0;
                if (frames.Count > 0)
                {
                    var row = Math.Clamp(selectRow < 0 ? 0 : selectRow, 0, frames.Count - 1);
                    grid.CurrentCell = grid.Rows[row].Cells[0];
                    grid.ClearSelection();
                    grid.Rows[row].Selected = true;
                }
            }
            finally
            {
                syncing = false;
            }
            RefreshInfo();
        }

        bool ConfirmDiscard()
        {
            if (!dirty) return true;
            return MessageBox.Show(
                this,
                "The current input edits are not saved. Discard them?",
                "Input-Editor",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) == DialogResult.Yes;
        }

        bool LoadFromPath(string path, bool askDiscard)
        {
            if (askDiscard && !ConfirmDiscard()) return false;
            if (!MovieInputEditor.TryLoad(path, out var loaded, out var error) || loaded is null)
            {
                SetStatus("Input-Editor: " + error, Theme.Bad);
                infoLabel.Text = error;
                infoLabel.ForeColor = Theme.Bad;
                return false;
            }
            sourcePath = loaded.Path;
            sourceHeader = loaded.Header;
            frames = new List<M64InputFrame>(loaded.Frames);
            dirty = false;
            pathBox.Text = sourcePath;
            _cfg.InputEditorMovie = sourcePath;
            _cfg.Save(_root);
            RefreshGrid(0);
            SetStatus($"Input-Editor loaded: {Path.GetFileName(sourcePath)} — {frames.Count:N0} frame(s)", Theme.Good);
            return true;
        }

        void OpenFromDialog()
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Open .m64 for frame editing",
                Filter = "Mupen Movies (*.m64)|*.m64|All files (*.*)|*.*",
                InitialDirectory = Directory.Exists(moviesDir) ? moviesDir : _root,
                CheckFileExists = true,
            };
            var current = pathBox.Text.Trim();
            if (current.Length > 0)
            {
                try
                {
                    var dir = Path.GetDirectoryName(Path.GetFullPath(current));
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
                }
                catch (Exception) { }
            }
            if (dlg.ShowDialog(this) == DialogResult.OK) LoadFromPath(dlg.FileName, askDiscard: true);
        }

        int SelectedRowOrEnd()
        {
            if (grid.SelectedRows.Count > 0) return grid.SelectedRows[0].Index;
            if (grid.CurrentCell is not null) return grid.CurrentCell.RowIndex;
            return frames.Count;
        }

        void InsertFrames(int count)
        {
            if (sourcePath.Length == 0) return;
            var at = Math.Clamp(SelectedRowOrEnd(), 0, frames.Count);
            frames = new List<M64InputFrame>(MovieInputEditor.InsertEmpty(frames, at, count));
            lastInsertCount = count;
            SetDirty(true);
            RefreshGrid(at);
            SetStatus($"Inserted {count} empty frame(s) at frame {at + 1}", Theme.Good);
        }

        void DeleteSelected()
        {
            if (sourcePath.Length == 0) return;
            var indices = new HashSet<int>();
            foreach (DataGridViewRow row in grid.SelectedRows)
                if (row.Index >= 0 && row.Index < frames.Count) indices.Add(row.Index);
            if (indices.Count == 0 && grid.CurrentCell is not null &&
                grid.CurrentCell.RowIndex >= 0 && grid.CurrentCell.RowIndex < frames.Count)
                indices.Add(grid.CurrentCell.RowIndex);
            if (indices.Count == 0)
            {
                SetStatus("Input-Editor: select one or more rows first.", Theme.Bad);
                return;
            }
            var first = indices.Min();
            frames = new List<M64InputFrame>(MovieInputEditor.DeleteAt(frames, indices));
            SetDirty(true);
            RefreshGrid(Math.Min(first, Math.Max(0, frames.Count - 1)));
            SetStatus($"Deleted {indices.Count} frame(s) — {frames.Count:N0} frame(s) left", Theme.Good);
        }

        void SaveAsNewMovie()
        {
            if (sourcePath.Length == 0 || sourceHeader is null)
            {
                SetStatus("Input-Editor: open a .m64 first.", Theme.Bad);
                return;
            }
            if (frames.Count > (int.MaxValue - MovieInputEditor.HeaderSize) / MovieInputEditor.FrameSize)
            {
                SetStatus("Input-Editor: frame count is too large for a .m64 file.", Theme.Bad);
                return;
            }
            var dir = Path.GetDirectoryName(sourcePath) ?? moviesDir;
            var stem = Path.GetFileNameWithoutExtension(sourcePath);
            using var dlg = new SaveFileDialog
            {
                Title = "Save edited movie as new .m64",
                Filter = "Mupen Movies (*.m64)|*.m64|All files (*.*)|*.*",
                DefaultExt = "m64",
                AddExtension = true,
                OverwritePrompt = true,
                InitialDirectory = Directory.Exists(dir) ? dir : moviesDir,
                FileName = stem + "_edit.m64",
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var outputPath = dlg.FileName;
            if (!Path.GetExtension(outputPath).Equals(".m64", StringComparison.OrdinalIgnoreCase))
                outputPath += ".m64";
            try
            {
                if (Path.GetFullPath(outputPath).Equals(Path.GetFullPath(sourcePath), StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus("Input-Editor: choose a new file name; the source movie is never overwritten.", Theme.Bad);
                    return;
                }
                if (File.Exists(outputPath))
                    MovieBackupStore.CreateSnapshot(_root, outputPath, "input-editor-overwrite");
                MovieInputEditor.SaveAs(sourcePath, frames, outputPath);
                var savedCount = frames.Count;
                SetStatus(
                    $"Input-Editor saved: {Path.GetFileName(outputPath)} — {savedCount:N0} frames " +
                    $"(0x18 = {savedCount}, 0x0C = {checked(savedCount * 2)})",
                    Theme.Good);
                LoadFromPath(outputPath, askDiscard: false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
                                           or ArgumentException or InvalidOperationException or OverflowException)
            {
                SetStatus("Input-Editor save failed: " + ex.Message, Theme.Bad);
                MessageBox.Show(this, ex.Message, "Input-Editor save failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        var rerecordMenu = new ContextMenuStrip
        {
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 9f),
        };
        var rerecordItem = new ToolStripMenuItem("Ab diesem Frame weiter-rerecorden")
        {
            ForeColor = Theme.Text,
            BackColor = Theme.PanelAlt,
        };
        rerecordMenu.Items.Add(rerecordItem);
        rerecordMenu.Opening += (_, e) =>
        {
            var row = grid.CurrentCell?.RowIndex ?? -1;
            if (row < 0 || row >= frames.Count || sourcePath.Length == 0)
            {
                e.Cancel = true;
                return;
            }
            rerecordItem.Enabled = true;
            rerecordItem.Text = $"Ab diesem Frame weiter-rerecorden (Frame {row + 1})";
        };
        rerecordItem.Click += (_, _) =>
        {
            grid.EndEdit();
            if (sourcePath.Length == 0) return;
            var row = grid.CurrentCell?.RowIndex ?? -1;
            if (row < 0 || row >= frames.Count)
            {
                SetStatus("Input-Editor: select a frame row first.", Theme.Bad);
                return;
            }
            if (dirty)
            {
                SetStatus("Input-Editor: save the edited movie before rerecording from a frame.", Theme.Bad);
                MessageBox.Show(
                    this,
                    "Save the edited movie as a new .m64 first; rerecording starts from the saved file on disk.",
                    "Input-Editor",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }
            TryLaunchRerecordAtFrame(sourcePath, row + 1);
        };
        grid.ContextMenuStrip = rerecordMenu;
        grid.CellMouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.RowIndex >= frames.Count) return;
            grid.CurrentCell = grid.Rows[e.RowIndex].Cells[Math.Max(0, e.ColumnIndex)];
            grid.ClearSelection();
            grid.Rows[e.RowIndex].Selected = true;
        };

        grid.CellValueNeeded += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= frames.Count) return;
            var frame = frames[e.RowIndex];
            if (e.ColumnIndex == 0) e.Value = e.RowIndex + 1;
            else if (e.ColumnIndex == 1) e.Value = frame.StickX;
            else if (e.ColumnIndex == 2) e.Value = frame.StickY;
            else
            {
                var button = e.ColumnIndex - 3;
                if (button >= 0 && button < MovieInputEditor.ButtonNames.Length)
                    e.Value = frame.GetButton(button);
            }
        };

        grid.CellValuePushed += (_, e) =>
        {
            if (syncing || e.RowIndex < 0 || e.RowIndex >= frames.Count) return;
            var frame = frames[e.RowIndex];
            if (e.ColumnIndex == 1 || e.ColumnIndex == 2)
            {
                var text = Convert.ToString(e.Value, CultureInfo.InvariantCulture)?.Trim() ?? "";
                if (!sbyte.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var stick))
                {
                    SetStatus("Input-Editor: stick values must be whole numbers from -128 to 127.", Theme.Bad);
                    grid.InvalidateCell(e.ColumnIndex, e.RowIndex);
                    return;
                }
                frame = e.ColumnIndex == 1 ? frame with { StickX = stick } : frame with { StickY = stick };
            }
            else if (e.ColumnIndex >= 3)
            {
                var button = e.ColumnIndex - 3;
                if (button >= MovieInputEditor.ButtonNames.Length) return;
                var pressed = e.Value is bool b && b;
                frame = frame.WithButton(button, pressed);
            }
            else
            {
                return;
            }
            frames[e.RowIndex] = frame;
            SetDirty(true);
            RefreshInfo();
        };

        grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell)
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };

        grid.CellEndEdit += (_, _) => grid.InvalidateRow(grid.CurrentCell?.RowIndex ?? 0);

        grid.DataError += (_, e) =>
        {
            e.ThrowException = false;
            SetStatus("Input-Editor: invalid value — stick is -128..127, buttons are on/off.", Theme.Bad);
            grid.Invalidate();
        };

        var openButton = Theme.Button("Open .m64…", primary: true, onClick: (_, _) => OpenFromDialog());
        openButton.Name = "inputEditorOpen";
        var saveButton = Theme.Button("Save as new .m64", onClick: (_, _) => SaveAsNewMovie());
        saveButton.Name = "inputEditorSaveAs";
        var insertOne = Theme.Button("+1 empty frame", onClick: (_, _) => InsertFrames(1));
        insertOne.Name = "inputEditorInsert1";
        var insertFive = Theme.Button("+5 empty frames", onClick: (_, _) => InsertFrames(5));
        insertFive.Name = "inputEditorInsert5";
        var deleteButton = Theme.Button("Delete selected", onClick: (_, _) => DeleteSelected());
        deleteButton.Name = "inputEditorDelete";
        var reloadButton = Theme.Button("Reload", onClick: (_, _) =>
        {
            if (sourcePath.Length > 0) LoadFromPath(sourcePath, askDiscard: true);
        });
        reloadButton.Name = "inputEditorReload";

        toolbar.Controls.Add(openButton);
        toolbar.Controls.Add(saveButton);
        toolbar.Controls.Add(insertOne);
        toolbar.Controls.Add(insertFive);
        toolbar.Controls.Add(deleteButton);
        toolbar.Controls.Add(reloadButton);
        toolbar.Controls.Add(Theme.Button("Open movies folder", onClick: (_, _) => OpenFolder(moviesDir)));
        toolbar.Controls.Add(Theme.Button("Open backups folder", onClick: (_, _) => OpenFolder(Path.Combine(_root, FolderLayout.BackupsDirName))));

        var initial = _cfg.InputEditorMovie.Trim();
        if (initial.Length > 0 && File.Exists(initial)) LoadFromPath(initial, askDiscard: false);
        else RefreshGrid();
        return page;
    }
}
