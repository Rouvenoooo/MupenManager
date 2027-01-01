using System.Text;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private Control BuildLibraryPage()
    {
        var (page, toolbar, body) = MakePage();
        if (_selectedGameId.Length == 0 || _library.Find(_selectedGameId) is null)
            _selectedGameId = _cfg.ActiveGameId.Length > 0 && _library.Find(_cfg.ActiveGameId) is not null
                ? _cfg.ActiveGameId
                : _library.Games.FirstOrDefault()?.Id ?? "";

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = true,
            BackColor = Theme.Bg,
            Padding = new Padding(2, 2, 2, 2),
        };

        var cards = new List<GameCard>();
        void SelectCard(GameEntry game)
        {
            if (_selectedGameId == game.Id) return;
            _selectedGameId = game.Id;
            foreach (var c in cards) c.Selected = ReferenceEquals(c.Tag, game);
        }

        void RebuildCards()
        {
            if (flow.IsDisposed) return;
            flow.SuspendLayout();
            cards.Clear();
            while (flow.Controls.Count > 0) flow.Controls[0].Dispose();
            if (_library.Games.Count == 0)
            {
                var hint = new Label
                {
                    Text = "No games yet.\n\nOpen Config, import the repack folder, then scan the ROM folder.",
                    ForeColor = Theme.Muted,
                    BackColor = Theme.Bg,
                    Font = new Font("Segoe UI", 10.5f),
                    AutoSize = false,
                    Size = new Size(560, 120),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Margin = new Padding(8, 24, 0, 0),
                };
                flow.Controls.Add(hint);
                flow.ResumeLayout();
                return;
            }
            var index = 0;
            foreach (var entry in _library.Games)
            {
                var game = entry;
                var card = new GameCard(game, FolderLayout.GameCover(_root, game.Id), index++, game.Id == _cfg.ActiveGameId, game.Id == _selectedGameId) { Tag = game };
                card.Click += (_, _) => SelectCard(game);
                card.DoubleClick += (_, _) => LaunchGame(game);
                cards.Add(card);
                flow.Controls.Add(card);
            }
            flow.ResumeLayout();
        }

        async Task DownloadCoversAsync(bool announce)
        {
            if (_coverBusy)
            {
                if (announce) SetStatus("Cover download is already running.");
                else _coverPending = true;
                return;
            }
            var missing = _library.Games
                .Where(g => g.Id.Length > 0 && !File.Exists(CoverArt.CoverPath(_root, g.Id)))
                .ToList();
            if (missing.Count == 0)
            {
                if (announce) SetStatus(_library.Games.Count == 0 ? "No games in the library." : "Covers: all games have cover art.", _library.Games.Count == 0 ? null : Theme.Good);
                return;
            }

            _coverBusy = true;
            SetStatus($"Covers: applying artwork for {missing.Count} game(s)…");
            var progress = new Progress<CoverResult>(r =>
            {
                if (IsDisposed || _currentId != "library") return;
                var detail = r.Outcome switch
                {
                    CoverOutcome.Local => r.ThumbnailName ?? "local cover",
                    CoverOutcome.Downloaded => "downloaded from " + (r.ThumbnailName ?? "libretro thumbnails"),
                    CoverOutcome.AlreadyPresent => "cover already present",
                    CoverOutcome.NoMatch => "no box art match",
                    CoverOutcome.Failed => "failed: " + (r.Error ?? "unknown error"),
                    _ => r.Outcome.ToString(),
                };
                SetStatus($"Covers: {r.GameName} — {detail}", r.Outcome == CoverOutcome.Failed ? Theme.Bad : null);
            });

            try
            {
                var results = await Task.Run(() => CoverArt.FetchMissingAsync(_root, missing, progress));
                if (!IsDisposed && !flow.IsDisposed) RebuildCards();
                if (!IsDisposed && _currentId == "library")
                {
                    var local = results.Count(r => r.Outcome == CoverOutcome.Local);
                    var downloaded = results.Count(r => r.Outcome == CoverOutcome.Downloaded);
                    var noMatch = results.Count(r => r.Outcome == CoverOutcome.NoMatch);
                    var failed = results.Count(r => r.Outcome == CoverOutcome.Failed);
                    var parts = new List<string>();
                    if (local > 0) parts.Add($"{local} local");
                    if (downloaded > 0) parts.Add($"{downloaded} downloaded");
                    if (noMatch > 0) parts.Add($"{noMatch} no match");
                    if (failed > 0) parts.Add($"{failed} failed");
                    SetStatus("Covers: " + (parts.Count > 0 ? string.Join(", ", parts) : "up to date"),
                        failed > 0 ? Theme.Bad : (local + downloaded) > 0 ? Theme.Good : null);
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed && _currentId == "library") SetStatus("Covers failed: " + ex.Message, Theme.Bad);
            }
            finally
            {
                _coverBusy = false;
                if (_coverPending && !IsDisposed)
                {
                    _coverPending = false;
                    _ = DownloadCoversAsync(announce: false);
                }
            }
        }

        GameEntry? Selected()
        {
            if (_selectedGameId.Length > 0 && _library.Find(_selectedGameId) is GameEntry byId) return byId;
            return _library.Games.FirstOrDefault();
        }

        toolbar.Controls.Add(Theme.Button("Launch", primary: true, onClick: (_, _) =>
        {
            var g = Selected();
            if (g is null) { SetStatus("Select a game first.", Theme.Bad); return; }
            LaunchGame(g);
        }));
        toolbar.Controls.Add(Theme.Button("Scan ROM folder", onClick: (_, _) =>
        {
            var dir = _cfg.RomSearchDirectory;
            if (!Directory.Exists(dir)) { SetStatus("ROM folder not found: " + dir, Theme.Bad); return; }
            var added = 0;
            RunBusy(() => added = _library.ScanRomDirectory(dir));
            _selectedGameId = _cfg.ActiveGameId.Length > 0 ? _cfg.ActiveGameId : _library.Games.FirstOrDefault()?.Id ?? "";
            RebuildCards();
            SetStatus($"Library: {_library.Games.Count} game(s), {added} added from {dir}", added > 0 ? Theme.Good : null);
            _ = DownloadCoversAsync(announce: false);
        }));
        toolbar.Controls.Add(Theme.Button("Add ROM…", onClick: (_, _) =>
        {
            using var dlg = new OpenFileDialog { Title = "Add ROM", Filter = "N64 ROMs|*.z64;*.n64;*.v64|All files|*.*" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var g = _library.AddFromRom(dlg.FileName);
            _selectedGameId = g.Id;
            RebuildCards();
            SetStatus($"Added {g.Name} ({g.Id})", Theme.Good);
            _ = DownloadCoversAsync(announce: false);
        }));
        toolbar.Controls.Add(Theme.Button("Download covers", onClick: (_, _) => _ = DownloadCoversAsync(announce: true)));
        toolbar.Controls.Add(Theme.Button("SHA-256", onClick: (_, _) =>
        {
            var g = Selected();
            if (g is null) { SetStatus("Select a game first.", Theme.Bad); return; }
            if (!File.Exists(g.RomPath)) { SetStatus("ROM missing: " + g.RomPath, Theme.Bad); return; }
            RunBusy(() =>
            {
                var hash = _library.ComputeAndStoreHash(g);
                SetStatus($"SHA-256 {g.Name}: {hash}", Theme.Good);
            });
            RebuildCards();
        }));
        toolbar.Controls.Add(Theme.Button("Remove", onClick: (_, _) =>
        {
            var g = Selected();
            if (g is null) return;
            var answer = MessageBox.Show(this,
                $"Remove '{g.Name}' from the library?\nThe ROM file and GameData folder stay.",
                "Remove game", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
            _library.Remove(g);
            if (_cfg.ActiveGameId == g.Id)
            {
                _cfg.ActiveGameId = "";
                _cfg.Save(_root);
                RefreshActiveLabel();
            }
            _selectedGameId = _library.Games.FirstOrDefault()?.Id ?? "";
            RebuildCards();
            SetStatus($"Removed {g.Name} from the library");
        }));
        toolbar.Controls.Add(Theme.Button("Open folder", onClick: (_, _) => OpenFolder(Path.Combine(_root, FolderLayout.GamesDirName))));

        RebuildCards();
        body.Controls.Add(flow);
        _ = DownloadCoversAsync(announce: false);
        return page;
    }

    private Control BuildEmulatorPage()
    {
        var (page, toolbar, body) = MakePage();

        var options = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Bg,
            Padding = new Padding(0, 6, 0, 4),
            Margin = Padding.Empty,
        };
        var useNightly = Theme.Check("Use nightly host (Emulator\\Mupen64\\nightly)", _cfg.UseNightly);
        useNightly.CheckedChanged += (_, _) =>
        {
            _cfg.UseNightly = useNightly.Checked;
            _cfg.Save(_root);
            SetStatus("UseNightly = " + _cfg.UseNightly);
        };
        var launchStroop = Theme.Check("Start STROOP together with Mupen", _cfg.LaunchStroop);
        launchStroop.CheckedChanged += (_, _) =>
        {
            _cfg.LaunchStroop = launchStroop.Checked;
            _cfg.Save(_root);
            SetStatus("LaunchStroop = " + _cfg.LaunchStroop);
        };
        options.Controls.Add(useNightly);
        options.Controls.Add(launchStroop);

        // ---- hotkey editor (modern mupen64-rr-lua config.json) ----
        var hotkeyPath = MupenHotkeys.DefaultConfigPath;
        var hotkeyHost = new Panel
        {
            Name = "hotkeyHost",
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            AutoScroll = true,
            Padding = new Padding(0, 6, 0, 8),
            Margin = Padding.Empty,
        };
        var hotkeyGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        hotkeyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        hotkeyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        hotkeyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76));

        var hotkeyTitle = Theme.Label("Mupen hotkeys (mupen64-rr-lua config.json)", Theme.Text, bold: true, size: 9.5f);
        hotkeyTitle.Margin = new Padding(0, 0, 0, 2);
        hotkeyGrid.Controls.Add(hotkeyTitle, 0, 0);
        hotkeyGrid.SetColumnSpan(hotkeyTitle, 3);

        var configLoaded = MupenHotkeys.TryLoad(hotkeyPath, out var hotkeyBindings, out var hotkeyLoadError);
        var pendingHotkeys = new Dictionary<string, HotkeyBinding>(StringComparer.OrdinalIgnoreCase);
        var hotkeyRow = 1;
        foreach (var action in MupenHotkeys.Actions)
        {
            var binding = configLoaded && hotkeyBindings.TryGetValue(action.Id, out var loadedBinding)
                ? loadedBinding.Clone()
                : new HotkeyBinding { Present = false };
            pendingHotkeys[action.Id] = binding;

            var actionLabel = Theme.Label(action.Label, Theme.Muted, size: 8.5f);
            actionLabel.Margin = new Padding(0, 6, 8, 4);
            actionLabel.Anchor = AnchorStyles.Left;
            actionLabel.AutoEllipsis = true;
            actionLabel.MaximumSize = new Size(202, 0);

            var box = new HotkeyCaptureBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 2, 6, 2),
                Enabled = configLoaded,
                Name = "hotkey_" + action.Id,
            };
            box.Text = binding.Present ? MupenHotkeys.Format(binding) : "(not in config)";
            _toolTip.SetToolTip(box, "Click, then press the new key combination. Backspace clears the binding.");

            var clearButton = Theme.Button("Clear", onClick: (_, _) =>
            {
                var cleared = new HotkeyBinding { Present = binding.Present, TriggerType = "keycode", KeyCode = 0 };
                pendingHotkeys[action.Id] = cleared;
                box.Text = MupenHotkeys.Format(cleared);
            });
            clearButton.Enabled = configLoaded;
            clearButton.Margin = new Padding(0, 1, 0, 1);
            clearButton.Height = 28;
            clearButton.Width = 64;

            var actionId = action.Id;
            box.HotkeyCaptured += (vk, modifiers) =>
            {
                var updated = new HotkeyBinding
                {
                    KeyCode = vk,
                    Ctrl = (modifiers & Keys.Control) != 0,
                    Alt = (modifiers & Keys.Alt) != 0,
                    Shift = (modifiers & Keys.Shift) != 0,
                    TriggerType = "keycode",
                    Present = pendingHotkeys[actionId].Present,
                };
                pendingHotkeys[actionId] = updated;
                box.Text = MupenHotkeys.Format(updated);
            };

            hotkeyGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            hotkeyGrid.Controls.Add(actionLabel, 0, hotkeyRow);
            hotkeyGrid.Controls.Add(box, 1, hotkeyRow);
            hotkeyGrid.Controls.Add(clearButton, 2, hotkeyRow);
            hotkeyRow++;
        }

        var hotkeyStatus = Theme.Label(
            configLoaded
                ? "Loaded from " + hotkeyPath + ". Close Mupen before saving; it writes config.json on exit."
                : hotkeyLoadError,
            configLoaded ? Theme.Muted : Theme.Bad,
            size: 8.5f);
        hotkeyStatus.Name = "hotkeyStatus";
        hotkeyStatus.MaximumSize = new Size(760, 0);
        hotkeyStatus.Margin = new Padding(0, 6, 8, 4);

        var saveHotkeys = Theme.Button("Save hotkeys", primary: true, onClick: (_, _) =>
        {
            if (!MupenHotkeys.TrySave(_root, hotkeyPath, pendingHotkeys, out var backupPath, out var saveError))
            {
                hotkeyStatus.Text = "Save failed: " + saveError;
                hotkeyStatus.ForeColor = Theme.Bad;
                SetStatus("Hotkey save failed: " + saveError, Theme.Bad);
                return;
            }
            foreach (var action in MupenHotkeys.Actions)
            {
                if (pendingHotkeys.TryGetValue(action.Id, out var saved) && hotkeyBindings.TryGetValue(action.Id, out var cache))
                {
                    saved.Present = true;
                    cache.Present = true;
                }
            }
            hotkeyStatus.Text = "Saved to " + hotkeyPath + " (backup: " + Path.GetFileName(backupPath) + ")";
            hotkeyStatus.ForeColor = Theme.Good;
            SetStatus("Mupen hotkeys saved (" + MupenHotkeys.Actions.Count + " actions, backup in Backups\\)", Theme.Good);
        });
        saveHotkeys.Name = "saveHotkeys";
        saveHotkeys.Enabled = configLoaded;
        saveHotkeys.Margin = new Padding(0, 2, 8, 2);

        var hotkeyButtons = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = true,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        hotkeyButtons.Controls.Add(saveHotkeys);
        hotkeyButtons.Controls.Add(hotkeyStatus);
        hotkeyStatus.Anchor = AnchorStyles.Left;
        hotkeyStatus.Margin = new Padding(4, 8, 0, 0);

        hotkeyGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        hotkeyGrid.Controls.Add(hotkeyButtons, 0, hotkeyRow);
        hotkeyGrid.SetColumnSpan(hotkeyButtons, 3);

        hotkeyHost.Controls.Add(hotkeyGrid);

        var videoCapturePanel = BuildVideoCapturePanel();

        var info = Theme.TextBox(BuildEmulatorReport(), multiline: true, readOnly: true);
        info.Name = "emulatorReport";
        info.Dock = DockStyle.Fill;
        info.ScrollBars = ScrollBars.Both;
        info.WordWrap = false;
        info.Margin = Padding.Empty;

        videoCapturePanel.Dock = DockStyle.Fill;
        videoCapturePanel.Margin = Padding.Empty;

        var emulatorLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        emulatorLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        emulatorLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        emulatorLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        emulatorLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        emulatorLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        emulatorLayout.Controls.Add(options, 0, 0);
        emulatorLayout.Controls.Add(videoCapturePanel, 0, 1);
        emulatorLayout.Controls.Add(hotkeyHost, 0, 2);
        emulatorLayout.Controls.Add(info, 0, 3);

        toolbar.Controls.Add(Theme.Button("Apply config now", onClick: (_, _) =>
        {
            try
            {
                var modern = ProcessLauncher.IsModernHost(_root, _cfg.UseNightly);
                var scripts = ProcessLauncher.ResolveActiveScripts(_root, _cfg, _cfg.UseNightly);
                ProcessLauncher.ApplyMupenConfig(_root, _cfg, _cfg.UseNightly);
                if (modern)
                {
                    SetStatus("Modern host keeps its own config; Launch Lua = " + (scripts.Count == 0 ? "(none)" : string.Join("; ", scripts.Select(Path.GetFileName))), Theme.Good);
                }
                else
                {
                    SetStatus("Wrote config.ini; lua_script_path = " + (scripts.FirstOrDefault() ?? "(empty)"), Theme.Good);
                }
                SelectCategory("emulator");
            }
            catch (Exception ex)
            {
                SetStatus("Apply failed: " + ex.Message, Theme.Bad);
                MessageBox.Show(this, ex.Message, "Apply failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }));
        toolbar.Controls.Add(Theme.Button("Start STROOP", onClick: (_, _) =>
        {
            var pid = ProcessLauncher.StartStroop(_root);
            if (pid is null) SetStatus("STROOP.exe not found: " + FolderLayout.StroopExe(_root), Theme.Bad);
            else SetStatus($"Started STROOP, PID {pid}", Theme.Good);
        }));
        toolbar.Controls.Add(Theme.Button("Open host folder", onClick: (_, _) => OpenFolder(FolderLayout.MupenDir(_root, _cfg.UseNightly))));
        toolbar.Controls.Add(Theme.Button("Open STROOP folder", onClick: (_, _) => OpenFolder(FolderLayout.StroopDir(_root))));
        toolbar.Controls.Add(Theme.Button("Reveal config.ini", onClick: (_, _) => RevealFile(FolderLayout.MupenIni(_root, _cfg.UseNightly))));
        toolbar.Controls.Add(Theme.Button("Reveal config.json", onClick: (_, _) =>
        {
            if (File.Exists(hotkeyPath)) RevealFile(hotkeyPath);
            else SetStatus("Mupen config.json not found: " + hotkeyPath, Theme.Bad);
        }));

        body.Controls.Add(emulatorLayout);
        return page;
    }

    private string BuildEmulatorReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Root: " + _root);

        void Host(string label, bool nightly)
        {
            var active = _cfg.UseNightly == nightly ? "  <- active" : "";
            sb.AppendLine();
            sb.AppendLine($"[{label}]{active}");
            var exe = FolderLayout.MupenExe(_root, nightly);
            var ini = FolderLayout.MupenIni(_root, nightly);
            var redux = FolderLayout.ReduxScript(_root, nightly);
            sb.AppendLine($"  layout:     {(ProcessLauncher.IsModernHost(_root, nightly) ? "single-folder repack (--rom / --lua)" : "legacy plugin folder (config.ini rewrite)")}");
            sb.AppendLine($"  exe:        {(File.Exists(exe) ? "ok" : "MISSING")}  {exe}");
            sb.AppendLine($"  config.ini: {(File.Exists(ini) ? "ok" : "MISSING")}  {ini}");
            foreach (var plugin in new[] { "TASVideo.dll", "TASAudio.dll", "TASInput.dll", "TASRSP.dll" })
            {
                var p = Path.Combine(FolderLayout.MupenPluginDir(_root, nightly), plugin);
                sb.AppendLine($"  plugin {plugin}: {(File.Exists(p) ? "ok" : "missing")}");
            }
            sb.AppendLine($"  SM64LuaRedux: {(File.Exists(redux) ? "ok" : "missing")}  {redux}");
            var mupenJson = MupenHotkeys.DefaultConfigPath;
            sb.AppendLine($"  hotkeys:    {(File.Exists(mupenJson) ? "ok" : "MISSING")}  {mupenJson}");
        }

        Host("stable", false);
        Host("nightly", true);

        sb.AppendLine();
        sb.AppendLine("[STROOP]");
        var stroopExe = FolderLayout.StroopExe(_root);
        var stroopXml = FolderLayout.StroopConfigXml(_root);
        sb.AppendLine($"  exe:        {(File.Exists(stroopExe) ? "ok" : "MISSING")}  {stroopExe}");
        sb.AppendLine($"  Config.xml: {(File.Exists(stroopXml) ? "ok" : "MISSING")}  {stroopXml}");
        sb.AppendLine($"  RomVersion: {StroopConfig.GetRomVersion(_root) ?? "(n/a)"}");
        foreach (var e in StroopConfig.GetEmulators(_root).Where(e => e.ProcessName.StartsWith("mupen", StringComparison.OrdinalIgnoreCase)))
            sb.AppendLine($"  emulator:   {e.Name}  process={e.ProcessName}  ramStart={e.RamStart}  autoDetect={e.AutoDetect}");

        sb.AppendLine();
        sb.AppendLine("Active game: " + (ActiveGame()?.Name ?? "(none)"));
        var activeScripts = ProcessLauncher.ResolveActiveScripts(_root, _cfg, _cfg.UseNightly);
        sb.AppendLine("Lua scripts: " + (activeScripts.Count == 0 ? "(none)" : string.Join("; ", activeScripts)));
        sb.AppendLine("Rom search:  " + _cfg.RomSearchDirectory);
        return sb.ToString();
    }

    private Control BuildFileListPage(string title, string pattern, string folderName)
    {
        var (page, toolbar, body) = MakePage();
        var dir = Path.Combine(_root, folderName);
        var list = Theme.List();
        AddColumn(list, "File", 380);
        AddColumn(list, "Size KB", 110);
        AddColumn(list, "Modified", 170);

        void RefreshList()
        {
            list.BeginUpdate();
            list.Items.Clear();
            if (Directory.Exists(dir))
            {
                foreach (var file in Directory.EnumerateFiles(dir, pattern).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    var fi = new FileInfo(file);
                    var item = new ListViewItem(Path.GetFileName(file)) { Tag = file };
                    item.SubItems.Add((fi.Length / 1024).ToString());
                    item.SubItems.Add(fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                    list.Items.Add(item);
                }
            }
            list.EndUpdate();
        }

        RefreshList();
        list.DoubleClick += (_, _) =>
        {
            if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is string path) RevealFile(path);
        };

        toolbar.Controls.Add(Theme.Button("Refresh", onClick: (_, _) =>
        {
            RefreshList();
            SetStatus($"{title}: {list.Items.Count} file(s) in {dir}");
        }));
        toolbar.Controls.Add(Theme.Button("Open folder", onClick: (_, _) => OpenFolder(dir)));

        body.Controls.Add(list);
        return page;
    }
}
