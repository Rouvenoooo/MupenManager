using System.Diagnostics;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private StateFolderWatcher? _stateWatcher;
    private Process? _sessionProcess;
    private string _sessionMoviePath = "";
    private MovieAutoWatcher? _autoWatcher;
    private ComboBox? _exportPresetCombo;
    private CheckBox? _autoWatchCheck;
    private bool _autoWatchSync;

    private void RestoreAutoWatch()
    {
        if (_cfg.AutoWatchEncode) ApplyAutoWatch(enabled: true, announce: false);
    }

    private void SyncAutoWatchCheck(bool value)
    {
        if (_autoWatchCheck is null || _autoWatchCheck.IsDisposed) return;
        _autoWatchSync = true;
        try { _autoWatchCheck.Checked = value; }
        finally { _autoWatchSync = false; }
    }

    private void StopAutoWatch()
    {
        _autoWatcher?.Dispose();
        _autoWatcher = null;
    }

    private void ApplyAutoWatch(bool enabled, bool announce)
    {
        if (enabled)
        {
            var codec = VideoExport.PrepareUtVideoForExport(_root, _cfg, _mupenConfigJsonPath);
            if (!codec.Success)
            {
                StopAutoWatch();
                _cfg.AutoWatchEncode = false;
                _cfg.Save(_root);
                SyncAutoWatchCheck(false);
                SetStatus("Auto-Watch & Encode: " + codec.Message, Theme.Bad);
                if (announce)
                    MessageBox.Show(this, codec.Message, "Auto-Watch & Encode", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            StopAutoWatch();
            var root = _root;
            _autoWatcher = new MovieAutoWatcher(
                root,
                message => PostAutoWatchStatus(message),
                (output, error) => PostAutoWatchDone(output, error));
            _cfg.AutoWatchEncode = true;
            _cfg.Save(_root);
            if (announce)
            {
                var folders = string.Join(", ", MovieAutoWatcher.WatchDirs(root).Select(Path.GetFileName));
                SetStatus($"Auto-Watch & Encode active ({folders}) -> *_720p60.mp4. {codec.Message}", Theme.Good);
            }
            return;
        }
        StopAutoWatch();
        _cfg.AutoWatchEncode = false;
        _cfg.Save(_root);
        if (announce) SetStatus("Auto-Watch & Encode off.");
    }

    private void PostAutoWatchStatus(string message)
    {
        try
        {
            if (!IsDisposed && IsHandleCreated)
                BeginInvoke(() => { if (!IsDisposed) SetStatus(message); });
        }
        catch (InvalidOperationException) { }
    }

    private void PostAutoWatchDone(string output, string? error)
    {
        try
        {
            if (!IsDisposed && IsHandleCreated)
            {
                BeginInvoke(() =>
                {
                    if (IsDisposed) return;
                    if (error is null)
                        SetStatus("Auto-Watch & Encode complete: " + output, Theme.Good);
                    else if (error != "cancelled")
                        SetStatus("Auto-Watch & Encode failed: " + error, Theme.Bad);
                });
            }
        }
        catch (InvalidOperationException) { }
    }

    private void StartStateWatcher()
    {
        try { MovieStateStore.Sweep(_root); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        _stateWatcher = new StateFolderWatcher(_root);
        _stateWatcher.Changed += notes =>
        {
            try
            {
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(() => OnStateFoldersChanged(notes));
            }
            catch (InvalidOperationException) { }
        };
    }

    private void OnStateFoldersChanged(IReadOnlyList<string> notes)
    {
        if (IsDisposed) return;
        if (notes.Count > 0)
            SetStatus("Savestates: " + notes[^1] + (notes.Count > 1 ? $" (+{notes.Count - 1} more)" : ""), Theme.Good);
        if (_currentId is "movies" or "savestates") SelectCategory(_currentId);
    }

    private bool MovieSessionActive => _sessionProcess is not null && !_sessionProcess.HasExited;

    private void BeginLinkedSession(Process process, string linkedMoviePath)
    {
        _sessionProcess = process;
        _sessionMoviePath = linkedMoviePath;
        if (_stateWatcher is not null) _stateWatcher.Enabled = false;
        process.EnableRaisingEvents = true;
        process.Exited += (_, _) =>
        {
            try
            {
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(() => EndLinkedSession(process));
            }
            catch (InvalidOperationException) { }
        };
        if (process.HasExited) EndLinkedSession(process);
    }

    private void CloseRerecordOverlay()
    {
        var overlay = _rerecordOverlay;
        _rerecordOverlay = null;
        if (overlay is not null)
        {
            try
            {
                if (!overlay.IsDisposed) overlay.Close();
            }
            catch (InvalidOperationException) { }
            overlay.Dispose();
        }
        var session = _rerecordSession;
        _rerecordSession = null;
        session?.Dispose();
    }

    private void AttachRerecordOverlay(LiveRerecordSession session, Process process)
    {
        CloseRerecordOverlay();
        _rerecordSession = session;
        var overlay = new RerecordOverlayForm(session, process);
        _rerecordOverlay = overlay;
        overlay.FormClosed += (_, _) =>
        {
            if (!ReferenceEquals(_rerecordOverlay, overlay)) return;
            _rerecordOverlay = null;
            var owned = _rerecordSession;
            _rerecordSession = null;
            owned?.Dispose();
        };
        overlay.Show();
    }

    private void EndLinkedSession(Process process)
    {
        if (!ReferenceEquals(_sessionProcess, process)) return;
        CloseRerecordOverlay();
        var moviePath = _sessionMoviePath;
        _sessionProcess = null;
        _sessionMoviePath = "";
        if (moviePath.Length > 0 && File.Exists(moviePath))
        {
            try { MovieBackupStore.CreateSnapshot(_root, moviePath, "exit"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        if (_stateWatcher is not null) _stateWatcher.Enabled = true;
        IReadOnlyList<string> notes;
        try { notes = MovieStateStore.Sweep(_root); }
        catch (Exception ex) { notes = new[] { "Sweep failed: " + ex.Message }; }
        if (!IsDisposed)
        {
            SetStatus(notes.Count > 0
                ? "Mupen exited — " + string.Join("; ", notes.Take(3))
                : "Mupen exited — savestates are in Savestates", Theme.Good);
            if (_currentId is "movies" or "savestates") SelectCategory(_currentId);
        }
    }

    private void LaunchMovieFromUi(string moviePath)
    {
        if (MovieSessionActive)
        {
            SetStatus("A Mupen movie session is still active. Exit it first.", Theme.Bad);
            return;
        }
        if (!File.Exists(moviePath))
        {
            SetStatus("Movie not found: " + moviePath, Theme.Bad);
            return;
        }

        var rom = MovieLauncher.ResolveRomForMovie(_root, _cfg, _library, moviePath);
        if (rom is null)
        {
            SetStatus("No matching ROM found — select an active game or scan the ROM folder.", Theme.Bad);
            return;
        }

        LiveRerecordSession? rerecord = null;
        try
        {
            if (_stateWatcher is not null) _stateWatcher.Enabled = false;
            var copied = MovieStateStore.CopyStatesForSession(_root, moviePath);
            var readOnly = _cfg.MovieReadOnly;
            if (readOnly) rerecord = LiveRerecordSession.Create(_root, moviePath);
            var p = MovieLauncher.LaunchMovie(_root, _cfg, moviePath, rom, readOnly, rerecord);
            BeginLinkedSession(p, moviePath);
            if (rerecord is not null)
            {
                AttachRerecordOverlay(rerecord, p);
                rerecord = null;
            }
            var extras = new List<string>();
            if (_cfg.TasHudEnabled) extras.Add("TAS-HUD");
            if (_cfg.TasFastForwardEnabled && _cfg.TasFastForwardFrame > 0) extras.Add($"FF->{_cfg.TasFastForwardFrame}");
            if (_cfg.TasAutoSaveEnabled && !readOnly) extras.Add($"Auto-Save/{Math.Max(1, _cfg.TasAutoSaveMinutes)}m");
            if (readOnly) extras.Add("Rerecord F9");
            var extraText = extras.Count > 0 ? ", " + string.Join(", ", extras) : "";
            SetStatus(
                $"Movie started: {Path.GetFileName(moviePath)} with {Path.GetFileName(rom)} — " +
                $"{(readOnly ? "Read-Only" : "Edit mode (backup created)")}, {copied.Count} state(s) linked{extraText} — PID {p.Id}",
                Theme.Good);
        }
        catch (Exception ex)
        {
            rerecord?.Dispose();
            if (_stateWatcher is not null) _stateWatcher.Enabled = true;
            SetStatus("Movie launch failed: " + ex.Message, Theme.Bad);
            MessageBox.Show(this, ex.Message, "Movie launch failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private bool TryLaunchRerecordAtFrame(string moviePath, int frameNumber)
    {
        if (MovieSessionActive)
        {
            SetStatus("A Mupen movie session is still active. Exit it first.", Theme.Bad);
            return false;
        }
        if (!File.Exists(moviePath))
        {
            SetStatus("Movie not found: " + moviePath, Theme.Bad);
            return false;
        }
        var rom = MovieLauncher.ResolveRomForMovie(_root, _cfg, _library, moviePath);
        if (rom is null)
        {
            SetStatus("No matching ROM found — select an active game or scan the ROM folder.", Theme.Bad);
            return false;
        }
        LiveRerecordSession? rerecord = null;
        try
        {
            if (_stateWatcher is not null) _stateWatcher.Enabled = false;
            MovieStateStore.CopyStatesForSession(_root, moviePath);
            rerecord = LiveRerecordSession.Create(_root, moviePath, frameNumber);
            var p = MovieLauncher.LaunchMovie(_root, _cfg, moviePath, rom, readOnly: true, rerecord);
            BeginLinkedSession(p, moviePath);
            AttachRerecordOverlay(rerecord, p);
            rerecord = null;
            SetStatus(
                $"Rerecord armed: {Path.GetFileName(moviePath)} fast-forwards to frame {frameNumber}, " +
                $"then backs up, saves state and continues recording — PID {p.Id}",
                Theme.Good);
            return true;
        }
        catch (Exception ex)
        {
            rerecord?.Dispose();
            if (_stateWatcher is not null) _stateWatcher.Enabled = true;
            SetStatus("Rerecord launch failed: " + ex.Message, Theme.Bad);
            MessageBox.Show(this, ex.Message, "Rerecord launch failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private void LaunchStateFromUi(string statePath)
    {
        if (MovieSessionActive)
        {
            SetStatus("A Mupen movie session is still active. Exit it first.", Theme.Bad);
            return;
        }
        if (!File.Exists(statePath))
        {
            SetStatus("Savestate not found: " + statePath, Theme.Bad);
            return;
        }

        var rom = MovieLauncher.ResolveRomForState(_root, _cfg, _library, statePath);
        if (rom is null)
        {
            SetStatus("No matching ROM found — select an active game or scan the ROM folder.", Theme.Bad);
            return;
        }

        try
        {
            if (_stateWatcher is not null) _stateWatcher.Enabled = false;
            var linkedMovie = MovieStateStore.FindMovieForState(_root, statePath)
                              ?? Path.Combine(MovieStateStore.MoviesDir(_root), Path.GetFileName(statePath));
            var p = MovieLauncher.LaunchState(_root, _cfg, statePath, rom);
            BeginLinkedSession(p, linkedMovie);
            SetStatus(
                $"Savestate started: {Path.GetFileName(statePath)} with {Path.GetFileName(rom)} — " +
                $"temporarily copied into the movie folder, PID {p.Id}",
                Theme.Good);
        }
        catch (Exception ex)
        {
            if (_stateWatcher is not null) _stateWatcher.Enabled = true;
            SetStatus("Savestate launch failed: " + ex.Message, Theme.Bad);
            MessageBox.Show(this, ex.Message, "Savestate launch failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static Panel MoviePathRow(TextBox box, string title, string filter, string initialDir, Action? picked = null)
    {
        var panel = new Panel { Height = 30, BackColor = Theme.Bg, Margin = new Padding(0, 2, 0, 2), Dock = DockStyle.Fill };
        var browse = Theme.Button("…", onClick: (_, _) =>
        {
            using var dlg = new OpenFileDialog
            {
                Title = title,
                Filter = filter,
                InitialDirectory = Directory.Exists(initialDir) ? initialDir : "",
            };
            var current = box.Text.Trim();
            if (current.Length > 0)
            {
                try
                {
                    var dir = Path.GetDirectoryName(Path.GetFullPath(current));
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
                }
                catch (Exception) { }
            }
            if (dlg.ShowDialog() != DialogResult.OK) return;
            box.Text = dlg.FileName;
            picked?.Invoke();
        });
        browse.Dock = DockStyle.Right;
        browse.Width = 34;
        browse.Height = 28;
        browse.Margin = Padding.Empty;
        var inner = new Panel { Dock = DockStyle.Fill, Height = 28, BackColor = Theme.Bg };
        box.Dock = DockStyle.Fill;
        inner.Controls.Add(box);
        inner.Controls.Add(browse);
        panel.Controls.Add(inner);
        return panel;
    }

    private static TextBox MoviePathBox(string initial) => new()
    {
        Text = initial,
        BackColor = Theme.PanelAlt,
        ForeColor = Theme.Text,
        BorderStyle = BorderStyle.FixedSingle,
        Font = new Font("Consolas", 9f),
    };

    private Control BuildMoviesPage()
    {
        var (page, toolbar, body) = MakePage();
        var moviesDir = MovieStateStore.MoviesDir(_root);
        Directory.CreateDirectory(moviesDir);

        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 480));

        var left = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Margin = new Padding(0, 0, 10, 0) };
        var list = Theme.List();
        AddColumn(list, "Movie", 190);
        AddColumn(list, "ROM (Header)", 190);
        AddColumn(list, "States", 50);
        AddColumn(list, "Size KB", 65);
        AddColumn(list, "Modified", 120);
        void FitMovieColumns()
        {
            if (list.IsDisposed || list.Columns.Count != 5) return;
            var available = Math.Max(220, list.ClientSize.Width - 4);
            var movie = (int)(available * 0.26);
            var rom = (int)(available * 0.23);
            var states = Math.Max(32, (int)(available * 0.08));
            var size = Math.Max(36, (int)(available * 0.09));
            var modified = Math.Max(84, available - movie - rom - states - size);
            list.Columns[0].Width = movie;
            list.Columns[1].Width = rom;
            list.Columns[2].Width = states;
            list.Columns[3].Width = size;
            list.Columns[4].Width = modified;
        }
        list.Resize += (_, _) => FitMovieColumns();
        left.Controls.Add(list);

        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 232));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // ---- header editor (always visible for the selected movie) ----
        var headerPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Margin = new Padding(0, 0, 0, 8) };
        var headerTitle = new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            ForeColor = Theme.Muted,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "Movie header",
        };
        var headerGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 5,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
            Padding = new Padding(0, 2, 0, 0),
        };
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        headerGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        headerGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        headerGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        headerGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        Label HeaderLabel(string text, int row)
        {
            var l = Theme.Label(text, Theme.Muted, size: 8.5f);
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Margin = Padding.Empty;
            headerGrid.Controls.Add(l, 0, row);
            return l;
        }

        HeaderLabel("Author 0x222", 0);
        var authorBox = Theme.TextBox("");
        authorBox.Name = "movieHeaderAuthor";
        authorBox.Dock = DockStyle.Fill;
        authorBox.MaxLength = MovieHeaderEditor.AuthorLength;
        authorBox.Font = new Font("Consolas", 8.5f);
        authorBox.Margin = new Padding(0, 2, 0, 2);

        HeaderLabel("Description 0x300", 1);
        var descBox = Theme.TextBox("", multiline: true);
        descBox.Name = "movieHeaderDescription";
        descBox.Dock = DockStyle.Fill;
        descBox.MaxLength = MovieHeaderEditor.DescriptionLength;
        descBox.ScrollBars = ScrollBars.Vertical;
        descBox.Font = new Font("Consolas", 8.5f);
        descBox.Margin = new Padding(0, 2, 0, 2);

        HeaderLabel("Rerecords", 2);
        var rerecordBox = new NumericUpDown
        {
            Minimum = 0,
            Maximum = uint.MaxValue,
            DecimalPlaces = 0,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9f),
            Width = 130,
            Margin = new Padding(0, 1, 0, 1),
        };
        rerecordBox.Name = "movieHeaderRerecords";

        var frameInfoLabel = Theme.Label("Select a movie to edit its header.", Theme.Muted, size: 8.5f);
        frameInfoLabel.Name = "movieHeaderFrameInfo";
        frameInfoLabel.Dock = DockStyle.Fill;
        frameInfoLabel.AutoSize = false;
        frameInfoLabel.TextAlign = ContentAlignment.MiddleLeft;
        frameInfoLabel.AutoEllipsis = true;
        frameInfoLabel.Margin = Padding.Empty;
        headerGrid.Controls.Add(frameInfoLabel, 0, 3);
        headerGrid.SetColumnSpan(frameInfoLabel, 2);

        var headerActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
            Padding = new Padding(0, 2, 0, 0),
        };
        var saveHeaderButton = Theme.Button("Save header", primary: true);
        saveHeaderButton.Name = "movieHeaderSave";
        var headerStatus = Theme.Label("No movie selected", Theme.Muted, size: 8.5f);
        headerStatus.AutoSize = false;
        headerStatus.Size = new Size(260, 28);
        headerStatus.TextAlign = ContentAlignment.MiddleLeft;
        headerStatus.AutoEllipsis = true;
        headerStatus.Margin = new Padding(2, 0, 0, 0);
        headerActions.Controls.Add(saveHeaderButton);
        headerActions.Controls.Add(headerStatus);
        headerGrid.Controls.Add(authorBox, 1, 0);
        headerGrid.Controls.Add(descBox, 1, 1);
        headerGrid.Controls.Add(rerecordBox, 1, 2);
        headerGrid.Controls.Add(headerActions, 1, 4);

        headerPanel.Controls.Add(headerGrid);
        headerPanel.Controls.Add(headerTitle);
        right.Controls.Add(headerPanel, 0, 0);

        // ---- lower tabs ----
        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9f),
        };
        var statesTab = new TabPage("Savestates") { BackColor = Theme.Bg, Padding = new Padding(4) };
        var autoTab = new TabPage("Auto-Saves") { BackColor = Theme.Bg, Padding = new Padding(4) };
        var startTab = new TabPage("TAS Start") { BackColor = Theme.Bg, Padding = new Padding(4) };
        var profileTab = new TabPage("RAM Profiles") { BackColor = Theme.Bg, Padding = new Padding(4) };

        // Savestates tab
        var linkLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 26,
            ForeColor = Theme.Muted,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = "Linked savestates",
        };
        var states = Theme.List();
        AddColumn(states, "Savestate", 190);
        AddColumn(states, "KB", 50);
        AddColumn(states, "Modified", 115);
        states.DoubleClick += (_, _) =>
        {
            if (states.SelectedItems.Count > 0 && states.SelectedItems[0].Tag is string state)
                LaunchStateFromUi(state);
        };
        statesTab.Controls.Add(states);
        statesTab.Controls.Add(linkLabel);

        // Auto-saves tab
        var autoLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 44,
            ForeColor = Theme.Muted,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 8.5f),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = "No movie selected",
        };
        var autoList = Theme.List();
        AddColumn(autoList, "Auto-Save", 190);
        AddColumn(autoList, "KB", 50);
        AddColumn(autoList, "Modified", 115);
        autoList.DoubleClick += (_, _) =>
        {
            if (autoList.SelectedItems.Count > 0 && autoList.SelectedItems[0].Tag is string state)
                LaunchStateFromUi(state);
        };
        autoTab.Controls.Add(autoList);
        autoTab.Controls.Add(autoLabel);

        // TAS Start tab
        var startScroll = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, AutoScroll = true };
        var startForm = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        startForm.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        startForm.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void AddStartRow(string label, Control control)
        {
            var row = startForm.RowCount++;
            startForm.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var l = Theme.Label(label, Theme.Muted, size: 8.5f);
            l.MaximumSize = new Size(162, 0);
            l.Margin = new Padding(0, 7, 6, 4);
            l.Anchor = AnchorStyles.Left;
            control.Margin = new Padding(0, 3, 0, 3);
            control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            startForm.Controls.Add(l, 0, row);
            startForm.Controls.Add(control, 1, row);
        }

        var hudCheck = Theme.Check("Start with SM64 TAS-HUD", _cfg.TasHudEnabled);
        hudCheck.Name = "tasHudEnabled";
        hudCheck.CheckedChanged += (_, _) =>
        {
            _cfg.TasHudEnabled = hudCheck.Checked;
            _cfg.Save(_root);
            SetStatus("SM64 TAS-HUD on movie start: " + (_cfg.TasHudEnabled ? "on" : "off"));
        };
        AddStartRow("SM64 HUD", hudCheck);

        var ghostMovieBox = MoviePathBox(_cfg.TasGhostMovie);
        ghostMovieBox.Name = "tasGhostMovie";
        ghostMovieBox.TextChanged += (_, _) => { _cfg.TasGhostMovie = ghostMovieBox.Text.Trim(); _cfg.Save(_root); };
        AddStartRow("Ghost reference .m64", MoviePathRow(ghostMovieBox, "Choose ghost/reference .m64", "Mupen Movies (*.m64)|*.m64|All files (*.*)|*.*", moviesDir));
        var ghostTrackBox = MoviePathBox(_cfg.TasGhostTrack);
        ghostTrackBox.Name = "tasGhostTrack";
        ghostTrackBox.TextChanged += (_, _) => { _cfg.TasGhostTrack = ghostTrackBox.Text.Trim(); _cfg.Save(_root); };
        AddStartRow("or XYZ trajectory", MoviePathRow(ghostTrackBox, "Choose recorded XYZ trajectory", "XYZ track (*.xyz;*.txt)|*.xyz;*.txt|All files (*.*)|*.*", moviesDir));

        var ffFlow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Margin = Padding.Empty };
        var ffCheck = Theme.Check("Auto fast-forward to frame X", _cfg.TasFastForwardEnabled);
        ffCheck.Name = "tasFastForwardEnabled";
        var ffFrame = new NumericUpDown
        {
            Minimum = 0,
            Maximum = 10000000,
            DecimalPlaces = 0,
            Value = Math.Clamp(_cfg.TasFastForwardFrame, 0, 10000000),
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9f),
            Width = 96,
            Margin = new Padding(4, 4, 0, 0),
        };
        ffFrame.Name = "tasFastForwardFrame";
        ffCheck.CheckedChanged += (_, _) =>
        {
            _cfg.TasFastForwardEnabled = ffCheck.Checked;
            _cfg.Save(_root);
        };
        ffFrame.ValueChanged += (_, _) =>
        {
            _cfg.TasFastForwardFrame = (int)ffFrame.Value;
            _cfg.Save(_root);
        };
        ffFlow.Controls.Add(ffCheck);
        ffFlow.Controls.Add(ffFrame);
        AddStartRow("Fast-forward", ffFlow);

        var autoFlow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Margin = Padding.Empty };
        var autoSaveCheck = Theme.Check("Auto-save while recording", _cfg.TasAutoSaveEnabled);
        autoSaveCheck.Name = "tasAutoSaveEnabled";
        var autoMinutes = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 600,
            DecimalPlaces = 0,
            Value = Math.Clamp(_cfg.TasAutoSaveMinutes, 1, 600),
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9f),
            Width = 64,
            Margin = new Padding(4, 4, 4, 0),
        };
        autoMinutes.Name = "tasAutoSaveMinutes";
        var minutesLabel = Theme.Label("minutes", Theme.Muted, size: 8.5f);
        minutesLabel.Margin = new Padding(0, 8, 0, 0);
        autoSaveCheck.CheckedChanged += (_, _) =>
        {
            _cfg.TasAutoSaveEnabled = autoSaveCheck.Checked;
            _cfg.Save(_root);
        };
        autoMinutes.ValueChanged += (_, _) =>
        {
            _cfg.TasAutoSaveMinutes = (int)autoMinutes.Value;
            _cfg.Save(_root);
        };
        autoFlow.Controls.Add(autoSaveCheck);
        autoFlow.Controls.Add(autoMinutes);
        autoFlow.Controls.Add(minutesLabel);
        AddStartRow("Auto-Save", autoFlow);

        var startHint = Theme.Label(
            "HUD writes mario_pos.txt and draws hSpeed/ySpeed/XYZ/yaw/action via emu.atinput + emu.atvi. " +
            "Ghost compares the same frame against the reference and can record the current run to " +
            "Luas\\<movie>_track.xyz. Fast-forward pauses at the target frame. Auto-save is active in " +
            "edit mode (Read-Only off), saves every minutes*60*30 input frames to 5 rotating slots in " +
            "Autosaves\\<MovieName>\\ and never pauses the game.",
            Theme.Muted, size: 8.5f);
        startHint.MaximumSize = new Size(430, 0);
        startHint.Margin = new Padding(0, 10, 0, 4);
        var hintRow = startForm.RowCount++;
        startForm.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        startForm.Controls.Add(startHint, 0, hintRow);
        startForm.SetColumnSpan(startHint, 2);
        startScroll.Controls.Add(startForm);
        startTab.Controls.Add(startScroll);

        // RAM Profiles tab
        var profileScroll = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, AutoScroll = true };
        var profilePanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        profilePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        profilePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void AddProfileRow(string label, Control control)
        {
            var row = profilePanel.RowCount++;
            profilePanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var l = Theme.Label(label, Theme.Muted, size: 8.5f);
            l.Margin = new Padding(0, 7, 6, 4);
            l.Anchor = AnchorStyles.Left;
            control.Margin = new Padding(0, 2, 0, 2);
            if (control is not FlowLayoutPanel) control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            profilePanel.Controls.Add(l, 0, row);
            profilePanel.Controls.Add(control, 1, row);
        }

        var profileCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.5f),
            Dock = DockStyle.Fill,
        };
        profileCombo.Name = "ramProfileCombo";
        AddProfileRow("Profile", profileCombo);
        var profileNameBox = Theme.TextBox("");
        profileNameBox.Name = "ramProfileName";
        profileNameBox.Font = new Font("Consolas", 8.5f);
        AddProfileRow("Name", profileNameBox);
        var profileRomBox = Theme.TextBox("");
        profileRomBox.Name = "ramProfileRom";
        profileRomBox.Font = new Font("Consolas", 8.5f);
        AddProfileRow("ROM file", MoviePathRow(profileRomBox, "Choose ROM for this profile", "N64 ROMs (*.z64;*.n64;*.v64)|*.z64;*.n64;*.v64|All files (*.*)|*.*", _root));

        TextBox MakeAddrBox(uint value)
        {
            var b = Theme.TextBox("0x" + value.ToString("X8"));
            b.Font = new Font("Consolas", 8.5f);
            b.Width = 130;
            return b;
        }

        var hsBox = MakeAddrBox(0x8033B1C4);
        var ysBox = MakeAddrBox(0x8033B1C8);
        var xBox = MakeAddrBox(0x8033B1AC);
        var yBox = MakeAddrBox(0x8033B1B0);
        var zBox = MakeAddrBox(0x8033B1B4);
        var yawBox = MakeAddrBox(0x8033B19E);
        var actionBox = MakeAddrBox(0x8033B17C);
        AddProfileRow("hSpeed", hsBox);
        AddProfileRow("ySpeed", ysBox);
        AddProfileRow("X position", xBox);
        AddProfileRow("Y position", yBox);
        AddProfileRow("Z position", zBox);
        AddProfileRow("Facing yaw", yawBox);
        AddProfileRow("Action", actionBox);

        var profileActions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Margin = Padding.Empty };
        var profileSaveButton = Theme.Button("Save profile", primary: true);
        var profileNewButton = Theme.Button("New");
        var profileDeleteButton = Theme.Button("Delete");
        profileActions.Controls.Add(profileSaveButton);
        profileActions.Controls.Add(profileNewButton);
        profileActions.Controls.Add(profileDeleteButton);
        AddProfileRow("", profileActions);

        var profileStatus = Theme.Label("Profiles are stored in Config\\ram_profiles.json", Theme.Muted, size: 8.5f);
        profileStatus.MaximumSize = new Size(430, 0);
        profileStatus.Margin = new Padding(0, 6, 0, 4);
        var statusRow = profilePanel.RowCount++;
        profilePanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        profilePanel.Controls.Add(profileStatus, 0, statusRow);
        profilePanel.SetColumnSpan(profileStatus, 2);
        profileScroll.Controls.Add(profilePanel);
        profileTab.Controls.Add(profileScroll);

        tabs.TabPages.Add(statesTab);
        tabs.TabPages.Add(autoTab);
        tabs.TabPages.Add(startTab);
        tabs.TabPages.Add(profileTab);
        right.Controls.Add(tabs, 0, 1);

        // ---- profile editing state and wiring ----
        var profiles = RamProfileStore.Load(_root);
        var profileLoading = false;
        var currentProfileIndex = -1;

        void SetAddr(TextBox box, uint v) => box.Text = "0x" + v.ToString("X8");
        void LoadProfileFields(RamAddressProfile p)
        {
            profileNameBox.Text = p.Name;
            profileRomBox.Text = p.RomPath;
            SetAddr(hsBox, p.HSpeed);
            SetAddr(ysBox, p.YSpeed);
            SetAddr(xBox, p.X);
            SetAddr(yBox, p.Y);
            SetAddr(zBox, p.Z);
            SetAddr(yawBox, p.FacingYaw);
            SetAddr(actionBox, p.Action);
        }

        bool TryReadProfileFields(out RamAddressProfile profile, out string error)
        {
            profile = RamAddressProfile.Default();
            error = "";
            var name = profileNameBox.Text.Trim();
            if (name.Length == 0)
            {
                error = "Profile name is required.";
                return false;
            }
            if (!RamProfileStore.TryParseAddress(hsBox.Text, out var hs) ||
                !RamProfileStore.TryParseAddress(ysBox.Text, out var ys) ||
                !RamProfileStore.TryParseAddress(xBox.Text, out var x) ||
                !RamProfileStore.TryParseAddress(yBox.Text, out var y) ||
                !RamProfileStore.TryParseAddress(zBox.Text, out var z) ||
                !RamProfileStore.TryParseAddress(yawBox.Text, out var yaw) ||
                !RamProfileStore.TryParseAddress(actionBox.Text, out var action))
            {
                error = "All addresses must be 32-bit hex values (for example 0x8033B1AC).";
                return false;
            }
            profile = new RamAddressProfile
            {
                Name = name,
                RomPath = profileRomBox.Text.Trim(),
                HSpeed = hs,
                YSpeed = ys,
                X = x,
                Y = y,
                Z = z,
                FacingYaw = yaw,
                Action = action,
            };
            return true;
        }

        void RefreshProfileCombo(string? selectName = null)
        {
            profileLoading = true;
            try
            {
                profileCombo.Items.Clear();
                foreach (var p in profiles) profileCombo.Items.Add(p.Name);
                var index = profileCombo.Items.IndexOf(selectName ?? "");
                if (index < 0 && selectName is null)
                {
                    index = profiles.FindIndex(p => p.Name.Equals(_cfg.TasRamProfileName, StringComparison.OrdinalIgnoreCase));
                }
                if (index < 0) index = 0;
                if (profileCombo.Items.Count > 0)
                {
                    profileCombo.SelectedIndex = index;
                    currentProfileIndex = index;
                    LoadProfileFields(profiles[index]);
                }
                else
                {
                    profileCombo.SelectedIndex = -1;
                    currentProfileIndex = -1;
                }
            }
            finally
            {
                profileLoading = false;
            }
        }

        profileCombo.SelectedIndexChanged += (_, _) =>
        {
            if (profileLoading || profileCombo.SelectedIndex < 0 || profileCombo.SelectedIndex >= profiles.Count) return;
            currentProfileIndex = profileCombo.SelectedIndex;
            LoadProfileFields(profiles[currentProfileIndex]);
            _cfg.TasRamProfileName = profiles[currentProfileIndex].Name;
            _cfg.Save(_root);
            profileStatus.Text = "Active RAM profile: " + _cfg.TasRamProfileName;
        };

        profileNewButton.Click += (_, _) =>
        {
            currentProfileIndex = -1;
            profileLoading = true;
            try { profileCombo.SelectedIndex = -1; }
            finally { profileLoading = false; }
            var selectedMovie = list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is string m ? m : "";
            var rom = selectedMovie.Length > 0 ? MovieLauncher.ResolveRomForMovie(_root, _cfg, _library, selectedMovie) ?? "" : "";
            var fresh = RamAddressProfile.Default();
            fresh.Name = "New profile";
            fresh.RomPath = rom;
            LoadProfileFields(fresh);
            profileStatus.Text = "New profile — edit name, ROM and addresses, then Save profile.";
        };

        profileSaveButton.Click += (_, _) =>
        {
            if (!TryReadProfileFields(out var profile, out var error))
            {
                SetStatus("RAM profile: " + error, Theme.Bad);
                profileStatus.Text = error;
                return;
            }
            if (currentProfileIndex >= 0 && currentProfileIndex < profiles.Count)
                profiles[currentProfileIndex] = profile;
            else
                profiles.Add(profile);
            RamProfileStore.Save(_root, profiles);
            _cfg.TasRamProfileName = profile.Name;
            _cfg.Save(_root);
            RefreshProfileCombo(profile.Name);
            profileStatus.Text = $"Saved profile: {profile.Name}";
            SetStatus("RAM profile saved: " + profile.Name, Theme.Good);
        };

        profileDeleteButton.Click += (_, _) =>
        {
            if (currentProfileIndex < 0 || currentProfileIndex >= profiles.Count)
            {
                profileStatus.Text = "Select a stored profile first.";
                return;
            }
            if (profiles.Count <= 1)
            {
                profileStatus.Text = "At least one profile must remain.";
                return;
            }
            var removed = profiles[currentProfileIndex].Name;
            profiles.RemoveAt(currentProfileIndex);
            RamProfileStore.Save(_root, profiles);
            if (_cfg.TasRamProfileName.Equals(removed, StringComparison.OrdinalIgnoreCase))
            {
                _cfg.TasRamProfileName = "";
                _cfg.Save(_root);
            }
            RefreshProfileCombo();
            profileStatus.Text = "Deleted profile: " + removed;
        };

        RefreshProfileCombo();

        // ---- selection refresh ----
        var headerEditing = false;
        MovieHeaderInfo? currentHeader = null;

        void RefreshHeaderForSelection(string? movie)
        {
            headerEditing = true;
            try
            {
                currentHeader = null;
                if (movie is null || !File.Exists(movie))
                {
                    authorBox.Text = "";
                    descBox.Text = "";
                    rerecordBox.Value = 0;
                    frameInfoLabel.Text = "Select a movie to edit its header.";
                    headerStatus.Text = "No movie selected";
                    headerStatus.ForeColor = Theme.Muted;
                    authorBox.Enabled = descBox.Enabled = rerecordBox.Enabled = saveHeaderButton.Enabled = false;
                    return;
                }
                if (!MovieHeaderEditor.TryRead(movie, out var info, out var error) || info is null)
                {
                    authorBox.Text = "";
                    descBox.Text = "";
                    rerecordBox.Value = 0;
                    frameInfoLabel.Text = "Header not readable.";
                    headerStatus.Text = error;
                    headerStatus.ForeColor = Theme.Bad;
                    authorBox.Enabled = descBox.Enabled = rerecordBox.Enabled = saveHeaderButton.Enabled = false;
                    return;
                }
                currentHeader = info;
                authorBox.Enabled = descBox.Enabled = rerecordBox.Enabled = saveHeaderButton.Enabled = true;
                authorBox.Text = info.Author;
                descBox.Text = info.Description;
                rerecordBox.Value = Math.Clamp((decimal)info.RerecordCount, rerecordBox.Minimum, rerecordBox.Maximum);
                frameInfoLabel.Text =
                    $"Frames: {info.HeaderFrameCount:N0} (file {info.FileFrameCount:N0})  |  " +
                    $"Duration: {info.DurationSeconds:0.00} s @ 30 fps  |  VI: {info.ViFrames:N0}";
                headerStatus.Text = Path.GetFileName(movie);
                headerStatus.ForeColor = Theme.Muted;
            }
            finally
            {
                headerEditing = false;
            }
        }

        saveHeaderButton.Click += (_, _) =>
        {
            if (headerEditing) return;
            if (list.SelectedItems.Count == 0 || list.SelectedItems[0].Tag is not string movie)
            {
                headerStatus.Text = "No movie selected";
                headerStatus.ForeColor = Theme.Bad;
                return;
            }
            if (currentHeader is null && !MovieHeaderEditor.TryRead(movie, out currentHeader, out var readError))
            {
                headerStatus.Text = readError;
                headerStatus.ForeColor = Theme.Bad;
                return;
            }
            try
            {
                var saved = MovieHeaderEditor.Save(
                    movie,
                    authorBox.Text,
                    descBox.Text,
                    (uint)rerecordBox.Value,
                    currentHeader?.HeaderFrameCount ?? 0,
                    _root);
                currentHeader = saved;
                frameInfoLabel.Text =
                    $"Frames: {saved.HeaderFrameCount:N0} (file {saved.FileFrameCount:N0})  |  " +
                    $"Duration: {saved.DurationSeconds:0.00} s @ 30 fps  |  VI: {saved.ViFrames:N0}";
                headerStatus.Text = "Saved (backup in Backups\\...)";
                headerStatus.ForeColor = Theme.Good;
                SetStatus($"Header saved: {Path.GetFileName(movie)} — {saved.HeaderFrameCount:N0} frames, {saved.RerecordCount:N0} rerecords", Theme.Good);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
            {
                headerStatus.Text = ex.Message;
                headerStatus.ForeColor = Theme.Bad;
                SetStatus("Header save failed: " + ex.Message, Theme.Bad);
            }
        };

        void RefreshForSelection()
        {
            states.BeginUpdate();
            states.Items.Clear();
            states.Tag = null;
            autoList.BeginUpdate();
            autoList.Items.Clear();
            autoList.Tag = null;
            string? selectedMovie = list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is string m ? m : null;
            if (selectedMovie is not null && File.Exists(selectedMovie))
            {
                states.Tag = selectedMovie;
                var linked = MovieStateStore.LinkedStates(_root, selectedMovie);
                foreach (var s in linked)
                {
                    var fi = new FileInfo(s);
                    var item = new ListViewItem(Path.GetFileName(s)) { Tag = s };
                    item.SubItems.Add((fi.Length / 1024).ToString());
                    item.SubItems.Add(fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                    states.Items.Add(item);
                }
                linkLabel.Text = $"Linked savestates: {linked.Count} (double-click loads state)";

                autoList.Tag = selectedMovie;
                var autos = AutosaveStore.List(_root, selectedMovie);
                foreach (var s in autos)
                {
                    var fi = new FileInfo(s);
                    var item = new ListViewItem(Path.GetFileName(s)) { Tag = s };
                    item.SubItems.Add((fi.Length / 1024).ToString());
                    item.SubItems.Add(fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                    autoList.Items.Add(item);
                }
                autoLabel.Text = $"Auto-saves: {autos.Count} in Autosaves\\{MovieBackupStore.MovieKey(selectedMovie)}\\ — double-click loads like a savestate";
            }
            else
            {
                linkLabel.Text = "No movie selected";
                autoLabel.Text = "No movie selected";
            }
            states.EndUpdate();
            autoList.EndUpdate();
            RefreshHeaderForSelection(selectedMovie);
        }

        void RefreshList()
        {
            var previouslySelected = list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is string prev ? prev : "";
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var file in Directory.EnumerateFiles(moviesDir, "*.m64").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var fi = new FileInfo(file);
                var rom = MovieLauncher.ResolveRomForMovie(_root, _cfg, _library, file);
                var romLabel = rom is null ? "—" : Path.GetFileName(rom);
                var stateCount = MovieStateStore.LinkedStates(_root, file).Count;
                var item = new ListViewItem(Path.GetFileName(file)) { Tag = file };
                item.SubItems.Add(romLabel);
                item.SubItems.Add(stateCount.ToString());
                item.SubItems.Add((fi.Length / 1024).ToString());
                item.SubItems.Add(fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                list.Items.Add(item);
            }
            list.EndUpdate();

            ListViewItem? toSelect = null;
            foreach (ListViewItem item in list.Items)
            {
                if (item.Tag is string path && path.Equals(previouslySelected, StringComparison.OrdinalIgnoreCase))
                {
                    toSelect = item;
                    break;
                }
            }
            toSelect ??= list.Items.Count > 0 ? list.Items[0] : null;
            if (toSelect is not null)
            {
                toSelect.Selected = true;
                toSelect.EnsureVisible();
            }
            RefreshForSelection();
        }

        list.SelectedIndexChanged += (_, _) => RefreshForSelection();
        list.DoubleClick += (_, _) =>
        {
            if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is string movie)
                LaunchMovieFromUi(movie);
        };

        var readOnly = Theme.Check("Read-Only (open movie in write-protected mode)", _cfg.MovieReadOnly);
        readOnly.CheckedChanged += (_, _) =>
        {
            _cfg.MovieReadOnly = readOnly.Checked;
            _cfg.Save(_root);
            SetStatus("Movie double-click: " + (_cfg.MovieReadOnly ? "Read-Only" : "edit mode with backup"));
        };
        readOnly.Margin = new Padding(4, 6, 12, 0);
        toolbar.Controls.Add(readOnly);
        var exportButton = Theme.Button("Export as MP4", primary: true, onClick: (_, _) =>
        {
            if (list.SelectedItems.Count == 0 || list.SelectedItems[0].Tag is not string selectedMovie)
            {
                SetStatus("Select a movie to export as MP4.", Theme.Bad);
                return;
            }
            ExportMovieToMp4(selectedMovie);
        });
        exportButton.Name = "movieExportMp4";
        toolbar.Controls.Add(exportButton);

        var presetLabel = Theme.Label("MP4 preset", Theme.Muted, size: 8.5f);
        presetLabel.Margin = new Padding(4, 8, 4, 0);
        toolbar.Controls.Add(presetLabel);
        var presetCombo = new ComboBox
        {
            Name = "exportPresetCombo",
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 8.5f),
            Width = 220,
            Margin = new Padding(0, 3, 10, 0),
        };
        foreach (var preset in VideoExport.RenderPresets) presetCombo.Items.Add(preset.Label);
        var selectedPreset = VideoExport.NormalizeRenderPreset(_cfg.ExportRenderPreset);
        for (var i = 0; i < VideoExport.RenderPresets.Count; i++)
        {
            if (VideoExport.RenderPresets[i].Id == selectedPreset)
            {
                presetCombo.SelectedIndex = i;
                break;
            }
        }
        if (presetCombo.SelectedIndex < 0 && presetCombo.Items.Count > 0) presetCombo.SelectedIndex = 0;
        presetCombo.SelectedIndexChanged += (_, _) =>
        {
            var index = presetCombo.SelectedIndex;
            if (index < 0 || index >= VideoExport.RenderPresets.Count) return;
            var preset = VideoExport.RenderPresets[index];
            _cfg.ExportRenderPreset = preset.Id;
            _cfg.Save(_root);
            SetStatus("MP4 export preset: " + preset.Label + (preset.VideoFilter is { Length: > 0 } filter
                ? " (" + filter + ")"
                : ""));
        };
        _exportPresetCombo = presetCombo;
        toolbar.Controls.Add(presetCombo);

        var autoWatch = Theme.Check("Auto-Watch & Encode (.avi -> 720p60 MP4)", _cfg.AutoWatchEncode);
        autoWatch.Name = "autoWatchEncode";
        autoWatch.Margin = new Padding(2, 6, 10, 0);
        autoWatch.CheckedChanged += (_, _) =>
        {
            if (_autoWatchSync) return;
            ApplyAutoWatch(autoWatch.Checked, announce: true);
        };
        _autoWatchCheck = autoWatch;
        toolbar.Controls.Add(autoWatch);

        var burnOverlay = Theme.Check("Burn in N64 Input Display & Frame-Counter", _cfg.ExportBurnInputOverlay);
        burnOverlay.Name = "burnInputOverlay";
        burnOverlay.Margin = new Padding(2, 6, 10, 0);
        burnOverlay.CheckedChanged += (_, _) =>
        {
            _cfg.ExportBurnInputOverlay = burnOverlay.Checked;
            _cfg.Save(_root);
            SetStatus("MP4 export input display: " + (_cfg.ExportBurnInputOverlay ? "burned in (ASS overlay)" : "off"));
        };
        toolbar.Controls.Add(burnOverlay);

        toolbar.Controls.Add(Theme.Button("Refresh", onClick: (_, _) =>
        {
            profiles = RamProfileStore.Load(_root);
            RefreshProfileCombo(_cfg.TasRamProfileName);
            RefreshList();
            SetStatus($"M64S: {list.Items.Count} movie(s) in {moviesDir}");
        }));
        toolbar.Controls.Add(Theme.Button("Sort states now", onClick: (_, _) =>
        {
            var notes = MovieStateStore.Sweep(_root);
            RefreshList();
            SetStatus(notes.Count > 0 ? "Savestates: " + string.Join("; ", notes) : "Savestates: nothing to move", Theme.Good);
        }));
        toolbar.Controls.Add(Theme.Button("Open movies folder", onClick: (_, _) => OpenFolder(moviesDir)));
        toolbar.Controls.Add(Theme.Button("Open savestates folder", onClick: (_, _) => OpenFolder(MovieStateStore.StatesDir(_root))));
        toolbar.Controls.Add(Theme.Button("Open autosaves folder", onClick: (_, _) => OpenFolder(FolderLayout.AutosavesDir(_root))));

        split.Controls.Add(left, 0, 0);
        split.Controls.Add(right, 1, 0);
        body.Controls.Add(split);
        RefreshList();
        return page;
    }

    private Control BuildSavestatesPage()
    {
        var (page, toolbar, body) = MakePage();
        var statesDir = MovieStateStore.StatesDir(_root);
        var moviesDir = MovieStateStore.MoviesDir(_root);
        Directory.CreateDirectory(statesDir);

        var list = Theme.List();
        AddColumn(list, "Savestate", 330);
        AddColumn(list, "Movie", 280);
        AddColumn(list, "Size KB", 90);
        AddColumn(list, "Modified", 150);

        void RefreshList()
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var file in Directory.EnumerateFiles(statesDir)
                         .Where(MovieStateStore.IsStateFile)
                         .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var fi = new FileInfo(file);
                var movie = MovieStateStore.FindMovieForState(_root, file);
                var item = new ListViewItem(Path.GetFileName(file)) { Tag = file };
                item.SubItems.Add(movie is null ? "—" : Path.GetFileName(movie));
                item.SubItems.Add((fi.Length / 1024).ToString());
                item.SubItems.Add(fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                list.Items.Add(item);
            }
            list.EndUpdate();
        }

        list.DoubleClick += (_, _) =>
        {
            if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is string state)
                LaunchStateFromUi(state);
        };

        toolbar.Controls.Add(Theme.Button("Refresh", onClick: (_, _) =>
        {
            RefreshList();
            SetStatus($"SAVESTATES: {list.Items.Count} state(s) in {statesDir} — double-click starts Mupen");
        }));
        toolbar.Controls.Add(Theme.Button("Sort states now", onClick: (_, _) =>
        {
            var notes = MovieStateStore.Sweep(_root);
            RefreshList();
            SetStatus(notes.Count > 0 ? "Savestates: " + string.Join("; ", notes) : "Savestates: nothing to move", Theme.Good);
        }));
        toolbar.Controls.Add(Theme.Button("Open savestates folder", onClick: (_, _) => OpenFolder(statesDir)));
        if (Directory.Exists(moviesDir))
            toolbar.Controls.Add(Theme.Button("Open movies folder", onClick: (_, _) => OpenFolder(moviesDir)));

        body.Controls.Add(list);
        RefreshList();
        return page;
    }
}
