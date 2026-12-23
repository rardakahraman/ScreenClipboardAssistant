using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Interop;
using ScreenClipboardAssistant.Models;
using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant.Forms;

public sealed class OverlaySnipForm : Form
{
    private const int MinSelectionPixels = 10;
    private const int HandleSize = 10;
    private const int HandleHitPadding = 5;

    private static readonly Font HintFont = new("Segoe UI", 9.5f, FontStyle.Bold);
    private static readonly Font BadgeFont = new("Consolas", 9f, FontStyle.Bold);
    private static readonly Font MiniLabelFont = new("Segoe UI", 8f, FontStyle.Bold);

    private static readonly Color[] PenPalette =
    [
        ColorTranslator.FromHtml("#FACC15"), // Fosforlu Sarı
        ColorTranslator.FromHtml("#EF4444"), // Kırmızı
        ColorTranslator.FromHtml("#38BDF8"), // Mavi
        ColorTranslator.FromHtml("#22C55E"), // Yeşil
        ColorTranslator.FromHtml("#FFFFFF")  // Beyaz
    ];

    private static readonly float[] PenThicknesses = [4f, 12f, 22f];
    private static readonly int[] PenAlphas = [97, 166, 255]; // %38, %65, %100

    private enum DragMode
    {
        None,
        NewSelection,
        Move,
        ResizeNW,
        ResizeN,
        ResizeNE,
        ResizeE,
        ResizeSE,
        ResizeS,
        ResizeSW,
        ResizeW,
        Annotating
    }

    private enum SnipTool
    {
        None,
        Highlight,
        Blur
    }

    private sealed class SnipAnnotation
    {
        public required SnipTool Tool { get; init; }
        public bool IsAutoPrivacy { get; init; }
        public Color Color { get; init; }
        public float Thickness { get; init; } = 12f;
        public List<Point> Points { get; } = [];
        public Point Start { get; set; }
        public Point End { get; set; }
    }

    private Bitmap? _snapshot;
    private readonly Rectangle _virtualBounds;
    private readonly RoundedCardPanel _floatingToolbar;
    private readonly Panel _penSettingsBar;
    private readonly List<SnipAnnotation> _annotations = [];
    private readonly List<ColorSwatchControl> _colorSwatches = [];
    private readonly List<ThicknessDotControl> _thicknessControls = [];
    private readonly List<OpacityChipControl> _opacityControls = [];

    private RoundedButton _highlightBtn = null!;
    private RoundedButton _blurBtn = null!;
    private RoundedButton _privacyScanBtn = null!;
    private RoundedButton _undoBtn = null!;
    private readonly RoundedCardPanel _privacyReviewBar;
    private readonly PillBadge _privacyReviewBadge = new();
    private readonly RoundedButton _privacyClearAutoBtn = new();
    private readonly Label _privacyUndoHintLabel = new();
    private readonly System.Windows.Forms.Timer _privacyNoticeTimer = new() { Interval = 2000 };
    private bool _privacyScanBusy;

    private DragMode _dragMode = DragMode.None;
    private SnipTool _activeTool = SnipTool.None;
    private SnipAnnotation? _activeAnnotation;
    private int _selectedColorIdx;
    private int _selectedThicknessIdx = 1; // Default: Medium (12 px)
    private int _selectedOpacityIdx;       // Default: Highlighter (38%)
    private Point _dragStart;
    private Rectangle _dragOriginRect;
    private Rectangle _selectionRect;
    private bool _hasSelection;

    private readonly ToolTip _toolTip = new();
    private RoundedButton _ocrBtn = null!;
    private RoundedButton _snipSpeakBtn = null!;
    private readonly RoundedCardPanel _voiceBar;
    private readonly Label _voiceStatusLabel = new();
    private readonly VoiceCommandService _voiceService = new();
    private readonly bool _autoStartVoiceOnSelection;
    private bool _voiceAutoTriggered;
    private bool _ocrBusy;
    private bool _confirmBusy;
    private bool _privacyBusy;
    private CancellationTokenSource? _privacyCts;
    private bool _privacyScannedCurrentSelection;
    private readonly string _foregroundWindowTitle;

    public AnalysisInput? CapturedInput { get; private set; }
    public bool WasTooSmallSelection { get; private set; }

    /// <summary>Summary of categories auto-blurred on the current selection (never contains raw sensitive text).</summary>
    internal string? LastPrivacySummary { get; private set; }

    /// <summary>Count of blur annotations automatically created by the Privacy Shield on the current selection.</summary>
    internal int AutoPrivacyBlurCount => _annotations.Count(a => a.IsAutoPrivacy);

    /// <summary>True when auto-privacy scan added blur boxes and paused Confirm so the user can review them.</summary>
    internal bool HasPendingPrivacyReview { get; private set; }

    /// <summary>Raised after a privacy scan completes (addedBoxCount, formattedSummary).</summary>
    internal event Action<int, string?>? PrivacyScanCompleted;

    /// <summary>In-memory WAV captured via "Snip &amp; Speak" (null when standard Confirm/OCR/Cancel).</summary>
    public AudioCaptureResult? CapturedVoiceAudio { get; private set; }

    /// <summary>Context-aware route detected when the user pressed Confirm (null when OCR-only or cancelled).</summary>
    public ContextRouteResult? DetectedRoute { get; private set; }

    /// <summary>Text extracted offline when the user pressed "Metni Çıkar" (null when Confirm or Cancel).</summary>
    public string? ExtractedOcrText { get; private set; }
    public string? OcrNotice { get; private set; }
    public bool OcrNoticeIsWarning { get; private set; }

    public OverlaySnipForm(bool autoStartVoiceOnSelection = false)
    {
        _autoStartVoiceOnSelection = autoStartVoiceOnSelection;
        // Must be read before the overlay steals focus: this is the window the user was working in.
        _foregroundWindowTitle = GetForegroundWindowTitleExcludingSelf();
        (_snapshot, _virtualBounds) = ScreenCaptureService.CaptureVirtualScreen();

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = _virtualBounds;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        KeyPreview = true;
        Cursor = Cursors.Cross;
        BackColor = Color.Black;
        Icon = AppIconGenerator.GetAppIcon();

        _floatingToolbar = BuildFloatingToolbar();
        _penSettingsBar = BuildPenSettingsBar();
        _privacyReviewBar = BuildPrivacyReviewBar();
        _voiceBar = BuildVoiceRecordingBar();
        Controls.Add(_floatingToolbar);
        Controls.Add(_penSettingsBar);
        Controls.Add(_privacyReviewBar);
        Controls.Add(_voiceBar);

        _privacyNoticeTimer.Tick += OnPrivacyNoticeTimerTick;
        PrivacyScanCompleted += OnPrivacyScanCompleted;
        _voiceService.RecordingTick += OnVoiceRecordingTick;
        _voiceService.MaxDurationReached += OnVoiceMaxDurationReached;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        EnforceVirtualScreenBounds();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        EnforceVirtualScreenBounds();
    }

    private void EnforceVirtualScreenBounds()
    {
        Bounds = _virtualBounds;
        if (IsHandleCreated)
        {
            // Explicitly span all monitors (including negative X/Y secondary displays) via Win32 SetWindowPos
            const uint SwpNoActivate = 0x0010;
            const uint SwpShowWindow = 0x0040;
            _ = SetWindowPos(
                Handle,
                new IntPtr(-1), // HWND_TOPMOST
                _virtualBounds.Left,
                _virtualBounds.Top,
                _virtualBounds.Width,
                _virtualBounds.Height,
                SwpShowWindow | SwpNoActivate);
        }
    }

    private Rectangle ClientToVirtualScreen(Rectangle clientRect) =>
        new(clientRect.X + _virtualBounds.Left, clientRect.Y + _virtualBounds.Top, clientRect.Width, clientRect.Height);

    private Rectangle VirtualScreenToClient(Rectangle screenRect) =>
        new(screenRect.X - _virtualBounds.Left, screenRect.Y - _virtualBounds.Top, screenRect.Width, screenRect.Height);

