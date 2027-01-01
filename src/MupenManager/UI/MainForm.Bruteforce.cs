using System.Diagnostics;
using System.Text;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private System.Windows.Forms.Timer? _bruteTimer;
    private Process? _bruteProcess;
    private string _bruteStatusPath = "";
    private string _bruteChainPath = "";
    private string _bruteScriptPath = "";
    private Action<BruteforceStatus?>? _bruteStatusSink;
    private readonly StringBuilder _bruteLog = new();
    private string _bruteLastSignature = "";

    private int _bruteObjectiveIndex;
    private decimal _bruteTargetX;
    private decimal _bruteTargetY;
    private decimal _bruteTargetZ;
    private decimal _bruteTargetRngIndex;
    private decimal _bruteFromFrame;
    private decimal _bruteToFrame = 15;
    private decimal _bruteAttemptsPerStep = 3500;
    private bool _bruteAntiBonk = true;
    private bool _bruteAllowA;
    private bool _bruteAllowB = true;
    private bool _bruteAllowZ;
    private bool _bruteAutoChain = true;
    private string _brutePresetId = BruteforcePresets.CustomId;

    private void EnsureBruteTimer()
    {
        if (_bruteTimer is not null) return;
        _bruteTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _bruteTimer.Tick += (_, _) => PollBruteforce();
        _bruteTimer.Start();
    }

    private void PollBruteforce()
    {
        if (_bruteProcess is null)
        {
            _bruteTimer?.Stop();
            return;
        }

        var status = _bruteStatusPath.Length > 0 ? BruteforceStatus.TryRead(_bruteStatusPath) : null;
        _bruteStatusSink?.Invoke(status);

        if (!_bruteProcess.HasExited) return;

        var final = _bruteStatusPath.Length > 0 ? BruteforceStatus.TryRead(_bruteStatusPath) : null;
        _bruteStatusSink?.Invoke(final);
        var state = final?.Get("state") ?? "";
        _bruteProcess.Dispose();
        _bruteProcess = null;
        _bruteTimer?.Stop();
        AppendBruteLog("Mupen exited" + (state.Length > 0 ? $" — Status: {state}" : ""));
        SetStatus("Bruteforcer stopped" + (state.Length > 0 ? $" ({state})" : ""), Theme.Good);
    }

    private void AppendBruteLog(string line)
    {
        _bruteLog.AppendLine($"[{DateTime.Now:HH:mm:ss}] {line}");
        var text = _bruteLog.ToString();
        if (text.Length > 60000) _bruteLog.Remove(0, text.Length - 40000);
        _bruteStatusSink?.Invoke(null);
    }

    private string BruteStem(string moviePath) => GameLibrary.Slug(Path.GetFileNameWithoutExtension(moviePath));

    private BruteforceConfig BuildBruteConfig(string startStatePath, string moviePath)
    {
        var luas = Path.Combine(_root, "Luas");
        Directory.CreateDirectory(luas);
        var stem = BruteStem(moviePath);
        return new BruteforceConfig
        {
            StartStatePath = Path.GetFullPath(startStatePath),
            MoviePath = Path.GetFullPath(moviePath),
            Objective = _bruteObjectiveIndex switch
            {
                1 => BruteforceObjective.YPos,
                2 => BruteforceObjective.Distance,
                3 => BruteforceObjective.RngIndex,
                4 => BruteforceObjective.LongjumpDistance,
                5 => BruteforceObjective.NegHSpeed,
                _ => BruteforceObjective.HSpeed,
            },
            TargetX = (double)_bruteTargetX,
            TargetY = (double)_bruteTargetY,
            TargetZ = (double)_bruteTargetZ,
            TargetRngIndex = (int)_bruteTargetRngIndex,
            RngAddress = Sm64Rng.DefaultRngAddress,
            FromFrame = (int)_bruteFromFrame,
            ToFrame = (int)_bruteToFrame,
            AttemptsPerStep = (int)_bruteAttemptsPerStep,
            AntiBonk = _bruteAntiBonk,
            AllowA = _bruteAllowA,
            AllowB = _bruteAllowB,
            AllowZ = _bruteAllowZ,
            AutoChain = _bruteAutoChain,
            TrickPreset = _brutePresetId,
            ChainStatePath = Path.Combine(luas, stem + "_chain_current.st"),
            ChainFilePath = Path.Combine(luas, stem + "_best_chain.txt"),
            StatusFilePath = Path.Combine(luas, stem + "_status.txt"),
        };
    }

    private bool BruteBusy()
    {
        if (_bruteProcess is not null && !_bruteProcess.HasExited)
        {
            SetStatus("Bruteforce/Replay is still running — exit Mupen first.", Theme.Bad);
            return true;
        }
        if (MovieSessionActive)
        {
            SetStatus("A Mupen movie session is still active. Exit it first.", Theme.Bad);
            return true;
        }
        return false;
    }

    private bool ValidateFrameWindow()
    {
        if (_bruteToFrame < _bruteFromFrame)
        {
            SetStatus("TO_FRAME must be greater than or equal to FROM_FRAME.", Theme.Bad);
            return false;
        }
        return true;
    }

    private void StartBruteforce(string startState, string moviePath)
    {
        if (BruteBusy()) return;
        if (!ValidateFrameWindow()) return;
        if (!File.Exists(startState)) { SetStatus("Start savestate not found: " + startState, Theme.Bad); return; }
        if (!File.Exists(moviePath)) { SetStatus("Target .m64 not found: " + moviePath, Theme.Bad); return; }

        var cfg = BuildBruteConfig(startState, moviePath);
        var rom = MovieLauncher.ResolveRomForMovie(_root, _cfg, _library, moviePath);
        if (rom is null) { SetStatus("No matching ROM found for the movie.", Theme.Bad); return; }

        try
        {
            var luas = Path.Combine(_root, "Luas");
            Directory.CreateDirectory(luas);
            _bruteScriptPath = Path.Combine(luas, BruteStem(moviePath) + "_bruteforce.lua");
            _bruteChainPath = cfg.ChainFilePath;
            _bruteStatusPath = cfg.StatusFilePath;

            if (File.Exists(cfg.ChainFilePath))
            {
                var backup = FolderLayout.BackupPath(_root, "bruteforce-chain-" + BruteStem(moviePath));
                File.Copy(cfg.ChainFilePath, backup, overwrite: true);
            }
            if (File.Exists(cfg.ChainFilePath)) File.Delete(cfg.ChainFilePath);
            if (File.Exists(cfg.ChainStatePath)) File.Delete(cfg.ChainStatePath);
            if (File.Exists(cfg.StatusFilePath)) File.Delete(cfg.StatusFilePath);

            FileUtil.WriteAllTextAtomic(_bruteScriptPath, BruteforceGenerator.GenerateSearchScript(cfg));
            _bruteLog.Clear();
            _bruteLastSignature = "";
            var frames = Math.Max(1, cfg.ToFrame - cfg.FromFrame + 1);
            AppendBruteLog($"Bruteforce: {BruteforceGenerator.ObjectiveId(cfg.Objective)}, preset {BruteforcePresets.LabelFor(cfg.TrickPreset)}, window {cfg.FromFrame}..{cfg.ToFrame} ({frames} frames), {cfg.AttemptsPerStep} attempts/step, Anti-Bonk={(cfg.AntiBonk ? "on" : "off")}, Auto-Chain={(cfg.AutoChain ? "on" : "off")}");
            if (cfg.Objective == BruteforceObjective.RngIndex)
                AppendBruteLog($"Target RNG index: {cfg.TargetRngIndex} = RNG 0x{Sm64Rng.ValueOf(cfg.TargetRngIndex):X4} at memory.readword(0x{cfg.RngAddress:X8})");

            var process = MovieLauncher.LaunchWithScript(_root, _cfg, rom, _bruteScriptPath);
            _bruteProcess = process;
            EnsureBruteTimer();
            AppendBruteLog($"Lua: {_bruteScriptPath}");
            AppendBruteLog($"Mupen started: {Path.GetFileName(rom)} — PID {process.Id}");
            SetStatus($"Bruteforce started with {Path.GetFileName(rom)} — PID {process.Id}", Theme.Good);
        }
        catch (Exception ex)
        {
            SetStatus("Bruteforce start failed: " + ex.Message, Theme.Bad);
            MessageBox.Show(this, ex.Message, "Bruteforce start failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void StartReplay(string startState, string moviePath)
    {
        if (BruteBusy()) return;
        if (!ValidateFrameWindow()) return;
        if (!File.Exists(startState)) { SetStatus("Start savestate not found: " + startState, Theme.Bad); return; }
        if (!File.Exists(moviePath)) { SetStatus("Target .m64 not found: " + moviePath, Theme.Bad); return; }

        var cfg = BuildBruteConfig(startState, moviePath);
        if (!File.Exists(cfg.ChainFilePath))
        {
            SetStatus("No record chain found: " + cfg.ChainFilePath + " — run Bruteforce first.", Theme.Bad);
            return;
        }
        var rom = MovieLauncher.ResolveRomForMovie(_root, _cfg, _library, moviePath);
        if (rom is null) { SetStatus("No matching ROM found for the movie.", Theme.Bad); return; }

        try
        {
            var luas = Path.Combine(_root, "Luas");
            Directory.CreateDirectory(luas);
            _bruteScriptPath = Path.Combine(luas, BruteStem(moviePath) + "_replay.lua");
            _bruteChainPath = cfg.ChainFilePath;
            _bruteStatusPath = cfg.StatusFilePath;
            if (File.Exists(cfg.StatusFilePath)) File.Delete(cfg.StatusFilePath);
            FileUtil.WriteAllTextAtomic(_bruteScriptPath, BruteforceGenerator.GenerateReplayScript(cfg));

            _bruteLog.Clear();
            _bruteLastSignature = "";
            AppendBruteLog($"Replay mode: chain {Path.GetFileName(cfg.ChainFilePath)} → {Path.GetFileName(moviePath)} (Read-Only off, .m64 backup is created)");

            var process = MovieLauncher.LaunchReplay(_root, _cfg, moviePath, rom, _bruteScriptPath);
            _bruteProcess = process;
            BeginLinkedSession(process, moviePath);
            EnsureBruteTimer();
            AppendBruteLog($"Mupen started: {Path.GetFileName(rom)} — PID {process.Id}");
            SetStatus($"Replay started with {Path.GetFileName(rom)} — movie backup created, PID {process.Id}", Theme.Good);
        }
        catch (Exception ex)
        {
            if (_stateWatcher is not null) _stateWatcher.Enabled = true;
            SetStatus("Replay start failed: " + ex.Message, Theme.Bad);
            MessageBox.Show(this, ex.Message, "Replay start failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private Control BuildBruteforcerPage()
    {
        var (page, toolbar, body) = MakePage();
        var luasDir = Path.Combine(_root, "Luas");
        Directory.CreateDirectory(luasDir);
        _bruteObjectiveIndex = Math.Clamp(_cfg.BruteforceObjective, 0, 5);
        _bruteTargetRngIndex = Math.Clamp(_cfg.BruteforceTargetRngIndex, Sm64Rng.MinIndex, Sm64Rng.MaxIndex);
        _brutePresetId = BruteforcePresets.NormalizeId(_cfg.BruteforcePreset);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 460));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // ---- left: configuration ----
        var leftScroll = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, AutoScroll = true, Margin = new Padding(0, 0, 12, 0) };
        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void AddRow(string label, Control control)
        {
            var row = form.RowCount++;
            form.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var l = Theme.Label(label, Theme.Muted);
            l.MaximumSize = new Size(168, 0);
            l.Margin = new Padding(0, 7, 6, 4);
            l.Anchor = AnchorStyles.Left;
            control.Margin = new Padding(0, 3, 0, 3);
            control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            form.Controls.Add(l, 0, row);
            form.Controls.Add(control, 1, row);
        }

        Panel PathRow(TextBox box, string filter, string title, string initialDir, Action<string> onPicked)
        {
            var panel = new Panel { Height = 30, BackColor = Theme.Bg, Margin = new Padding(0, 2, 0, 2), Dock = DockStyle.Fill };
            var browse = Theme.Button("…", onClick: (_, _) =>
            {
                using var dlg = new OpenFileDialog
                {
                    Title = title,
                    Filter = filter,
                    InitialDirectory = Directory.Exists(initialDir) ? initialDir : _root,
                };
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    box.Text = dlg.FileName;
                    onPicked(dlg.FileName);
                    _cfg.Save(_root);
                }
            });
            browse.Dock = DockStyle.Right;
            browse.Width = 34;
            browse.Margin = Padding.Empty;
            var inner = new Panel { Dock = DockStyle.Fill, Height = 28, BackColor = Theme.Bg };
            inner.Controls.Add(box);
            inner.Controls.Add(browse);
            panel.Controls.Add(inner);
            return panel;
        }

        TextBox MakePathBox(string initial) => new()
        {
            Text = initial,
            Dock = DockStyle.Fill,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9f),
        };

        var moviesDir = MovieStateStore.MoviesDir(_root);
        var statesDir = MovieStateStore.StatesDir(_root);
        var startStateInitial = _cfg.BruteforceStartState.Length > 0 && File.Exists(_cfg.BruteforceStartState)
            ? _cfg.BruteforceStartState
            : "";
        var movieInitial = _cfg.BruteforceMovie.Length > 0 && File.Exists(_cfg.BruteforceMovie)
            ? _cfg.BruteforceMovie
            : "";
        var startStateBox = MakePathBox(startStateInitial);
        var movieBox = MakePathBox(movieInitial);
        var startPanel = PathRow(startStateBox, "Savestates|*.st;*.savestate|All files|*.*", "Choose start savestate", statesDir,
            picked => _cfg.BruteforceStartState = picked);
        var moviePanel = PathRow(movieBox, "Mupen Movies|*.m64|All files|*.*", "Choose target .m64", moviesDir,
            picked => _cfg.BruteforceMovie = picked);
        startStateBox.TextChanged += (_, _) => { _cfg.BruteforceStartState = startStateBox.Text.Trim(); };
        movieBox.TextChanged += (_, _) => { _cfg.BruteforceMovie = movieBox.Text.Trim(); };
        AddRow("Start-Savestate (.st)", startPanel);
        AddRow("Target .m64", moviePanel);

        var objective = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f),
        };
        objective.Items.AddRange(new object[]
        {
            "Max horizontal speed (hSpeed)",
            "Max Y height (yPos)",
            "Min 3D distance to target (x, y, z)",
            "Reach target RNG index",
            "Max longjump distance (X/Z from start)",
            "Max negative hSpeed (BLJ / backwards speed)",
        });
        objective.Name = "bruteObjective";
        objective.SelectedIndex = Math.Clamp(_bruteObjectiveIndex, 0, 5);
        Action? markCustomPreset = null;
        var applyingPreset = false;

        NumericUpDown MakeNum(decimal value, decimal min, decimal max, int decimals, string? name = null)
        {
            return new NumericUpDown
            {
                Name = name ?? "",
                Minimum = min,
                Maximum = max,
                DecimalPlaces = decimals,
                Value = Math.Clamp(value, min, max),
                BackColor = Theme.PanelAlt,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9.5f),
                Width = 120,
            };
        }

        var targetX = MakeNum(_bruteTargetX, -1000000m, 1000000m, 3);
        var targetY = MakeNum(_bruteTargetY, -1000000m, 1000000m, 3);
        var targetZ = MakeNum(_bruteTargetZ, -1000000m, 1000000m, 3);
        targetX.Width = 78;
        targetY.Width = 78;
        targetZ.Width = 78;
        var targetPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Margin = Padding.Empty };
        targetPanel.Controls.Add(targetX);
        targetPanel.Controls.Add(targetY);
        targetPanel.Controls.Add(targetZ);

        var targetRngIndex = MakeNum(_bruteTargetRngIndex, Sm64Rng.MinIndex, Sm64Rng.MaxIndex, 0, "bruteTargetRngIndex");
        targetRngIndex.Width = 88;
        var targetRngValueLabel = Theme.Label("", Theme.Muted, size: 8.5f);
        targetRngValueLabel.Name = "bruteTargetRngValue";
        targetRngValueLabel.MaximumSize = new Size(185, 0);
        targetRngValueLabel.Margin = new Padding(6, 7, 0, 0);
        var targetRngPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Margin = Padding.Empty };
        targetRngPanel.Controls.Add(targetRngIndex);
        targetRngPanel.Controls.Add(targetRngValueLabel);

        void UpdateTargetRngLabel()
        {
            var index = (int)targetRngIndex.Value;
            targetRngValueLabel.Text = $"= RNG 0x{Sm64Rng.ValueOf(index):X4} (memory.readword(0x{Sm64Rng.DefaultRngAddress:X8}))";
        }
        UpdateTargetRngLabel();

        void UpdateTargetEnabled()
        {
            var xyzOn = objective.SelectedIndex == 2;
            targetX.Enabled = xyzOn;
            targetY.Enabled = xyzOn;
            targetZ.Enabled = xyzOn;
            var rngOn = objective.SelectedIndex == 3;
            targetRngIndex.Enabled = rngOn;
            targetRngValueLabel.ForeColor = rngOn ? Theme.Muted : Theme.Blend(Theme.Muted, Theme.Bg, 0.45f);
        }
        objective.SelectedIndexChanged += (_, _) =>
        {
            _bruteObjectiveIndex = objective.SelectedIndex;
            _cfg.BruteforceObjective = _bruteObjectiveIndex;
            _cfg.Save(_root);
            UpdateTargetEnabled();
            markCustomPreset?.Invoke();
        };
        UpdateTargetEnabled();

        var fromFrame = MakeNum(_bruteFromFrame, 0, 100000, 0, "bruteFromFrame");
        var toFrame = MakeNum(_bruteToFrame, 0, 100000, 0, "bruteToFrame");
        var attempts = MakeNum(_bruteAttemptsPerStep, 1, 1000000, 0, "bruteAttempts");

        var antiBonk = Theme.Check("Anti-Bonk filter (discards bonk actions)", _bruteAntiBonk);
        antiBonk.Name = "bruteAntiBonk";
        var allowA = Theme.Check("Allow A", _bruteAllowA);
        allowA.Name = "bruteAllowA";
        var allowB = Theme.Check("Allow B", _bruteAllowB);
        allowB.Name = "bruteAllowB";
        var allowZ = Theme.Check("Allow Z", _bruteAllowZ);
        allowZ.Name = "bruteAllowZ";
        var allowPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Margin = Padding.Empty };
        allowPanel.Controls.Add(allowA);
        allowPanel.Controls.Add(allowB);
        allowPanel.Controls.Add(allowZ);
        var autoChain = Theme.Check("Auto-Chaining (new anchor + continue)", _bruteAutoChain);
        autoChain.Name = "bruteAutoChain";
        var stickNote = Theme.Label("Analog stick is always allowed (-127..127).", Theme.Muted, size: 8.5f);
        stickNote.Margin = new Padding(0, 2, 0, 2);

        // ---- SM64 trick presets ----
        var presetCombo = new ComboBox
        {
            Name = "brutePreset",
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f),
            Width = 270,
        };
        foreach (var preset in BruteforcePresets.All) presetCombo.Items.Add(preset.Label);
        var presetDescription = Theme.Label("", Theme.Muted, size: 8.5f);
        presetDescription.Name = "brutePresetDescription";
        presetDescription.MaximumSize = new Size(270, 0);
        var presetPanel = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        presetPanel.Controls.Add(presetCombo);
        presetPanel.Controls.Add(presetDescription);

        void UpdatePresetDescription()
        {
            var preset = BruteforcePresets.Find(_brutePresetId);
            presetDescription.Text = preset?.Description ?? BruteforcePresets.All[0].Description;
        }

        void ApplyPreset(BruteforcePreset preset)
        {
            applyingPreset = true;
            try
            {
                objective.SelectedIndex = preset.Objective switch
                {
                    BruteforceObjective.YPos => 1,
                    BruteforceObjective.Distance => 2,
                    BruteforceObjective.RngIndex => 3,
                    BruteforceObjective.LongjumpDistance => 4,
                    BruteforceObjective.NegHSpeed => 5,
                    _ => 0,
                };
                fromFrame.Value = Math.Clamp(preset.FromFrame, (int)fromFrame.Minimum, (int)fromFrame.Maximum);
                toFrame.Value = Math.Clamp(preset.ToFrame, (int)toFrame.Minimum, (int)toFrame.Maximum);
                attempts.Value = Math.Clamp(preset.AttemptsPerStep, attempts.Minimum, attempts.Maximum);
                antiBonk.Checked = preset.AntiBonk;
                allowA.Checked = preset.AllowA;
                allowB.Checked = preset.AllowB;
                allowZ.Checked = preset.AllowZ;
                autoChain.Checked = preset.AutoChain;
                _bruteObjectiveIndex = objective.SelectedIndex;
                _cfg.BruteforceObjective = _bruteObjectiveIndex;
                _bruteFromFrame = fromFrame.Value;
                _bruteToFrame = toFrame.Value;
                _bruteAttemptsPerStep = attempts.Value;
                _bruteAntiBonk = antiBonk.Checked;
                _bruteAllowA = allowA.Checked;
                _bruteAllowB = allowB.Checked;
                _bruteAllowZ = allowZ.Checked;
                _bruteAutoChain = autoChain.Checked;
                UpdateTargetEnabled();
            }
            finally
            {
                applyingPreset = false;
            }
        }

        var initialPresetIndex = 0;
        for (var i = 0; i < BruteforcePresets.All.Count; i++)
        {
            if (BruteforcePresets.All[i].Id != _brutePresetId) continue;
            initialPresetIndex = i;
            break;
        }
        presetCombo.SelectedIndex = initialPresetIndex;
        var initialPreset = BruteforcePresets.Find(_brutePresetId);
        if (initialPreset is not null && initialPreset.Id != BruteforcePresets.CustomId) ApplyPreset(initialPreset);
        UpdatePresetDescription();

        presetCombo.SelectedIndexChanged += (_, _) =>
        {
            if (presetCombo.SelectedIndex < 0 || presetCombo.SelectedIndex >= BruteforcePresets.All.Count) return;
            var preset = BruteforcePresets.All[presetCombo.SelectedIndex];
            _brutePresetId = preset.Id;
            _cfg.BruteforcePreset = preset.Id;
            if (preset.Id != BruteforcePresets.CustomId) ApplyPreset(preset);
            UpdatePresetDescription();
            _cfg.Save(_root);
            SetStatus("Bruteforce preset: " + preset.Label);
        };

        markCustomPreset = () =>
        {
            if (applyingPreset || _brutePresetId == BruteforcePresets.CustomId) return;
            _brutePresetId = BruteforcePresets.CustomId;
            _cfg.BruteforcePreset = BruteforcePresets.CustomId;
            var customIndex = 0;
            for (var i = 0; i < BruteforcePresets.All.Count; i++)
            {
                if (BruteforcePresets.All[i].Id != BruteforcePresets.CustomId) continue;
                customIndex = i;
                break;
            }
            if (presetCombo.SelectedIndex != customIndex)
            {
                applyingPreset = true;
                try { presetCombo.SelectedIndex = customIndex; }
                finally { applyingPreset = false; }
            }
            UpdatePresetDescription();
            _cfg.Save(_root);
        };

        var takePosButton = Theme.Button("Apply current Mario XYZ", onClick: (_, _) =>
        {
            if (!MarioPosFile.TryRead(FolderLayout.MarioPosPath(_root), out var pos, out var readError))
            {
                SetStatus(readError, Theme.Bad);
                return;
            }
            targetX.Value = Math.Clamp((decimal)Math.Clamp(pos.X, -1000000.0, 1000000.0), targetX.Minimum, targetX.Maximum);
            targetY.Value = Math.Clamp((decimal)Math.Clamp(pos.Y, -1000000.0, 1000000.0), targetY.Minimum, targetY.Maximum);
            targetZ.Value = Math.Clamp((decimal)Math.Clamp(pos.Z, -1000000.0, 1000000.0), targetZ.Minimum, targetZ.Maximum);
            _bruteTargetX = targetX.Value;
            _bruteTargetY = targetY.Value;
            _bruteTargetZ = targetZ.Value;
            if (objective.SelectedIndex != 2)
            {
                objective.SelectedIndex = 2;
                _cfg.BruteforceObjective = 2;
                _cfg.Save(_root);
            }
            UpdateTargetEnabled();
            SetStatus(
                string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"Mario XYZ taken over: X={pos.X:0.###} Y={pos.Y:0.###} Z={pos.Z:0.###}"),
                Theme.Good);
        });
        takePosButton.Name = "bruteTakeMarioPos";
        var takePosPanel = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        takePosPanel.Controls.Add(takePosButton);
        var takePosNote = Theme.Label("reads mario_pos.txt from the SM64 TAS-HUD", Theme.Muted, size: 8.5f);
        takePosNote.MaximumSize = new Size(280, 0);
        takePosNote.Margin = new Padding(2, 4, 0, 0);
        takePosPanel.Controls.Add(takePosNote);

        AddRow("SM64 Trick-Presets", presetPanel);
        AddRow("Objective", objective);
        AddRow("Target RNG index (0..65113)", targetRngPanel);
        AddRow("Target X / Y / Z (distance)", targetPanel);
        AddRow("Live Mario position", takePosPanel);
        AddRow("From frame (FROM_FRAME)", fromFrame);
        AddRow("To frame (TO_FRAME)", toFrame);
        AddRow("ATTEMPTS_PER_STEP", attempts);
        AddRow("Filter", antiBonk);
        AddRow("Allowed buttons", allowPanel);
        AddRow("Chaining", autoChain);
        AddRow("", stickNote);

        var hint = Theme.Label(
            "Workflow: choose start savestate + target .m64, set window FROM_FRAME..TO_FRAME, start. Mupen loads " +
            "the generated Lua via --lua; frames up to FROM_FRAME run neutral, only FROM_FRAME..TO_FRAME is " +
            "mutated and measured. \"Reach target RNG index\" matches memory.readword(0x8038EEE0) against the " +
            "value for the target index (SM64LuaRedux table) and stops on the hit frame; use a loading-screen " +
            "savestate and a window covering the loading inputs. The preset list fills objective, buttons, window " +
            "and attempts for Sign-Dive, BLJ, Longjump and the Loading-Screen RNG Finder; manual edits switch back " +
            "to Custom. Status/attempts/record show on the right. Replay " +
            "opens the .m64 in edit mode (backup in Backups\\) and injects the chain from the start savestate.",
            Theme.Muted, size: 8.5f);
        hint.MaximumSize = new Size(440, 0);
        hint.Margin = new Padding(0, 10, 0, 4);
        AddRow("", hint);

        leftScroll.Controls.Add(form);

        // ---- right: live status + log ----
        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Label StatusLine(string text, bool bold = false)
        {
            var lbl = Theme.Label(text, Theme.Muted, bold: bold);
            lbl.AutoSize = false;
            lbl.Dock = DockStyle.Fill;
            lbl.TextAlign = ContentAlignment.MiddleLeft;
            lbl.AutoEllipsis = true;
            lbl.Margin = Padding.Empty;
            return lbl;
        }

        var stateLabel = StatusLine("Status: ready", bold: true);
        var attemptsLabel = StatusLine("Attempts: 0 / 0   (Stage 0)");
        var bestLabel = StatusLine("Best value: —   |   Anchor: —");
        var chainLabel = StatusLine("Saved chain: 0 frames");

        var logBox = Theme.TextBox("", multiline: true, readOnly: true);
        logBox.Dock = DockStyle.Fill;
        logBox.ScrollBars = ScrollBars.Both;
        logBox.WordWrap = false;
        logBox.Font = new Font("Consolas", 9f);
        logBox.Margin = Padding.Empty;

        right.Controls.Add(stateLabel, 0, 0);
        right.Controls.Add(attemptsLabel, 0, 1);
        right.Controls.Add(bestLabel, 0, 2);
        right.Controls.Add(chainLabel, 0, 3);
        right.Controls.Add(logBox, 0, 4);

        layout.Controls.Add(leftScroll, 0, 0);
        layout.Controls.Add(right, 1, 0);
        body.Controls.Add(layout);

        // ---- live status sink ----
        void ApplyStatus(BruteforceStatus? st)
        {
            if (logBox.IsDisposed) return;
            if (st is null)
            {
                logBox.Text = _bruteLog.ToString();
                return;
            }
            var mode = st.Get("mode");
            var state = st.Get("state");
            var objectiveId = st.Get("objective");
            var iteration = st.Integer("iteration");
            var perStep = st.Integer("attempts_per_step");
            var stage = st.Integer("stage");
            var chainFrames = st.Integer("chain_frames");
            var best = st.Get("best_value");
            var global = st.Get("global_best");
            var done = st.Get("done") == "1";

            if (mode == "replay")
            {
                stateLabel.Text = $"Status: Replay — {state}" + (done ? " (done)" : "");
                attemptsLabel.Text = $"Replay frame: {st.Integer("replay_frame")} / {chainFrames}";
                bestLabel.Text = "Goal: inject chain into the .m64";
                chainLabel.Text = $"Saved chain: {chainFrames} frames";
            }
            else
            {
                var unit = objectiveId switch
                {
                    "hSpeed" => "hSpeed",
                    "negHSpeed" => "negHSpeed",
                    "yPos" => "yPos",
                    "distance" => "distance",
                    "longjump" => "longjump distance",
                    "rngIndex" => "RNG index",
                    _ => objectiveId,
                };
                var fromFrame = st.Integer("from_frame");
                var toFrame = st.Integer("to_frame");
                stateLabel.Text = $"Status: {state}   (Objective: {unit}, window: {fromFrame}..{toFrame})";
                attemptsLabel.Text = $"Attempts: {iteration} / {perStep}   (Stage {stage})";
                if (objectiveId == "rngIndex")
                {
                    var currentRng = st.Integer("current_rng");
                    var targetRng = st.Integer("target_rng");
                    var targetIndex = st.Integer("target_rng_index");
                    var currentIndex = Sm64Rng.IndexOf(currentRng);
                    var currentIndexText = currentIndex >= 0 ? currentIndex.ToString() : "unreachable";
                    bestLabel.Text = $"RNG: 0x{currentRng:X4} (Index {currentIndexText})   |   Target index {targetIndex} = 0x{targetRng:X4}";
                }
                else
                {
                    bestLabel.Text = $"Best value: {best}   |   Anchor: {global}";
                }
                chainLabel.Text = $"Saved chain: {chainFrames} frames   |   Segment: {toFrame - fromFrame + 1} frames";
            }

            var signature = $"{mode}|{state}|{stage}|{chainFrames}";
            if (signature != _bruteLastSignature)
            {
                _bruteLastSignature = signature;
                var line = mode == "replay"
                    ? $"Replay: {state} ({st.Integer("replay_frame")}/{chainFrames})"
                    : $"Stage {stage}: {state} — attempt {iteration}/{perStep}, value {best}, chain {chainFrames} frames";
                _bruteLog.AppendLine($"[{DateTime.Now:HH:mm:ss}] {line}");
                if (_bruteLog.Length > 60000) _bruteLog.Remove(0, _bruteLog.Length - 40000);
                logBox.Text = _bruteLog.ToString();
                logBox.SelectionStart = logBox.TextLength;
                logBox.ScrollToCaret();
            }
            else
            {
                logBox.Text = _bruteLog.ToString();
            }
        }

        Action<BruteforceStatus?> statusSink = ApplyStatus;
        _bruteStatusSink = statusSink;
        page.Disposed += (_, _) =>
        {
            if (ReferenceEquals(_bruteStatusSink, statusSink)) _bruteStatusSink = null;
        };
        logBox.Text = _bruteLog.ToString();
        if (_bruteStatusPath.Length > 0) ApplyStatus(BruteforceStatus.TryRead(_bruteStatusPath));

        // ---- toolbar actions ----
        toolbar.Controls.Add(Theme.Button("Generate & start Bruteforce Lua", primary: true, onClick: (_, _) =>
        {
            _cfg.BruteforceStartState = startStateBox.Text.Trim();
            _cfg.BruteforceMovie = movieBox.Text.Trim();
            _cfg.Save(_root);
            StartBruteforce(_cfg.BruteforceStartState, _cfg.BruteforceMovie);
        }));
        toolbar.Controls.Add(Theme.Button("Inject record into .m64 (Replay mode)", onClick: (_, _) =>
        {
            _cfg.BruteforceStartState = startStateBox.Text.Trim();
            _cfg.BruteforceMovie = movieBox.Text.Trim();
            _cfg.Save(_root);
            StartReplay(_cfg.BruteforceStartState, _cfg.BruteforceMovie);
        }));
        toolbar.Controls.Add(Theme.Button("Show Lua", onClick: (_, _) =>
        {
            if (_bruteScriptPath.Length > 0 && File.Exists(_bruteScriptPath))
                Process.Start(new ProcessStartInfo(_bruteScriptPath) { UseShellExecute = true });
            else
                SetStatus("No Lua generated yet.", Theme.Bad);
        }));
        toolbar.Controls.Add(Theme.Button("Open Luas folder", onClick: (_, _) => OpenFolder(luasDir)));

        // Bind control changes back to remembered settings.
        fromFrame.ValueChanged += (_, _) => { _bruteFromFrame = fromFrame.Value; markCustomPreset?.Invoke(); };
        toFrame.ValueChanged += (_, _) => { _bruteToFrame = toFrame.Value; markCustomPreset?.Invoke(); };
        attempts.ValueChanged += (_, _) => { _bruteAttemptsPerStep = attempts.Value; markCustomPreset?.Invoke(); };
        targetX.ValueChanged += (_, _) => _bruteTargetX = targetX.Value;
        targetY.ValueChanged += (_, _) => _bruteTargetY = targetY.Value;
        targetZ.ValueChanged += (_, _) => _bruteTargetZ = targetZ.Value;
        targetRngIndex.ValueChanged += (_, _) =>
        {
            _bruteTargetRngIndex = targetRngIndex.Value;
            _cfg.BruteforceTargetRngIndex = (int)targetRngIndex.Value;
            _cfg.Save(_root);
            UpdateTargetRngLabel();
        };
        antiBonk.CheckedChanged += (_, _) => { _bruteAntiBonk = antiBonk.Checked; markCustomPreset?.Invoke(); };
        allowA.CheckedChanged += (_, _) => { _bruteAllowA = allowA.Checked; markCustomPreset?.Invoke(); };
        allowB.CheckedChanged += (_, _) => { _bruteAllowB = allowB.Checked; markCustomPreset?.Invoke(); };
        allowZ.CheckedChanged += (_, _) => { _bruteAllowZ = allowZ.Checked; markCustomPreset?.Invoke(); };
        autoChain.CheckedChanged += (_, _) => { _bruteAutoChain = autoChain.Checked; markCustomPreset?.Invoke(); };

        // Sync controls with remembered values (initial values already set from fields).
        return page;
    }
}
