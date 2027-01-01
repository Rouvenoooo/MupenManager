using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private Control BuildInstancesPage()
    {
        var (page, toolbar, body) = MakePage();

        var list = Theme.List();
        list.Name = "instancesList";
        list.MultiSelect = false;
        list.Dock = DockStyle.Fill;
        AddColumn(list, "Label", 130);
        AddColumn(list, "ROM", 270);
        AddColumn(list, "Lua", 220);

        var running = Theme.List();
        running.Name = "instancesRunningList";
        running.MultiSelect = false;
        running.Dock = DockStyle.Fill;
        AddColumn(running, "PID", 70);
        AddColumn(running, "Window title", 420);

        var status = Theme.Label("", Theme.Muted, size: 8.5f);
        status.Name = "instancesStatus";
        status.AutoSize = false;
        status.Dock = DockStyle.Fill;
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.AutoEllipsis = true;

        static TextBox MakeBox(string name) => new()
        {
            Name = name,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9.5f),
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 3, 0, 3),
        };

        var labelBox = MakeBox("instanceLabel");
        var romBox = MakeBox("instanceRom");
        var luaBox = MakeBox("instanceLua");

        var labelCaption = Theme.Label("Label", Theme.Muted, size: 8.5f);
        labelCaption.Dock = DockStyle.Fill;
        labelCaption.TextAlign = ContentAlignment.MiddleLeft;
        var romCaption = Theme.Label("ROM", Theme.Muted, size: 8.5f);
        romCaption.Dock = DockStyle.Fill;
        romCaption.TextAlign = ContentAlignment.MiddleLeft;
        var luaCaption = Theme.Label("Lua scripts", Theme.Muted, size: 8.5f);
        luaCaption.Dock = DockStyle.Fill;
        luaCaption.TextAlign = ContentAlignment.MiddleLeft;

        var browseRom = Theme.Button("Browse ROM…");
        browseRom.Name = "instanceBrowseRom";
        browseRom.Dock = DockStyle.Fill;
        browseRom.Margin = new Padding(4, 3, 0, 3);

        var browseLua = Theme.Button("Add Lua…");
        browseLua.Name = "instanceBrowseLua";
        browseLua.Dock = DockStyle.Fill;
        browseLua.Margin = new Padding(4, 3, 0, 3);

        static Control PathRow(Control box, Control button)
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Theme.Bg,
                Margin = Padding.Empty,
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
            row.Controls.Add(box, 0, 0);
            row.Controls.Add(button, 1, 0);
            return row;
        }

        var editor = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
            Padding = new Padding(0, 8, 0, 0),
        };
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        editor.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));
        editor.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3f));
        editor.RowStyles.Add(new RowStyle(SizeType.Percent, 33.4f));
        editor.Controls.Add(labelCaption, 0, 0);
        editor.Controls.Add(labelBox, 1, 0);
        editor.Controls.Add(romCaption, 0, 1);
        editor.Controls.Add(PathRow(romBox, browseRom), 1, 1);
        editor.Controls.Add(luaCaption, 0, 2);
        editor.Controls.Add(PathRow(luaBox, browseLua), 1, 2);

        var leftTitle = Theme.Label("Saved instances", Theme.Text, bold: true, size: 9.5f);
        leftTitle.Dock = DockStyle.Fill;
        leftTitle.TextAlign = ContentAlignment.MiddleLeft;
        var rightTitle = Theme.Label("Running Mupen windows", Theme.Text, bold: true, size: 9.5f);
        rightTitle.Dock = DockStyle.Fill;
        rightTitle.TextAlign = ContentAlignment.MiddleLeft;

        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 8, 0),
        };
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        left.Controls.Add(leftTitle, 0, 0);
        left.Controls.Add(list, 0, 1);
        left.Controls.Add(editor, 0, 2);

        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Theme.Bg,
            Margin = new Padding(8, 0, 0, 0),
        };
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        right.Controls.Add(rightTitle, 0, 0);
        right.Controls.Add(running, 0, 1);
        right.Controls.Add(status, 0, 2);

        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.Controls.Add(left, 0, 0);
        split.Controls.Add(right, 1, 0);
        body.Controls.Add(split);

        var timer = new System.Windows.Forms.Timer { Interval = 2000 };
        timer.Tick += (_, _) => RefreshRunning(announce: false);
        page.Disposed += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
        };

        void SetInst(string text, bool bad = false)
        {
            if (status.IsDisposed) return;
            status.Text = text;
            status.ForeColor = bad ? Theme.Bad : Theme.Muted;
            SetStatus("Instances: " + text, bad ? Theme.Bad : null);
        }

        MultiInstanceSpec? SelectedSpec()
        {
            if (list.SelectedItems.Count == 0) return null;
            return list.SelectedItems[0].Tag as MultiInstanceSpec;
        }

        void LoadEditor()
        {
            var spec = SelectedSpec();
            if (spec is null)
            {
                labelBox.Text = "";
                romBox.Text = "";
                luaBox.Text = "";
                return;
            }
            labelBox.Text = spec.Label;
            romBox.Text = spec.RomPath;
            luaBox.Text = spec.LuaPath;
        }

        void FillInstances(MultiInstanceSpec? select = null)
        {
            if (list.IsDisposed) return;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var spec in _cfg.MultiInstances)
            {
                var item = new ListViewItem(spec.Label) { Tag = spec };
                item.SubItems.Add(spec.RomPath);
                item.SubItems.Add(spec.LuaPath);
                list.Items.Add(item);
                if (ReferenceEquals(spec, select)) item.Selected = true;
            }
            list.EndUpdate();
            if (list.SelectedItems.Count == 0 && list.Items.Count > 0)
                list.Items[0].Selected = true;
            LoadEditor();
        }

        bool ApplyEditor(MultiInstanceSpec? spec)
        {
            if (spec is null)
            {
                SetInst("Select or add a saved instance first.", bad: true);
                return false;
            }
            var rom = romBox.Text.Trim();
            if (rom.Length == 0 || !File.Exists(rom))
            {
                SetInst("ROM not found: " + (rom.Length == 0 ? "(empty)" : rom), bad: true);
                return false;
            }
            var label = labelBox.Text.Trim();
            if (label.Length == 0) label = Path.GetFileNameWithoutExtension(rom);
            spec.Label = label;
            spec.RomPath = Path.GetFullPath(rom);
            spec.LuaPath = luaBox.Text.Trim();
            try
            {
                _cfg.Save(_root);
            }
            catch (Exception ex)
            {
                SetInst("Saving instance failed: " + ex.Message, bad: true);
                return false;
            }
            foreach (ListViewItem item in list.Items)
            {
                if (!ReferenceEquals(item.Tag, spec)) continue;
                item.Text = spec.Label;
                item.SubItems[1].Text = spec.RomPath;
                item.SubItems[2].Text = spec.LuaPath;
                break;
            }
            romBox.Text = spec.RomPath;
            labelBox.Text = spec.Label;
            return true;
        }

        void RefreshRunning(bool announce)
        {
            if (running.IsDisposed) return;
            var found = MupenWindows.Enumerate();
            running.BeginUpdate();
            running.Items.Clear();
            foreach (var item in found)
            {
                var row = new ListViewItem(item.Pid.ToString()) { Tag = item };
                row.SubItems.Add(item.Title.Length > 0 ? item.Title : "(no window)");
                running.Items.Add(row);
            }
            running.EndUpdate();
            if (announce)
                SetInst(found.Count == 0 ? "No running Mupen64 instances." : $"{found.Count} running Mupen64 instance(s).");
        }

        void LaunchSpec(MultiInstanceSpec spec)
        {
            try
            {
                var result = MupenMultiLauncher.Launch(_root, _cfg, spec);
                var lua = result.LuaArgument.Length > 0 ? result.LuaArgument : "(no Lua)";
                SetInst($"Launched {result.Label} - PID {result.Pid} - Lua {lua}");
                RefreshRunning(announce: false);
            }
            catch (Exception ex)
            {
                SetInst("Launch failed: " + ex.Message, bad: true);
            }
        }

        void AddInstance()
        {
            var spec = new MultiInstanceSpec { Label = "Instance " + (_cfg.MultiInstances.Count + 1) };
            _cfg.MultiInstances.Add(spec);
            try { _cfg.Save(_root); }
            catch (Exception ex)
            {
                SetInst("Saving instance failed: " + ex.Message, bad: true);
                return;
            }
            FillInstances(spec);
            SetInst("Added " + spec.Label + ". Enter a ROM and Lua scripts.");
        }

        void SaveInstance()
        {
            var spec = SelectedSpec();
            if (spec is null) { SetInst("Select or add a saved instance first.", bad: true); return; }
            if (ApplyEditor(spec)) SetInst("Saved " + spec.Label + ".");
        }

        void DeleteInstance()
        {
            var spec = SelectedSpec();
            if (spec is null) { SetInst("Select a saved instance first.", bad: true); return; }
            var confirm = MessageBox.Show(
                this,
                $"Delete saved instance \"{spec.Label}\"? The ROM and Lua files are not touched.",
                "Delete instance",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;
            _cfg.MultiInstances.Remove(spec);
            try { _cfg.Save(_root); }
            catch (Exception ex)
            {
                SetInst("Saving instances failed: " + ex.Message, bad: true);
                return;
            }
            FillInstances();
            SetInst("Deleted " + spec.Label + ".");
        }

        void LaunchSelected()
        {
            var spec = SelectedSpec();
            if (!ApplyEditor(spec)) return;
            LaunchSpec(spec!);
        }

        void LaunchAll()
        {
            var current = SelectedSpec();
            if (current is not null && !ApplyEditor(current)) return;
            if (_cfg.MultiInstances.Count == 0)
            {
                SetInst("No saved instances. Add one first.", bad: true);
                return;
            }
            var launched = 0;
            var errors = new List<string>();
            foreach (var spec in _cfg.MultiInstances)
            {
                if (string.IsNullOrWhiteSpace(spec.RomPath) || !File.Exists(spec.RomPath))
                {
                    errors.Add((spec.Label.Length > 0 ? spec.Label : "(unnamed)") + ": ROM not found");
                    continue;
                }
                try
                {
                    MupenMultiLauncher.Launch(_root, _cfg, spec);
                    launched++;
                }
                catch (Exception ex)
                {
                    errors.Add((spec.Label.Length > 0 ? spec.Label : "(unnamed)") + ": " + ex.Message);
                }
            }
            RefreshRunning(announce: false);
            SetInst(errors.Count == 0
                ? $"Launched {launched} instance(s)."
                : $"Launched {launched} instance(s), {errors.Count} error(s): " + string.Join("; ", errors),
                errors.Count > 0);
        }

        RunningMupen? SelectedRunning()
        {
            if (running.SelectedItems.Count == 0) return null;
            return running.SelectedItems[0].Tag as RunningMupen;
        }

        void FocusSelected()
        {
            var item = SelectedRunning();
            if (item is null) { SetInst("Select a running window first.", bad: true); return; }
            if (MupenWindows.Focus(item.WindowHandle))
                SetInst($"Focused PID {item.Pid}.");
            else
                SetInst($"Could not focus PID {item.Pid} (window not available).", bad: true);
        }

        void CloseSelected()
        {
            var item = SelectedRunning();
            if (item is null) { SetInst("Select a running window first.", bad: true); return; }
            if (MupenWindows.CloseWindow(item.WindowHandle))
                SetInst($"Close request sent to PID {item.Pid}.");
            else
                SetInst($"Could not close PID {item.Pid} (window not available).", bad: true);
            RefreshRunning(announce: false);
        }

        void Arrange(WindowLayoutMode mode, string name)
        {
            var handles = MupenWindows.Enumerate()
                .Where(m => m.WindowHandle != IntPtr.Zero)
                .Select(m => m.WindowHandle)
                .ToList();
            if (handles.Count == 0)
            {
                SetInst("No running Mupen windows to arrange.", bad: true);
                return;
            }
            var applied = MupenWindows.Arrange(handles, mode);
            RefreshRunning(announce: false);
            SetInst($"{name}: placed {applied} of {handles.Count} window(s).", applied == 0);
        }

        Button AddTool(string text, string name, Action action, bool primary = false)
        {
            var button = Theme.Button(text, primary: primary, onClick: (_, _) => action());
            button.Name = name;
            toolbar.Controls.Add(button);
            return button;
        }

        AddTool("Add", "instancesAdd", AddInstance);
        AddTool("Save", "instancesSave", SaveInstance);
        AddTool("Delete", "instancesDelete", DeleteInstance);
        AddTool("Launch", "instancesLaunch", LaunchSelected, primary: true);
        AddTool("Launch all", "instancesLaunchAll", LaunchAll, primary: true);
        AddTool("Refresh", "instancesRefreshRunning", () => RefreshRunning(announce: true));
        AddTool("Focus window", "instancesFocus", FocusSelected);
        AddTool("Close window", "instancesClose", CloseSelected);
        AddTool("Grid", "instancesLayoutGrid", () => Arrange(WindowLayoutMode.Grid, "Grid"));
        AddTool("Side by side", "instancesLayoutSide", () => Arrange(WindowLayoutMode.SideBySide, "Side by side"));
        AddTool("Stacked", "instancesLayoutStacked", () => Arrange(WindowLayoutMode.Stacked, "Stacked"));
        AddTool("Cascade", "instancesLayoutCascade", () => Arrange(WindowLayoutMode.Cascade, "Cascade"));

        list.SelectedIndexChanged += (_, _) => LoadEditor();
        running.SelectedIndexChanged += (_, _) =>
        {
            var item = SelectedRunning();
            if (item is not null) SetInst($"Selected PID {item.Pid}: {item.Title}");
        };

        browseRom.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Select ROM",
                Filter = "N64 ROMs (*.z64;*.n64;*.v64)|*.z64;*.n64;*.v64|All files (*.*)|*.*",
                CheckFileExists = true,
            };
            var start = romBox.Text.Trim();
            if (start.Length > 0 && Directory.Exists(Path.GetDirectoryName(start)))
                dialog.InitialDirectory = Path.GetDirectoryName(start);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            romBox.Text = dialog.FileName;
            if (labelBox.Text.Trim().Length == 0)
                labelBox.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
        };

        browseLua.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Select Lua scripts",
                Filter = "Lua scripts (*.lua)|*.lua|All files (*.*)|*.*",
                Multiselect = true,
                CheckFileExists = true,
                InitialDirectory = Directory.Exists(FolderLayout.LuasDir(_root)) ? FolderLayout.LuasDir(_root) : _root,
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var current = luaBox.Text.Trim().TrimEnd(';');
            var added = string.Join(";", dialog.FileNames);
            luaBox.Text = current.Length == 0 ? added : current + ";" + added;
        };

        FillInstances();
        RefreshRunning(announce: false);
        timer.Start();
        return page;
    }
}