    private Rectangle GetMonitorClientWorkAreaForSelection()
    {
        var selectionScreen = ClientToVirtualScreen(_selectionRect);
        var monitorWorkAreaScreen = Screen.FromRectangle(selectionScreen).WorkingArea;
        var clientWorkArea = VirtualScreenToClient(monitorWorkAreaScreen);
        var clamped = Rectangle.Intersect(clientWorkArea, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
        return clamped.Width > 0 && clamped.Height > 0 ? clamped : new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
    }

    public static Point ComputeClampedToolbarLocation(Rectangle selectionClientRect, Rectangle monitorClientWorkArea, Size toolbarSize)
    {
        var minX = monitorClientWorkArea.Left + 12;
        var maxX = Math.Max(minX, monitorClientWorkArea.Right - toolbarSize.Width - 12);
        var preferredX = selectionClientRect.Right - toolbarSize.Width;
        if (preferredX < selectionClientRect.Left)
            preferredX = selectionClientRect.Left;
        var x = Math.Clamp(preferredX, minX, maxX);

        var minY = monitorClientWorkArea.Top + 12;
        var maxY = Math.Max(minY, monitorClientWorkArea.Bottom - toolbarSize.Height - 12);
        var y = selectionClientRect.Bottom + 10;
        if (y + toolbarSize.Height > monitorClientWorkArea.Bottom - 12)
            y = selectionClientRect.Top - toolbarSize.Height - 10;
        y = Math.Clamp(y, minY, maxY);

        return new Point(x, y);
    }

    public static Point ComputeClampedPenBarLocation(Rectangle toolbarClientRect, Rectangle monitorClientWorkArea, Size penBarSize)
    {
        var minX = monitorClientWorkArea.Left + 12;
        var maxX = Math.Max(minX, monitorClientWorkArea.Right - penBarSize.Width - 12);
        var x = Math.Clamp(toolbarClientRect.Left, minX, maxX);

        var minY = monitorClientWorkArea.Top + 12;
        var maxY = Math.Max(minY, monitorClientWorkArea.Bottom - penBarSize.Height - 12);
        var y = toolbarClientRect.Top - penBarSize.Height - 8;
        if (y < monitorClientWorkArea.Top + 60)
            y = toolbarClientRect.Bottom + 8;
        y = Math.Clamp(y, minY, maxY);

        return new Point(x, y);
    }

    private RoundedCardPanel BuildFloatingToolbar()
    {
        var bar = new RoundedCardPanel
        {
            Visible = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 10,
            Padding = new Padding(8, 6, 8, 6),
            Cursor = Cursors.Default
        };
        bar.ApplyRoleColors();

        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        _highlightBtn = new RoundedButton
        {
            Text = LocalizationService.T("SnipHighlightBtn"),
            Variant = StitchButtonVariant.Secondary,
            Font = UiTheme.LabelSm,
            Height = 34,
            Margin = new Padding(0, 0, 5, 0)
        };
        _highlightBtn.SizeToContent(94, 18);
        _highlightBtn.Click += (_, _) => SetActiveTool(_activeTool == SnipTool.Highlight ? SnipTool.None : SnipTool.Highlight);

        _blurBtn = new RoundedButton
        {
            Text = LocalizationService.T("SnipBlurBtn"),
            Variant = StitchButtonVariant.Secondary,
            Font = UiTheme.LabelSm,
            Height = 34,
            Margin = new Padding(0, 0, 5, 0)
        };
        _blurBtn.SizeToContent(106, 18);
        _blurBtn.Click += (_, _) => SetActiveTool(_activeTool == SnipTool.Blur ? SnipTool.None : SnipTool.Blur);

        _privacyScanBtn = new RoundedButton
        {
            Text = LocalizationService.T("PrivacySnipScanBtn"),
            Variant = StitchButtonVariant.Secondary,
            Font = UiTheme.LabelSm,
            Height = 34,
            Margin = new Padding(0, 0, 5, 0)
        };
        _privacyScanBtn.SizeToContent(122, 18);
        _toolTip.SetToolTip(_privacyScanBtn, LocalizationService.T("PrivacySnipScanTooltip"));
        _privacyScanBtn.Click += async (_, _) => await RunManualPrivacyScanAsync();

        _undoBtn = new RoundedButton
        {
            Text = LocalizationService.T("SnipUndoBtn"),
            Variant = StitchButtonVariant.Secondary,
            Font = UiTheme.LabelSm,
            Height = 34,
            Enabled = false,
            Margin = new Padding(0, 0, 8, 0)
        };
        _undoBtn.SizeToContent(82, 18);
        _undoBtn.Click += (_, _) => UndoLastAnnotation();

        var confirmBtn = new RoundedButton
        {
            Text = LocalizationService.T("SnipConfirmBtn"),
            Variant = StitchButtonVariant.Primary,
            Font = UiTheme.LabelSm,
            Height = 34,
            Margin = new Padding(0, 0, 5, 0)
        };
        confirmBtn.SizeToContent(88, 20);
        confirmBtn.Click += async (_, _) => await ConfirmSelectionAsync();

        _ocrBtn = new RoundedButton
        {
            Text = LocalizationService.T("OcrBtn"),
            Variant = StitchButtonVariant.Secondary,
            Font = UiTheme.LabelSm,
            Height = 34,
            Margin = new Padding(0, 0, 5, 0)
        };
        _ocrBtn.SizeToContent(116, 18);
        _toolTip.SetToolTip(_ocrBtn, LocalizationService.T("OcrTooltip"));
        _ocrBtn.Click += async (_, _) => await RunOfflineOcrOnlyAsync();

        _snipSpeakBtn = new RoundedButton
        {
            Text = LocalizationService.T("SnipSpeakBtn"),
            Variant = StitchButtonVariant.Secondary,
            Font = UiTheme.LabelSm,
            Height = 34,
            Margin = new Padding(0, 0, 5, 0)
        };
        _snipSpeakBtn.SizeToContent(114, 18);
        _toolTip.SetToolTip(_snipSpeakBtn, LocalizationService.T("SnipSpeakTooltip"));
        _snipSpeakBtn.Click += (_, _) => StartVoiceSnipRecording();

        var cancelBtn = new RoundedButton
        {
            Text = LocalizationService.T("CancelBtn"),
            Variant = StitchButtonVariant.Destructive,
            Font = UiTheme.LabelSm,
            Height = 34,
            Margin = new Padding(0)
        };
        cancelBtn.SizeToContent(64, 18);
        cancelBtn.Click += (_, _) =>
        {
            CancelAndDisposePrivacyScan();
            _voiceService.CancelRecording();
            DialogResult = DialogResult.Cancel;
            Close();
        };

        flow.Controls.AddRange([_highlightBtn, _blurBtn, _privacyScanBtn, _undoBtn, confirmBtn, _ocrBtn, _snipSpeakBtn, cancelBtn]);
        bar.Controls.Add(flow);
        return bar;
    }

    private RoundedCardPanel BuildPrivacyReviewBar()
    {
        var bar = new RoundedCardPanel
        {
            Visible = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 10,
            Padding = new Padding(8, 5, 8, 5),
            Cursor = Cursors.Default
        };
        bar.ApplyRoleColors();

        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        _privacyReviewBadge.Variant = StitchBadgeVariant.Warning;
        _privacyReviewBadge.ShowDot = true;
        _privacyReviewBadge.Margin = new Padding(0, 2, 8, 2);

        _privacyClearAutoBtn.Text = LocalizationService.T("PrivacySnipClearAutoBtn");
        _privacyClearAutoBtn.Variant = StitchButtonVariant.Secondary;
        _privacyClearAutoBtn.Font = UiTheme.LabelSm;
        _privacyClearAutoBtn.Height = 28;
        _privacyClearAutoBtn.CornerRadius = 7;
        _privacyClearAutoBtn.Margin = new Padding(0, 0, 8, 0);
        _privacyClearAutoBtn.SizeToContent(116, 16);
        _privacyClearAutoBtn.Click += (_, _) => ClearAutoPrivacyAnnotations();

        _privacyUndoHintLabel.Text = LocalizationService.T("PrivacySnipUndoHint");
        _privacyUndoHintLabel.Font = UiTheme.LabelSm;
        _privacyUndoHintLabel.ForeColor = UiTheme.TextSecondary;
        _privacyUndoHintLabel.AutoSize = true;
        _privacyUndoHintLabel.UseMnemonic = false;
        _privacyUndoHintLabel.Margin = new Padding(0, 6, 2, 0);

        flow.Controls.AddRange([_privacyReviewBadge, _privacyClearAutoBtn, _privacyUndoHintLabel]);
        bar.Controls.Add(flow);
        return bar;
    }

    private async Task RunManualPrivacyScanAsync()
    {
        if (_privacyScanBusy || _privacyBusy || _ocrBusy || _confirmBusy || IsDisposed || Disposing)
            return;

        if (!_hasSelection || _selectionRect.Width < MinSelectionPixels || _selectionRect.Height < MinSelectionPixels)
            return;

        var settings = new SettingsStore().Load();
        if (!settings.EnablePrivacyGuard)
        {
            ShowTransientPrivacyNotice(LocalizationService.T("PrivacySnipDisabledNotice"));
            return;
        }

        _privacyScanBusy = true;
        _privacyScanBtn.Enabled = false;
        _privacyScanBtn.Text = LocalizationService.T("PrivacySnipScanning");
        var ct = BeginPrivacyScanToken();
        try
        {
            var added = await ScanSelectionPrivacyAsync(ct);
            if (ct.IsCancellationRequested || IsDisposed || Disposing)
                return;

            if (added > 0)
            {
                HasPendingPrivacyReview = true;
                Invalidate();
            }
            else
            {
                ShowTransientPrivacyNotice(LocalizationService.T("PrivacySnipNoFindings"));
            }
        }
        catch (OperationCanceledException)
        {
            // Overlay closed or scan superseded
        }
        finally
        {
            _privacyScanBusy = false;
            if (!IsDisposed && !Disposing)
            {
                _privacyScanBtn.Text = LocalizationService.T("PrivacySnipScanBtn");
                _privacyScanBtn.Enabled = true;
            }
        }
    }

    private void OnPrivacyScanCompleted(int addedBoxes, string? summary)
    {
        if (IsDisposed || Disposing)
            return;

        if (addedBoxes > 0)
            ShowPrivacyReviewStrip(addedBoxes);
    }

    private void ShowPrivacyReviewStrip(int autoBlurCount)
    {
        if (IsDisposed || Disposing || !_hasSelection)
            return;

        _privacyNoticeTimer.Stop();
        _privacyReviewBadge.Variant = StitchBadgeVariant.Warning;
        _privacyReviewBadge.ShowDot = true;
        _privacyReviewBadge.Text = autoBlurCount == 1
            ? LocalizationService.T("PrivacySnipReviewBannerSingle")
            : string.Format(LocalizationService.T("PrivacySnipReviewBannerPlural"), autoBlurCount);
        _privacyClearAutoBtn.Visible = true;
        _privacyUndoHintLabel.Visible = true;
        PositionPrivacyReviewBar();
        _privacyReviewBar.Visible = true;
        _privacyReviewBar.BringToFront();
    }

    private void ShowTransientPrivacyNotice(string message)
    {
        if (IsDisposed || Disposing || !_hasSelection)
            return;

        _privacyNoticeTimer.Stop();
        _privacyReviewBadge.Variant = StitchBadgeVariant.Neutral;
        _privacyReviewBadge.ShowDot = false;
        _privacyReviewBadge.Text = message;
        _privacyClearAutoBtn.Visible = false;
        _privacyUndoHintLabel.Visible = false;
        PositionPrivacyReviewBar();
        _privacyReviewBar.Visible = true;
        _privacyReviewBar.BringToFront();
        _privacyNoticeTimer.Start();
    }

    private void HidePrivacyReviewStrip()
    {
        _privacyNoticeTimer.Stop();
        if (!IsDisposed && !Disposing)
            _privacyReviewBar.Visible = false;
    }

    private void OnPrivacyNoticeTimerTick(object? sender, EventArgs e)
    {
        _privacyNoticeTimer.Stop();
        if (!IsDisposed && !Disposing && !HasPendingPrivacyReview && AutoPrivacyBlurCount == 0)
            _privacyReviewBar.Visible = false;
    }

    private void PositionPrivacyReviewBar()
    {
        _privacyReviewBar.PerformLayout();
        var barSize = _privacyReviewBar.PreferredSize;
        var monitorWorkArea = GetMonitorClientWorkAreaForSelection();
        var toolbarRect = new Rectangle(_floatingToolbar.Location, _floatingToolbar.PreferredSize);

        var minX = monitorWorkArea.Left + 12;
        var maxX = Math.Max(minX, monitorWorkArea.Right - barSize.Width - 12);
        var x = Math.Clamp(toolbarRect.Left + (toolbarRect.Width - barSize.Width) / 2, minX, maxX);

        var minY = monitorWorkArea.Top + 12;
        var maxY = Math.Max(minY, monitorWorkArea.Bottom - barSize.Height - 12);
        var belowY = toolbarRect.Bottom + 6;
        var aboveY = toolbarRect.Top - barSize.Height - 6;

        int y;
        if (belowY + barSize.Height <= monitorWorkArea.Bottom - 12)
        {
            y = belowY;
        }
        else if (aboveY >= monitorWorkArea.Top + 60)
        {
            y = aboveY;
        }
        else
        {
            y = Math.Clamp(belowY, minY, maxY);
        }

        if (_penSettingsBar.Visible)
        {
            var penRect = new Rectangle(_penSettingsBar.Location, _penSettingsBar.PreferredSize);
            var candidate = new Rectangle(x, y, barSize.Width, barSize.Height);
            if (candidate.IntersectsWith(penRect))
            {
                var altAbove = penRect.Top - barSize.Height - 6;
                var altBelow = penRect.Bottom + 6;
                y = altAbove >= monitorWorkArea.Top + 60
                    ? altAbove
                    : Math.Clamp(altBelow, minY, maxY);
            }
        }

        _privacyReviewBar.Location = new Point(x, y);
    }

    private RoundedCardPanel BuildVoiceRecordingBar()
    {
        var bar = new RoundedCardPanel
        {
            Visible = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 12,
            Padding = new Padding(10, 7, 10, 7),
            Cursor = Cursors.Default
        };

        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        _voiceStatusLabel.Text = string.Format(LocalizationService.T("SnipSpeakHeader"), 0, 0);
        _voiceStatusLabel.Font = UiTheme.LabelSm;
        _voiceStatusLabel.ForeColor = UiTheme.Error;
        _voiceStatusLabel.AutoSize = true;
        _voiceStatusLabel.UseMnemonic = false;
        _voiceStatusLabel.Margin = new Padding(2, 9, 10, 0);

        var stopSendBtn = new RoundedButton
        {
            Text = LocalizationService.T("SnipSpeakStopBtn"),
            Variant = StitchButtonVariant.Primary,
            Font = UiTheme.LabelSm,
            Height = 32,
            Margin = new Padding(0, 0, 6, 0)
        };
        stopSendBtn.SizeToContent(128, 18);
        stopSendBtn.Click += (_, _) => CompleteVoiceSnipRecording();

        var cancelVoiceBtn = new RoundedButton
        {
            Text = LocalizationService.T("SnipSpeakCancelBtn"),
            Variant = StitchButtonVariant.Destructive,
            Font = UiTheme.LabelSm,
            Height = 32,
            Margin = new Padding(0)
        };
        cancelVoiceBtn.SizeToContent(84, 18);
        cancelVoiceBtn.Click += (_, _) => CancelVoiceSnipRecording();

        flow.Controls.AddRange([_voiceStatusLabel, stopSendBtn, cancelVoiceBtn]);
        bar.Controls.Add(flow);
        return bar;
    }

    private void StartVoiceSnipRecording()
    {
        if (IsDisposed || Disposing || _ocrBusy || _confirmBusy || _voiceService.IsRecording)
            return;

        if (!_hasSelection || _selectionRect.Width < MinSelectionPixels || _selectionRect.Height < MinSelectionPixels)
            return;

        var micDeviceIndex = new SettingsStore().Load().PreferredMicDeviceIndex;
        var (started, error) = _voiceService.StartRecording(autoStopOnSilence: false, deviceIndex: micDeviceIndex);
        if (!started)
        {
            OcrNotice = error ?? LocalizationService.T("VoiceMicFailed");
            OcrNoticeIsWarning = true;
            _voiceStatusLabel.Text = OcrNotice;
            PositionVoiceBar();
            _voiceBar.Visible = true;
            _voiceBar.BringToFront();
            return;
        }

        _floatingToolbar.Visible = false;
        _penSettingsBar.Visible = false;
        HidePrivacyReviewStrip();
        _voiceStatusLabel.Text = string.Format(LocalizationService.T("SnipSpeakHeader"), 0, 0);
        PositionVoiceBar();
        _voiceBar.Visible = true;
        _voiceBar.BringToFront();
    }

    private void CancelVoiceSnipRecording()
    {
        _voiceService.CancelRecording();
        if (IsDisposed || Disposing)
            return;

        _voiceBar.Visible = false;
        if (_hasSelection)
        {
            PositionFloatingToolbar();
            _floatingToolbar.Visible = true;
            _floatingToolbar.BringToFront();
        }
    }

    private void CompleteVoiceSnipRecording()
    {
        if (IsDisposed || Disposing || !_voiceService.IsRecording)
            return;

        var audio = _voiceService.StopAndCollectAudio();
        try
        {
            using var bitmap = BuildSelectionBitmap(out var safeRect);
            CapturedInput = ScreenCaptureService.EncodeImageToInput(
                bitmap,
                InputSourceKind.ScreenSnip,
                $"Ekran Bölgesi ({safeRect.Width}×{safeRect.Height} px)");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[OverlaySnipForm.CompleteVoiceSnipRecording] {ex.Message}");
            OcrNotice = LocalizationService.IsEnglish
                ? $"Screen capture failed: {ex.Message}"
                : $"Ekran yakalama başarısız oldu: {ex.Message}";
            OcrNoticeIsWarning = true;
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }

        CapturedVoiceAudio = audio;
        ClipboardWatcherService.SuppressNotificationsFor(TimeSpan.FromMilliseconds(1500));
        DialogResult = DialogResult.OK;
        Close();
    }

    private void OnVoiceRecordingTick(int elapsedSec, int maxSec)
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing && _voiceService.IsRecording)
                    _voiceStatusLabel.Text = string.Format(LocalizationService.T("SnipSpeakHeader"), elapsedSec / 60, elapsedSec % 60);
            });
            return;
        }

        if (_voiceService.IsRecording)
            _voiceStatusLabel.Text = string.Format(LocalizationService.T("SnipSpeakHeader"), elapsedSec / 60, elapsedSec % 60);
    }

    private void OnVoiceMaxDurationReached()
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing && _voiceService.IsRecording)
                    CompleteVoiceSnipRecording();
            });
            return;
        }

        if (_voiceService.IsRecording)
            CompleteVoiceSnipRecording();
    }

    private void PositionVoiceBar()
    {
        _voiceBar.PerformLayout();
        var barSize = _voiceBar.PreferredSize;
        var monitorWorkArea = GetMonitorClientWorkAreaForSelection();
        var minX = monitorWorkArea.Left + 8;
        var maxX = Math.Max(minX, monitorWorkArea.Right - barSize.Width - 8);
        var x = Math.Clamp(_selectionRect.Left + (_selectionRect.Width - barSize.Width) / 2, minX, maxX);

        var preferredY = _selectionRect.Bottom + 10;
        if (preferredY + barSize.Height > monitorWorkArea.Bottom - 8)
            preferredY = _selectionRect.Top - barSize.Height - 10;
        var y = Math.Clamp(preferredY, monitorWorkArea.Top + 8, Math.Max(monitorWorkArea.Top + 8, monitorWorkArea.Bottom - barSize.Height - 8));

        _voiceBar.Location = new Point(x, y);
    }

    private Panel BuildPenSettingsBar()
    {
        var bar = new DarkCapsulePanel
        {
            Visible = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10, 6, 10, 6),
            Cursor = Cursors.Default
        };

        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        // 1. 5-Color Swatches
        for (var i = 0; i < PenPalette.Length; i++)
        {
            var idx = i;
            var swatch = new ColorSwatchControl(PenPalette[i])
            {
                IsSelected = i == _selectedColorIdx,
                Margin = new Padding(0, 2, 5, 2)
            };
            swatch.Click += (_, _) => SelectColor(idx);
            _colorSwatches.Add(swatch);
            flow.Controls.Add(swatch);
        }

        flow.Controls.Add(CreateVerticalSeparator());

        // 2. 3 Thickness Dot Controls (4px, 12px, 22px)
        int[] dotPreviewDiameters = [6, 11, 16];
        for (var i = 0; i < PenThicknesses.Length; i++)
        {
            var idx = i;
            var dotCtrl = new ThicknessDotControl(dotPreviewDiameters[i])
            {
                IsSelected = i == _selectedThicknessIdx,
                Margin = new Padding(0, 1, 4, 1)
            };
            dotCtrl.Click += (_, _) => SelectThickness(idx);
            _thicknessControls.Add(dotCtrl);
            flow.Controls.Add(dotCtrl);
        }

        flow.Controls.Add(CreateVerticalSeparator());

        // 3. 3 Opacity Pills (38%, 65%, 100%)
        string[] opacityLabels =
        [
            LocalizationService.T("SnipOpHighlighter"),
            LocalizationService.T("SnipOpSemi"),
            LocalizationService.T("SnipOpSolid")
        ];
        for (var i = 0; i < PenAlphas.Length; i++)
        {
            var idx = i;
            var chip = new OpacityChipControl(opacityLabels[i])
            {
                IsSelected = i == _selectedOpacityIdx,
                Margin = new Padding(0, 1, i == PenAlphas.Length - 1 ? 0 : 4, 1)
            };
            chip.Click += (_, _) => SelectOpacity(idx);
            _opacityControls.Add(chip);
            flow.Controls.Add(chip);
        }

        bar.Controls.Add(flow);
        return bar;
    }

    private static Panel CreateVerticalSeparator() => new()
    {
        Width = 1,
        Height = 20,
        BackColor = ColorTranslator.FromHtml("#475569"),
        Margin = new Padding(5, 3, 9, 3)
    };

    private void SelectColor(int idx)
    {
        _selectedColorIdx = idx;
        for (var i = 0; i < _colorSwatches.Count; i++)
            _colorSwatches[i].IsSelected = i == idx;
    }

    private void SelectThickness(int idx)
    {
        _selectedThicknessIdx = idx;
        for (var i = 0; i < _thicknessControls.Count; i++)
            _thicknessControls[i].IsSelected = i == idx;
    }

    private void SelectOpacity(int idx)
    {
        _selectedOpacityIdx = idx;
        for (var i = 0; i < _opacityControls.Count; i++)
            _opacityControls[i].IsSelected = i == idx;
    }

    private void SetActiveTool(SnipTool tool)
    {
        _activeTool = tool;
        _highlightBtn.Variant = tool == SnipTool.Highlight ? StitchButtonVariant.Primary : StitchButtonVariant.Secondary;
        _blurBtn.Variant = tool == SnipTool.Blur ? StitchButtonVariant.Primary : StitchButtonVariant.Secondary;

        var showPenBar = _hasSelection && _floatingToolbar.Visible && tool == SnipTool.Highlight;
        _penSettingsBar.Visible = showPenBar;
        if (showPenBar)
        {
            PositionPenSettingsBar();
            _penSettingsBar.BringToFront();
        }

        Cursor = tool == SnipTool.None ? Cursors.Default : Cursors.Cross;
        Invalidate();
    }

    private void UndoLastAnnotation()
    {
        if (_annotations.Count == 0) return;
        _annotations.RemoveAt(_annotations.Count - 1);
        _undoBtn.Enabled = _annotations.Count > 0;
        var remainingAuto = AutoPrivacyBlurCount;
        if (remainingAuto == 0)
        {
            HasPendingPrivacyReview = false;
            LastPrivacySummary = null;
            HidePrivacyReviewStrip();
        }
        else if (_privacyReviewBar.Visible)
        {
            ShowPrivacyReviewStrip(remainingAuto);
        }
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
        {
            if (_voiceService.IsRecording)
            {
                CancelVoiceSnipRecording();
                return;
            }
            CancelAndDisposePrivacyScan();
            DialogResult = DialogResult.Cancel;
            Close();
        }
        else if (e.KeyCode == Keys.Enter && _hasSelection)
        {
            if (_voiceService.IsRecording)
            {
                CompleteVoiceSnipRecording();
                return;
            }
            _ = ConfirmSelectionAsync();
        }
        else if (e.Control && e.KeyCode == Keys.Z)
        {
            UndoLastAnnotation();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.Button == MouseButtons.Right)
        {
            if (_activeTool != SnipTool.None)
            {
                SetActiveTool(SnipTool.None);
            }
            else if (_hasSelection)
            {
                ResetSelection();
            }
            else
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
            return;
        }

        if (e.Button != MouseButtons.Left) return;

        if (_hasSelection)
        {
            var hit = HitTest(e.Location);

            // Resize handles remain interactive even while a tool is selected
            if (hit is not DragMode.None and not DragMode.Move)
            {
                _dragMode = hit;
                _dragStart = e.Location;
                _dragOriginRect = _selectionRect;
                _floatingToolbar.Visible = false;
                _penSettingsBar.Visible = false;
                HidePrivacyReviewStrip();
                return;
            }

            // Active Highlight or Blur tool inside selection
            if (_activeTool != SnipTool.None && _selectionRect.Contains(e.Location))
            {
                _dragMode = DragMode.Annotating;
                var clamped = ClampToSelection(e.Location);
                var baseColor = PenPalette[_selectedColorIdx];
                var alpha = PenAlphas[_selectedOpacityIdx];
                _activeAnnotation = new SnipAnnotation
                {
                    Tool = _activeTool,
                    Color = Color.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B),
                    Thickness = PenThicknesses[_selectedThicknessIdx],
                    Start = clamped,
                    End = clamped
                };
                if (_activeTool == SnipTool.Highlight)
                    _activeAnnotation.Points.Add(clamped);
                Invalidate();
                return;
            }

            if (hit == DragMode.Move)
            {
                _dragMode = DragMode.Move;
                _dragStart = e.Location;
                _dragOriginRect = _selectionRect;
                _floatingToolbar.Visible = false;
                _penSettingsBar.Visible = false;
                HidePrivacyReviewStrip();
                return;
            }
        }

        _annotations.Clear();
        _undoBtn.Enabled = false;
        SetActiveTool(SnipTool.None);
        _hasSelection = false;
        _floatingToolbar.Visible = false;
        _penSettingsBar.Visible = false;
        HidePrivacyReviewStrip();
        _dragMode = DragMode.NewSelection;
        _dragStart = e.Location;
        _selectionRect = new Rectangle(e.Location, Size.Empty);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_dragMode == DragMode.None)
        {
            if (!_hasSelection)
            {
                Cursor = Cursors.Cross;
                return;
            }

            var hit = HitTest(e.Location);
            if (_activeTool != SnipTool.None && hit == DragMode.Move)
                Cursor = Cursors.Cross;
            else
                Cursor = CursorForMode(hit);
            return;
        }

        if (_dragMode == DragMode.Annotating && _activeAnnotation is not null)
        {
            var pt = ClampToSelection(e.Location);
            _activeAnnotation.End = pt;
            if (_activeAnnotation.Tool == SnipTool.Highlight)
            {
                var pts = _activeAnnotation.Points;
                if (pts.Count == 0 || Math.Abs(pts[^1].X - pt.X) + Math.Abs(pts[^1].Y - pt.Y) >= 2)
                    pts.Add(pt);
            }
            Invalidate();
            return;
        }

        if (_dragMode == DragMode.NewSelection)
        {
            _selectionRect = NormalizeRectangle(_dragStart, ClampToClient(e.Location));
            ResetPrivacyScanState();
        }
        else if (_dragMode == DragMode.Move)
        {
            var dx = e.X - _dragStart.X;
            var dy = e.Y - _dragStart.Y;
            var newX = Math.Clamp(_dragOriginRect.X + dx, 0, Math.Max(0, ClientSize.Width - _dragOriginRect.Width));
            var newY = Math.Clamp(_dragOriginRect.Y + dy, 0, Math.Max(0, ClientSize.Height - _dragOriginRect.Height));
            var shiftX = newX - _selectionRect.X;
            var shiftY = newY - _selectionRect.Y;
            _selectionRect = new Rectangle(newX, newY, _dragOriginRect.Width, _dragOriginRect.Height);
            if (shiftX != 0 || shiftY != 0)
            {
                OffsetAnnotations(shiftX, shiftY);
                ResetPrivacyScanState();
            }
        }
        else
        {
            _selectionRect = ApplyHandleResize(_dragOriginRect, _dragMode, e.X - _dragStart.X, e.Y - _dragStart.Y);
            ResetPrivacyScanState();
        }

        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragMode == DragMode.None || e.Button != MouseButtons.Left) return;

        var finishedMode = _dragMode;
        _dragMode = DragMode.None;

        if (finishedMode == DragMode.Annotating)
        {
            if (_activeAnnotation is not null)
            {
                _annotations.Add(_activeAnnotation);
                _activeAnnotation = null;
                _undoBtn.Enabled = _annotations.Count > 0;
            }
            Invalidate();
            return;
        }

        if (_selectionRect.Width < MinSelectionPixels || _selectionRect.Height < MinSelectionPixels)
        {
            if (finishedMode == DragMode.NewSelection)
            {
                WasTooSmallSelection = true;
                DialogResult = DialogResult.Cancel;
                Close();
            }
            return;
        }

        _hasSelection = true;
        PositionFloatingToolbar();
        _floatingToolbar.Visible = true;
        _floatingToolbar.BringToFront();

        if (_activeTool == SnipTool.Highlight)
        {
            PositionPenSettingsBar();
            _penSettingsBar.Visible = true;
            _penSettingsBar.BringToFront();
        }

        if (finishedMode == DragMode.NewSelection && _autoStartVoiceOnSelection && !_voiceAutoTriggered)
        {
            _voiceAutoTriggered = true;
            StartVoiceSnipRecording();
        }

        Invalidate();
    }

    private void ResetPrivacyScanState()
    {
        _privacyScannedCurrentSelection = false;
        HasPendingPrivacyReview = false;
        LastPrivacySummary = null;
        HidePrivacyReviewStrip();
    }

    internal void ClearAutoPrivacyAnnotations()
    {
        var removed = _annotations.RemoveAll(a => a.IsAutoPrivacy);
        if (removed > 0)
        {
            _undoBtn.Enabled = _annotations.Count > 0;
            HasPendingPrivacyReview = false;
            LastPrivacySummary = null;
            HidePrivacyReviewStrip();
            Invalidate();
        }
    }

    /// <summary>
    /// Runs offline word-level OCR strictly on the currently selected region, scans lines with
    /// <see cref="PrivacyGuardService"/>, and adds <see cref="SnipTool.Blur"/> annotations marked
    /// <c>IsAutoPrivacy = true</c> over matched word boxes. Never throws on missing OCR or errors.
    /// </summary>
    internal async Task<int> ScanSelectionPrivacyAsync(CancellationToken ct = default)
    {
        if (_privacyBusy || IsDisposed || Disposing || _snapshot is null)
            return 0;

        if (!_hasSelection || _selectionRect.Width < MinSelectionPixels || _selectionRect.Height < MinSelectionPixels)
            return 0;

        var settings = new SettingsStore().Load();
        if (!settings.EnablePrivacyGuard)
            return 0;

        _privacyBusy = true;
        try
        {
            var safeRect = Rectangle.Intersect(_selectionRect, new Rectangle(0, 0, _snapshot.Width, _snapshot.Height));
            if (safeRect.Width < MinSelectionPixels || safeRect.Height < MinSelectionPixels)
                return 0;

            LocalOcrWordResult ocrResult;
            using (var cropBmp = _snapshot.Clone(safeRect, PixelFormat.Format32bppArgb))
            {
                ocrResult = await LocalOcrService.RecognizeWordsAsync(cropBmp, ct);
            }

            if (IsDisposed || Disposing)
                return 0;

            _privacyScannedCurrentSelection = true;
            _annotations.RemoveAll(a => a.IsAutoPrivacy);

            if (!ocrResult.EngineAvailable || !ocrResult.HasLines)
            {
                LastPrivacySummary = null;
                HasPendingPrivacyReview = false;
                _undoBtn.Enabled = _annotations.Count > 0;
                PrivacyScanCompleted?.Invoke(0, null);
                Invalidate();
                return 0;
            }

            var dpiScale = Math.Clamp(DeviceDpi / 96f, 1f, 2f);
            var pad = (int)Math.Round(4f * dpiScale);
            var totalCounts = new Dictionary<PrivacyCategory, int>();
            var addedBoxes = 0;

            foreach (var line in ocrResult.Lines)
            {
                if (line.Words.Count == 0)
                    continue;

                var sb = new System.Text.StringBuilder();
                var wordRanges = new (int Start, int End, RectangleF Bounds)[line.Words.Count];
                for (var i = 0; i < line.Words.Count; i++)
                {
                    if (i > 0)
                        sb.Append(' ');
                    var start = sb.Length;
                    sb.Append(line.Words[i].Text);
                    wordRanges[i] = (start, sb.Length, line.Words[i].Bounds);
                }

                var scan = PrivacyGuardService.ScanText(sb.ToString(), settings, isOcr: true);
                if (!scan.HasFindings)
                    continue;

                foreach (var kv in scan.CategoryCounts)
                {
                    totalCounts.TryGetValue(kv.Key, out var cur);
                    totalCounts[kv.Key] = cur + kv.Value;
                }

                foreach (var span in scan.Spans)
                {
                    RectangleF? unionRect = null;
                    for (var i = 0; i < wordRanges.Length; i++)
                    {
                        var wr = wordRanges[i];
                        if (wr.Start < span.End && span.Start < wr.End)
                        {
                            var wordRect = wr.Bounds;
                            var wordLen = wr.End - wr.Start;
                            var clippedStart = Math.Max(span.Start, wr.Start);
                            var clippedEnd = Math.Min(span.End, wr.End);
                            if (wordLen > 0 && (clippedStart > wr.Start || clippedEnd < wr.End))
                            {
                                var localStart = (float)(clippedStart - wr.Start) / wordLen;
                                var localEnd = (float)(clippedEnd - wr.Start) / wordLen;
                                wordRect = new RectangleF(
                                    wr.Bounds.Left + wr.Bounds.Width * localStart,
                                    wr.Bounds.Top,
                                    Math.Max(4f, wr.Bounds.Width * (localEnd - localStart)),
                                    wr.Bounds.Height);
                            }

                            unionRect = unionRect.HasValue
                                ? RectangleF.Union(unionRect.Value, wordRect)
                                : wordRect;
                        }
                    }

                    if (!unionRect.HasValue)
                        continue;

                    var r = unionRect.Value;
                    var left = Math.Clamp(safeRect.X + (int)Math.Floor(r.Left) - pad, safeRect.Left, safeRect.Right);
                    var top = Math.Clamp(safeRect.Y + (int)Math.Floor(r.Top) - pad, safeRect.Top, safeRect.Bottom);
                    var right = Math.Clamp(safeRect.X + (int)Math.Ceiling(r.Right) + pad, safeRect.Left, safeRect.Right);
                    var bottom = Math.Clamp(safeRect.Y + (int)Math.Ceiling(r.Bottom) + pad, safeRect.Top, safeRect.Bottom);

                    if (right <= left || bottom <= top)
                        continue;

                    _annotations.Add(new SnipAnnotation
                    {
                        Tool = SnipTool.Blur,
                        IsAutoPrivacy = true,
                        Start = new Point(left, top),
                        End = new Point(right, bottom)
                    });
                    addedBoxes++;
                }
            }

            LastPrivacySummary = totalCounts.Count > 0 ? PrivacyGuardService.FormatSummary(totalCounts) : null;
            _undoBtn.Enabled = _annotations.Count > 0;
            PrivacyScanCompleted?.Invoke(addedBoxes, LastPrivacySummary);
            Invalidate();
            return addedBoxes;
        }
        catch (OperationCanceledException)
        {
            return 0;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[OverlaySnipForm.ScanSelectionPrivacyAsync] {ex.Message}");
            return 0;
        }
        finally
        {
            _privacyBusy = false;
        }
    }

    private CancellationToken BeginPrivacyScanToken()
    {
        CancelAndDisposePrivacyScan();
        _privacyCts = new CancellationTokenSource();
        return _privacyCts.Token;
    }

    private void CancelAndDisposePrivacyScan()
    {
        var cts = _privacyCts;
        _privacyCts = null;
        if (cts is not null)
        {
            try { cts.Cancel(); }
            catch (ObjectDisposedException) { }
            cts.Dispose();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        CancelAndDisposePrivacyScan();
        base.OnFormClosing(e);
    }

    private async Task ConfirmSelectionAsync()
    {
        if (_confirmBusy || _ocrBusy || _privacyBusy || IsDisposed || Disposing)
            return;

        if (!_hasSelection || _selectionRect.Width < MinSelectionPixels || _selectionRect.Height < MinSelectionPixels)
        {
            WasTooSmallSelection = true;
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }

        _confirmBusy = true;
        try
        {
            var settings = new SettingsStore().Load();
            if (settings.EnablePrivacyGuard && settings.PrivacyAutoScanScreenshots && !_privacyScannedCurrentSelection)
            {
                var ct = BeginPrivacyScanToken();
                var addedCount = await ScanSelectionPrivacyAsync(ct);
                if (ct.IsCancellationRequested || IsDisposed || Disposing)
                    return;

                if (addedCount > 0 && !settings.AutoMaskBeforeSend)
                {
                    HasPendingPrivacyReview = true;
                    PositionFloatingToolbar();
                    _floatingToolbar.Visible = true;
                    _floatingToolbar.BringToFront();
                    ShowPrivacyReviewStrip(addedCount);
                    Invalidate();
                    return;
                }
            }

            HasPendingPrivacyReview = false;

            using (var selectionBitmap = BuildSelectionBitmap(out var safeRect))
            {
                CapturedInput = ScreenCaptureService.EncodeImageToInput(
                    selectionBitmap,
                    InputSourceKind.ScreenSnip,
                    $"Ekran Bölgesi ({safeRect.Width}×{safeRect.Height} px)");

                DetectedRoute = await DetectContextAsync(selectionBitmap);
            }

            // Release full-screen snapshot buffer immediately once crop is encoded
            ReleaseSnapshotBuffer(trimMemory: false);

            if (IsDisposed || Disposing)
                return;

            ClipboardWatcherService.SuppressNotificationsFor(TimeSpan.FromMilliseconds(1500));
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (OperationCanceledException)
        {
            // Cancelled while closing overlay
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[OverlaySnipForm.ConfirmSelectionAsync] {ex.Message}");
            if (IsDisposed || Disposing)
                return;

            OcrNotice = LocalizationService.IsEnglish
                ? $"Screen selection could not be processed: {ex.Message}"
                : $"Ekran seçimi işlenemedi: {ex.Message}";
            OcrNoticeIsWarning = true;
            DialogResult = CapturedInput is not null ? DialogResult.OK : DialogResult.Cancel;
            Close();
        }
        finally
        {
            _confirmBusy = false;
        }
    }

    /// <summary>Selection crop with all blur/highlight annotations baked in (caller disposes).</summary>
    private Bitmap BuildSelectionBitmap(out Rectangle safeRect)
    {
        if (_snapshot is null)
            throw new ObjectDisposedException(nameof(_snapshot));

        safeRect = Rectangle.Intersect(_selectionRect, new Rectangle(0, 0, _snapshot.Width, _snapshot.Height));
        var bitmap = _snapshot.Clone(safeRect, PixelFormat.Format32bppArgb);
        if (_annotations.Count > 0)
            BakeAnnotationsOntoBitmap(bitmap, safeRect.Location);
        return bitmap;
    }

    private void ReleaseSnapshotBuffer(bool trimMemory)
    {
        var snap = _snapshot;
        _snapshot = null;
        snap?.Dispose();

        if (trimMemory)
            MemoryTrimHelper.TrimBackgroundWorkingSet();
    }

    private async Task<ContextRouteResult> DetectContextAsync(Bitmap selectionBitmap)
    {
        var defaultMode = AnalysisMode.ErrorAndCodeDebugger;
        try
        {
            defaultMode = new SettingsStore().Load().DefaultMode;
        }
        catch
        {
            // keep built-in default
        }

        try
        {
            var sample = await LocalOcrService.RecognizeSampleAsync(selectionBitmap, timeoutMs: 600);
            return ContextRoutingService.Route(_foregroundWindowTitle, sample, defaultMode);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[OverlaySnipForm.DetectContextAsync] {ex.Message}");
            return new ContextRouteResult(defaultMode, false, 0);
        }
    }

    private async Task RunOfflineOcrOnlyAsync()
    {
        if (_ocrBusy || _confirmBusy || IsDisposed || Disposing)
            return;

        if (!_hasSelection || _selectionRect.Width < MinSelectionPixels || _selectionRect.Height < MinSelectionPixels)
        {
            WasTooSmallSelection = true;
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }

        _ocrBusy = true;
        _ocrBtn.Enabled = false;
        try
        {
            LocalOcrResult result;
            using (var bitmap = BuildSelectionBitmap(out var safeRect))
            {
                CapturedInput = ScreenCaptureService.EncodeImageToInput(
                    bitmap,
                    InputSourceKind.ScreenSnip,
                    $"Ekran Bölgesi ({safeRect.Width}×{safeRect.Height} px)");
                result = await LocalOcrService.RecognizeAsync(bitmap);
            }

            ReleaseSnapshotBuffer(trimMemory: false);

            if (IsDisposed || Disposing)
                return;

            if (result.HasText)
            {
                ExtractedOcrText = result.Text;
                ClipboardWatcherService.SuppressNotificationsFor(TimeSpan.FromMilliseconds(1500));
                ClipboardService.TrySetText(result.Text);
                OcrNotice = string.Format(LocalizationService.T("OcrCopiedNotice"), result.Text.Length);
                OcrNoticeIsWarning = false;
            }
            else
            {
                ExtractedOcrText = string.Empty;
                OcrNotice = result.Warning ?? LocalizationService.T("OcrNoTextNotice");
                OcrNoticeIsWarning = true;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[OverlaySnipForm.RunOfflineOcrOnlyAsync] {ex.Message}");
            if (IsDisposed || Disposing)
                return;

            ExtractedOcrText = string.Empty;
            OcrNotice = LocalizationService.IsEnglish
                ? $"Offline OCR failed: {ex.Message}"
                : $"Çevrimdışı OCR başarısız oldu: {ex.Message}";
            OcrNoticeIsWarning = true;
            DialogResult = CapturedInput is not null ? DialogResult.OK : DialogResult.Cancel;
            Close();
        }
        finally
        {
            _ocrBusy = false;
            if (!IsDisposed && !Disposing)
                _ocrBtn.Enabled = true;
        }
    }

    private static string GetForegroundWindowTitleExcludingSelf()
    {
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
                return string.Empty;

            _ = GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == (uint)Environment.ProcessId)
                return string.Empty;

            var length = GetWindowTextLength(hwnd);
            if (length <= 0)
                return string.Empty;

            var buffer = new System.Text.StringBuilder(length + 1);
            _ = GetWindowText(hwnd, buffer, buffer.Capacity);
            return buffer.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    private void BakeAnnotationsOntoBitmap(Bitmap target, Point cropOrigin)
    {
        // 1. Apply pixelation blur blocks directly onto bitmap pixels
        foreach (var ann in _annotations)
        {
            if (ann.Tool != SnipTool.Blur) continue;
            var localRect = NormalizeBlurRect(
                new Point(ann.Start.X - cropOrigin.X, ann.Start.Y - cropOrigin.Y),
                new Point(ann.End.X - cropOrigin.X, ann.End.Y - cropOrigin.Y));
            ApplyPixelMosaic(target, localRect, blockSize: 10);
        }

        // 2. Render each highlight stroke with its own (Color, Thickness, Alpha)
        using var g = Graphics.FromImage(target);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        foreach (var ann in _annotations)
        {
            if (ann.Tool == SnipTool.Highlight)
                DrawHighlightStroke(g, ann, -cropOrigin.X, -cropOrigin.Y);
        }
    }

    private static void DrawHighlightStroke(Graphics g, SnipAnnotation ann, int offsetX, int offsetY)
    {
        var width = Math.Max(2f, ann.Thickness);
        if (ann.Points.Count >= 2)
        {
            using var path = new GraphicsPath();
            var shifted = new Point[ann.Points.Count];
            for (var i = 0; i < ann.Points.Count; i++)
                shifted[i] = new Point(ann.Points[i].X + offsetX, ann.Points[i].Y + offsetY);
            path.AddLines(shifted);

            using var pen = new Pen(ann.Color, width)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawPath(pen, path);
        }
        else if (ann.Points.Count == 1)
        {
            var p = ann.Points[0];
            using var b = new SolidBrush(ann.Color);
            g.FillEllipse(b, p.X + offsetX - width / 2f, p.Y + offsetY - width / 2f, width, width);
        }
    }

    private void DrawBlurPreview(Graphics g, Rectangle rect, bool isAutoPrivacy = false)
    {
        if (_snapshot is null) return;
        var safe = Rectangle.Intersect(rect, new Rectangle(0, 0, _snapshot.Width, _snapshot.Height));
        if (safe.Width <= 1 || safe.Height <= 1) return;

        using var blockBmp = _snapshot.Clone(safe, PixelFormat.Format32bppArgb);
        ApplyPixelMosaic(blockBmp, new Rectangle(0, 0, blockBmp.Width, blockBmp.Height), blockSize: 10);
        g.DrawImageUnscaled(blockBmp, safe.Location);

        var borderColor = isAutoPrivacy
            ? Color.FromArgb(215, 245, 158, 11)
            : Color.FromArgb(140, 148, 163, 184);
        using var borderPen = new Pen(borderColor, isAutoPrivacy ? 1.5f : 1f) { DashStyle = DashStyle.Dash };
        g.DrawRectangle(borderPen, safe);
    }

    public static void ApplyPixelMosaic(Bitmap bmp, Rectangle area, int blockSize = 10)
    {
        var safe = Rectangle.Intersect(area, new Rectangle(0, 0, bmp.Width, bmp.Height));
        if (safe.Width <= 0 || safe.Height <= 0) return;

        var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            var stride = data.Stride;
            var totalBytes = Math.Abs(stride) * bmp.Height;
            var buffer = new byte[totalBytes];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, buffer, 0, totalBytes);

            for (var by = safe.Top; by < safe.Bottom; by += blockSize)
            {
                var yEnd = Math.Min(by + blockSize, safe.Bottom);
                for (var bx = safe.Left; bx < safe.Right; bx += blockSize)
                {
                    var xEnd = Math.Min(bx + blockSize, safe.Right);
                    long sumB = 0, sumG = 0, sumR = 0, count = 0;

                    for (var y = by; y < yEnd; y++)
                    {
                        var row = y * stride;
                        for (var x = bx; x < xEnd; x++)
                        {
                            var idx = row + x * 4;
                            sumB += buffer[idx];
                            sumG += buffer[idx + 1];
                            sumR += buffer[idx + 2];
                            count++;
                        }
                    }

                    if (count == 0) continue;
                    var avgB = (byte)(sumB / count);
                    var avgG = (byte)(sumG / count);
                    var avgR = (byte)(sumR / count);

                    for (var y = by; y < yEnd; y++)
                    {
                        var row = y * stride;
                        for (var x = bx; x < xEnd; x++)
                        {
                            var idx = row + x * 4;
                            buffer[idx] = avgB;
                            buffer[idx + 1] = avgG;
                            buffer[idx + 2] = avgR;
                            buffer[idx + 3] = 255;
                        }
                    }
                }
            }

            System.Runtime.InteropServices.Marshal.Copy(buffer, 0, data.Scan0, totalBytes);
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    private static Rectangle NormalizeBlurRect(Point a, Point b)
    {
        var r = NormalizeRectangle(a, b);
        var w = Math.Max(18, r.Width);
        var h = Math.Max(18, r.Height);
        return new Rectangle(r.X, r.Y, w, h);
    }

    private void OffsetAnnotations(int dx, int dy)
    {
        foreach (var ann in _annotations)
        {
            ann.Start = new Point(ann.Start.X + dx, ann.Start.Y + dy);
            ann.End = new Point(ann.End.X + dx, ann.End.Y + dy);
            for (var i = 0; i < ann.Points.Count; i++)
                ann.Points[i] = new Point(ann.Points[i].X + dx, ann.Points[i].Y + dy);
        }
    }

    private void ResetSelection()
    {
        _annotations.Clear();
        _activeAnnotation = null;
        ResetPrivacyScanState();
        _undoBtn.Enabled = false;
        SetActiveTool(SnipTool.None);
        _hasSelection = false;
        _dragMode = DragMode.None;
        _selectionRect = Rectangle.Empty;
        _floatingToolbar.Visible = false;
        _penSettingsBar.Visible = false;
        Cursor = Cursors.Cross;
        Invalidate();
    }

    private void PositionFloatingToolbar()
    {
        _floatingToolbar.PerformLayout();
        var monitorWorkArea = GetMonitorClientWorkAreaForSelection();
        _floatingToolbar.Location = ComputeClampedToolbarLocation(
            _selectionRect,
            monitorWorkArea,
            _floatingToolbar.PreferredSize);
    }

    private void PositionPenSettingsBar()
    {
        _penSettingsBar.PerformLayout();
        var monitorWorkArea = GetMonitorClientWorkAreaForSelection();
        var toolbarRect = new Rectangle(_floatingToolbar.Location, _floatingToolbar.PreferredSize);
        _penSettingsBar.Location = ComputeClampedPenBarLocation(
            toolbarRect,
            monitorWorkArea,
            _penSettingsBar.PreferredSize);
    }

    private DragMode HitTest(Point pt)
    {
        foreach (var (mode, rect) in GetHandleRectangles(_selectionRect))
        {
            var expanded = Rectangle.Inflate(rect, HandleHitPadding, HandleHitPadding);
            if (expanded.Contains(pt))
                return mode;
        }

        return _selectionRect.Contains(pt) ? DragMode.Move : DragMode.None;
    }

    private static (DragMode Mode, Rectangle Rect)[] GetHandleRectangles(Rectangle r)
    {
        var half = HandleSize / 2;
        var midX = r.Left + r.Width / 2;
        var midY = r.Top + r.Height / 2;

        return
        [
            (DragMode.ResizeNW, new Rectangle(r.Left - half, r.Top - half, HandleSize, HandleSize)),
            (DragMode.ResizeN,  new Rectangle(midX - half, r.Top - half, HandleSize, HandleSize)),
            (DragMode.ResizeNE, new Rectangle(r.Right - half, r.Top - half, HandleSize, HandleSize)),
            (DragMode.ResizeE,  new Rectangle(r.Right - half, midY - half, HandleSize, HandleSize)),
            (DragMode.ResizeSE, new Rectangle(r.Right - half, r.Bottom - half, HandleSize, HandleSize)),
            (DragMode.ResizeS,  new Rectangle(midX - half, r.Bottom - half, HandleSize, HandleSize)),
            (DragMode.ResizeSW, new Rectangle(r.Left - half, r.Bottom - half, HandleSize, HandleSize)),
            (DragMode.ResizeW,  new Rectangle(r.Left - half, midY - half, HandleSize, HandleSize))
        ];
    }

    private Rectangle ApplyHandleResize(Rectangle orig, DragMode mode, int dx, int dy)
    {
        var left = orig.Left;
        var top = orig.Top;
        var right = orig.Right;
        var bottom = orig.Bottom;

        if (mode is DragMode.ResizeNW or DragMode.ResizeW or DragMode.ResizeSW)
            left = Math.Clamp(orig.Left + dx, 0, right - MinSelectionPixels);
        if (mode is DragMode.ResizeNE or DragMode.ResizeE or DragMode.ResizeSE)
            right = Math.Clamp(orig.Right + dx, left + MinSelectionPixels, ClientSize.Width);
        if (mode is DragMode.ResizeNW or DragMode.ResizeN or DragMode.ResizeNE)
            top = Math.Clamp(orig.Top + dy, 0, bottom - MinSelectionPixels);
        if (mode is DragMode.ResizeSW or DragMode.ResizeS or DragMode.ResizeSE)
            bottom = Math.Clamp(orig.Bottom + dy, top + MinSelectionPixels, ClientSize.Height);

        return Rectangle.FromLTRB(left, top, right, bottom);
    }

    private static Cursor CursorForMode(DragMode mode) => mode switch
    {
        DragMode.ResizeNW or DragMode.ResizeSE => Cursors.SizeNWSE,
        DragMode.ResizeNE or DragMode.ResizeSW => Cursors.SizeNESW,
        DragMode.ResizeN or DragMode.ResizeS => Cursors.SizeNS,
        DragMode.ResizeW or DragMode.ResizeE => Cursors.SizeWE,
        DragMode.Move => Cursors.SizeAll,
        _ => Cursors.Cross
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_snapshot is null)
            return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.DrawImageUnscaled(_snapshot, 0, 0);

        using (var dimBrush = new SolidBrush(Color.FromArgb(145, 10, 15, 28)))
        {
            g.FillRectangle(dimBrush, ClientRectangle);
        }

        DrawHintBanner(g);

        if (_selectionRect.Width > 0 && _selectionRect.Height > 0)
        {
            g.DrawImage(_snapshot, _selectionRect, _selectionRect, GraphicsUnit.Pixel);

            if (_annotations.Count > 0 || _activeAnnotation is not null)
            {
                var clipState = g.Save();
                g.SetClip(_selectionRect);

                // First render blur blocks
                foreach (var ann in _annotations)
                {
                    if (ann.Tool == SnipTool.Blur)
                        DrawBlurPreview(g, NormalizeBlurRect(ann.Start, ann.End), ann.IsAutoPrivacy);
                }
                if (_activeAnnotation is { Tool: SnipTool.Blur })
                    DrawBlurPreview(g, NormalizeBlurRect(_activeAnnotation.Start, _activeAnnotation.End), _activeAnnotation.IsAutoPrivacy);

                // Then render highlight strokes with per-stroke color, thickness & opacity
                foreach (var ann in _annotations)
                {
                    if (ann.Tool == SnipTool.Highlight)
                        DrawHighlightStroke(g, ann, 0, 0);
                }
                if (_activeAnnotation is { Tool: SnipTool.Highlight })
                    DrawHighlightStroke(g, _activeAnnotation, 0, 0);

                g.Restore(clipState);
            }

            using var borderPen = new Pen(ColorTranslator.FromHtml("#3B82F6"), 2f);
            g.DrawRectangle(borderPen, _selectionRect);

            DrawDimensionBadge(g, _selectionRect);

            if (_hasSelection)
            {
                using var fillBrush = new SolidBrush(ColorTranslator.FromHtml("#3B82F6"));
                using var whitePen = new Pen(Color.White, 1.5f);
                foreach (var (_, handleRect) in GetHandleRectangles(_selectionRect))
                {
                    g.FillRectangle(fillBrush, handleRect);
                    g.DrawRectangle(whitePen, handleRect);
                }
            }
        }
    }

    private void DrawHintBanner(Graphics g)
    {
        var activeScreenBounds = _hasSelection && _selectionRect.Width > 0 && _selectionRect.Height > 0
            ? Screen.FromRectangle(ClientToVirtualScreen(_selectionRect)).Bounds
            : Screen.FromPoint(Cursor.Position).Bounds;
        var localMonitor = VirtualScreenToClient(activeScreenBounds);

        var hint = _hasSelection
            ? (HasPendingPrivacyReview && !string.IsNullOrWhiteSpace(LastPrivacySummary)
                ? string.Format(LocalizationService.T("PrivacyAutoBlurHint"), LastPrivacySummary)
                : (LocalizationService.IsEnglish
                    ? "Resize with 8 handles or use Highlight (color/size/opacity) & Blur  •  Confirm: Enter  •  Undo: Ctrl+Z  •  Cancel: ESC"
                    : "8 tutamaçla ayarlayın veya İşaretle (renk/kalınlık/opaklık) ve Sansür kullanın  •  Onayla: Enter  •  Geri Al: Ctrl+Z  •  İptal: ESC"))
            : (LocalizationService.IsEnglish
                ? "Drag across any monitor to select a screen region  •  Adjust handles or highlight/blur afterwards  •  Cancel: ESC"
                : "Herhangi bir ekranda analiz edilecek bölgeyi sürükleyip seçin  •  Seçim sonrası 8 tutamaç, işaretleme ve sansür kullanabilirsiniz  •  İptal: ESC");

        var textSize = g.MeasureString(hint, HintFont);
        var bannerW = Math.Min(localMonitor.Width - 24f, textSize.Width + 62f);
        var bannerH = Math.Max(38f, textSize.Height + 16f);
        var bannerRect = new RectangleF(
            localMonitor.Left + (localMonitor.Width - bannerW) / 2f,
            localMonitor.Top + 18f,
            bannerW,
            bannerH);

        using var path = UiTheme.CreateRoundedRectPath(bannerRect, 10f);
        using var bgBrush = new SolidBrush(Color.FromArgb(230, 15, 23, 42));
        using var borderPen = new Pen(Color.FromArgb(140, 59, 130, 246), 1.2f);
        g.FillPath(bgBrush, path);
        g.DrawPath(borderPen, path);

        AppIconGenerator.DrawBrandIcon(g, new RectangleF(bannerRect.X + 10, bannerRect.Y + (bannerH - 22) / 2f, 22, 22));
        g.DrawString(hint, HintFont, Brushes.White, bannerRect.X + 40, bannerRect.Y + (bannerH - textSize.Height) / 2f);
    }

    private void DrawDimensionBadge(Graphics g, Rectangle selection)
    {
        var screenRect = ClientToVirtualScreen(selection);
        var monitorWorkArea = GetMonitorClientWorkAreaForSelection();
        var label = $"{selection.Width} × {selection.Height} px  (X:{screenRect.X}, Y:{screenRect.Y})";
        var size = g.MeasureString(label, BadgeFont);
        var badgeW = (int)Math.Ceiling(size.Width) + 16;
        var badgeH = (int)Math.Ceiling(size.Height) + 8;

        var minX = monitorWorkArea.Left + 6;
        var maxX = Math.Max(minX, monitorWorkArea.Right - badgeW - 6);
        var x = Math.Clamp(selection.Left, minX, maxX);
        var y = selection.Top >= monitorWorkArea.Top + badgeH + 10
            ? selection.Top - badgeH - 8
            : Math.Min(monitorWorkArea.Bottom - badgeH - 6, selection.Bottom + 8);
        y = Math.Clamp(y, monitorWorkArea.Top + 6, Math.Max(monitorWorkArea.Top + 6, monitorWorkArea.Bottom - badgeH - 6));

        var badgeRect = new RectangleF(x, y, badgeW, badgeH);
        using var path = UiTheme.CreateRoundedRectPath(badgeRect, 6f);
        using var bgBrush = new SolidBrush(Color.FromArgb(230, 15, 23, 42));
        using var borderPen = new Pen(ColorTranslator.FromHtml("#3B82F6"), 1f);
        g.FillPath(bgBrush, path);
        g.DrawPath(borderPen, path);
        g.DrawString(label, BadgeFont, Brushes.White, badgeRect.X + 8, badgeRect.Y + 4);
    }

    private Point ClampToClient(Point p) =>
        new(Math.Clamp(p.X, 0, ClientSize.Width), Math.Clamp(p.Y, 0, ClientSize.Height));

    private Point ClampToSelection(Point p) =>
        new(Math.Clamp(p.X, _selectionRect.Left, _selectionRect.Right), Math.Clamp(p.Y, _selectionRect.Top, _selectionRect.Bottom));

    private static Rectangle NormalizeRectangle(Point a, Point b) =>
        new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            CancelAndDisposePrivacyScan();
            _privacyNoticeTimer.Stop();
            _privacyNoticeTimer.Tick -= OnPrivacyNoticeTimerTick;
            _privacyNoticeTimer.Dispose();
            PrivacyScanCompleted -= OnPrivacyScanCompleted;
            _voiceService.RecordingTick -= OnVoiceRecordingTick;
            _voiceService.MaxDurationReached -= OnVoiceMaxDurationReached;
            _voiceService.Dispose();
            _toolTip.Dispose();
            ReleaseSnapshotBuffer(trimMemory: true);
        }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);

    private sealed class DarkCapsulePanel : Panel
    {
        public DarkCapsulePanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = ColorTranslator.FromHtml("#0F172A");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ColorTranslator.FromHtml("#0F172A"));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = UiTheme.CreateRoundedRectPath(rect, 10f);
            using var bg = new SolidBrush(Color.FromArgb(240, 15, 23, 42));
            using var border = new Pen(ColorTranslator.FromHtml("#334155"), 1.2f);
            g.FillPath(bg, path);
            g.DrawPath(border, path);
        }
    }

    private sealed class ColorSwatchControl : Control
    {
        private readonly Color _swatchColor;
        private bool _selected;
        private bool _hovered;

        public ColorSwatchControl(Color color)
        {
            _swatchColor = color;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;
            Size = new Size(22, 22);
            Cursor = Cursors.Hand;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool IsSelected { get => _selected; set { _selected = value; Invalidate(); } }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ColorTranslator.FromHtml("#0F172A"));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var inner = new RectangleF(4f, 4f, Width - 8f, Height - 8f);
            using (var fill = new SolidBrush(_swatchColor))
                g.FillEllipse(fill, inner);

            if (_selected)
            {
                using var ring = new Pen(Color.White, 2f);
                g.DrawEllipse(ring, 1.5f, 1.5f, Width - 3f, Height - 3f);
            }
            else if (_hovered)
            {
                using var ring = new Pen(ColorTranslator.FromHtml("#94A3B8"), 1.3f);
                g.DrawEllipse(ring, 2f, 2f, Width - 4f, Height - 4f);
            }
        }
    }

    private sealed class ThicknessDotControl : Control
    {
        private readonly int _dotDiameter;
        private bool _selected;
        private bool _hovered;

        public ThicknessDotControl(int dotDiameter)
        {
            _dotDiameter = dotDiameter;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;
            Size = new Size(26, 24);
            Cursor = Cursors.Hand;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool IsSelected { get => _selected; set { _selected = value; Invalidate(); } }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ColorTranslator.FromHtml("#0F172A"));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            if (_selected || _hovered)
            {
                using var path = UiTheme.CreateRoundedRectPath(rect, 6f);
                using var bg = new SolidBrush(_selected ? ColorTranslator.FromHtml("#2563EB") : ColorTranslator.FromHtml("#1E293B"));
                g.FillPath(bg, path);
            }

            var d = (float)_dotDiameter;
            using var dotBrush = new SolidBrush(Color.White);
            g.FillEllipse(dotBrush, (Width - d) / 2f, (Height - d) / 2f, d, d);
        }
    }

    private sealed class OpacityChipControl : Control
    {
        private readonly string _label;
        private bool _selected;
        private bool _hovered;

        public OpacityChipControl(string label)
        {
            _label = label;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            var measured = TextRenderer.MeasureText(label, MiniLabelFont, Size.Empty, TextFormatFlags.NoPrefix);
            Size = new Size(Math.Max(58, measured.Width + 14), 24);
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool IsSelected { get => _selected; set { _selected = value; Invalidate(); } }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ColorTranslator.FromHtml("#0F172A"));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = UiTheme.CreateRoundedRectPath(rect, 6f);
            var bgCol = _selected
                ? ColorTranslator.FromHtml("#2563EB")
                : (_hovered ? ColorTranslator.FromHtml("#334155") : ColorTranslator.FromHtml("#1E293B"));
            using var bg = new SolidBrush(bgCol);
            g.FillPath(bg, path);

            TextRenderer.DrawText(
                g,
                _label,
                MiniLabelFont,
                ClientRectangle,
                _selected ? Color.White : ColorTranslator.FromHtml("#E2E8F0"),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
}
