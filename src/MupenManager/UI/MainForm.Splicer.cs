using System.Drawing.Drawing2D;
using System.Text;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private Control BuildSplicerPage()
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
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 520));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var leftScroll = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            AutoScroll = true,
            Margin = new Padding(0, 0, 12, 0),
        };
        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void AddRow(string label, Control control)
        {
            var row = form.RowCount++;
            form.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            control.Margin = new Padding(0, 3, 0, 3);
            control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            if (label.Length == 0)
            {
                form.Controls.Add(control, 0, row);
                form.SetColumnSpan(control, 2);
                return;
            }
            var l = Theme.Label(label, Theme.Muted);
            l.MaximumSize = new Size(232, 0);
            l.Margin = new Padding(0, 7, 6, 4);
            l.Anchor = AnchorStyles.Left;
            form.Controls.Add(l, 0, row);
            form.Controls.Add(control, 1, row);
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

        NumericUpDown MakeNum(decimal value, decimal min, decimal max) => new()
        {
            Minimum = min,
            Maximum = max,
            DecimalPlaces = 0,
            Value = Math.Clamp(value, min, max),
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9.5f),
            Width = 150,
        };

        const decimal MaxFrame = 10000000m;
        var initialA = _cfg.SplicerMovieA.Length > 0 && File.Exists(_cfg.SplicerMovieA) ? _cfg.SplicerMovieA : "";
        var initialB = _cfg.SplicerMovieB.Length > 0 && File.Exists(_cfg.SplicerMovieB) ? _cfg.SplicerMovieB : "";

        var movieABox = MakePathBox(initialA);
        movieABox.Name = "splicerMovieA";
        var movieBBox = MakePathBox(initialB);
        movieBBox.Name = "splicerMovieB";

        var initialTrackA = _cfg.SplicerTrackA.Length > 0 && File.Exists(_cfg.SplicerTrackA)
            ? _cfg.SplicerTrackA
            : initialA.Length > 0 ? MovieTrajectory.FindCompanionTrack(_root, initialA) ?? "" : "";
        var initialTrackB = _cfg.SplicerTrackB.Length > 0 && File.Exists(_cfg.SplicerTrackB)
            ? _cfg.SplicerTrackB
            : initialB.Length > 0 ? MovieTrajectory.FindCompanionTrack(_root, initialB) ?? "" : "";
        var trackABox = MakePathBox(initialTrackA);
        trackABox.Name = "splicerTrackA";
        var trackBBox = MakePathBox(initialTrackB);
        trackBBox.Name = "splicerTrackB";

        var insertA = MakeNum(Math.Clamp(_cfg.SplicerInsertFrameA, 0, (int)MaxFrame), 0, MaxFrame);
        insertA.Name = "splicerInsertA";
        var fromB = MakeNum(Math.Clamp(_cfg.SplicerFromFrameB, 0, (int)MaxFrame), 0, MaxFrame);
        fromB.Name = "splicerFromB";
        var toB = MakeNum(Math.Clamp(_cfg.SplicerToFrameB, 0, (int)MaxFrame), 0, MaxFrame);
        toB.Name = "splicerToB";

        var outputBox = Theme.TextBox("", readOnly: true);
        outputBox.Name = "splicerOutput";
        outputBox.Dock = DockStyle.Fill;
        outputBox.Font = new Font("Consolas", 8.5f);

        var infoALabel = Theme.Label("Movie A: no file selected.", Theme.Muted, size: 8.5f);
        infoALabel.MaximumSize = new Size(490, 0);
        var infoBLabel = Theme.Label("Movie B: no file selected.", Theme.Muted, size: 8.5f);
        infoBLabel.MaximumSize = new Size(490, 0);

        MovieFileInfo? infoA = null;
        MovieFileInfo? infoB = null;
        var refreshing = false;
        var lastOutput = "";

        Panel PathRow(TextBox box, string title, bool isMovieB)
        {
            var panel = new Panel { Height = 30, BackColor = Theme.Bg, Margin = new Padding(0, 2, 0, 2), Dock = DockStyle.Fill };
            var browse = Theme.Button("…", onClick: (_, _) =>
            {
                var current = box.Text.Trim();
                var currentDir = "";
                try { if (current.Length > 0) currentDir = Path.GetDirectoryName(Path.GetFullPath(current)) ?? ""; }
                catch (Exception) { currentDir = ""; }
                using var dlg = new OpenFileDialog
                {
                    Title = title,
                    Filter = "Mupen Movies (*.m64)|*.m64|All files (*.*)|*.*",
                    InitialDirectory = Directory.Exists(currentDir) ? currentDir : moviesDir,
                };
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var chosen = dlg.FileName;
                var changed = !string.Equals(current, chosen, StringComparison.OrdinalIgnoreCase);
                box.Text = chosen;
                if (isMovieB && changed && MovieSplicer.TryInspect(chosen, out var picked, out _) && picked is not null)
                {
                    fromB.Value = 0;
                    toB.Value = picked.FrameCount > 0 ? picked.FrameCount - 1 : 0;
                }
                _cfg.Save(_root);
            });
            browse.Dock = DockStyle.Right;
            browse.Width = 34;
            browse.Height = 28;
            browse.Margin = Padding.Empty;
            var inner = new Panel { Dock = DockStyle.Fill, Height = 28, BackColor = Theme.Bg };
            inner.Controls.Add(box);
            inner.Controls.Add(browse);
            panel.Controls.Add(inner);
            return panel;
        }

        Panel TrackRow(TextBox box, string title)
        {
            var panel = new Panel { Height = 30, BackColor = Theme.Bg, Margin = new Padding(0, 2, 0, 2), Dock = DockStyle.Fill };
            var browse = Theme.Button("…", onClick: (_, _) =>
            {
                var current = box.Text.Trim();
                var currentDir = "";
                try { if (current.Length > 0) currentDir = Path.GetDirectoryName(Path.GetFullPath(current)) ?? ""; }
                catch (Exception) { currentDir = ""; }
                using var dlg = new OpenFileDialog
                {
                    Title = title,
                    Filter = "Trajectory track (*.xyz;*.txt;*.m64)|*.xyz;*.txt;*.m64|All files (*.*)|*.*",
                    InitialDirectory = Directory.Exists(currentDir) ? currentDir
                        : Directory.Exists(Path.Combine(_root, "Luas")) ? Path.Combine(_root, "Luas") : moviesDir,
                };
                if (dlg.ShowDialog(this) == DialogResult.OK) box.Text = dlg.FileName;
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

        var movieAPanel = PathRow(movieABox, "Choose Movie A", isMovieB: false);
        var movieBPanel = PathRow(movieBBox, "Choose Movie B", isMovieB: true);
        var trackAPanel = TrackRow(trackABox, "Choose Track A (.xyz or .m64 with companion track)");
        var trackBPanel = TrackRow(trackBBox, "Choose Track B (.xyz or .m64 with companion track)");

        AddRow("Movie A (current)", movieAPanel);
        AddRow("", infoALabel);
        AddRow("Track A (.xyz / .m64)", trackAPanel);
        AddRow("Insert from frame (start frame in Movie A)", insertA);
        AddRow("Movie B (donor)", movieBPanel);
        AddRow("", infoBLabel);
        AddRow("Track B (.xyz / .m64)", trackBPanel);
        AddRow("From frame", fromB);
        AddRow("To frame", toB);
        AddRow("Output (.m64)", outputBox);

        var hint = Theme.Label(
            "Layout: header 0x000..0x3FF from Movie A, then Movie A bytes 0x400..0x400+(InsertAt*4), " +
            "then Movie B bytes 0x400+(From*4)..0x400+((To+1)*4). InsertAt is the start frame in Movie A: " +
            "frames 0..InsertAt-1 are kept, Movie B's section begins at InsertAt (From and To inclusive). " +
            "Header 0x18 = total frames, header 0x0C = frames*2 (4-byte little-endian each). " +
            "The new file is written next to Movie A as <Name>_spliced.m64 and appears in the M64S tab; there turn Read-Only " +
            "off, open it, play to the end and keep recording.",
            Theme.Muted, size: 8.5f);
        hint.MaximumSize = new Size(490, 0);
        hint.Margin = new Padding(0, 10, 0, 4);
        AddRow("", hint);
        leftScroll.Controls.Add(form);

        // ---- right: run diff, live preview and last result ----
        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 8,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 24));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 28));

        Label LineLabel(string text, Color color, bool bold = false)
        {
            var lbl = Theme.Label(text, color, bold: bold);
            lbl.AutoSize = false;
            lbl.Dock = DockStyle.Fill;
            lbl.TextAlign = ContentAlignment.MiddleLeft;
            lbl.AutoEllipsis = true;
            lbl.Margin = Padding.Empty;
            return lbl;
        }

        var summaryLabel = LineLabel("Ready — choose Movie A and Movie B.", Theme.Muted, bold: true);
        var rangeLabel = LineLabel("A kept: — | B section: — | Result: —", Theme.Muted);
        var warningLabel = LineLabel("", Theme.Bad);

        // ---- 2D run diff controls ----
        var diffPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
            Padding = new Padding(0, 2, 0, 2),
        };
        diffPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        diffPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        diffPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        var diffSlider = new TrackBar
        {
            Name = "runDiffSlider",
            Dock = DockStyle.Fill,
            Minimum = 0,
            Maximum = 1,
            Value = 0,
            TickStyle = TickStyle.None,
            SmallChange = 1,
            LargeChange = 30,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 0, 0),
            Enabled = false,
        };
        var diffReadoutA = LineLabel("Run Diff: choose Track A and Track B (recorded .xyz or .m64 with companion track).", Theme.Muted);
        diffReadoutA.Name = "runDiffReadoutA";
        diffReadoutA.Font = new Font("Consolas", 8.5f);
        var diffReadoutB = LineLabel("A = cyan, B = green. Hover the map or drag the frame slider.", Theme.Muted);
        diffReadoutB.Name = "runDiffReadoutB";
        diffReadoutB.Font = new Font("Consolas", 8.5f);
        diffPanel.Controls.Add(diffSlider, 0, 0);
        diffPanel.Controls.Add(diffReadoutA, 0, 1);
        diffPanel.Controls.Add(diffReadoutB, 0, 2);

        var diffCanvas = new BufferedPictureBox
        {
            Name = "runDiffCanvas",
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(13, 18, 24),
            Margin = new Padding(0, 0, 0, 8),
        };
        diffCanvas.TabStop = false;

        var previewBox = Theme.TextBox("", multiline: true, readOnly: true);
        previewBox.Name = "splicerPreview";
        previewBox.Dock = DockStyle.Fill;
        previewBox.ScrollBars = ScrollBars.Both;
        previewBox.WordWrap = false;
        previewBox.Font = new Font("Consolas", 9f);
        previewBox.Margin = new Padding(0, 0, 0, 8);
        var resultLabel = LineLabel("No file created yet.", Theme.Muted, bold: true);
        resultLabel.Name = "splicerResultLabel";
        var resultBox = Theme.TextBox("", multiline: true, readOnly: true);
        resultBox.Name = "splicerResult";
        resultBox.Dock = DockStyle.Fill;
        resultBox.ScrollBars = ScrollBars.Both;
        resultBox.WordWrap = false;
        resultBox.Font = new Font("Consolas", 9f);
        resultBox.Margin = Padding.Empty;

        right.Controls.Add(summaryLabel, 0, 0);
        right.Controls.Add(rangeLabel, 0, 1);
        right.Controls.Add(warningLabel, 0, 2);
        right.Controls.Add(diffPanel, 0, 3);
        right.Controls.Add(diffCanvas, 0, 4);
        right.Controls.Add(previewBox, 0, 5);
        right.Controls.Add(resultLabel, 0, 6);
        right.Controls.Add(resultBox, 0, 7);

        split.Controls.Add(leftScroll, 0, 0);
        split.Controls.Add(right, 1, 0);
        body.Controls.Add(split);

        // ---- run diff state ----
        TrajectoryTrack? runA = null;
        TrajectoryTrack? runB = null;
        RunDiffSample? diffSample = null;
        var diffLoading = false;

        void RefreshRunDiff()
        {
            if (diffSlider.IsDisposed) return;
            diffLoading = true;
            try
            {
                string? errA = null;
                string? errB = null;
                runA = null;
                runB = null;
                diffSample = null;
                var pathA = trackABox.Text.Trim();
                var pathB = trackBBox.Text.Trim();
                if (pathA.Length > 0 && !MovieTrajectory.TryResolveTrack(_root, pathA, out runA, out var eA)) errA = eA;
                if (pathB.Length > 0 && !MovieTrajectory.TryResolveTrack(_root, pathB, out runB, out var eB)) errB = eB;
                if (runA is not null && runB is not null)
                {
                    var min = runA.MinFrame;
                    var max = Math.Max(min + 1, runA.MaxFrame);
                    diffSlider.Minimum = min;
                    diffSlider.Maximum = max;
                    diffSlider.Value = Math.Clamp(diffSlider.Value, min, max);
                    diffSlider.Enabled = true;
                }
                else
                {
                    diffSlider.Enabled = false;
                }
                UpdateRunDiffReadout(errA, errB);
            }
            finally
            {
                diffLoading = false;
            }
            diffCanvas.Invalidate();
        }

        void UpdateRunDiffReadout(string? errA = null, string? errB = null)
        {
            if (diffReadoutA.IsDisposed || diffReadoutB.IsDisposed) return;
            if (runA is null && runB is null)
            {
                diffReadoutA.ForeColor = Theme.Muted;
                diffReadoutB.ForeColor = Theme.Muted;
                var problem = !string.IsNullOrEmpty(errA) ? errA : !string.IsNullOrEmpty(errB) ? errB
                    : "Run Diff: choose Track A and Track B (recorded .xyz or .m64 with companion track).";
                diffReadoutA.Text = problem;
                diffReadoutB.Text = "A = cyan, B = green. Hover the map or drag the frame slider.";
                diffSample = null;
                return;
            }
            if (runA is null || runB is null)
            {
                diffReadoutA.ForeColor = Theme.Bad;
                diffReadoutB.ForeColor = Theme.Muted;
                diffReadoutA.Text = "Run Diff: " + (!string.IsNullOrEmpty(errA) ? errA
                    : !string.IsNullOrEmpty(errB) ? errB
                    : runA is null ? "Track A is missing." : "Track B is missing.");
                diffReadoutB.Text = "Both tracks are needed for the frame difference.";
                diffSample = null;
                return;
            }
            try
            {
                diffSample = MovieTrajectory.CompareAtFrame(runA, runB, diffSlider.Value);
            }
            catch (ArgumentException ex)
            {
                diffSample = null;
                diffReadoutA.ForeColor = Theme.Bad;
                diffReadoutA.Text = "Run Diff: " + ex.Message;
                diffReadoutB.Text = "";
                return;
            }
            var s = diffSample;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            diffReadoutA.ForeColor = Theme.Text;
            diffReadoutA.Text = string.Create(inv,
                $"Frame {s.FrameA}: A X {s.PointA.X:0.00} Z {s.PointA.Z:0.00} | dX {s.DeltaX:+0.00;-0.00;0.00} dZ {s.DeltaZ:+0.00;-0.00;0.00} | dist {s.DistanceXZ:0.00}");
            diffReadoutB.ForeColor = s.AFaster ? Theme.Good : s.ASlower ? Theme.Bad : Theme.Muted;
            diffReadoutB.Text = string.Create(inv,
                $"B frame {s.FrameB}: X {s.PointB.X:0.00} Z {s.PointB.Z:0.00} | Frame diff: {MovieTrajectory.FormatFrameDelta(s.FrameDelta)}");
        }

        diffSlider.ValueChanged += (_, _) =>
        {
            if (diffLoading) return;
            UpdateRunDiffReadout();
            diffCanvas.Invalidate();
        };
        diffCanvas.Paint += (_, e) => PaintRunDiff(e.Graphics, diffCanvas.ClientSize, runA, runB, diffSample);
        diffCanvas.MouseMove += (_, e) =>
        {
            if (runA is null || runB is null || !TryRunDiffTransform(runA, runB, diffCanvas.ClientSize, out var t)) return;
            var world = t.ToWorld(e.X, e.Y);
            var idx = MovieTrajectory.NearestIndexByXZ(runA, world.X, world.Z);
            if (idx < 0) return;
            var p = runA.Points[idx];
            var sp = t.ToScreen(p.X, p.Z);
            if (Math.Abs(sp.X - e.X) > 22 || Math.Abs(sp.Y - e.Y) > 22) return;
            var target = Math.Clamp(p.Frame, diffSlider.Minimum, diffSlider.Maximum);
            if (diffSlider.Value != target) diffSlider.Value = target;
        };

        static string CrcText(byte[] crc) => string.Join(" ", crc.Select(b => b.ToString("X2")));

        void UpdateOutputBox()
        {
            var aPath = movieABox.Text.Trim();
            var text = "";
            if (aPath.Length > 0)
            {
                try { text = MovieSplicer.DefaultOutputPath(aPath); }
                catch (Exception) { text = ""; }
            }
            outputBox.Text = text;
        }

        void ShowPreviewError(string message)
        {
            summaryLabel.Text = "Check input";
            summaryLabel.ForeColor = Theme.Bad;
            rangeLabel.Text = "A kept: — | B section: — | Result: —";
            rangeLabel.ForeColor = Theme.Muted;
            warningLabel.Text = "";
            previewBox.ForeColor = Theme.Bad;
            previewBox.Text = "Cannot calculate:\r\n" + message + "\r\n";
        }

        void RefreshPreview()
        {
            if (summaryLabel.IsDisposed) return;
            previewBox.ForeColor = Theme.Text;

            if (infoA is null || infoB is null)
            {
                summaryLabel.Text = infoA is null && infoB is null
                    ? "Ready — choose Movie A and Movie B."
                    : infoA is null ? "Movie A is missing or invalid." : "Movie B is missing or invalid.";
                summaryLabel.ForeColor = Theme.Muted;
                rangeLabel.Text = "A kept: — | B section: — | Result: —";
                rangeLabel.ForeColor = Theme.Muted;
                warningLabel.Text = "";
                previewBox.Text = "Choose Movie A (current movie) and Movie B (donor movie), then set InsertAt, From and To.\r\n";
                return;
            }

            var insert = (int)insertA.Value;
            var from = (int)fromB.Value;
            var to = (int)toB.Value;
            if (insert < 0 || insert > infoA.FrameCount)
            {
                ShowPreviewError($"Insert frame must be between 0 and {infoA.FrameCount} (Movie A has {infoA.FrameCount} frames).");
                return;
            }
            if (infoB.FrameCount == 0)
            {
                ShowPreviewError("Movie B contains no input frames.");
                return;
            }
            if (from < 0 || from >= infoB.FrameCount || to < from || to >= infoB.FrameCount)
            {
                ShowPreviewError($"Invalid range in Movie B: From {from} to {to}; allowed is 0..{infoB.FrameCount - 1} with From <= To.");
                return;
            }

            var kept = insert;
            var inserted = to - from + 1;
            var total = kept + inserted;
            var totalBytes = MovieSplicer.HeaderSize + (long)total * MovieSplicer.FrameSize;
            var outPath = outputBox.Text.Trim();
            var fullOut = outPath;
            try { if (outPath.Length > 0) fullOut = Path.GetFullPath(outPath); }
            catch (Exception) { fullOut = outPath; }

            summaryLabel.Text = $"Ready: {total:N0} frames → {Path.GetFileName(outPath)}";
            summaryLabel.ForeColor = Theme.Text;
            rangeLabel.Text = $"A kept: {kept:N0} frames | B section: {from:N0}..{to:N0} ({inserted:N0} frames) | Result: {total:N0} frames";
            rangeLabel.ForeColor = Theme.Muted;
            warningLabel.Text = infoA.SameRomAs(infoB)
                ? ""
                : "Warning: ROM headers of Movie A and Movie B differ (name/CRC).";

            var sb = new StringBuilder();
            sb.AppendLine("Formula:");
            sb.AppendLine("  Header 0x000..0x3FF         : Movie A (0x400 bytes)");
            if (kept == 0)
                sb.AppendLine("  Movie A frames              : none (0 frames)");
            else
                sb.AppendLine($"  Movie A frames 0..{kept - 1}         : {kept:N0} frames ({kept * 4:N0} bytes)");
            sb.AppendLine($"  Movie B frames {from}..{to} incl.   : {inserted:N0} frames ({inserted * 4:N0} bytes)");
            sb.AppendLine();
            sb.AppendLine("Result:");
            sb.AppendLine($"  Frames total : {total:N0}");
            sb.AppendLine($"  VI Frames    : {total * 2:N0}  (Header 0x0C, LE)");
            sb.AppendLine($"  File size    : {totalBytes:N0} bytes");
            sb.AppendLine($"  Header 0x18  : {total:N0}  (Input Samples, LE)");
            sb.AppendLine($"  Output       : {fullOut}");
            sb.AppendLine();
            sb.AppendLine($"Movie A: {infoA.FrameCount:N0} frames; {Math.Max(0, infoA.FrameCount - kept):N0} frames from index {kept} are dropped.");
            sb.AppendLine($"Movie B: {infoB.FrameCount:N0} frames; {Math.Max(0, infoB.FrameCount - inserted):N0} frames remain untouched.");
            previewBox.Text = sb.ToString();
        }

        void RefreshFromPaths()
        {
            if (refreshing) return;
            refreshing = true;
            try
            {
                var aPath = movieABox.Text.Trim();
                if (MovieSplicer.TryInspect(aPath, out var ia, out var errA))
                {
                    infoA = ia;
                    infoALabel.Text = $"Movie A: {ia!.FrameCount:N0} frames | ROM: {(ia.RomName.Length > 0 ? ia.RomName : "(empty)")} | CRC {CrcText(ia.CrcBytes)}";
                    infoALabel.ForeColor = Theme.Muted;
                }
                else
                {
                    infoA = null;
                    infoALabel.Text = aPath.Length == 0 ? "Movie A: no file selected." : "Movie A: " + errA;
                    infoALabel.ForeColor = aPath.Length == 0 ? Theme.Muted : Theme.Bad;
                }
                var maxA = infoA is not null ? (decimal)infoA.FrameCount : MaxFrame;
                if (insertA.Maximum != maxA) insertA.Maximum = Math.Max(0m, maxA);
                if (insertA.Value > insertA.Maximum) insertA.Value = insertA.Maximum;
                _cfg.SplicerInsertFrameA = (int)insertA.Value;

                var bPath = movieBBox.Text.Trim();
                if (MovieSplicer.TryInspect(bPath, out var ib, out var errB))
                {
                    infoB = ib;
                    infoBLabel.Text = $"Movie B: {ib!.FrameCount:N0} frames | ROM: {(ib.RomName.Length > 0 ? ib.RomName : "(empty)")} | CRC {CrcText(ib.CrcBytes)}";
                    infoBLabel.ForeColor = Theme.Muted;
                }
                else
                {
                    infoB = null;
                    infoBLabel.Text = bPath.Length == 0 ? "Movie B: no file selected." : "Movie B: " + errB;
                    infoBLabel.ForeColor = bPath.Length == 0 ? Theme.Muted : Theme.Bad;
                }
                var maxB = infoB is not null ? Math.Max(0, infoB.FrameCount - 1) : MaxFrame;
                if (fromB.Maximum != maxB) fromB.Maximum = maxB;
                if (toB.Maximum != maxB) toB.Maximum = maxB;
                if (fromB.Value > maxB) fromB.Value = maxB;
                if (toB.Value > maxB) toB.Value = maxB;
                _cfg.SplicerFromFrameB = (int)fromB.Value;
                _cfg.SplicerToFrameB = (int)toB.Value;

                UpdateOutputBox();
            }
            finally
            {
                refreshing = false;
            }
            RefreshPreview();
        }

        void ShowCreateError(string message)
        {
            resultLabel.Text = "Error: " + message;
            resultLabel.ForeColor = Theme.Bad;
            resultBox.ForeColor = Theme.Bad;
            resultBox.Text = message + "\r\n";
            SetStatus("Splicer: " + message, Theme.Bad);
        }

        void CreateSpliced()
        {
            var aPath = movieABox.Text.Trim();
            var bPath = movieBBox.Text.Trim();
            _cfg.SplicerMovieA = aPath;
            _cfg.SplicerMovieB = bPath;
            _cfg.SplicerInsertFrameA = (int)insertA.Value;
            _cfg.SplicerFromFrameB = (int)fromB.Value;
            _cfg.SplicerToFrameB = (int)toB.Value;

            if (!MovieSplicer.TryInspect(aPath, out var ia, out var errA))
            {
                ShowCreateError("Movie A: " + errA);
                return;
            }
            if (!MovieSplicer.TryInspect(bPath, out var ib, out var errB))
            {
                ShowCreateError("Movie B: " + errB);
                return;
            }

            var outPath = outputBox.Text.Trim();
            if (outPath.Length == 0)
            {
                try { outPath = MovieSplicer.DefaultOutputPath(aPath); outputBox.Text = outPath; }
                catch (Exception) { outPath = ""; }
            }
            if (outPath.Length == 0)
            {
                ShowCreateError("Output path is missing.");
                return;
            }

            try
            {
                MovieBackupStore.CreateSnapshot(_root, aPath, "splicer");
                if (File.Exists(outPath)) MovieBackupStore.CreateSnapshot(_root, outPath, "splicer-overwrite");
                var result = MovieSplicer.SpliceFiles(aPath, (int)insertA.Value, bPath, (int)fromB.Value, (int)toB.Value, outPath);
                var s = result.Summary;
                lastOutput = Path.GetFullPath(outPath);
                _cfg.Save(_root);

                resultLabel.Text = $"Created: {Path.GetFileName(lastOutput)} — {s.TotalFrames:N0} frames, {result.Bytes.Length:N0} bytes";
                resultLabel.ForeColor = Theme.Good;
                resultBox.ForeColor = Theme.Text;
                var sb = new StringBuilder();
                sb.AppendLine($"File     : {lastOutput}");
                sb.AppendLine($"Size     : {result.Bytes.Length:N0} bytes (0x400 header + {s.KeptFrames * 4:N0} + {s.InsertedFrames * 4:N0} bytes)");
                sb.AppendLine($"Movie A  : {s.SourceAFrames:N0} frames; kept 0..{s.InsertAtFrameA - 1} ({s.KeptFrames:N0} frames), dropped from {s.InsertAtFrameA}");
                sb.AppendLine($"Movie B  : section {s.FromFrameB}..{s.ToFrameB} incl. ({s.InsertedFrames:N0} frames of {s.SourceBFrames:N0})");
                sb.AppendLine($"Result   : {s.TotalFrames:N0} frames, {s.ViFrames:N0} VI frames");
                sb.AppendLine($"Header   : 0x18 = {s.TotalFrames} (Input Samples), 0x0C = {s.ViFrames} (VI Frames), LE");
                sb.AppendLine();
                sb.AppendLine("Next step: M64S tab → turn Read-Only off → double-click the new file, play to the end and keep recording.");
                resultBox.Text = sb.ToString();
                SetStatus($"New .m64 created: {Path.GetFileName(lastOutput)} — {s.TotalFrames:N0} frames (A 0..{s.InsertAtFrameA - 1} + B {s.FromFrameB}..{s.ToFrameB})", Theme.Good);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or InvalidOperationException)
            {
                ShowCreateError(ex.Message);
            }
        }

        void LaunchOutputInMupen()
        {
            if (lastOutput.Length == 0 || !File.Exists(lastOutput))
            {
                var candidate = outputBox.Text.Trim();
                if (candidate.Length > 0 && File.Exists(candidate)) lastOutput = Path.GetFullPath(candidate);
            }
            if (lastOutput.Length == 0 || !File.Exists(lastOutput))
            {
                SetStatus("No spliced .m64 created yet — click Create new .m64 first.", Theme.Bad);
                return;
            }
            if (MovieSessionActive)
            {
                SetStatus("A Mupen movie session is still active. Exit it first.", Theme.Bad);
                return;
            }
            var rom = MovieLauncher.ResolveRomForMovie(_root, _cfg, _library, lastOutput);
            if (rom is null)
            {
                SetStatus("No matching ROM found — select an active game or scan the ROM folder.", Theme.Bad);
                return;
            }
            try
            {
                if (_stateWatcher is not null) _stateWatcher.Enabled = false;
                var copied = MovieStateStore.CopyStatesForSession(_root, lastOutput);
                var p = MovieLauncher.LaunchMovie(_root, _cfg, lastOutput, rom, readOnly: false);
                BeginLinkedSession(p, lastOutput);
                SetStatus(
                    $"Spliced movie started: {Path.GetFileName(lastOutput)} with {Path.GetFileName(rom)} — " +
                    $"Edit mode (Read-Only off, backup created), {copied.Count} state(s) linked — PID {p.Id}",
                    Theme.Good);
            }
            catch (Exception ex)
            {
                if (_stateWatcher is not null) _stateWatcher.Enabled = true;
                SetStatus("Movie launch failed: " + ex.Message, Theme.Bad);
                MessageBox.Show(this, ex.Message, "Movie launch failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ---- persistence while editing ----
        movieABox.TextChanged += (_, _) =>
        {
            _cfg.SplicerMovieA = movieABox.Text.Trim();
            if (trackABox.Text.Trim().Length == 0 && _cfg.SplicerMovieA.Length > 0)
            {
                var companion = MovieTrajectory.FindCompanionTrack(_root, _cfg.SplicerMovieA);
                if (companion is not null) trackABox.Text = companion;
            }
            RefreshFromPaths();
        };
        movieBBox.TextChanged += (_, _) =>
        {
            _cfg.SplicerMovieB = movieBBox.Text.Trim();
            if (trackBBox.Text.Trim().Length == 0 && _cfg.SplicerMovieB.Length > 0)
            {
                var companion = MovieTrajectory.FindCompanionTrack(_root, _cfg.SplicerMovieB);
                if (companion is not null) trackBBox.Text = companion;
            }
            RefreshFromPaths();
        };
        trackABox.TextChanged += (_, _) =>
        {
            _cfg.SplicerTrackA = trackABox.Text.Trim();
            _cfg.Save(_root);
            RefreshRunDiff();
        };
        trackBBox.TextChanged += (_, _) =>
        {
            _cfg.SplicerTrackB = trackBBox.Text.Trim();
            _cfg.Save(_root);
            RefreshRunDiff();
        };
        insertA.ValueChanged += (_, _) =>
        {
            _cfg.SplicerInsertFrameA = (int)insertA.Value;
            if (!refreshing) RefreshPreview();
        };
        fromB.ValueChanged += (_, _) =>
        {
            _cfg.SplicerFromFrameB = (int)fromB.Value;
            if (!refreshing) RefreshPreview();
        };
        toB.ValueChanged += (_, _) =>
        {
            _cfg.SplicerToFrameB = (int)toB.Value;
            if (!refreshing) RefreshPreview();
        };

        // ---- toolbar ----
        var createButton = Theme.Button("Create new .m64", primary: true, onClick: (_, _) => CreateSpliced());
        createButton.Name = "splicerCreate";
        toolbar.Controls.Add(createButton);
        toolbar.Controls.Add(Theme.Button("Open in Mupen (Read-Only off)", onClick: (_, _) => LaunchOutputInMupen()));
        toolbar.Controls.Add(Theme.Button("Reveal output", onClick: (_, _) =>
        {
            if (lastOutput.Length > 0 && File.Exists(lastOutput)) RevealFile(lastOutput);
            else SetStatus("No output file yet.", Theme.Bad);
        }));
        toolbar.Controls.Add(Theme.Button("Open M64S", onClick: (_, _) => SelectCategory("movies")));
        toolbar.Controls.Add(Theme.Button("Open movies folder", onClick: (_, _) => OpenFolder(moviesDir)));

        RefreshFromPaths();
        RefreshRunDiff();
        return page;
    }

    private sealed class BufferedPictureBox : PictureBox
    {
        public BufferedPictureBox()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }
    }

    private readonly record struct RunDiffTransform(
        double MinX, double MaxX, double MinZ, double MaxZ, float Scale, float OffsetX, float OffsetY, int Width, int Height)
    {
        public PointF ToScreen(double x, double z) =>
            new((float)((x - MinX) * Scale + OffsetX), (float)((z - MinZ) * Scale + OffsetY));

        public (double X, double Z) ToWorld(float sx, float sy) =>
            ((sx - OffsetX) / Scale + MinX, (sy - OffsetY) / Scale + MinZ);
    }

    private static bool TryRunDiffTransform(TrajectoryTrack a, TrajectoryTrack b, Size size, out RunDiffTransform transform)
    {
        transform = default;
        if (a.Points.Count == 0 || b.Points.Count == 0 || size.Width < 16 || size.Height < 16) return false;
        double minX = double.PositiveInfinity, maxX = double.NegativeInfinity;
        double minZ = double.PositiveInfinity, maxZ = double.NegativeInfinity;
        void Include(TrajectoryTrack track)
        {
            foreach (var p in track.Points)
            {
                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Z < minZ) minZ = p.Z;
                if (p.Z > maxZ) maxZ = p.Z;
            }
        }
        Include(a);
        Include(b);
        if (maxX - minX < 1e-6) { minX -= 1; maxX += 1; }
        if (maxZ - minZ < 1e-6) { minZ -= 1; maxZ += 1; }
        var padX = (maxX - minX) * 0.08;
        var padZ = (maxZ - minZ) * 0.08;
        minX -= padX;
        maxX += padX;
        minZ -= padZ;
        maxZ += padZ;
        const float margin = 10f;
        var scale = (float)Math.Min((size.Width - margin * 2) / (maxX - minX), (size.Height - margin * 2) / (maxZ - minZ));
        if (!(scale > 0) || !float.IsFinite(scale)) return false;
        var offsetX = (float)((size.Width - (maxX - minX) * scale) / 2.0 - minX * scale);
        var offsetY = (float)((size.Height - (maxZ - minZ) * scale) / 2.0 - minZ * scale);
        transform = new RunDiffTransform(minX, maxX, minZ, maxZ, scale, offsetX, offsetY, size.Width, size.Height);
        return true;
    }

    private static PointF[] SampleRunPolyline(TrajectoryTrack track, RunDiffTransform t)
    {
        const int maxDrawn = 4000;
        var count = track.Points.Count;
        var step = Math.Max(1, (int)Math.Ceiling(count / (double)maxDrawn));
        var list = new List<PointF>(Math.Min(count, maxDrawn) + 1);
        for (var i = 0; i < count; i += step) list.Add(t.ToScreen(track.Points[i].X, track.Points[i].Z));
        if ((count - 1) % step != 0) list.Add(t.ToScreen(track.Points[^1].X, track.Points[^1].Z));
        return list.ToArray();
    }

    private static void PaintRunDiff(Graphics g, Size size, TrajectoryTrack? a, TrajectoryTrack? b, RunDiffSample? sample)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var bg = new SolidBrush(Color.FromArgb(13, 18, 24))) g.FillRectangle(bg, 0, 0, size.Width, size.Height);
        if (a is null || b is null || !TryRunDiffTransform(a, b, size, out var t))
        {
            using var hintFont = new Font("Segoe UI", 9f);
            using var hintBrush = new SolidBrush(Theme.Muted);
            var text = "2D Run Diff (X / Z): load a recorded track for A and B.";
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(text, hintFont, hintBrush, new RectangleF(0, 0, size.Width, size.Height), sf);
            return;
        }
        using (var gridPen = new Pen(Color.FromArgb(30, 255, 255, 255), 1f))
        {
            for (var x = 0; x < size.Width; x += 64) g.DrawLine(gridPen, x, 0, x, size.Height);
            for (var y = 0; y < size.Height; y += 64) g.DrawLine(gridPen, 0, y, size.Width, y);
        }
        var polyB = SampleRunPolyline(b, t);
        var polyA = SampleRunPolyline(a, t);
        using (var penB = new Pen(Theme.Good, 2.4f) { LineJoin = LineJoin.Round })
        using (var penA = new Pen(Theme.Accent, 2.4f) { LineJoin = LineJoin.Round })
        {
            if (polyB.Length >= 2) g.DrawLines(penB, polyB);
            if (polyA.Length >= 2) g.DrawLines(penA, polyA);
        }
        if (sample is not null)
        {
            var pa = t.ToScreen(sample.PointA.X, sample.PointA.Z);
            var pb = t.ToScreen(sample.PointB.X, sample.PointB.Z);
            using (var link = new Pen(Theme.Bad, 1.6f) { DashStyle = DashStyle.Dash })
                g.DrawLine(link, pa, pb);
            using (var brushA = new SolidBrush(Theme.Accent))
            using (var brushB = new SolidBrush(Theme.Good))
            using (var ring = new Pen(Color.FromArgb(240, 255, 255, 255), 1.4f))
            {
                g.FillEllipse(brushB, pb.X - 5f, pb.Y - 5f, 10f, 10f);
                g.DrawEllipse(ring, pb.X - 5f, pb.Y - 5f, 10f, 10f);
                g.FillEllipse(brushA, pa.X - 6f, pa.Y - 6f, 12f, 12f);
                g.DrawEllipse(ring, pa.X - 6f, pa.Y - 6f, 12f, 12f);
            }
        }
        using var legendFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        using var legendBrushA = new SolidBrush(Theme.Accent);
        using var legendBrushB = new SolidBrush(Theme.Good);
        g.DrawString("A: " + Path.GetFileName(a.SourcePath), legendFont, legendBrushA, 6, 4);
        g.DrawString("B: " + Path.GetFileName(b.SourcePath), legendFont, legendBrushB, 6, 20);
        using var axisFont = new Font("Consolas", 7.5f);
        using var axisBrush = new SolidBrush(Theme.Muted);
        g.DrawString(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"X {t.MinX:0}..{t.MaxX:0}  Z {t.MinZ:0}..{t.MaxZ:0}"), axisFont, axisBrush, 6, size.Height - 16);
    }
}
