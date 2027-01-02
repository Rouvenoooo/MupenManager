using System.Diagnostics;
using System.Runtime.InteropServices;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm : Form
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private IntPtr _logoIconHandle;
    private readonly string _root;
    private readonly string? _mupenConfigJsonPath;
    private readonly ManagerConfig _cfg;
    private readonly GameLibrary _library;
    private readonly ToolTip _toolTip = new();

    private readonly Panel _topBar = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly Panel _statusBar = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly Panel _rail = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly Panel _contentArea = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly RoundedPanel _pageFrame = new() { Dock = DockStyle.Fill, CornerRadius = 18, Padding = new Padding(14, 12, 14, 10), Margin = Padding.Empty };
    private readonly Panel _pageHost = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };

    private readonly Label _titleLabel = new();
    private readonly Label _activeLabel = new();
    private readonly Label _statusLabel = new();
    private readonly Label _headerTitle = new();
    private readonly Label _headerSummary = new();
    private readonly Dictionary<string, RailButton> _railButtons = new();

    private TableLayoutPanel? _topLayout;
    private FlowLayoutPanel? _topRight;
    private TableLayoutPanel? _titleLayout;
    private PictureBox? _titleLogoBox;
    private FlowLayoutPanel? _railFlow;
    private TableLayoutPanel? _contentGrid;
    private TableLayoutPanel? _headerPanel;

    private string _currentId = "library";
    private string _selectedGameId = "";
    private bool _coverBusy;
    private bool _coverPending;
    private RerecordOverlayForm? _rerecordOverlay;
    private LiveRerecordSession? _rerecordSession;

    public MainForm(string root, string? mupenConfigJsonPath = null)
    {
        _root = root;
        _mupenConfigJsonPath = mupenConfigJsonPath;
        FolderLayout.Ensure(root);
        _cfg = ManagerConfig.Load(root);
        _library = new GameLibrary(root);
        _library.Load();
        if (_cfg.ActiveGameId.Length > 0 && _library.Find(_cfg.ActiveGameId) is null)
        {
            _cfg.ActiveGameId = "";
            _cfg.Save(root);
        }

        if (string.IsNullOrWhiteSpace(_cfg.ThemeId) ||
            Theme.Palettes.All(p => !p.Id.Equals(_cfg.ThemeId, StringComparison.OrdinalIgnoreCase)))
        {
            using var picker = new ThemePickerDialog(_cfg.ThemeId, allowCancel: false);
            picker.ShowDialog();
            _cfg.ThemeId = picker.SelectedThemeId;
            _cfg.Save(root);
        }
        Theme.Apply(_cfg.ThemeId);

        Text = "MupenManager";
        using (var logo = AppIcons.ManagerLogo(64))
        {
            _logoIconHandle = logo.GetHicon();
            Icon = Icon.FromHandle(_logoIconHandle);
        }
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1240, 800);
        MinimumSize = new Size(1000, 660);
        Font = new Font("Segoe UI", 9.5f);
        DoubleBuffered = true;

        BuildShell();
        ApplyThemeToForm();
        RefreshActiveLabel();
        StartStateWatcher();
        RestoreAutoWatch();
        SelectCategory("library");
        Shown += (_, _) =>
        {
            if (!_cfg.TutorialCompleted) StartTutorial();
        };
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        CloseRerecordOverlay();
        _stateWatcher?.Dispose();
        StopAutoWatch();
        _bruteTimer?.Stop();
        _bruteTimer?.Dispose();
        if (_logoIconHandle != IntPtr.Zero)
        {
            DestroyIcon(_logoIconHandle);
            _logoIconHandle = IntPtr.Zero;
        }
        if (_titleLogoBox?.Image is not null)
        {
            _titleLogoBox.Image.Dispose();
            _titleLogoBox.Image = null;
        }
        base.OnFormClosed(e);
    }

    private void BuildShell()
    {
        _titleLabel.Name = "titleLabel";
        _titleLabel.Text = "MupenManager";
        _titleLabel.Dock = DockStyle.Fill;
        _titleLabel.TextAlign = ContentAlignment.MiddleLeft;
        _titleLabel.AutoSize = false;
        _titleLabel.AutoEllipsis = true;
        _titleLabel.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        _titleLabel.BackColor = Color.Transparent;
        _titleLabel.Margin = Padding.Empty;

        _titleLogoBox = new PictureBox
        {
            Name = "titleLogo",
            Image = AppIcons.ManagerLogo(28),
            Size = new Size(28, 28),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 10, 0),
            Anchor = AnchorStyles.Left,
        };
        _titleLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        _titleLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _titleLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _titleLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _titleLayout.Controls.Add(_titleLogoBox, 0, 0);
        _titleLayout.Controls.Add(_titleLabel, 1, 0);

        _activeLabel.AutoSize = true;
        _activeLabel.Font = new Font("Segoe UI", 9f);
        _activeLabel.BackColor = Color.Transparent;
        _activeLabel.Margin = new Padding(0, 0, 12, 0);

        _topLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(18, 0, 12, 0),
            Margin = Padding.Empty,
        };
        _topLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _topLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _topLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _topRight = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom,
        };
        var tutorialButton = Theme.Button("?", onClick: (_, _) => StartTutorial());
        tutorialButton.Name = "tutorialButton";
        tutorialButton.Width = 34;
        tutorialButton.Margin = new Padding(0, 8, 8, 0);
        _toolTip.SetToolTip(tutorialButton, "Restart tutorial");
        var themeButton = Theme.Button("Theme", onClick: (_, _) => OpenThemePicker());
        themeButton.Margin = new Padding(0, 8, 8, 0);
        var launch = Theme.Button("Launch", primary: true, onClick: (_, _) => LaunchActive());
        launch.Margin = new Padding(0, 8, 0, 0);
        _topRight.Controls.Add(_activeLabel);
        _topRight.Controls.Add(tutorialButton);
        _topRight.Controls.Add(themeButton);
        _topRight.Controls.Add(launch);
        _topLayout.Controls.Add(_titleLayout, 0, 0);
        _topLayout.Controls.Add(_topRight, 1, 0);
        _topBar.Controls.Add(_topLayout);

        _railFlow = new FlowLayoutPanel
        {
            Name = "railFlow",
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = false,
            Padding = new Padding(10, 6, 10, 6),
            Margin = Padding.Empty,
        };
        foreach (var entry in Catalog.Entries)
        {
            var id = entry.Id;
            var button = new RailButton { Glyph = GlyphFor(id) };
            if (id == "download") button.Icon = AppIcons.MupenLogo(30);
            button.Click += (_, _) => SelectCategory(id);
            _toolTip.SetToolTip(button, NiceTitle(entry.Title));
            _railButtons[id] = button;
            _railFlow.Controls.Add(button);
        }
        _railFlow.Resize += (_, _) => UpdateRailLayout();
        _rail.Controls.Add(_railFlow);
        UpdateRailLayout();

        _headerTitle.Dock = DockStyle.Fill;
        _headerTitle.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
        _headerTitle.TextAlign = ContentAlignment.MiddleLeft;
        _headerTitle.BackColor = Color.Transparent;
        _headerTitle.Margin = Padding.Empty;

        _headerSummary.Dock = DockStyle.Fill;
        _headerSummary.AutoEllipsis = true;
        _headerSummary.Font = new Font("Segoe UI", 9f);
        _headerSummary.TextAlign = ContentAlignment.MiddleLeft;
        _headerSummary.BackColor = Color.Transparent;
        _headerSummary.Margin = Padding.Empty;

        _headerPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(6, 2, 6, 4),
            Margin = Padding.Empty,
        };
        _headerPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        _headerPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _headerPanel.Controls.Add(_headerTitle, 0, 0);
        _headerPanel.Controls.Add(_headerSummary, 0, 1);

        _pageFrame.BackColor = Theme.Bg;
        _pageFrame.Controls.Add(_pageHost);

        _contentGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
        };
        _contentGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        _contentGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _contentGrid.Controls.Add(_headerPanel, 0, 0);
        _contentGrid.Controls.Add(_pageFrame, 0, 1);
        _contentArea.Padding = new Padding(12, 8, 14, 10);
        _contentArea.Controls.Add(_contentGrid);

        var middle = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 1,
            ColumnCount = 2,
            Margin = Padding.Empty,
        };
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64));
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        middle.Controls.Add(_rail, 0, 0);
        middle.Controls.Add(_contentArea, 1, 0);

        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.Font = new Font("Segoe UI", 9f);
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _statusLabel.Margin = Padding.Empty;
        _statusLabel.Padding = new Padding(18, 0, 0, 0);
        _statusLabel.Text = "Ready";
        _statusBar.Controls.Add(_statusLabel);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 3,
            ColumnCount = 1,
            Margin = Padding.Empty,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        layout.Controls.Add(_topBar, 0, 0);
        layout.Controls.Add(middle, 0, 1);
        layout.Controls.Add(_statusBar, 0, 2);
        Controls.Add(layout);
    }

    /// <summary>Fits all rail buttons into the available height so no scrollbar can cover the rail.</summary>
    private void UpdateRailLayout()
    {
        if (_railFlow is null || _railFlow.IsDisposed) return;
        var buttons = _railFlow.Controls.Cast<Control>().ToList();
        if (buttons.Count == 0) return;
        const int margin = 2;
        var available = _railFlow.ClientSize.Height - _railFlow.Padding.Vertical;
        var perButton = (available - margin * 2 * buttons.Count) / buttons.Count;
        var height = Math.Clamp(perButton, 20, 44);
        foreach (var button in buttons)
        {
            button.Margin = new Padding(0, margin, 0, margin);
            button.Size = new Size(44, height);
        }
    }

    private void ApplyThemeToForm()
    {
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        _topBar.BackColor = Theme.Rail;
        _rail.BackColor = Theme.Rail;
        _contentArea.BackColor = Theme.Window;
        _statusBar.BackColor = Theme.Window;
        _pageFrame.BackColor = Theme.Bg;
        _pageHost.BackColor = Theme.Bg;
        if (_topLayout is not null) _topLayout.BackColor = Theme.Rail;
        if (_topRight is not null) _topRight.BackColor = Theme.Rail;
        if (_titleLayout is not null) _titleLayout.BackColor = Color.Transparent;
        if (_railFlow is not null) _railFlow.BackColor = Theme.Rail;
        if (_contentGrid is not null) _contentGrid.BackColor = Theme.Window;
        if (_headerPanel is not null) _headerPanel.BackColor = Theme.Window;
        _titleLabel.ForeColor = Theme.Accent;
        _headerTitle.ForeColor = Theme.Text;
        _headerSummary.ForeColor = Theme.Muted;
        _statusLabel.BackColor = Theme.Window;
        _statusLabel.ForeColor = Theme.Muted;
        RefreshActiveLabel();
    }

    private void OpenThemePicker()
    {
        using var picker = new ThemePickerDialog(_cfg.ThemeId, allowCancel: true);
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        if (picker.SelectedThemeId == _cfg.ThemeId) return;
        _cfg.ThemeId = picker.SelectedThemeId;
        _cfg.Save(_root);
        Theme.Apply(_cfg.ThemeId);
        ApplyThemeToForm();
        SelectCategory(_currentId);
        Invalidate(true);
        SetStatus("Theme: " + Theme.Current.DisplayName, Theme.Good);
    }

    private static string NiceTitle(string title) =>
        title.Length == 0 ? title : char.ToUpperInvariant(title[0]) + title[1..].ToLowerInvariant();

    private static string GlyphFor(string id) => id switch
    {
        "library" => "\uE8F1",
        "instances" => "\uE772",
        "emulator" => "\uE756",
        "movies" => "\uE714",
        "savestates" => "\uE74E",
        "patches" => "\uE90F",
        "scripts" => "\uE943",
        "bruteforce" => "\uE945",
        "bruteforcer" => "\uE8CB",
        "splicer" => "\uE8C6",
        "input-editor" => "\uE70F",
        "tools" => "\uE896",
        "docs" => "\uE8A5",
        "files" => "\uE8B7",
        "config" => "\uE713",
        _ => "\uE8F1",
    };

    private GameEntry? ActiveGame() =>
        _cfg.ActiveGameId.Length == 0 ? null : _library.Find(_cfg.ActiveGameId);

    private void SelectCategory(string id)
    {
        _currentId = id;
        foreach (var (key, button) in _railButtons)
        {
            button.Selected = key == id;
            button.Invalidate();
        }

        var entry = Catalog.Get(id);
        _headerTitle.Text = NiceTitle(entry.Title);
        _headerSummary.Text = entry.Summary;
        _toolTip.SetToolTip(_headerTitle, entry.Info);
        _toolTip.SetToolTip(_headerSummary, entry.Info);

        var page = BuildPage(id);
        page.Dock = DockStyle.Fill;
        var old = _pageHost.Controls.Cast<Control>().ToList();
        _pageHost.Controls.Clear();
        foreach (var c in old) c.Dispose();
        _pageHost.Controls.Add(page);
    }

    private Control BuildPage(string id) => id switch
    {
        "library" => BuildLibraryPage(),
        "instances" => BuildInstancesPage(),
        "emulator" => BuildEmulatorPage(),
        "download" => BuildDownloadPage(),
        "movies" => BuildMoviesPage(),
        "savestates" => BuildSavestatesPage(),
        "patches" => BuildPatchesPage(),
        "scripts" => BuildScriptsPage(),
        "bruteforce" => BuildBruteforcePage(),
        "bruteforcer" => BuildBruteforcerPage(),
        "splicer" => BuildSplicerPage(),
        "input-editor" => BuildInputEditorPage(),
        "tools" => BuildToolsPage(),
        "docs" => BuildDocsPage(),
        "files" => BuildExplorerPage(),
        "config" => BuildConfigPage(),
        _ => BuildLibraryPage(),
    };

    private (Panel page, FlowLayoutPanel toolbar, Panel body) MakePage()
    {
        var page = new Panel { BackColor = Theme.Bg, Padding = Padding.Empty };
        var toolbar = Theme.Toolbar();
        toolbar.Name = "pageToolbar";
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Margin = Padding.Empty };
        page.Controls.Add(body);
        page.Controls.Add(toolbar);
        return (page, toolbar, body);
    }

    private void RefreshActiveLabel()
    {
        var game = ActiveGame();
        _activeLabel.Text = game is null ? "No active game" : "Active: " + game.Name;
        _activeLabel.ForeColor = game is null ? Theme.Muted : Theme.Text;
    }

    private void SetStatus(string text, Color? color = null)
    {
        _statusLabel.Text = text;
        _statusLabel.ForeColor = color ?? Theme.Muted;
    }

    private void LaunchActive()
    {
        var game = ActiveGame();
        if (game is null)
        {
            SetStatus("No active game. Pick a card in Library.", Theme.Bad);
            return;
        }
        LaunchGame(game);
    }

    private void LaunchGame(GameEntry game)
    {
        try
        {
            if (_cfg.ActiveGameId != game.Id)
            {
                _cfg.ActiveGameId = game.Id;
                _cfg.Save(_root);
                RefreshActiveLabel();
                SelectCategory(_currentId);
            }
            var result = ProcessLauncher.Launch(_root, _cfg, game);
            var stroop = result.StroopPid is int sp ? $", STROOP PID {sp}" : "";
            SetStatus($"Launched {game.Name} — Mupen PID {result.MupenPid}{stroop}", Theme.Good);
        }
        catch (Exception ex)
        {
            SetStatus("Launch failed: " + ex.Message, Theme.Bad);
            MessageBox.Show(this, ex.Message, "Launch failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RunBusy(Action action)
    {
        var old = Cursor;
        Cursor = Cursors.WaitCursor;
        try { action(); }
        finally { Cursor = old; }
    }

    private void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe", FileUtil.Quote(path)) { UseShellExecute = true });
    }

    private void RevealFile(string path)
    {
        if (!File.Exists(path)) return;
        Process.Start(new ProcessStartInfo("explorer.exe", "/select," + FileUtil.Quote(path)) { UseShellExecute = true });
    }

    private static void AddColumn(ListView list, string text, int width) =>
        list.Columns.Add(text, width, HorizontalAlignment.Left);
}
