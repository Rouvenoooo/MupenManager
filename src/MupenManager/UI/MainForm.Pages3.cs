using System.Diagnostics;
using System.Text;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private bool _toolBusy;

    private Control BuildToolsPage()
    {
        var (page, toolbar, body) = MakePage();
        var tools = ToolCatalog.All;

        var list = Theme.List();
        AddColumn(list, "Tool", 170);
        AddColumn(list, "Status", 100);
        list.Dock = DockStyle.Fill;
        list.Margin = new Padding(0, 0, 10, 0);

        var title = new Label
        {
            AutoSize = true,
            ForeColor = Theme.Text,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 2),
        };
        var type = new Label
        {
            AutoSize = true,
            ForeColor = Theme.Muted,
            BackColor = Theme.Bg,
            Font = new Font("Segoe UI", 9f),
            Margin = new Padding(0, 0, 0, 6),
        };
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
            Text = "Link: —",
        };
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
        var btnStart = Theme.Button("Start");
        var btnFolder = Theme.Button("Open folder");

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 8, 0, 0),
        };
        buttons.Controls.Add(btnDownload);
        buttons.Controls.Add(btnStart);
        buttons.Controls.Add(btnFolder);

        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 6,
            ColumnCount = 1,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.Controls.Add(title, 0, 0);
        right.Controls.Add(type, 0, 1);
        right.Controls.Add(viewer, 0, 2);
        right.Controls.Add(linkLabel, 0, 3);
        right.Controls.Add(progressLabel, 0, 4);
        right.Controls.Add(buttons, 0, 5);

        ToolDefinition? SelectedTool() =>
            list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as ToolDefinition : null;

        void ShowTool(ToolDefinition tool)
        {
            var exe = ToolInstaller.FindExecutable(_root, tool);
            var installed = ToolInstaller.IsInstalled(_root, tool);
            var isWeb = tool.Kind == ToolSourceKind.Web;

            title.Text = tool.Name;
            type.Text = tool.TypeLabel + (isWeb ? "  |  opens in browser" : "  |  direct download + auto-extract to Tools\\" + tool.FolderName);

            var sb = new StringBuilder();
            sb.AppendLine(tool.Summary);
            sb.AppendLine();
            sb.AppendLine("HOW TO USE");
            sb.AppendLine(tool.Usage);
            sb.AppendLine();
            sb.AppendLine("SOURCE");
            sb.AppendLine(tool.SourceUrl);
            if (!isWeb)
            {
                sb.AppendLine();
                sb.AppendLine("INSTALL");
                sb.AppendLine("Folder: " + ToolInstaller.InstallDir(_root, tool));
                if (exe is not null) sb.AppendLine("Executable: " + exe);
                else if (installed) sb.AppendLine("Status: installed");
                else sb.AppendLine("Status: not downloaded yet");
                sb.AppendLine("Download resolves the latest release asset through the GitHub API and saves it directly. " +
                              "No release page, no manual asset picking; the archive is extracted and replaces the folder above.");
            }
            viewer.Text = sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");

            linkLabel.Tag = tool.SourceUrl;
            if (tool.SourceUrl.Length > 0)
            {
                linkLabel.Text = "Link: " + tool.SourceUrl;
                linkLabel.Links.Clear();
                linkLabel.Links.Add(6, tool.SourceUrl.Length, tool.SourceUrl);
            }
            else
            {
                linkLabel.Text = "Link: —";
                linkLabel.Links.Clear();
            }

            btnDownload.Text = tool.OpenLabel;
            btnStart.Visible = tool.ExeNames.Length > 0;
            btnStart.Enabled = exe is not null && !_toolBusy;
            btnFolder.Visible = !isWeb;
            btnFolder.Enabled = !_toolBusy;
            progressLabel.Text = isWeb
                ? "Runs in your browser; nothing is stored under Tools."
                : installed ? "Installed" : "Not installed";
            progressLabel.ForeColor = installed ? Theme.Good : Theme.Muted;
        }

        void RefreshList(string? selectId = null)
        {
            var current = SelectedTool()?.Id;
            var targetId = selectId ?? current ?? tools[0].Id;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var tool in tools)
            {
                var item = new ListViewItem(tool.Name) { Tag = tool };
                var status = tool.Kind == ToolSourceKind.Web
                    ? "Web"
                    : ToolInstaller.IsInstalled(_root, tool) ? "Installed" : "Not installed";
                item.SubItems.Add(status);
                list.Items.Add(item);
            }
            list.EndUpdate();

            ListViewItem? select = null;
            foreach (ListViewItem item in list.Items)
            {
                if (item.Tag is ToolDefinition td && td.Id == targetId)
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
            if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is ToolDefinition tool) ShowTool(tool);
        };

        btnDownload.Click += async (_, _) =>
        {
            var tool = SelectedTool();
            if (tool is null) return;
            if (tool.Kind == ToolSourceKind.Web)
            {
                OpenExternalUrl(tool.SourceUrl);
                SetStatus("Opened " + tool.Name + " in the browser");
                return;
            }
            if (_toolBusy)
            {
                SetStatus("A tool download is already running.", Theme.Bad);
                return;
            }

            _toolBusy = true;
            btnDownload.Enabled = false;
            btnStart.Enabled = false;
            btnFolder.Enabled = false;
            var originalText = btnDownload.Text;
            btnDownload.Text = "Downloading…";
            progressLabel.ForeColor = Theme.Accent;
            progressLabel.Text = "Resolving latest release…";
            SetStatus($"{tool.Name}: resolving latest release…");

            var progress = new Progress<ToolProgress>(p =>
            {
                if (IsDisposed) return;
                var msg = FormatToolProgress(p);
                if (!progressLabel.IsDisposed)
                {
                    progressLabel.Text = msg;
                    progressLabel.ForeColor = Theme.Accent;
                }
                SetStatus($"{tool.Name}: {msg}");
            });

            try
            {
                var result = await Task.Run(() => ToolInstaller.InstallAsync(tool, _root, progress));
                var summary = $"Installed {tool.Name} ({result.Release.Label}) — {result.FileCount} files -> {result.InstallDir}";
                if (list.IsDisposed || btnDownload.IsDisposed)
                {
                    SetStatus(summary, Theme.Good);
                    return;
                }
                SetStatus(summary, Theme.Good);
                RefreshList(tool.Id);
            }
            catch (Exception ex)
            {
                SetStatus($"{tool.Name}: download failed — {ex.Message}", Theme.Bad);
                if (!IsDisposed && !progressLabel.IsDisposed && !btnDownload.IsDisposed && !btnStart.IsDisposed && !btnFolder.IsDisposed)
                {
                    progressLabel.Text = "Download failed: " + ex.Message;
                    progressLabel.ForeColor = Theme.Bad;
                    btnDownload.Enabled = true;
                    btnDownload.Text = originalText;
                    btnStart.Enabled = ToolInstaller.FindExecutable(_root, tool) is not null;
                    btnFolder.Enabled = true;
                    MessageBox.Show(this, ex.Message, "Download failed — " + tool.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                _toolBusy = false;
                if (!btnDownload.IsDisposed)
                {
                    btnDownload.Enabled = true;
                    btnDownload.Text = originalText;
                }
                if (!btnStart.IsDisposed)
                {
                    var selected = SelectedTool();
                    btnStart.Enabled = selected is not null && ToolInstaller.FindExecutable(_root, selected) is not null;
                }
                if (!btnFolder.IsDisposed) btnFolder.Enabled = true;
            }
        };

        btnStart.Click += (_, _) =>
        {
            var tool = SelectedTool();
            if (tool is null) return;
            var exe = ToolInstaller.FindExecutable(_root, tool);
            if (exe is null)
            {
                SetStatus($"{tool.Name} is not installed.", Theme.Bad);
                return;
            }
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? _root,
                    UseShellExecute = true,
                };
                var proc = Process.Start(psi);
                SetStatus(proc is null ? $"Started {Path.GetFileName(exe)}" : $"Started {tool.Name} — PID {proc.Id}", Theme.Good);
            }
            catch (Exception ex)
            {
                SetStatus($"Could not start {tool.Name}: {ex.Message}", Theme.Bad);
                MessageBox.Show(this, ex.Message, "Start failed — " + tool.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };

        btnFolder.Click += (_, _) =>
        {
            var tool = SelectedTool();
            if (tool is null) return;
            var dir = ToolInstaller.InstallDir(_root, tool);
            OpenFolder(Directory.Exists(dir) ? dir : FolderLayout.ToolsDir(_root));
        };

        toolbar.Controls.Add(Theme.Button("Open tools folder", onClick: (_, _) => OpenFolder(FolderLayout.ToolsDir(_root))));
        toolbar.Controls.Add(Theme.Button("Refresh", onClick: (_, _) =>
        {
            RefreshList();
            SetStatus("Tools: " + ToolCatalog.All.Count(t => t.Kind == ToolSourceKind.Web || ToolInstaller.IsInstalled(_root, t)) + " of " + ToolCatalog.All.Count + " ready");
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

    private static string FormatToolProgress(ToolProgress p)
    {
        if (p.Phase == ToolProgressPhase.Resolve) return "Resolving latest release…";
        if (p.Phase == ToolProgressPhase.Extract) return "Extracting archive…";
        if (p.Phase == ToolProgressPhase.Install) return "Installing files…";
        if (p.Phase == ToolProgressPhase.Download)
        {
            var mb = p.Bytes / 1048576.0;
            if (p.Total > 0)
            {
                var total = p.Total / 1048576.0;
                var pct = (int)Math.Clamp(p.Bytes * 100 / p.Total, 0, 100);
                return $"Downloading… {mb:0.0} / {total:0.0} MB ({pct}%)";
            }
            return $"Downloading… {mb:0.0} MB";
        }
        return p.Phase;
    }

    private void OpenExternalUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            SetStatus("Unsupported link: " + url, Theme.Bad);
            return;
        }
        try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception) { SetStatus("Could not open link.", Theme.Bad); }
    }
}
