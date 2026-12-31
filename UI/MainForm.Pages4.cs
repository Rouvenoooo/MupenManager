using System.Diagnostics;
using System.Text;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private bool _mupenBusy;

    private Control BuildDownloadPage()
    {
        var (page, toolbar, body) = MakePage();
        var channels = MupenCatalog.Channels;

        var list = Theme.List();
        AddColumn(list, "Mupen64", 140);
        AddColumn(list, "Status", 100);
        list.Dock = DockStyle.Fill;
        list.Margin = new Padding(0, 0, 10, 0);

        var logoBox = new PictureBox
        {
            Size = new Size(74, 74),
            SizeMode = PictureBoxSizeMode.Zoom,
            Image = AppIcons.MupenLogo(72),
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 12, 4),
        };
        logoBox.Disposed += (_, _) => logoBox.Image?.Dispose();

        var title = new Label
        {
            AutoSize = true,
            ForeColor = Theme.Text,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 2),
        };
        var subtitle = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(600, 0),
            ForeColor = Theme.Muted,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 9f),
            Margin = new Padding(0, 0, 0, 0),
        };

        var titleBlock = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        titleBlock.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        titleBlock.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titleBlock.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titleBlock.Controls.Add(title, 0, 0);
        titleBlock.Controls.Add(subtitle, 0, 1);

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 0, 6),
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        header.Controls.Add(logoBox, 0, 0);
        header.Controls.Add(titleBlock, 1, 0);

        var viewer = Theme.TextBox("", multiline: true, readOnly: true);
        viewer.Dock = DockStyle.Fill;
        viewer.Font = new Font("Segoe UI", 10f);
        viewer.WordWrap = true;
        viewer.ScrollBars = ScrollBars.Vertical;
        viewer.Margin = Padding.Empty;

        var linkLabel = new LinkLabel
        {
            AutoSize = true,
            BackColor = Theme.Bg,
            LinkColor = Theme.Accent,
            ActiveLinkColor = Theme.Accent,
            VisitedLinkColor = Theme.Accent,
            LinkBehavior = LinkBehavior.HoverUnderline,
            Font = new Font("Segoe UI", 9.5f),
            Margin = new Padding(0, 8, 0, 0),
            Text = "Link: " + MupenCatalog.SiteUrl,
        };
        linkLabel.Links.Add(6, MupenCatalog.SiteUrl.Length, MupenCatalog.SiteUrl);
        linkLabel.LinkClicked += (_, _) =>
        {
            if (linkLabel.Tag is string url && url.Length > 0) OpenExternalUrl(url);
        };

        var progressLabel = new Label
        {
            AutoSize = true,
            ForeColor = Theme.Muted,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 9f),
            Margin = new Padding(0, 6, 0, 0),
            Text = "",
        };

        var btnDownload = Theme.Button("Download latest", primary: true);
        var btnUse = Theme.Button("Use for launch");
        var btnStart = Theme.Button("Start Mupen");
        var btnFolder = Theme.Button("Open folder");

        var buttons = new FlowLayoutPanel
        {
            Name = "downloadButtons",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 8, 0, 0),
        };
        buttons.Controls.Add(btnDownload);
        buttons.Controls.Add(btnUse);
        buttons.Controls.Add(btnStart);
        buttons.Controls.Add(btnFolder);

        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 5,
            ColumnCount = 1,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.Controls.Add(header, 0, 0);
        right.Controls.Add(viewer, 0, 1);
        right.Controls.Add(linkLabel, 0, 2);
        right.Controls.Add(progressLabel, 0, 3);
        right.Controls.Add(buttons, 0, 4);

        MupenChannel? SelectedChannel() =>
            list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as MupenChannel : null;

        void ShowChannel(MupenChannel channel)
        {
            var installed = MupenInstaller.IsInstalled(_root, channel);
            var exe = MupenInstaller.ExecutablePath(_root, channel);
            var exeExists = File.Exists(exe);
            var active = _cfg.UseNightly == channel.Nightly;

            title.Text = "Mupen64 " + channel.Name;
            subtitle.Text = $"Windows x64 repack  |  Emulator\\Mupen64\\{(channel.Nightly ? "nightly" : "stable")}  |  " +
                            (active ? "active launch host" : "not the active launch host");

            var sb = new StringBuilder();
            sb.AppendLine(channel.Summary);
            sb.AppendLine();
            sb.AppendLine("HOW IT WORKS");
            if (channel.Nightly)
            {
                sb.AppendLine("Download reads the current tip of the mupen64/repack " + channel.Branch + " branch (commit and date) " +
                              "through the GitHub API and saves the branch archive zip directly.");
            }
            else
            {
                sb.AppendLine("Download reads the newest Windows x64 repack link from " + MupenCatalog.ReleasesUrl + " at click time " +
                              "and saves that zip directly. If the page cannot be reached it falls back to the " + channel.Branch + " branch archive.");
            }
            sb.AppendLine("The archive is extracted, its single top-level folder is flattened and replaces the folder below; " +
                          "an existing config.ini in that folder is kept.");
            sb.AppendLine();
            sb.AppendLine("SOURCE");
            sb.AppendLine(channel.Nightly ? MupenCatalog.SiteUrl : MupenCatalog.ReleasesUrl);
            sb.AppendLine();
            sb.AppendLine("INSTALL");
            sb.AppendLine("Folder: " + MupenInstaller.InstallDir(_root, channel));
            if (exeExists) sb.AppendLine("Executable: " + exe);
            if (installed) sb.AppendLine("Status: installed" + (active ? " (active launch host)" : ""));
            else if (exeExists) sb.AppendLine("Status: executable present, SM64LuaRedux script missing");
            else sb.AppendLine("Status: not downloaded yet");
            sb.AppendLine();
            sb.AppendLine("LAUNCH");
            sb.AppendLine("Use for launch makes this channel the host that the top-bar Launch button starts. " +
                          "The downloaded single-folder repack is started with --rom <game> and --lua <active script>; " +
                          "its own settings stay untouched.");
            viewer.Text = sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");

            linkLabel.Tag = MupenCatalog.SiteUrl;
            linkLabel.Text = "Link: " + MupenCatalog.SiteUrl;
            linkLabel.Links.Clear();
            linkLabel.Links.Add(6, MupenCatalog.SiteUrl.Length, MupenCatalog.SiteUrl);

            if (!_mupenBusy)
            {
                progressLabel.Text = installed ? "Installed" : "Not installed";
                progressLabel.ForeColor = installed ? Theme.Good : Theme.Muted;
            }
            btnDownload.Text = _mupenBusy ? "Downloading…" : "Download latest";
            btnDownload.Enabled = !_mupenBusy;
            btnStart.Enabled = exeExists && !_mupenBusy;
            btnUse.Text = active ? "Active for launch" : "Use for launch";
            btnUse.Enabled = !active && !_mupenBusy;
            btnFolder.Enabled = !_mupenBusy;
        }

        void RefreshList(string? selectId = null)
        {
            var current = SelectedChannel()?.Id;
            var targetId = selectId ?? current ?? channels[0].Id;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var channel in channels)
            {
                var item = new ListViewItem("Mupen64 " + channel.Name) { Tag = channel };
                item.SubItems.Add(MupenInstaller.IsInstalled(_root, channel) ? "Installed" : "Not installed");
                list.Items.Add(item);
            }
            list.EndUpdate();

            ListViewItem? select = null;
            foreach (ListViewItem item in list.Items)
            {
                if (item.Tag is MupenChannel ch && ch.Id == targetId)
                {
                    select = item;
                    break;
                }
            }
            select ??= list.Items.Count > 0 ? list.Items[0] : null;
            if (select is not null)
            {
                select.Selected = true;
                select.Focused = true;
                select.EnsureVisible();
            }
        }

        list.SelectedIndexChanged += (_, _) =>
        {
            if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is MupenChannel channel) ShowChannel(channel);
        };

        btnDownload.Click += async (_, _) =>
        {
            var channel = SelectedChannel();
            if (channel is null) return;
            if (_mupenBusy)
            {
                SetStatus("A download is already running.", Theme.Bad);
                return;
            }

            _mupenBusy = true;
            btnDownload.Enabled = false;
            btnStart.Enabled = false;
            btnUse.Enabled = false;
            btnFolder.Enabled = false;
            btnDownload.Text = "Downloading…";
            progressLabel.ForeColor = Theme.Accent;
            progressLabel.Text = "Resolving latest release…";
            SetStatus($"Mupen64 {channel.Name}: resolving latest release…");

            var progress = new Progress<ToolProgress>(p =>
            {
                if (IsDisposed) return;
                var msg = FormatToolProgress(p);
                if (!progressLabel.IsDisposed)
                {
                    progressLabel.Text = msg;
                    progressLabel.ForeColor = Theme.Accent;
                }
                SetStatus($"Mupen64 {channel.Name}: {msg}");
            });

            var failed = false;
            try
            {
                var result = await Task.Run(() => MupenInstaller.InstallAsync(channel, _root, progress));
                var summary = $"Installed Mupen64 {channel.Name} ({result.Release.Label}) — {result.FileCount} files -> {result.InstallDir}";
                SetStatus(summary, Theme.Good);
                _mupenBusy = false;
                if (!IsDisposed) RefreshList(channel.Id);
            }
            catch (Exception ex)
            {
                failed = true;
                _mupenBusy = false;
                SetStatus($"Mupen64 {channel.Name}: download failed — {ex.Message}", Theme.Bad);
                if (!IsDisposed && !progressLabel.IsDisposed)
                {
                    progressLabel.Text = "Download failed: " + ex.Message;
                    progressLabel.ForeColor = Theme.Bad;
                    if (!btnDownload.IsDisposed)
                    {
                        btnDownload.Enabled = true;
                        btnDownload.Text = "Download latest";
                    }
                    var selected = SelectedChannel();
                    if (!btnStart.IsDisposed) btnStart.Enabled = selected is not null && File.Exists(MupenInstaller.ExecutablePath(_root, selected));
                    if (!btnUse.IsDisposed) btnUse.Enabled = selected is not null && _cfg.UseNightly != selected.Nightly;
                    if (!btnFolder.IsDisposed) btnFolder.Enabled = true;
                    MessageBox.Show(this, ex.Message, "Download failed — Mupen64 " + channel.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                _mupenBusy = false;
                if (!IsDisposed)
                {
                    var current = SelectedChannel();
                    if (!failed && current is not null)
                    {
                        ShowChannel(current);
                    }
                    else if (current is not null)
                    {
                        btnDownload.Enabled = true;
                        btnDownload.Text = "Download latest";
                        btnStart.Enabled = File.Exists(MupenInstaller.ExecutablePath(_root, current));
                        btnUse.Enabled = _cfg.UseNightly != current.Nightly;
                        btnFolder.Enabled = true;
                    }
                }
            }
        };

        btnUse.Click += (_, _) =>
        {
            var channel = SelectedChannel();
            if (channel is null) return;
            _cfg.UseNightly = channel.Nightly;
            _cfg.Save(_root);
            SetStatus($"Launch host: Mupen64 {channel.Name}", Theme.Good);
            ShowChannel(channel);
        };

        btnStart.Click += (_, _) =>
        {
            var channel = SelectedChannel();
            if (channel is null) return;
            var exe = MupenInstaller.ExecutablePath(_root, channel);
            if (!File.Exists(exe))
            {
                SetStatus($"Mupen64 {channel.Name} is not installed.", Theme.Bad);
                return;
            }
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = MupenInstaller.InstallDir(_root, channel),
                    UseShellExecute = true,
                };
                var proc = Process.Start(psi);
                SetStatus(proc is null ? $"Started {Path.GetFileName(exe)}" : $"Started Mupen64 {channel.Name} — PID {proc.Id}", Theme.Good);
            }
            catch (Exception ex)
            {
                SetStatus($"Could not start Mupen64 {channel.Name}: {ex.Message}", Theme.Bad);
                MessageBox.Show(this, ex.Message, "Start failed — Mupen64 " + channel.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };

        btnFolder.Click += (_, _) =>
        {
            var channel = SelectedChannel();
            if (channel is null) return;
            OpenFolder(MupenInstaller.InstallDir(_root, channel));
        };

        toolbar.Controls.Add(Theme.Button("Open mupen64.com", onClick: (_, _) => OpenExternalUrl(MupenCatalog.SiteUrl)));
        toolbar.Controls.Add(Theme.Button("Open releases page", onClick: (_, _) => OpenExternalUrl(MupenCatalog.ReleasesUrl)));
        toolbar.Controls.Add(Theme.Button("Open emulator folder", onClick: (_, _) => OpenFolder(Path.Combine(_root, "Emulator", "Mupen64"))));
        toolbar.Controls.Add(Theme.Button("Refresh", onClick: (_, _) =>
        {
            RefreshList();
            var ready = channels.Count(c => MupenInstaller.IsInstalled(_root, c));
            SetStatus($"Mupen64: {ready} of {channels.Count} channels installed");
        }));

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 1,
            ColumnCount = 2,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 290));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.Controls.Add(list, 0, 0);
        grid.Controls.Add(right, 1, 0);
        body.Controls.Add(grid);

        RefreshList();
        return page;
    }
}
