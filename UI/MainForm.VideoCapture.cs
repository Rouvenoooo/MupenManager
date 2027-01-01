using System.ComponentModel;
using MupenManager.Core;

namespace MupenManager.UI;

public sealed partial class MainForm
{
    private ComboBox? _videoCodecCombo;
    private Label? _videoCaptureStatus;
    private Button? _installUtVideoButton;
    private Button? _captureSafePluginButton;
    private bool _loadingVideoCodec;
    private bool _utVideoBusy;

    private Control BuildVideoCapturePanel()
    {
        var panel = new Panel
        {
            Name = "videoCapturePanel",
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Bg,
            Padding = new Padding(0, 10, 0, 6),
            Margin = Padding.Empty,
        };
        var layout = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
        };

        var title = Theme.Label("Video Capture & Codec", Theme.Text, bold: true, size: 9.5f);
        title.Margin = new Padding(0, 0, 0, 2);

        var row = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 2, 0, 0),
        };
        var codecLabel = Theme.Label("Video Capture Codec", Theme.Muted, size: 8.5f);
        codecLabel.Margin = new Padding(0, 8, 8, 0);

        var combo = new ComboBox
        {
            Name = "videoCodecCombo",
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 9f),
            Width = 280,
            Margin = new Padding(0, 5, 8, 0),
        };
        _videoCodecCombo = combo;
        combo.SelectedIndexChanged += (_, _) => OnVideoCodecChanged();

        var installButton = Theme.Button("Install UtVideo Codec (x64)", onClick: async (_, _) => await InstallUtVideoAsync());
        installButton.Name = "installUtVideoButton";
        _installUtVideoButton = installButton;

        var pluginButton = Theme.Button("Set Capture-Safe Plugin", onClick: (_, _) => ApplyCaptureSafePlugin());
        pluginButton.Name = "captureSafePluginButton";
        _captureSafePluginButton = pluginButton;

        row.Controls.Add(codecLabel);
        row.Controls.Add(combo);
        row.Controls.Add(installButton);
        row.Controls.Add(pluginButton);

        var status = Theme.Label("", Theme.Muted, size: 8.5f);
        status.Name = "videoCaptureStatus";
        status.MaximumSize = new Size(840, 0);
        status.Margin = new Padding(0, 4, 0, 0);
        _videoCaptureStatus = status;

        layout.Controls.Add(title);
        layout.Controls.Add(row);
        layout.Controls.Add(status);
        panel.Controls.Add(layout);

        RefreshVideoCapturePanel(announce: false);
        return panel;
    }

    private void RefreshVideoCapturePanel(bool announce)
    {
        if (_videoCodecCombo is null || _videoCodecCombo.IsDisposed) return;
        var codecs = VfwCodecs.Enumerate();
        var current = VideoCapture.EffectiveFourCc(_root, _cfg, _cfg.UseNightly);
        _loadingVideoCodec = true;
        try
        {
            _videoCodecCombo.Items.Clear();
            var selectedIndex = 0;
            for (var i = 0; i < codecs.Count; i++)
            {
                _videoCodecCombo.Items.Add(codecs[i].DisplayName);
                if (codecs[i].FourCc.Equals(current, StringComparison.OrdinalIgnoreCase)) selectedIndex = i;
            }
            _videoCodecCombo.Tag = codecs;
            _videoCodecCombo.SelectedIndex = _videoCodecCombo.Items.Count > 0 ? selectedIndex : -1;
        }
        finally
        {
            _loadingVideoCodec = false;
        }

        if (_videoCaptureStatus is null || _videoCaptureStatus.IsDisposed) return;
        var dir = FolderLayout.MupenDir(_root, _cfg.UseNightly);
        var aviFourCc = MupenAviConfig.ReadFourCc(dir);
        var loaded = MupenFrontendConfig.TryRead(MupenFrontendConfig.DefaultPath, out var capture, out var readError);
        var encoder = capture is null
            ? "config.json missing"
            : capture.EncoderType == VideoCapture.EncoderVfw ? "VFW (avi.cfg)"
            : capture.EncoderType == VideoCapture.EncoderFfmpeg ? "FFmpeg" : "unknown (" + capture.EncoderType + ")";
        var plugin = capture is null
            ? "?"
            : capture.SelectedVideoPlugin.Length == 0 ? "Built-in TAS Video" : Path.GetFileName(capture.SelectedVideoPlugin);
        var codecText = aviFourCc.Length == 0 ? "(no avi.cfg)" : aviFourCc;
        var codecCount = codecs.Count - 1;
        _videoCaptureStatus.ForeColor = loaded ? Theme.Muted : Theme.Bad;
        _videoCaptureStatus.Text = loaded
            ? $"Active: Encoder {encoder} | avi.cfg FourCC {codecText} | Video plugin {plugin} | {codecCount} VfW codecs (x64). Close Mupen before changing these; it rewrites config.json on exit."
            : $"Active: avi.cfg FourCC {codecText} | {codecCount} VfW codecs (x64) | {readError}";
        if (announce) SetStatus("Video Capture & Codec refreshed: " + _videoCaptureStatus.Text);
    }

    private void OnVideoCodecChanged()
    {
        if (_loadingVideoCodec || _videoCodecCombo?.Tag is not IReadOnlyList<VfwCodec> codecs) return;
        var index = _videoCodecCombo.SelectedIndex;
        if (index < 0 || index >= codecs.Count) return;
        var codec = codecs[index];

        if (VideoCapture.TryApplyCodec(_root, _cfg, codec, out var message))
        {
            SetStatus("Video Capture Codec: " + message, Theme.Good);
            if (_videoCaptureStatus is not null && !_videoCaptureStatus.IsDisposed)
            {
                _videoCaptureStatus.ForeColor = Theme.Good;
                _videoCaptureStatus.Text = message;
            }
        }
        else
        {
            SetStatus("Video Capture Codec: " + message, Theme.Bad);
            RefreshVideoCapturePanel(announce: false);
            if (_videoCaptureStatus is not null && !_videoCaptureStatus.IsDisposed)
            {
                _videoCaptureStatus.ForeColor = Theme.Bad;
                _videoCaptureStatus.Text = message;
            }
        }
    }

    private void ApplyCaptureSafePlugin()
    {
        var result = CaptureSafePlugin.Apply(_root, _cfg);
        var color = result.Success ? Theme.Good : Theme.Bad;
        SetStatus("Video Capture: " + result.Message, color);
        if (_videoCaptureStatus is not null && !_videoCaptureStatus.IsDisposed)
        {
            _videoCaptureStatus.ForeColor = color;
            _videoCaptureStatus.Text = result.Message;
        }
    }

    private async Task InstallUtVideoAsync()
    {
        if (_utVideoBusy) return;
        _utVideoBusy = true;
        var button = _installUtVideoButton;
        if (button is not null && !button.IsDisposed)
        {
            button.Enabled = false;
            button.Text = "Installing UtVideo…";
        }
        if (_videoCaptureStatus is not null && !_videoCaptureStatus.IsDisposed)
        {
            _videoCaptureStatus.ForeColor = Theme.Accent;
            _videoCaptureStatus.Text = "UtVideo: resolving latest version…";
        }
        SetStatus("UtVideo: resolving latest version…");

        var progress = new Progress<string>(message =>
        {
            if (IsDisposed) return;
            if (_videoCaptureStatus is not null && !_videoCaptureStatus.IsDisposed)
            {
                _videoCaptureStatus.ForeColor = Theme.Accent;
                _videoCaptureStatus.Text = message;
            }
            SetStatus(message);
        });

        string message;
        Color color;
        try
        {
            var tag = await Task.Run(() => UtVideoInstaller.InstallLatestAsync(progress));
            RefreshVideoCapturePanel(announce: false);
            var codecs = VfwCodecs.Enumerate();
            var hasUtVideo = codecs.Any(c => c.DisplayName.Contains("UtVideo", StringComparison.OrdinalIgnoreCase));
            if (hasUtVideo)
            {
                message = $"UtVideo {tag} installed; {codecs.Count - 1} VfW codecs (x64) detected, dropdown refreshed.";
                color = Theme.Good;
            }
            else
            {
                message = $"UtVideo installer {tag} finished, but no UtVideo codec was found in Drivers32.";
                color = Theme.Bad;
            }
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            message = "UtVideo installation cancelled (UAC declined).";
            color = Theme.Bad;
        }
        catch (Exception ex)
        {
            message = "UtVideo installation failed: " + ex.Message;
            color = Theme.Bad;
        }
        finally
        {
            _utVideoBusy = false;
            if (button is not null && !button.IsDisposed)
            {
                button.Enabled = true;
                button.Text = "Install UtVideo Codec (x64)";
            }
        }

        SetStatus(message, color);
        if (_videoCaptureStatus is not null && !_videoCaptureStatus.IsDisposed)
        {
            _videoCaptureStatus.ForeColor = color;
            _videoCaptureStatus.Text = message;
        }
    }
}
