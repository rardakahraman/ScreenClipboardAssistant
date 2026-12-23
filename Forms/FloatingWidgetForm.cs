using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Interop;
using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant.Forms;

public enum WidgetVoiceVisualState
{
    Idle = 0,
    Listening = 1,
    Processing = 2,
    Completed = 3,
    Warning = 4,
    Error = 5
}

/// <summary>
/// Tarayıcı (Chrome vb.) gibi Windows sağ tık menüsünün çıkmadığı uygulamalarda tek tıkla
/// erişim sağlayan, Win32 WS_EX_LAYERED + UpdateLayeredWindow (32-bit PARGB) tabanlı
/// pürüzsüz yuvarlak animasyonlu "Yüzen Hızlı Erişim Simgesi".
/// </summary>
public sealed class FloatingWidgetForm : Form
{
    private const int CanvasWidth = 1140;
    private const int CanvasHeight = 440;
    private const int CenterX = CanvasWidth / 2;
    private const int CenterY = CanvasHeight / 2;
    private const int MainOrbDiameter = 56;
    private const int MainOrbRadius = MainOrbDiameter / 2;
    private const int SubBtnCount = 5;
    private const int SubBtnBaseDiameter = 42;
    private const int SubBtnHoverDiameter = 48;
    private const int DragThresholdPx = 5;
    private const int EdgePaddingPx = 38;
    private const double OpenDurationMs = 200.0;
    private const double CloseDurationMs = 175.0;
    private const double CollapseDelayMs = 350.0;
    private const int SheenIntervalMs = 20000;
    private const double SheenDurationMs = 1200.0;
    private const double ToastOpenDurationMs = 280.0;
    private const double ToastCloseDurationMs = 240.0;
    private const long ToastAutoHideMs = 5500;
    private const float ToastHeight = 44f;

    private static readonly Font TooltipFont = new("Segoe UI", 8.5f, FontStyle.Bold);
    private static readonly Font ToastFont = new("Segoe UI", 9f, FontStyle.Bold);

    private readonly SettingsStore _settingsStore;
    private readonly Action _onSnip;
    private readonly Action? _onSnipAndSpeak;
    private readonly Action? _onVoiceCommand;
    private readonly Action? _onVoiceCancel;
    private readonly Action _onClipboard;
    private readonly Action _onOpenControlPanel;
    private readonly Action _onOpenSettings;
    private readonly Action _onHideRequested;
    private readonly Action<string>? _onFileDropped;
    private readonly Action<bool>? _onClipboardMonitorToggled;
    private ToolStripMenuItem? _ctxClipboardMonitorItem;
    private bool _isDragOver;

    // Orb-emergent horizontal clipboard notification banner state
    private bool _toastWantOpen;
    private float _toastProgress;
    private long _toastAutoHideAtMs = -1;
    private bool _toastLockedToOrbitOutside;
    private long _orbHoverStartMs = -1;
    private const long OrbExpandIntentDelayMs = 140;
    private bool _toastBodyHovered;
    private bool _toastAnalyzeHovered;
    private bool _toastCloseHovered;
    private bool _toastMuteHovered;
    private RectangleF _toastBodyRect;
    private RectangleF _toastAnalyzeRect;
    private RectangleF _toastCloseRect;
    private RectangleF _toastMuteRect;

    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly System.Windows.Forms.Timer _sheenTriggerTimer;
    private readonly Stopwatch _frameClock = new();
    private readonly ContextMenuStrip _contextMenu;
    private readonly Bitmap _renderBuffer;

    private Point _orbScreenCenter;
    private float _expandProgress;
    private bool _wantExpanded;
    private long _leftZoneTimestampMs = -1;
    private float _breathPhase;
    private bool _sheenEnabled = true;
    private bool _isSheenAnimating;
    private float _sheenProgress;
    private bool _isHoveringMainOrb;
    private int _hoveredSubIndex = -1;
    private readonly float[] _subHoverScale = new float[SubBtnCount];

    private bool _isPointerDownOnOrb;
    private bool _isDragging;
    private Point _dragStartMouseScreen;
    private Point _dragStartOrbCenter;

    // Modern Audio-Reactive 7-Bar Equalizer & Chat-Style Voice Status Bubble (NO circular halo)
    private WidgetVoiceVisualState _voiceState = WidgetVoiceVisualState.Idle;
    private VoiceCommandService? _voiceEnvelopeSource;
    private readonly float[] _waveTargetBars = new float[AudioRecorderInterop.WaveformBarCount];
    private readonly float[] _waveDisplayBars = new float[AudioRecorderInterop.WaveformBarCount];
    private float _voicePhase;
    private string _voiceBubbleText = string.Empty;
    private bool _voiceBubbleWantOpen;
    private float _voiceBubbleProgress;
    private long _voiceBubbleAutoHideAtMs = -1;
    private RectangleF _voiceBubbleRect;
    private RectangleF _voiceStopRect;
    private RectangleF _voiceCancelRect;
    private bool _voiceStopHovered;
    private bool _voiceCancelHovered;

    private bool IsVoiceOverlayBlockingRadial =>
        _voiceState is WidgetVoiceVisualState.Listening or WidgetVoiceVisualState.Processing ||
        _voiceBubbleWantOpen ||
        _voiceBubbleProgress > 0.05f;

    private string[] _actionTooltips = [];

    public FloatingWidgetForm(
        SettingsStore settingsStore,
        Action onSnip,
        Action onClipboard,
        Action onOpenControlPanel,
        Action onOpenSettings,
        Action onHideRequested,
        Action<string>? onFileDropped = null,
        Action<bool>? onClipboardMonitorToggled = null,
        Action? onSnipAndSpeak = null,
        Action? onVoiceCommand = null,
        Action? onVoiceCancel = null)
    {
        _settingsStore = settingsStore;
        _onSnip = onSnip;
        _onSnipAndSpeak = onSnipAndSpeak;
        _onVoiceCommand = onVoiceCommand;
        _onVoiceCancel = onVoiceCancel;
        _onClipboard = onClipboard;
        _onOpenControlPanel = onOpenControlPanel;
        _onOpenSettings = onOpenSettings;
        _onHideRequested = onHideRequested;
        _onFileDropped = onFileDropped;
        _onClipboardMonitorToggled = onClipboardMonitorToggled;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        Size = new Size(CanvasWidth, CanvasHeight);

        DragEnter += (_, e) =>
        {
            var file = MainControlForm.ExtractFirstSupportedDropFile(e.Data);
            if (file is not null)
            {
                e.Effect = DragDropEffects.Copy;
                _isDragOver = true;
                RenderLayeredWindow();
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        };
        DragLeave += (_, _) =>
        {
            if (_isDragOver)
            {
                _isDragOver = false;
                RenderLayeredWindow();
            }
        };
        DragDrop += (_, e) =>
        {
            _isDragOver = false;
            RenderLayeredWindow();
            var file = MainControlForm.ExtractFirstSupportedDropFile(e.Data);
            if (file is not null)
                _onFileDropped?.Invoke(file);
        };

        _renderBuffer = new Bitmap(CanvasWidth, CanvasHeight, PixelFormat.Format32bppPArgb);
        _contextMenu = new ContextMenuStrip();
        _sheenEnabled = _settingsStore.Load().EnableWidgetSheen;
        ApplyLocalization();

        LoadInitialOrbPosition();

        _frameClock.Start();
        _animTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _animTimer.Tick += OnAnimationTick;

        _sheenTriggerTimer = new System.Windows.Forms.Timer { Interval = SheenIntervalMs };
        _sheenTriggerTimer.Tick += (_, _) =>
        {
            if (IsDisposed || !Visible || _isDragging || !_sheenEnabled) return;
            _isSheenAnimating = true;
            _sheenProgress = 0f;
            EnsureTimerRunning();
        };

        UiTheme.ThemeChanged += OnThemeChanged;
        LocalizationService.LanguageChanged += OnLanguageChanged;
        HandleCreated += (_, _) =>
        {
            UiTheme.TryEnableDragDrop(this);
            RenderLayeredWindow();
        };
        Shown += (_, _) =>
        {
            UiTheme.TryEnableDragDrop(this);
            RenderLayeredWindow();
            if (_sheenEnabled && !_sheenTriggerTimer.Enabled)
                _sheenTriggerTimer.Start();
        };
    }

    public void ShowClipboardSuggestionToast()
    {
        if (IsDisposed) return;

        if (InvokeRequired)
        {
            BeginInvoke(ShowClipboardSuggestionToast);
            return;
        }

        if (!Visible)
            return;

        _toastWantOpen = true;
        _toastLockedToOrbitOutside = _wantExpanded || _expandProgress > 0.15f;
        _toastAutoHideAtMs = _frameClock.ElapsedMilliseconds + ToastAutoHideMs;
        EnsureTimerRunning();
        RenderLayeredWindow();
    }

    public void DismissClipboardToast()
    {
        if (!_toastWantOpen && _toastProgress <= 0.001f) return;
        _toastWantOpen = false;
        _toastLockedToOrbitOutside = false;
        _toastAutoHideAtMs = -1;
        _orbHoverStartMs = -1;
        _toastBodyHovered = false;
        _toastAnalyzeHovered = false;
        _toastCloseHovered = false;
        _toastMuteHovered = false;
        EnsureTimerRunning();
    }

    public void SyncClipboardMonitorMenuState(bool enabled)
    {
        if (_ctxClipboardMonitorItem is not null)
            _ctxClipboardMonitorItem.Checked = enabled;
        if (!enabled)
            DismissClipboardToast();
    }

    private void SetClipboardNotificationsEnabled(bool enabled)
    {
        var settings = _settingsStore.Load();
        settings.EnableSmartClipboardMonitor = enabled;
        _settingsStore.Save(settings);

        SyncClipboardMonitorMenuState(enabled);
        _onClipboardMonitorToggled?.Invoke(enabled);
    }

    public void SetSheenEnabled(bool enabled)
    {
        _sheenEnabled = enabled;
        if (!enabled)
        {
            _sheenTriggerTimer.Stop();
            _isSheenAnimating = false;
            _sheenProgress = 0f;
            if (IsHandleCreated && Visible) RenderLayeredWindow();
        }
        else if (Visible && !IsDisposed && !_sheenTriggerTimer.Enabled)
        {
            _sheenTriggerTimer.Start();
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible)
        {
            _animTimer.Stop();
            _sheenTriggerTimer.Stop();
            _isSheenAnimating = false;
            _sheenProgress = 0f;
            ResetVoiceVisualSilent();
        }
        else if (!IsDisposed)
        {
            if (_sheenEnabled && !_sheenTriggerTimer.Enabled)
                _sheenTriggerTimer.Start();
            if (IsHandleCreated)
                RenderLayeredWindow();
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_LAYERED = 0x00080000;
            const int WS_EX_TOOLWINDOW = 0x00000080;
            const int WS_EX_NOACTIVATE = 0x08000000;
            const int WS_EX_TOPMOST = 0x00000008;

            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
            return cp;
        }
    }

    private float ComputeEffectiveOrbitRadius()
    {
        var scale = Math.Clamp(DeviceDpi / 96f, 1f, 1.5f);
        // MainOrbDiameter (56) and SubBtnBaseDiameter (42) are drawn directly in _renderBuffer pixels (no extra DPI multiplication).
        const float buttonSize = SubBtnBaseDiameter;
        const float mainButtonSize = MainOrbDiameter;
        var targetGap = 8f * scale;
        var innerGap = 12f * scale;
        var radiusFromChord = (buttonSize + targetGap) / (2f * MathF.Sin(MathF.PI / 8f));
        var radiusFromMain = (mainButtonSize / 2f) + (buttonSize / 2f) + innerGap;
        return MathF.Max(radiusFromChord, radiusFromMain);
    }

    private float EffectiveOrbitRadius => ComputeEffectiveOrbitRadius();

    public static double[] ComputeRadialAnglesDegrees(Point orbCenter, Rectangle workArea, float orbitRadius = 66f)
    {
        var edgeMargin = Math.Max(135, (int)Math.Ceiling(orbitRadius + SubBtnHoverDiameter + 20f));
        var nearRight = (workArea.Right - orbCenter.X) < edgeMargin;
        var nearLeft = (orbCenter.X - workArea.Left) < edgeMargin;
        var nearTop = (orbCenter.Y - workArea.Top) < edgeMargin;
        var nearBottom = (workArea.Bottom - orbCenter.Y) < edgeMargin;

        // 4 corners: keep all 5 buttons safely inside screen bounds
        if (nearLeft && nearTop)
            return [10.0, 338.0, 306.0, 274.0, 242.0];

        if (nearRight && nearTop)
            return [170.0, 202.0, 234.0, 266.0, 298.0];

        if (nearLeft && nearBottom)
            return [100.0, 68.0, 36.0, 4.0, 332.0];

        if (nearRight && nearBottom)
            return [80.0, 112.0, 144.0, 176.0, 208.0];

        // Left edge: 180° arc opening right (45° step)
        if (nearLeft)
            return [90.0, 45.0, 0.0, 315.0, 270.0];

        // Top edge: 180° arc opening downward (45° step)
        if (nearTop)
            return [180.0, 225.0, 270.0, 315.0, 0.0];

        // Bottom edge: 180° arc opening upward (45° step)
        if (nearBottom)
            return [180.0, 135.0, 90.0, 45.0, 0.0];

        // Default / Right edge: 180° arc opening left (45° step)
        return [90.0, 135.0, 180.0, 225.0, 270.0];
    }

    public void SetVoiceVisualState(
        WidgetVoiceVisualState state,
        string? bubbleText = null,
        VoiceCommandService? envelopeSource = null,
        int autoHideMs = 0)
    {
        if (IsDisposed || Disposing)
            return;

        if (InvokeRequired)
        {
            BeginInvoke(() => SetVoiceVisualState(state, bubbleText, envelopeSource, autoHideMs));
            return;
        }

        if (!Visible)
        {
            ResetVoiceVisualSilent();
            return;
        }

        var now = _frameClock.ElapsedMilliseconds;
        _voiceState = state;
        _voiceEnvelopeSource = state == WidgetVoiceVisualState.Listening ? envelopeSource : null;

        if (!string.IsNullOrWhiteSpace(bubbleText))
        {
            _voiceBubbleText = bubbleText.Trim();
            _voiceBubbleWantOpen = true;
            _toastWantOpen = false;
            _toastProgress = 0f;
        }
        else if (state == WidgetVoiceVisualState.Idle)
        {
            _voiceBubbleWantOpen = false;
        }

        switch (state)
        {
            case WidgetVoiceVisualState.Listening:
                // Immediately collapse radial menu so no radial button ever collides with the voice bubble
                _wantExpanded = false;
                _expandProgress = 0f;
                _hoveredSubIndex = -1;
                Array.Clear(_subHoverScale);
                _voiceBubbleAutoHideAtMs = -1;
                _animTimer.Interval = 33;
                EnsureTimerRunning();
                break;

            case WidgetVoiceVisualState.Processing:
                _wantExpanded = false;
                _expandProgress = 0f;
                Array.Clear(_waveTargetBars);
                _voiceStopRect = RectangleF.Empty;
                _voiceCancelRect = RectangleF.Empty;
                _voiceStopHovered = false;
                _voiceCancelHovered = false;
                _voiceBubbleAutoHideAtMs = -1;
                _animTimer.Interval = 33;
                EnsureTimerRunning();
                break;

            case WidgetVoiceVisualState.Completed:
            case WidgetVoiceVisualState.Warning:
            case WidgetVoiceVisualState.Error:
                Array.Clear(_waveTargetBars);
                _voiceStopRect = RectangleF.Empty;
                _voiceCancelRect = RectangleF.Empty;
                _voiceStopHovered = false;
                _voiceCancelHovered = false;
                var hideDelay = autoHideMs > 0 ? autoHideMs : 2600;
                _voiceBubbleAutoHideAtMs = _voiceBubbleWantOpen ? now + hideDelay : -1;
                _animTimer.Interval = 33;
                EnsureTimerRunning();
                break;

            default:
                ResetVoiceVisualSilent();
                if (IsHandleCreated)
                    RenderLayeredWindow();
                break;
        }
    }

    private void ResetVoiceVisualSilent()
    {
        _voiceState = WidgetVoiceVisualState.Idle;
        _voiceEnvelopeSource = null;
        Array.Clear(_waveTargetBars);
        Array.Clear(_waveDisplayBars);
        _voiceBubbleWantOpen = false;
        _voiceBubbleProgress = 0f;
        _voiceBubbleAutoHideAtMs = -1;
        _voiceBubbleText = string.Empty;
        _voiceBubbleRect = RectangleF.Empty;
        _voiceStopRect = RectangleF.Empty;
        _voiceCancelRect = RectangleF.Empty;
        _voiceStopHovered = false;
        _voiceCancelHovered = false;
    }

    private void ApplyLocalization()
    {
        _actionTooltips =
        [
            LocalizationService.T("SelectScreenRegion"),
            LocalizationService.T("VoiceWidgetMicTooltip"),
            LocalizationService.T("AnalyzeClipboard"),
            LocalizationService.T("OpenControlPanel"),
            LocalizationService.T("HideWidgetRadialTooltip")
        ];

        _contextMenu.Items.Clear();
        if (_onSnipAndSpeak is not null)
        {
            _contextMenu.Items.Add(LocalizationService.T("SnipSpeakBtn"), null, (_, _) => _onSnipAndSpeak());
            _contextMenu.Items.Add(new ToolStripSeparator());
        }
        _ctxClipboardMonitorItem = new ToolStripMenuItem(LocalizationService.T("ContextClipboardNotifications"))
        {
            Checked = _settingsStore.Load().EnableSmartClipboardMonitor
        };
        _ctxClipboardMonitorItem.Click += (_, _) =>
        {
            var nextState = !_settingsStore.Load().EnableSmartClipboardMonitor;
            SetClipboardNotificationsEnabled(nextState);
        };
        _contextMenu.Items.Add(_ctxClipboardMonitorItem);
        _contextMenu.Items.Add(LocalizationService.T("HideWidgetFull"), null, (_, _) => _onHideRequested());
        _contextMenu.Items.Add(new ToolStripSeparator());
        _contextMenu.Items.Add(LocalizationService.T("ControlPanelShort"), null, (_, _) => _onOpenControlPanel());
        _contextMenu.Items.Add(LocalizationService.T("TraySettings"), null, (_, _) => _onOpenSettings());
    }

    private void OnLanguageChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(() => { ApplyLocalization(); RenderLayeredWindow(); });
        else { ApplyLocalization(); RenderLayeredWindow(); }
    }

    private void LoadInitialOrbPosition()
    {
        var settings = _settingsStore.Load();
        var primaryArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);

        Point desiredCenter;
        if (settings.FloatingWidgetX.HasValue && settings.FloatingWidgetY.HasValue)
        {
            desiredCenter = new Point(settings.FloatingWidgetX.Value, settings.FloatingWidgetY.Value);
        }
        else
        {
            desiredCenter = new Point(primaryArea.Right - 48, primaryArea.Bottom - 52);
        }

        SetOrbScreenCenter(desiredCenter, persist: false);
    }

    private void SetOrbScreenCenter(Point desiredCenter, bool persist)
    {
        var screen = Screen.FromPoint(desiredCenter);
        var wa = screen.WorkingArea;
        var clampedX = Math.Clamp(desiredCenter.X, wa.Left + EdgePaddingPx, wa.Right - EdgePaddingPx);
        var clampedY = Math.Clamp(desiredCenter.Y, wa.Top + EdgePaddingPx, wa.Bottom - EdgePaddingPx);

        _orbScreenCenter = new Point(clampedX, clampedY);
        Location = new Point(_orbScreenCenter.X - CenterX, _orbScreenCenter.Y - CenterY);

        if (persist)
        {
            var settings = _settingsStore.Load();
            settings.FloatingWidgetX = _orbScreenCenter.X;
            settings.FloatingWidgetY = _orbScreenCenter.Y;
            _settingsStore.Save(settings);
        }
    }

    private void EnsureTimerRunning()
    {
        if (!_animTimer.Enabled)
            _animTimer.Start();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (_isDragging || IsVoiceOverlayBlockingRadial)
            return;

        var localPt = PointToClient(Cursor.Position);
        if (_toastProgress > 0.05f && !_wantExpanded)
        {
            // Never jump/expand radial menu just because pointer entered the notification card or corridor
            if (IsCursorOnToastOrCorridor(localPt))
                return;

            if (IsPointOnMainOrb(localPt))
            {
                _orbHoverStartMs = _frameClock.ElapsedMilliseconds;
                EnsureTimerRunning();
            }
            return;
        }

        if (IsPointOnMainOrb(localPt))
        {
            _wantExpanded = true;
            _leftZoneTimestampMs = -1;
            EnsureTimerRunning();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_isPointerDownOnOrb)
        {
            var curMouse = Cursor.Position;
            var dx = curMouse.X - _dragStartMouseScreen.X;
            var dy = curMouse.Y - _dragStartMouseScreen.Y;

            if (!_isDragging && (Math.Abs(dx) >= DragThresholdPx || Math.Abs(dy) >= DragThresholdPx))
            {
                _isDragging = true;
                _wantExpanded = false;
                _hoveredSubIndex = -1;
                DismissClipboardToast();
            }

            if (_isDragging)
            {
                SetOrbScreenCenter(new Point(_dragStartOrbCenter.X + dx, _dragStartOrbCenter.Y + dy), persist: false);
                RenderLayeredWindow();
                return;
            }
        }

        // Update Stop & Cancel hover states inside voice bubble
        var prevStop = _voiceStopHovered;
        var prevCancel = _voiceCancelHovered;
        _voiceStopHovered = _voiceBubbleProgress > 0.35f && !_voiceStopRect.IsEmpty && _voiceStopRect.Contains(e.Location);
        _voiceCancelHovered = _voiceBubbleProgress > 0.35f && !_voiceCancelRect.IsEmpty && _voiceCancelRect.Contains(e.Location);

        if (_voiceStopHovered || _voiceCancelHovered)
        {
            Cursor = Cursors.Hand;
            if (prevStop != _voiceStopHovered || prevCancel != _voiceCancelHovered)
                RenderLayeredWindow();
            return;
        }

        if (prevStop != _voiceStopHovered || prevCancel != _voiceCancelHovered)
            RenderLayeredWindow();

        UpdateHoverState(e.Location);
        if (!IsVoiceOverlayBlockingRadial)
        {
            if (_toastProgress > 0.05f && _expandProgress < 0.05f && !_wantExpanded)
            {
                // Hover Lock: keep notification stationary while cursor is on card/corridor; require deliberate orb dwell
                if (IsCursorOnToastOrCorridor(e.Location))
                {
                    _orbHoverStartMs = -1;
                }
                else if (_isHoveringMainOrb)
                {
                    if (_orbHoverStartMs < 0)
                        _orbHoverStartMs = _frameClock.ElapsedMilliseconds;
                    EnsureTimerRunning();
                }
                else
                {
                    _orbHoverStartMs = -1;
                }
            }
            else if (_isHoveringMainOrb || _hoveredSubIndex >= 0)
            {
                _wantExpanded = true;
                if (_toastWantOpen)
                    _toastLockedToOrbitOutside = true;
                _leftZoneTimestampMs = -1;
                EnsureTimerRunning();
            }
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.Button == MouseButtons.Right)
        {
            if (_ctxClipboardMonitorItem is not null)
                _ctxClipboardMonitorItem.Checked = _settingsStore.Load().EnableSmartClipboardMonitor;
            _contextMenu.Show(Cursor.Position);
            return;
        }

        if (e.Button != MouseButtons.Left) return;

        // Voice bubble Stop & Cancel hit-testing — strictly prevent drag initiation
        if (_voiceBubbleProgress > 0.3f && !_voiceStopRect.IsEmpty && _voiceStopRect.Contains(e.Location))
        {
            _onVoiceCommand?.Invoke();
            return;
        }

        if (_voiceBubbleProgress > 0.3f && !_voiceCancelRect.IsEmpty && _voiceCancelRect.Contains(e.Location))
        {
            _onVoiceCancel?.Invoke();
            return;
        }

        if (_voiceBubbleProgress > 0.3f && !_voiceBubbleRect.IsEmpty && _voiceBubbleRect.Contains(e.Location) && !IsPointOnMainOrb(e.Location))
            return;

        if (_toastProgress > 0.2f && _toastCloseRect.Contains(e.Location))
        {
            DismissClipboardToast();
            return;
        }

        if (_toastProgress > 0.2f && _toastMuteRect.Contains(e.Location))
        {
            SetClipboardNotificationsEnabled(false);
            return;
        }

        if (_toastProgress > 0.2f && (_toastAnalyzeRect.Contains(e.Location) || (_toastBodyRect.Contains(e.Location) && !IsPointOnMainOrb(e.Location))))
        {
            DismissClipboardToast();
            _onClipboard();
            return;
        }

        if (IsPointOnMainOrb(e.Location))
        {
            _isPointerDownOnOrb = true;
            _isDragging = false;
            _dragStartMouseScreen = Cursor.Position;
            _dragStartOrbCenter = _orbScreenCenter;
            Capture = true;
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;

        if (_isPointerDownOnOrb)
        {
            Capture = false;
            _isPointerDownOnOrb = false;

            if (_isDragging)
            {
                _isDragging = false;
                SetOrbScreenCenter(_orbScreenCenter, persist: true);
                RenderLayeredWindow();
                return;
            }

            // Simple click on main orb: stop active listening, otherwise toggle radial fan-out
            if (_voiceState == WidgetVoiceVisualState.Listening && _onVoiceCommand is not null)
            {
                _onVoiceCommand();
                return;
            }

            _wantExpanded = !_wantExpanded;
            if (_wantExpanded && _toastWantOpen)
                _toastLockedToOrbitOutside = true;
            _orbHoverStartMs = -1;
            _leftZoneTimestampMs = -1;
            EnsureTimerRunning();
            return;
        }

        // Check click on one of the 5 radial action buttons
        var clickedSub = HitTestSubButton(e.Location);
        if (clickedSub >= 0)
        {
            CollapseImmediately();
            switch (clickedSub)
            {
                case 0:
                    _onSnip();
                    break;
                case 1:
                    (_onVoiceCommand ?? _onSnipAndSpeak ?? _onSnip)();
                    break;
                case 2:
                    DismissClipboardToast();
                    _onClipboard();
                    break;
                case 3:
                    _onOpenControlPanel();
                    break;
                case 4:
                    _onHideRequested();
                    break;
            }
        }
    }

    private void CollapseImmediately()
    {
        _wantExpanded = false;
        _expandProgress = 0f;
        _hoveredSubIndex = -1;
        _isHoveringMainOrb = false;
        Array.Clear(_subHoverScale);
        _leftZoneTimestampMs = -1;
        _animTimer.Stop();
        if (Visible && IsHandleCreated)
            RenderLayeredWindow();
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        if (IsDisposed || !Visible)
        {
            _animTimer.Stop();
            return;
        }

        var localCursor = PointToClient(Cursor.Position);
        var dtMs = (double)_animTimer.Interval;
        if (!_isDragging && !IsVoiceOverlayBlockingRadial)
        {
            UpdateHoverState(localCursor);
            var onToastOrCorridor = IsCursorOnToastOrCorridor(localCursor);
            var nowMs = _frameClock.ElapsedMilliseconds;

            if (_toastProgress > 0.05f && _expandProgress < 0.05f && !_wantExpanded)
            {
                // Toast is visible in side position: keep it locked unless user dwells deliberately on the main orb
                if (onToastOrCorridor)
                {
                    _orbHoverStartMs = -1;
                }
                else if (IsPointOnMainOrb(localCursor))
                {
                    if (_orbHoverStartMs < 0)
                        _orbHoverStartMs = nowMs;
                    else if (nowMs - _orbHoverStartMs >= OrbExpandIntentDelayMs)
                    {
                        _wantExpanded = true;
                        _toastLockedToOrbitOutside = true;
                        _orbHoverStartMs = -1;
                        _leftZoneTimestampMs = -1;
                    }
                }
                else
                {
                    _orbHoverStartMs = -1;
                }
            }
            else
            {
                var inZone = IsCursorInInteractionZone(localCursor);
                if (inZone)
                {
                    _wantExpanded = true;
                    if (_toastWantOpen)
                        _toastLockedToOrbitOutside = true;
                    _leftZoneTimestampMs = -1;
                }
                else if (_wantExpanded && !_contextMenu.Visible)
                {
                    if (_leftZoneTimestampMs < 0)
                        _leftZoneTimestampMs = nowMs;
                    else if (nowMs - _leftZoneTimestampMs >= CollapseDelayMs)
                        _wantExpanded = false;
                }
            }

            // When radial menu has closed, only glide toast back to side if pointer is NOT hovering the toast
            if (!_wantExpanded && _expandProgress <= 0.01f && _toastLockedToOrbitOutside && !onToastOrCorridor)
            {
                _toastLockedToOrbitOutside = false;
            }
        }
        else if (IsVoiceOverlayBlockingRadial)
        {
            _wantExpanded = false;
            _expandProgress = 0f;
            _hoveredSubIndex = -1;
        }

        // Advance expand/collapse progress (~200 ms open, ~175 ms close)
        var step = _wantExpanded
            ? (float)(dtMs / OpenDurationMs)
            : -(float)(dtMs / CloseDurationMs);
        _expandProgress = Math.Clamp(_expandProgress + step, 0f, 1f);

        // Smooth hover scale per sub-button
        for (var i = 0; i < SubBtnCount; i++)
        {
            var target = (_hoveredSubIndex == i && _expandProgress > 0.6f) ? 1f : 0f;
            _subHoverScale[i] += (target - _subHoverScale[i]) * 0.30f;
            if (Math.Abs(target - _subHoverScale[i]) < 0.01f) _subHoverScale[i] = target;
        }

        // Gentle breathing pulse while hovered or expanded
        _breathPhase += (float)(0.08 * (dtMs / 16.0));
        if (_breathPhase > MathF.Tau) _breathPhase -= MathF.Tau;

        // Advance periodic diagonal specular sheen sweep
        if (_isSheenAnimating)
        {
            _sheenProgress += (float)(dtMs / SheenDurationMs);
            if (_sheenProgress >= 1f)
            {
                _sheenProgress = 0f;
                _isSheenAnimating = false;
            }
        }

        // Advance voice wave halo & non-activating voice status bubble
        UpdateVoiceVisualTick(dtMs);

        // Advance orb-emergent clipboard notification banner (280 ms Cubic Ease-Out / 5.5 s / Cubic Ease-In)
        if (_toastWantOpen)
        {
            if (_toastProgress < 1f)
                _toastProgress = Math.Clamp(_toastProgress + (float)(dtMs / ToastOpenDurationMs), 0f, 1f);

            if (_toastBodyHovered || _toastAnalyzeHovered || _toastCloseHovered || _toastMuteHovered)
            {
                // Pause auto-hide countdown while pointer hovers over banner
                _toastAutoHideAtMs = _frameClock.ElapsedMilliseconds + 1800;
            }
            else if (_toastAutoHideAtMs > 0 && _frameClock.ElapsedMilliseconds >= _toastAutoHideAtMs)
            {
                _toastWantOpen = false;
                _toastAutoHideAtMs = -1;
            }
        }
        else if (_toastProgress > 0f)
        {
            _toastProgress = Math.Clamp(_toastProgress - (float)(dtMs / ToastCloseDurationMs), 0f, 1f);
            if (_toastProgress <= 0.001f)
            {
                _toastProgress = 0f;
                _toastBodyRect = RectangleF.Empty;
                _toastAnalyzeRect = RectangleF.Empty;
                _toastCloseRect = RectangleF.Empty;
                _toastMuteRect = RectangleF.Empty;
            }
        }

        RenderLayeredWindow();

        // Stop timer when completely idle (~0% CPU)
        var voiceActive = _voiceState is WidgetVoiceVisualState.Listening or WidgetVoiceVisualState.Processing ||
                          _voiceBubbleWantOpen ||
                          _voiceBubbleProgress > 0.005f;

        if (!_wantExpanded && _expandProgress <= 0.001f && !_isHoveringMainOrb && !_isDragging && !_isSheenAnimating &&
            !_toastWantOpen && _toastProgress <= 0.001f && !voiceActive)
        {
            _expandProgress = 0f;
            _toastProgress = 0f;
            _voiceBubbleProgress = 0f;
            _voiceState = WidgetVoiceVisualState.Idle;
            _animTimer.Interval = 16;
            Array.Clear(_subHoverScale);
            RenderLayeredWindow();
            _animTimer.Stop();
        }
    }

    private void UpdateVoiceVisualTick(double dtMs)
    {
        var now = _frameClock.ElapsedMilliseconds;
        _voicePhase += (float)(0.16 * (dtMs / 33.0));
        if (_voicePhase > MathF.Tau)
            _voicePhase -= MathF.Tau;

        if (_voiceState == WidgetVoiceVisualState.Listening)
        {
            if (_voiceEnvelopeSource is not null)
                _voiceEnvelopeSource.TryCopyWaveformBarsSnapshot(_waveTargetBars, out _);

            // Fast attack / smooth decay easing for 7 equalizer bars
            for (var i = 0; i < _waveDisplayBars.Length; i++)
            {
                var target = _waveTargetBars[i];
                var cur = _waveDisplayBars[i];
                var rate = target > cur ? 0.56f : 0.24f;
                _waveDisplayBars[i] = cur + (target - cur) * rate;
            }
        }
        else
        {
            // Decay equalizer bars smoothly to 0 within ~200 ms when transitioning to Processing/Done
            for (var i = 0; i < _waveDisplayBars.Length; i++)
                _waveDisplayBars[i] *= 0.65f;
        }

        if (_voiceBubbleWantOpen)
        {
            if (_voiceBubbleProgress < 1f)
                _voiceBubbleProgress = Math.Clamp(_voiceBubbleProgress + (float)(dtMs / 210.0), 0f, 1f);

            if (_voiceBubbleAutoHideAtMs > 0 && now >= _voiceBubbleAutoHideAtMs)
            {
                _voiceBubbleWantOpen = false;
                _voiceBubbleAutoHideAtMs = -1;
            }
        }
        else if (_voiceBubbleProgress > 0f)
        {
            _voiceBubbleProgress = Math.Clamp(_voiceBubbleProgress - (float)(dtMs / 190.0), 0f, 1f);
            if (_voiceBubbleProgress <= 0.005f)
            {
                _voiceBubbleProgress = 0f;
                _voiceBubbleText = string.Empty;
                _voiceBubbleRect = RectangleF.Empty;
                _voiceStopRect = RectangleF.Empty;
                _voiceCancelRect = RectangleF.Empty;
                _voiceState = WidgetVoiceVisualState.Idle;
            }
        }
    }

    private void UpdateHoverState(Point localPt)
    {
        _isHoveringMainOrb = IsPointOnMainOrb(localPt);
        _hoveredSubIndex = _expandProgress > 0.35f ? HitTestSubButton(localPt) : -1;

        var toastActive = _toastProgress > 0.25f && !_isHoveringMainOrb;
        _toastCloseHovered = toastActive && _toastCloseRect.Contains(localPt);
        _toastMuteHovered = toastActive && !_toastCloseHovered && _toastMuteRect.Contains(localPt);
        _toastAnalyzeHovered = toastActive && !_toastCloseHovered && !_toastMuteHovered && _toastAnalyzeRect.Contains(localPt);
        _toastBodyHovered = toastActive && !_toastCloseHovered && !_toastMuteHovered && _toastBodyRect.Contains(localPt);

        Cursor = (_isHoveringMainOrb || _hoveredSubIndex >= 0 || _toastBodyHovered || _toastAnalyzeHovered || _toastCloseHovered || _toastMuteHovered)
            ? Cursors.Hand
            : Cursors.Default;
    }

    private bool IsCursorInInteractionZone(Point localPt)
    {
        if (IsPointOnMainOrb(localPt) || HitTestSubButton(localPt) >= 0)
            return true;

        if (_expandProgress <= 0.05f)
            return false;

        // Generous bridge zone between main orb and sub-buttons so cursor never drops prematurely
        var dx = localPt.X - CenterX;
        var dy = localPt.Y - CenterY;
        var dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist > EffectiveOrbitRadius + SubBtnHoverDiameter * 0.72f)
            return false;

        var centers = GetSubButtonCenters(EaseOutCubic(_expandProgress));
        foreach (var c in centers)
        {
            var bx = localPt.X - c.X;
            var by = localPt.Y - c.Y;
            if (bx * bx + by * by <= 38f * 38f)
                return true;

            // Check distance to segment from center to button
            if (DistanceToSegment(localPt, new PointF(CenterX, CenterY), c) <= 28f)
                return true;
        }

        return false;
    }

    private static bool IsPointOnMainOrb(Point localPt)
    {
        var dx = localPt.X - CenterX;
        var dy = localPt.Y - CenterY;
        return dx * dx + dy * dy <= (MainOrbRadius + 4) * (MainOrbRadius + 4);
    }

    private bool IsCursorOnToastOrCorridor(Point localPt)
    {
        if (_toastProgress <= 0.05f || _toastBodyRect.IsEmpty)
            return false;

        if (RectangleF.Inflate(_toastBodyRect, 6f, 6f).Contains(localPt))
            return true;

        // Thin transit corridor between notification card and outer edge of main orb (excluding orb interior)
        if (IsPointOnMainOrb(localPt))
            return false;

        var top = MathF.Min(_toastBodyRect.Top - 4f, CenterY - MainOrbRadius);
        var bottom = MathF.Max(_toastBodyRect.Bottom + 4f, CenterY + MainOrbRadius);
        if (localPt.Y < top || localPt.Y > bottom)
            return false;

        if (_toastBodyRect.Right <= CenterX)
            return localPt.X >= _toastBodyRect.Right && localPt.X <= (CenterX - MainOrbRadius);

        if (_toastBodyRect.Left >= CenterX)
            return localPt.X >= (CenterX + MainOrbRadius) && localPt.X <= _toastBodyRect.Left;

        return false;
    }

    private int HitTestSubButton(Point localPt)
    {
        var eased = EaseOutCubic(_expandProgress);
        if (eased < 0.25f) return -1;

        var centers = GetSubButtonCenters(eased);
        for (var i = 0; i < centers.Length; i++)
        {
            var r = (SubBtnBaseDiameter + (SubBtnHoverDiameter - SubBtnBaseDiameter) * _subHoverScale[i]) * 0.5f + 4f;
            var dx = localPt.X - centers[i].X;
            var dy = localPt.Y - centers[i].Y;
            if (dx * dx + dy * dy <= r * r)
                return i;
        }

        return -1;
    }

    private PointF[] GetSubButtonCenters(float easedProgress)
    {
        var wa = Screen.FromPoint(_orbScreenCenter).WorkingArea;
        var orbitRadius = EffectiveOrbitRadius;
        var angles = ComputeRadialAnglesDegrees(_orbScreenCenter, wa, orbitRadius);
        var radius = orbitRadius * easedProgress;
        var points = new PointF[angles.Length];

        for (var i = 0; i < angles.Length; i++)
        {
            var rad = angles[i] * Math.PI / 180.0;
            points[i] = new PointF(
                CenterX + (float)(Math.Cos(rad) * radius),
                CenterY - (float)(Math.Sin(rad) * radius));
        }

        return points;
    }

    private void OnThemeChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(RenderLayeredWindow);
        else RenderLayeredWindow();
    }

    public void RenderLayeredWindow()
    {
        if (IsDisposed || !IsHandleCreated) return;

        using (var g = Graphics.FromImage(_renderBuffer))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            var eased = EaseOutCubic(_expandProgress);

            // 1. Draw adaptive orbit-aware clipboard notification card BEFORE radial tooltips
            //    so tooltips always sit cleanly above cards if needed and hit-test rects are fresh
            if (_toastProgress > 0.005f)
            {
                DrawClipboardToastBanner(g, eased);
            }

            // 2. Draw the 5 radial action buttons if expanding/expanded
            if (eased > 0.01f)
            {
                var centers = GetSubButtonCenters(eased);
                for (var i = 0; i < centers.Length; i++)
                {
                    DrawSubActionButton(g, i, centers[i], eased, _subHoverScale[i]);
                }

                // 3. Draw outward non-overlapping pill tooltip on top of sub-buttons
                if (_hoveredSubIndex >= 0 && _hoveredSubIndex < centers.Length && eased > 0.65f)
                {
                    DrawPillTooltip(g, _actionTooltips[_hoveredSubIndex], centers[_hoveredSubIndex]);
                }
            }

            // 3b. Draw modern chat-style voice bubble with tail & 7-bar equalizer (NO circular halo)
            if (_voiceBubbleProgress > 0.005f && !string.IsNullOrEmpty(_voiceBubbleText))
            {
                DrawVoiceStatusBubble(g);
                if (_voiceStopHovered && !_voiceStopRect.IsEmpty)
                    DrawIconHoverTooltip(g, LocalizationService.T("VoiceBubbleStopTooltip"), new PointF(_voiceStopRect.X + _voiceStopRect.Width * 0.5f, _voiceStopRect.Top - 6f));
                else if (_voiceCancelHovered && !_voiceCancelRect.IsEmpty)
                    DrawIconHoverTooltip(g, LocalizationService.T("VoiceBubbleCancelTooltip"), new PointF(_voiceCancelRect.X + _voiceCancelRect.Width * 0.5f, _voiceCancelRect.Top - 6f));
            }

            // 4. Draw main center orb (56x56) LAST so it is ALWAYS on top
            DrawMainOrb(g);

            // Subtle small recording indicator dot on top-right edge of orb while listening (no circular halo)
            if (_voiceState == WidgetVoiceVisualState.Listening)
            {
                var dotPulse = 0.65f + 0.35f * MathF.Sin(_voicePhase * 1.6f);
                var dotR = 4.2f;
                var dotX = CenterX + MainOrbRadius * 0.68f - dotR;
                var dotY = CenterY - MainOrbRadius * 0.68f - dotR;
                using var borderBrush = new SolidBrush(UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#0F172A") : Color.White);
                g.FillEllipse(borderBrush, dotX - 1.5f, dotY - 1.5f, dotR * 2f + 3f, dotR * 2f + 3f);
                using var recBrush = new SolidBrush(Color.FromArgb((int)(255 * dotPulse), ColorTranslator.FromHtml("#38BDF8")));
                g.FillEllipse(recBrush, dotX, dotY, dotR * 2f, dotR * 2f);
            }
        }

        ApplyLayeredBitmap(_renderBuffer);
    }

    private void DrawVoiceStatusBubble(Graphics g)
    {
        var t = _voiceBubbleWantOpen ? EaseOutCubic(_voiceBubbleProgress) : EaseInCubic(_voiceBubbleProgress);
        var alpha = (int)Math.Clamp(t * 255f, 0f, 255f);
        if (alpha <= 2)
            return;

        var scale = Math.Clamp(DeviceDpi / 96f, 1f, 1.5f);
        var isListening = _voiceState == WidgetVoiceVisualState.Listening;
        var text = _voiceBubbleText;

        const float cornerRadius = 16f;
        const float tailWidth = 8f;
        var orbGap = 15f * scale;
        const float leftSlotW = 36f; // 7-bar equalizer / processing dots / status icon
        const float actionBtnSize = 24f;
        var rightActionsW = isListening ? (actionBtnSize * 2f + 12f) : 0f;
        var extraBreathPad = 16f * scale;

        var wa = Screen.FromPoint(_orbScreenCenter).WorkingArea;
        var spaceLeft = Math.Max(0f, _orbScreenCenter.X - wa.Left);
        var spaceRight = Math.Max(0f, wa.Right - _orbScreenCenter.X);

        // Compute true available horizontal width on the chosen side inside both 880x320 canvas & monitor WorkingArea
        var canvasSideAvail = Math.Max(180f, CenterX - MainOrbRadius - orbGap - tailWidth - 10f);
        var screenLeftAvail = Math.Max(180f, spaceLeft - MainOrbRadius - orbGap - tailWidth - 12f);
        var screenRightAvail = Math.Max(180f, spaceRight - MainOrbRadius - orbGap - tailWidth - 12f);
        var extendsLeft = screenLeftAvail >= screenRightAvail;
        var sideAvailableWidth = Math.Min(canvasSideAvail, extendsLeft ? screenLeftAvail : screenRightAvail);

        // Use identical GenericTypographic StringFormat for both measurement & rendering (eliminates kerning & width mismatch)
        using var textFmt = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisWord,
            FormatFlags = StringFormatFlags.MeasureTrailingSpaces
        };

        var chromeWidth = 14f + leftSlotW + 10f + rightActionsW + extraBreathPad + 12f;
        var maxTextWidth = Math.Max(90f, sideAvailableWidth - chromeWidth);
        var singleLineSize = g.MeasureString(text, ToastFont, new SizeF(10000f, 100f), textFmt);
        var needsTwoLines = singleLineSize.Width > maxTextWidth;

        float bubbleH;
        float bubbleW;
        if (needsTwoLines)
        {
            var wrappedSize = g.MeasureString(text, ToastFont, new SizeF(maxTextWidth, 64f), textFmt);
            bubbleW = Math.Clamp(chromeWidth + MathF.Ceiling(wrappedSize.Width), isListening ? 220f : 168f, sideAvailableWidth);
            bubbleH = Math.Clamp(MathF.Ceiling(wrappedSize.Height) + 18f, 52f, 64f);
        }
        else
        {
            bubbleW = Math.Clamp(chromeWidth + MathF.Ceiling(singleLineSize.Width), isListening ? 220f : 168f, sideAvailableWidth);
            bubbleH = 44f;
        }

        // Flip side if one side is much tighter than needed
        if (extendsLeft && screenLeftAvail < bubbleW && screenRightAvail > screenLeftAvail)
            extendsLeft = false;
        else if (!extendsLeft && screenRightAvail < bubbleW && screenLeftAvail > screenRightAvail)
            extendsLeft = true;

        var slideOffset = (1f - t) * 10f;
        var bubbleX = extendsLeft
            ? (CenterX - MainOrbRadius - orbGap - bubbleW + slideOffset)
            : (CenterX + MainOrbRadius + orbGap - slideOffset);
        bubbleX = Math.Clamp(bubbleX, 8f, Math.Max(8f, CanvasWidth - bubbleW - 8f));
        var bubbleY = CenterY - bubbleH * 0.5f;
        var bubbleRect = new RectangleF(bubbleX, bubbleY, bubbleW, bubbleH);
        _voiceBubbleRect = bubbleRect;

        // Soft drop shadow
        var shadowRect = RectangleF.Inflate(bubbleRect, 1.5f, 1.5f);
        shadowRect.Offset(0f, 2.5f);
        using (var sp = UiTheme.CreateRoundedRectPath(shadowRect, cornerRadius))
        using (var sb = new SolidBrush(Color.FromArgb((int)(alpha * 0.24f), 2, 6, 23)))
            g.FillPath(sb, sp);

        var fillAlpha = (int)((UiTheme.IsDarkMode ? 240 : 248) * t);
        var fillCol = UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#161F33") : Color.White;
        var borderCol = _voiceState switch
        {
            WidgetVoiceVisualState.Warning => ColorTranslator.FromHtml("#F59E0B"),
            WidgetVoiceVisualState.Error => ColorTranslator.FromHtml("#EF4444"),
            WidgetVoiceVisualState.Listening or WidgetVoiceVisualState.Processing => ColorTranslator.FromHtml("#334155"),
            _ => UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#334155") : ColorTranslator.FromHtml("#CBD5E1")
        };
        var textCol = UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#F8FAFC") : ColorTranslator.FromHtml("#0F172A");

        // Bubble body + tail pointing toward the orb
        using (var bubblePath = UiTheme.CreateRoundedRectPath(bubbleRect, cornerRadius))
        using (var fillBrush = new SolidBrush(Color.FromArgb(fillAlpha, fillCol)))
        using (var borderPen = new Pen(Color.FromArgb(alpha, borderCol), 1.15f))
        {
            g.FillPath(fillBrush, bubblePath);
            g.DrawPath(borderPen, bubblePath);

            // Subtle tail triangle pointing toward orb center
            var tailTipX = extendsLeft ? bubbleRect.Right + tailWidth : bubbleRect.Left - tailWidth;
            var tailBaseX = extendsLeft ? bubbleRect.Right - 1.5f : bubbleRect.Left + 1.5f;
            PointF[] tailPts =
            [
                new(tailBaseX, CenterY - 6f),
                new(tailTipX, CenterY),
                new(tailBaseX, CenterY + 6f)
            ];
            g.FillPolygon(fillBrush, tailPts);
            g.DrawLine(borderPen, tailPts[0], tailPts[1]);
            g.DrawLine(borderPen, tailPts[1], tailPts[2]);
        }

        if (t < 0.35f)
            return;

        var contentAlpha = (int)Math.Clamp(((t - 0.35f) / 0.65f) * 255f, 0f, 255f);

        // 1. Left indicator slot: 7-bar audio-reactive equalizer / processing 3-dots / status icon
        var slotRect = new RectangleF(bubbleRect.Left + 12f, bubbleRect.Top + (bubbleH - 28f) * 0.5f, leftSlotW, 28f);
        DrawBubbleLeftIndicator(g, slotRect, contentAlpha);

        // 2. Right interactive buttons during Listening: [Stop & Send] [× Cancel]
        var textRightLimit = bubbleRect.Right - 12f;
        if (isListening)
        {
            var cancelX = bubbleRect.Right - 10f - actionBtnSize;
            var stopX = cancelX - 6f - actionBtnSize;
            var btnY = bubbleRect.Top + (bubbleH - actionBtnSize) * 0.5f;

            _voiceStopRect = new RectangleF(stopX, btnY, actionBtnSize, actionBtnSize);
            _voiceCancelRect = new RectangleF(cancelX, btnY, actionBtnSize, actionBtnSize);
            textRightLimit = stopX - 8f;

            // Stop & Send button (primary blue rounded square icon)
            var stopBg = _voiceStopHovered
                ? ColorTranslator.FromHtml("#2563EB")
                : ColorTranslator.FromHtml("#1E5EFF");
            using (var stopBgBrush = new SolidBrush(Color.FromArgb(contentAlpha, stopBg)))
                g.FillEllipse(stopBgBrush, _voiceStopRect);
            var sq = new RectangleF(_voiceStopRect.X + 7.5f, _voiceStopRect.Y + 7.5f, 9f, 9f);
            using (var sqPath = UiTheme.CreateRoundedRectPath(sq, 2f))
            using (var whiteBrush = new SolidBrush(Color.FromArgb(contentAlpha, Color.White)))
                g.FillPath(whiteBrush, sqPath);

            // × Cancel button
            if (_voiceCancelHovered)
            {
                using var cHoverBrush = new SolidBrush(Color.FromArgb(contentAlpha / 3, ColorTranslator.FromHtml("#EF4444")));
                g.FillEllipse(cHoverBrush, _voiceCancelRect);
            }
            using var xPen = new Pen(
                Color.FromArgb(contentAlpha, _voiceCancelHovered ? ColorTranslator.FromHtml("#EF4444") : UiTheme.TextSecondary),
                1.7f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            var cp = 7f;
            g.DrawLine(xPen, _voiceCancelRect.Left + cp, _voiceCancelRect.Top + cp, _voiceCancelRect.Right - cp, _voiceCancelRect.Bottom - cp);
            g.DrawLine(xPen, _voiceCancelRect.Right - cp, _voiceCancelRect.Top + cp, _voiceCancelRect.Left + cp, _voiceCancelRect.Bottom - cp);
        }
        else
        {
            _voiceStopRect = RectangleF.Empty;
            _voiceCancelRect = RectangleF.Empty;
        }

        // 3. Status text (same GenericTypographic format as measurement -> crisp kerning, zero last-char clip)
        var textX = slotRect.Right + 10f;
        var textRect = new RectangleF(textX, bubbleRect.Top + 4f, Math.Max(10f, textRightLimit - textX), bubbleH - 8f);
        using (var textBrush = new SolidBrush(Color.FromArgb(contentAlpha, textCol)))
        {
            g.DrawString(text, ToastFont, textBrush, textRect, textFmt);
        }

        // 4. Subtle 2 px bottom silence/countdown progress line while listening
        if (isListening && _voiceEnvelopeSource is not null)
        {
            var silenceProg = _voiceEnvelopeSource.SilenceCountdownProgress;
            if (silenceProg > 0.02f)
            {
                var lineW = (bubbleRect.Width - 28f) * silenceProg;
                var lineRect = new RectangleF(bubbleRect.Left + 14f, bubbleRect.Bottom - 3.5f, Math.Max(4f, lineW), 2f);
                using var lineBrush = new SolidBrush(Color.FromArgb((int)(contentAlpha * 0.7f), ColorTranslator.FromHtml("#38BDF8")));
                g.FillRectangle(lineBrush, lineRect);
            }
        }
    }

    private void DrawBubbleLeftIndicator(Graphics g, RectangleF slot, int alpha)
    {
        if (_voiceState == WidgetVoiceVisualState.Listening)
        {
            const int barCount = AudioRecorderInterop.WaveformBarCount;
            const float barW = 3f;
            var gap = (slot.Width - barCount * barW) / (barCount - 1);
            var cy = slot.Top + slot.Height * 0.5f;
            var maxBarH = slot.Height - 2f;

            using var barBrush = new LinearGradientBrush(
                slot,
                Color.FromArgb(alpha, ColorTranslator.FromHtml("#38BDF8")),
                Color.FromArgb(alpha, ColorTranslator.FromHtml("#60A5FA")),
                LinearGradientMode.Vertical);

            for (var i = 0; i < barCount; i++)
            {
                var amp = _waveDisplayBars[i];
                var h = Math.Clamp(3.2f + amp * (maxBarH - 3.2f), 3.2f, maxBarH);
                var x = slot.Left + i * (barW + gap);
                var r = new RectangleF(x, cy - h * 0.5f, barW, h);
                using var p = UiTheme.CreateRoundedRectPath(r, barW * 0.5f);
                g.FillPath(barBrush, p);
            }
            return;
        }

        if (_voiceState == WidgetVoiceVisualState.Processing)
        {
            // Calm 3-dot sliding wave animation
            var cy = slot.Top + slot.Height * 0.5f;
            for (var i = 0; i < 3; i++)
            {
                var wave = 0.5f + 0.5f * MathF.Sin(_voicePhase * 1.4f - i * 0.9f);
                var r = 2.6f + wave * 1.4f;
                var x = slot.Left + 6f + i * 11f;
                var dotAlpha = (int)(alpha * (0.45f + wave * 0.55f));
                using var b = new SolidBrush(Color.FromArgb(dotAlpha, ColorTranslator.FromHtml("#38BDF8")));
                g.FillEllipse(b, x - r, cy - r, r * 2f, r * 2f);
            }
            return;
        }

        // Completed / Warning / Error crisp single vector icon
        var iconColor = _voiceState switch
        {
            WidgetVoiceVisualState.Warning => ColorTranslator.FromHtml("#F59E0B"),
            WidgetVoiceVisualState.Error => ColorTranslator.FromHtml("#EF4444"),
            _ => ColorTranslator.FromHtml("#38BDF8")
        };

        var cx = slot.Left + slot.Width * 0.5f;
        var midY = slot.Top + slot.Height * 0.5f;
        using var pen = new Pen(Color.FromArgb(alpha, iconColor), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

        if (_voiceState == WidgetVoiceVisualState.Completed)
        {
            g.DrawLines(pen, [new PointF(cx - 5.5f, midY), new PointF(cx - 1.5f, midY + 4.5f), new PointF(cx + 6f, midY - 4.5f)]);
        }
        else if (_voiceState == WidgetVoiceVisualState.Error)
        {
            g.DrawLine(pen, cx - 4.5f, midY - 4.5f, cx + 4.5f, midY + 4.5f);
            g.DrawLine(pen, cx + 4.5f, midY - 4.5f, cx - 4.5f, midY + 4.5f);
        }
        else
        {
            g.DrawLine(pen, cx, midY - 5.5f, cx, midY + 1.2f);
            using var dot = new SolidBrush(Color.FromArgb(alpha, iconColor));
            g.FillEllipse(dot, cx - 1.3f, midY + 3.8f, 2.6f, 2.6f);
        }
    }

    private void DrawClipboardToastBanner(Graphics g, float radialExpandedEased)
    {
        var t = _toastWantOpen ? EaseOutCubic(_toastProgress) : EaseInCubic(_toastProgress);
        var alpha = (int)Math.Clamp(t * 255f, 0f, 255f);
        if (alpha <= 2) return;

        var scale = Math.Clamp(DeviceDpi / 96f, 1f, 1.5f);
        var text = LocalizationService.T("ClipboardToastText");
        var analyzeText = LocalizationService.T("ClipboardToastAnalyzeBtn");

        using var measureSf = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces
        };

        var textWidth = MathF.Ceiling(g.MeasureString(text, ToastFont, new SizeF(1000f, 60f), measureSf).Width) + 6f;
        var analyzeTextW = MathF.Ceiling(g.MeasureString(analyzeText, TooltipFont, new SizeF(400f, 40f), measureSf).Width);
        var analyzeChipW = Math.Max(68f, analyzeTextW + 18f);
        const float analyzeChipH = 26f;

        const float iconBoxW = 24f;
        const float btnSize = 22f;
        const float cornerRadius = 14f;
        const float tailWidth = 8f;
        var orbGap = 15f * scale;

        var idealCardW = 12f + iconBoxW + 6f + textWidth + 10f + analyzeChipW + 8f + btnSize + 4f + btnSize + 12f;
        var cardH = ToastHeight;

        var wa = Screen.FromPoint(_orbScreenCenter).WorkingArea;
        var winLeft = _orbScreenCenter.X - CenterX;
        var winTop = _orbScreenCenter.Y - CenterY;

        // Position A (radial closed): strictly outside main logo bounds (never overlaps orb or icons)
        var mainLogoLeft = (float)(CenterX - MainOrbRadius);
        var mainLogoRight = (float)(CenterX + MainOrbRadius);
        var spaceLeft = Math.Max(0f, _orbScreenCenter.X - wa.Left);
        var spaceRight = Math.Max(0f, wa.Right - _orbScreenCenter.X);

        var leftSideAvail = Math.Min(mainLogoLeft - orbGap - 10f, spaceLeft - MainOrbRadius - orbGap - 12f);
        var rightSideAvail = Math.Min(CanvasWidth - mainLogoRight - orbGap - 10f, spaceRight - MainOrbRadius - orbGap - 12f);
        var extendsLeft = leftSideAvail >= rightSideAvail;
        var maxSideW = Math.Max(220f, extendsLeft ? leftSideAvail : rightSideAvail);

        var closedCardW = Math.Clamp(idealCardW, 220f, maxSideW);
        var openCardW = Math.Clamp(idealCardW, 280f, Math.Min(CanvasWidth - 24f, Math.Max(280f, wa.Width - 24f)));

        var slideOffset = (1f - t) * 10f;
        var closedX = extendsLeft
            ? (mainLogoLeft - orbGap - closedCardW + slideOffset)
            : (mainLogoRight + orbGap - slideOffset);
        var closedY = CenterY - cardH * 0.5f;

        // Position B (radial open): strictly OUTSIDE the 5-button radial arc (above, or below if near top edge)
        var orbitClearance = EffectiveOrbitRadius + SubBtnHoverDiameter * 0.5f + 14f * scale;
        var placeAbove = (_orbScreenCenter.Y - wa.Top) >= (orbitClearance + cardH + 22f);
        var openY = placeAbove
            ? (CenterY - orbitClearance - cardH)
            : (CenterY + orbitClearance);
        var openX = CenterX - openCardW * 0.5f;

        // Clamp open position and Y cleanly within monitor WorkingArea & canvas
        static float ClampLocalX(float lx, float w, int wLeft, Rectangle area)
        {
            var sx = Math.Clamp(wLeft + lx, area.Left + 10f, Math.Max(area.Left + 10f, area.Right - w - 10f));
            return Math.Clamp(sx - wLeft, 8f, Math.Max(8f, CanvasWidth - w - 8f));
        }

        static float ClampLocalY(float ly, float h, int wTop, Rectangle area)
        {
            var sy = Math.Clamp(wTop + ly, area.Top + 10f, Math.Max(area.Top + 10f, area.Bottom - h - 10f));
            return Math.Clamp(sy - wTop, 8f, Math.Max(8f, CanvasHeight - h - 8f));
        }

        closedY = ClampLocalY(closedY, cardH, winTop, wa);
        openX = ClampLocalX(openX, openCardW, winLeft, wa);
        openY = ClampLocalY(openY, cardH, winTop, wa);

        // Smooth glide only when toast is in orbit-outside mode; otherwise stay rock-solid stationary at the side
        var orbitBlend = _toastLockedToOrbitOutside
            ? (_wantExpanded || _expandProgress > 0.01f ? radialExpandedEased : 1f)
            : 0f;
        var cardW = closedCardW + (openCardW - closedCardW) * orbitBlend;
        var x = closedX + (openX - closedX) * orbitBlend;
        var y = closedY + (openY - closedY) * orbitBlend;

        var cardRect = new RectangleF(x, y, cardW, cardH);
        _toastBodyRect = cardRect;

        // Soft layered drop shadow
        var shadowRect = RectangleF.Inflate(cardRect, 2f, 2f);
        shadowRect.Offset(0f, 2.5f);
        using (var sp = UiTheme.CreateRoundedRectPath(shadowRect, cornerRadius))
        using (var sb = new SolidBrush(Color.FromArgb((int)(alpha * 0.28f), 2, 6, 23)))
            g.FillPath(sb, sp);

        var fillAlpha = (int)((UiTheme.IsDarkMode ? 244 : 250) * t);
        var baseFill = UiTheme.IsDarkMode
            ? (_toastBodyHovered ? ColorTranslator.FromHtml("#222F44") : ColorTranslator.FromHtml("#161F33"))
            : (_toastBodyHovered ? ColorTranslator.FromHtml("#F8FAFC") : ColorTranslator.FromHtml("#FFFFFF"));
        var borderCol = UiTheme.IsDarkMode
            ? ColorTranslator.FromHtml("#334155")
            : ColorTranslator.FromHtml("#CBD5E1");
        var textCol = UiTheme.IsDarkMode
            ? ColorTranslator.FromHtml("#F8FAFC")
            : ColorTranslator.FromHtml("#0F172A");

        using var cardPath = UiTheme.CreateRoundedRectPath(cardRect, cornerRadius);
        using (var bgBrush = new SolidBrush(Color.FromArgb(fillAlpha, baseFill)))
            g.FillPath(bgBrush, cardPath);
        using (var borderPen = new Pen(Color.FromArgb(alpha, borderCol), 1.2f))
        {
            g.DrawPath(borderPen, cardPath);

            // Show pointing tail toward orb when toast is in side position (not orbit-outside)
            if (orbitBlend < 0.15f)
            {
                var tailAlpha = (int)(alpha * (1f - orbitBlend / 0.15f));
                using var tailFill = new SolidBrush(Color.FromArgb((int)(fillAlpha * (1f - orbitBlend / 0.15f)), baseFill));
                using var tailPen = new Pen(Color.FromArgb(tailAlpha, borderCol), 1.2f);
                var tailTipX = extendsLeft ? cardRect.Right + tailWidth : cardRect.Left - tailWidth;
                var tailBaseX = extendsLeft ? cardRect.Right - 1.5f : cardRect.Left + 1.5f;
                PointF[] tailPts =
                [
                    new(tailBaseX, CenterY - 6f),
                    new(tailTipX, CenterY),
                    new(tailBaseX, CenterY + 6f)
                ];
                g.FillPolygon(tailFill, tailPts);
                g.DrawLine(tailPen, tailPts[0], tailPts[1]);
                g.DrawLine(tailPen, tailPts[1], tailPts[2]);
            }
        }

        // Right-side layout: [Analyze Chip] [Mute] [× Close]
        var btnY = y + (cardH - btnSize) * 0.5f;
        var closeX = cardRect.Right - 10f - btnSize;
        var muteX = closeX - 4f - btnSize;
        var analyzeX = muteX - 8f - analyzeChipW;
        var analyzeY = y + (cardH - analyzeChipH) * 0.5f;

        _toastCloseRect = new RectangleF(closeX - 1f, btnY - 2f, btnSize + 2f, btnSize + 4f);
        _toastMuteRect = new RectangleF(muteX - 1f, btnY - 2f, btnSize + 2f, btnSize + 4f);
        _toastAnalyzeRect = new RectangleF(analyzeX, analyzeY, analyzeChipW, analyzeChipH);

        if (t > 0.35f)
        {
            var contentAlpha = (int)Math.Clamp(((t - 0.35f) / 0.65f) * 255f, 0f, 255f);

            // 1. Crisp GDI+ Vector Clipboard Icon on the left
            var iconCx = cardRect.Left + 12f + iconBoxW * 0.5f;
            var iconCy = y + cardH * 0.5f;
            DrawVectorClipboardIcon(g, new PointF(iconCx, iconCy), contentAlpha);

            // 2. Notification text
            var textLeft = cardRect.Left + 12f + iconBoxW + 6f;
            var textRect = new RectangleF(textLeft, y, Math.Max(10f, analyzeX - textLeft - 8f), cardH);
            using (var textBrush = new SolidBrush(Color.FromArgb(contentAlpha, textCol)))
                g.DrawString(text, ToastFont, textBrush, textRect, measureSf);

            // 3. Short "Analiz Et" / "Analyze" accent action chip
            var chipBg = _toastAnalyzeHovered
                ? ColorTranslator.FromHtml("#2563EB")
                : ColorTranslator.FromHtml("#1E5EFF");
            using (var chipPath = UiTheme.CreateRoundedRectPath(_toastAnalyzeRect, analyzeChipH * 0.5f))
            using (var chipBrush = new SolidBrush(Color.FromArgb(contentAlpha, chipBg)))
                g.FillPath(chipBrush, chipPath);
            using (var chipTextBrush = new SolidBrush(Color.FromArgb(contentAlpha, Color.White)))
            using (var chipSf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(analyzeText, TooltipFont, chipTextBrush, _toastAnalyzeRect, chipSf);

            // 4. Mute (Slashed Bell) button with elevated legible contrast
            var muteCircle = new RectangleF(muteX, btnY, btnSize, btnSize);
            if (_toastMuteHovered)
            {
                using var muteHoverBrush = new SolidBrush(Color.FromArgb((int)(contentAlpha * 0.24f), 245, 158, 11));
                g.FillEllipse(muteHoverBrush, muteCircle);
            }
            DrawVectorMuteBellIcon(
                g,
                new PointF(muteCircle.X + btnSize * 0.5f, muteCircle.Y + btnSize * 0.5f),
                contentAlpha,
                _toastMuteHovered);

            // 5. Close (×) button with elevated legible contrast (#94A3B8 dark / #475569 light)
            var closeCircle = new RectangleF(closeX, btnY, btnSize, btnSize);
            if (_toastCloseHovered)
            {
                using var closeHoverBrush = new SolidBrush(Color.FromArgb((int)(contentAlpha * 0.24f), 239, 68, 68));
                g.FillEllipse(closeHoverBrush, closeCircle);
            }

            var cx = closeCircle.X + btnSize * 0.5f;
            var cy = closeCircle.Y + btnSize * 0.5f;
            var normalIconCol = UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#94A3B8") : ColorTranslator.FromHtml("#475569");
            var xColor = _toastCloseHovered ? UiTheme.Error : normalIconCol;
            using (var xPen = new Pen(Color.FromArgb(contentAlpha, xColor), 1.75f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(xPen, cx - 3.6f, cy - 3.6f, cx + 3.6f, cy + 3.6f);
                g.DrawLine(xPen, cx + 3.6f, cy - 3.6f, cx - 3.6f, cy + 3.6f);
            }
        }

        // Draw floating hover tooltip above Mute or Close icon when hovered
        if (t > 0.65f && _toastMuteHovered)
        {
            DrawIconHoverTooltip(g, LocalizationService.T("MuteClipboardTooltip"), new PointF(muteX + btnSize * 0.5f, y - 6f));
        }
        else if (t > 0.65f && _toastCloseHovered)
        {
            DrawIconHoverTooltip(g, LocalizationService.T("CloseNotificationTooltip"), new PointF(closeX + btnSize * 0.5f, y - 6f));
        }
    }

    private static void DrawVectorMuteBellIcon(Graphics g, PointF center, int alpha, bool hovered)
    {
        var normalCol = UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#94A3B8") : ColorTranslator.FromHtml("#475569");
        var col = Color.FromArgb(
            alpha,
            hovered
                ? ColorTranslator.FromHtml("#F59E0B")
                : normalCol);

        using var pen = new Pen(col, 1.45f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

        // Bell dome & flare
        using var bellPath = new GraphicsPath();
        bellPath.AddArc(center.X - 4f, center.Y - 5.2f, 8f, 7.2f, 180, 180);
        bellPath.AddLine(center.X + 4f, center.Y - 1.6f, center.X + 5.2f, center.Y + 2.8f);
        bellPath.AddLine(center.X + 5.2f, center.Y + 2.8f, center.X - 5.2f, center.Y + 2.8f);
        bellPath.AddLine(center.X - 5.2f, center.Y + 2.8f, center.X - 4f, center.Y - 1.6f);
        g.DrawPath(pen, bellPath);

        // Bell clapper
        g.DrawArc(pen, center.X - 1.5f, center.Y + 2.4f, 3f, 2.4f, 0, 180);

        // Diagonal mute slash across bell
        using var slashPen = new Pen(Color.FromArgb(alpha, hovered ? UiTheme.Error : col), 1.55f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawLine(slashPen, center.X - 5.5f, center.Y - 5.2f, center.X + 5.5f, center.Y + 5.2f);
    }

    private void DrawIconHoverTooltip(Graphics g, string tip, PointF anchorBottomCenter)
    {
        var measured = g.MeasureString(tip, TooltipFont);
        var w = MathF.Ceiling(measured.Width) + 22f;
        var h = MathF.Ceiling(measured.Height) + 10f;
        var wa = Screen.FromPoint(_orbScreenCenter).WorkingArea;
        var rect = ComputeClampedTooltipRect(
            desiredLocalX: anchorBottomCenter.X - w * 0.5f,
            desiredLocalY: anchorBottomCenter.Y - h,
            pillW: w,
            pillH: h,
            orbScreenCenter: _orbScreenCenter,
            screenArea: wa);

        using var path = UiTheme.CreateRoundedRectPath(rect, h / 2f);
        using (var bg = new SolidBrush(Color.FromArgb(245, UiTheme.CardSurface)))
            g.FillPath(bg, path);
        using (var pen = new Pen(UiTheme.Border, 1f))
            g.DrawPath(pen, path);

        using var brush = new SolidBrush(UiTheme.TextPrimary);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(tip, TooltipFont, brush, rect, sf);
    }

    private static void DrawVectorClipboardIcon(Graphics g, PointF center, int alpha)
    {
        var accent = Color.FromArgb(alpha, UiTheme.Primary);
        var lineCol = Color.FromArgb((int)(alpha * 0.85f), UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#93C5FD") : UiTheme.Primary);

        // Rounded clipboard board
        var board = new RectangleF(center.X - 6.5f, center.Y - 6.5f, 13f, 15f);
        using (var path = UiTheme.CreateRoundedRectPath(board, 2.5f))
        using (var pen = new Pen(accent, 1.55f))
            g.DrawPath(pen, path);

        // Top clasp clip
        var clipRect = new RectangleF(center.X - 3.2f, center.Y - 8.5f, 6.4f, 3.4f);
        using (var clipPath = UiTheme.CreateRoundedRectPath(clipRect, 1.2f))
        using (var fill = new SolidBrush(accent))
            g.FillPath(fill, clipPath);

        // Two subtle inner document lines
        using var linePen = new Pen(lineCol, 1.25f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(linePen, center.X - 3.4f, center.Y - 0.5f, center.X + 3.4f, center.Y - 0.5f);
        g.DrawLine(linePen, center.X - 3.4f, center.Y + 3.2f, center.X + 1.8f, center.Y + 3.2f);
    }

    private static float EaseInCubic(float t) => t * t * t;

    private void DrawMainOrb(Graphics g)
    {
        var rect = new RectangleF(
            CenterX - MainOrbRadius,
            CenterY - MainOrbRadius,
            MainOrbDiameter,
            MainOrbDiameter);

        // Soft layered drop shadow
        for (var i = 4; i >= 1; i--)
        {
            var shadowRect = RectangleF.Inflate(rect, i * 1.4f, i * 1.4f);
            shadowRect.Offset(0, i * 0.9f);
            using var shadowBrush = new SolidBrush(Color.FromArgb(14 + (5 - i) * 6, 2, 6, 23));
            g.FillEllipse(shadowBrush, shadowRect);
        }

        // Hover / breathing glow ring
        var pulse = (_isHoveringMainOrb || _expandProgress > 0.05f)
            ? 0.55f + 0.45f * MathF.Sin(_breathPhase)
            : 0.15f;
        var glowAlpha = (int)(pulse * 78);
        if (glowAlpha > 6)
        {
            var haloRect = RectangleF.Inflate(rect, 4.5f + pulse * 2.5f, 4.5f + pulse * 2.5f);
            using var haloBrush = new SolidBrush(Color.FromArgb(glowAlpha, 59, 130, 246));
            g.FillEllipse(haloBrush, haloRect);
        }

        // Circular brand icon clip + periodic diagonal specular sheen strictly inside circle
        using (var clipPath = new GraphicsPath())
        {
            clipPath.AddEllipse(rect);
            var state = g.Save();
            g.SetClip(clipPath);
            AppIconGenerator.DrawBrandIcon(g, RectangleF.Inflate(rect, 2f, 2f));

            if (_isSheenAnimating)
            {
                DrawOrbSpecularSheen(g, rect, EaseInOutCubic(_sheenProgress));
            }

            g.Restore(state);
        }

        // Crisp circular border highlight (glows cyan when dragging a file over orb)
        var borderColor = _isDragOver
            ? ColorTranslator.FromHtml("#22D3EE")
            : (_isHoveringMainOrb || _wantExpanded
                ? Color.FromArgb(235, 147, 197, 253)
                : Color.FromArgb(160, 255, 255, 255));
        using var ringPen = new Pen(borderColor, _isDragOver ? 3.2f : 1.75f);
        g.DrawEllipse(ringPen, rect);
    }

    private static void DrawOrbSpecularSheen(Graphics g, RectangleF orbRect, float easedT)
    {
        // Sweep a 45-degree luminous white-cyan beam from top-left (-1.2R) to bottom-right (+1.2R)
        var span = orbRect.Width * 1.9f;
        var offset = -span * 0.55f + easedT * (span * 1.1f);
        var beamWidth = orbRect.Width * 0.44f;
        var cx = orbRect.Left + orbRect.Width * 0.5f;
        var cy = orbRect.Top + orbRect.Height * 0.5f;

        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(-45f);

        var beamRect = new RectangleF(offset - beamWidth * 0.5f, -orbRect.Height, beamWidth, orbRect.Height * 2f);
        using var sheenBrush = new LinearGradientBrush(
            beamRect,
            Color.Transparent,
            Color.Transparent,
            LinearGradientMode.Horizontal);

        // Subtle slow-gliding glass sheen (max alpha <= 55)
        sheenBrush.InterpolationColors = new ColorBlend
        {
            Colors =
            [
                Color.FromArgb(0, 103, 232, 249),
                Color.FromArgb(26, 103, 232, 249),
                Color.FromArgb(52, 255, 255, 255),
                Color.FromArgb(24, 103, 232, 249),
                Color.FromArgb(0, 103, 232, 249)
            ],
            Positions = [0f, 0.30f, 0.50f, 0.70f, 1f]
        };

        g.FillRectangle(sheenBrush, beamRect);
        g.Restore(state);
    }

    private void DrawSubActionButton(Graphics g, int index, PointF center, float eased, float hoverScale)
    {
        var diameter = (SubBtnBaseDiameter + (SubBtnHoverDiameter - SubBtnBaseDiameter) * hoverScale) * (0.45f + 0.55f * eased);
        var radius = diameter * 0.5f;
        var alphaFactor = Math.Clamp(eased * 1.15f, 0f, 1f);
        var rect = new RectangleF(center.X - radius, center.Y - radius, diameter, diameter);

        // Soft drop shadow
        for (var i = 3; i >= 1; i--)
        {
            var sRect = RectangleF.Inflate(rect, i * 1.1f, i * 1.1f);
            sRect.Offset(0, i * 0.8f);
            using var sb = new SolidBrush(Color.FromArgb((int)((12 + (4 - i) * 7) * alphaFactor), 2, 6, 23));
            g.FillEllipse(sb, sRect);
        }

        var isHovered = hoverScale > 0.25f;
        var isHideBtn = index == 4;
        var baseBg = isHovered
            ? (isHideBtn ? UiTheme.Error : UiTheme.Primary)
            : UiTheme.CardSurface;
        var borderCol = isHovered
            ? (isHideBtn ? UiTheme.Error : UiTheme.PrimaryHover)
            : UiTheme.Border;
        var iconCol = isHovered
            ? Color.White
            : (isHideBtn
                ? UiTheme.TextSecondary
                : (UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#93C5FD") : UiTheme.Primary));

        using (var bgBrush = new SolidBrush(Color.FromArgb((int)(250 * alphaFactor), baseBg)))
            g.FillEllipse(bgBrush, rect);

        using (var borderPen = new Pen(Color.FromArgb((int)(230 * alphaFactor), borderCol), isHovered ? 1.8f : 1.3f))
            g.DrawEllipse(borderPen, rect);

        var iconAlphaCol = Color.FromArgb((int)(255 * alphaFactor), iconCol);
        DrawVectorActionIcon(g, index, center, diameter * 0.42f, iconAlphaCol);

        // Magnetic cyan notification dot on radial Clipboard button (index 2) when clipboard suggestion is active
        if (index == 2 && (_toastWantOpen || _toastProgress > 0.05f))
        {
            var dotR = 4.2f;
            var dotX = center.X + radius * 0.68f - dotR;
            var dotY = center.Y - radius * 0.68f - dotR;
            using var ringBrush = new SolidBrush(Color.FromArgb((int)(255 * alphaFactor), UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#0F172A") : Color.White));
            g.FillEllipse(ringBrush, dotX - 1.5f, dotY - 1.5f, dotR * 2f + 3f, dotR * 2f + 3f);
            using var dotBrush = new SolidBrush(Color.FromArgb((int)(255 * alphaFactor), ColorTranslator.FromHtml("#38BDF8")));
            g.FillEllipse(dotBrush, dotX, dotY, dotR * 2f, dotR * 2f);
        }
    }

    private static void DrawVectorActionIcon(Graphics g, int index, PointF c, float s, Color color)
    {
        using var pen = new Pen(color, 1.85f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        var half = s * 0.5f;

        switch (index)
        {
            case 0: // Ekran Bölgesi Seç (Crop / Snip viewfinder)
                var b = half * 0.42f;
                // 4 corners
                g.DrawLines(pen, [new PointF(c.X - half, c.Y - half + b), new PointF(c.X - half, c.Y - half), new PointF(c.X - half + b, c.Y - half)]);
                g.DrawLines(pen, [new PointF(c.X + half - b, c.Y - half), new PointF(c.X + half, c.Y - half), new PointF(c.X + half, c.Y - half + b)]);
                g.DrawLines(pen, [new PointF(c.X + half, c.Y + half - b), new PointF(c.X + half, c.Y + half), new PointF(c.X + half - b, c.Y + half)]);
                g.DrawLines(pen, [new PointF(c.X - half + b, c.Y + half), new PointF(c.X - half, c.Y + half), new PointF(c.X - half, c.Y + half - b)]);
                // Center crosshair
                var ch = half * 0.34f;
                g.DrawLine(pen, c.X - ch, c.Y, c.X + ch, c.Y);
                g.DrawLine(pen, c.X, c.Y - ch, c.X, c.Y + ch);
                break;

            case 1: // Seç ve Söyle (Microphone)
                var cap = new RectangleF(c.X - half * 0.34f, c.Y - half * 0.86f, half * 0.68f, half * 1.02f);
                using (var capPath = UiTheme.CreateRoundedRectPath(cap, half * 0.34f))
                using (var fill = new SolidBrush(color))
                    g.FillPath(fill, capPath);
                g.DrawArc(pen, c.X - half * 0.62f, c.Y - half * 0.44f, half * 1.24f, half * 0.98f, 10, 160);
                g.DrawLine(pen, c.X, c.Y + half * 0.56f, c.X, c.Y + half * 0.88f);
                g.DrawLine(pen, c.X - half * 0.36f, c.Y + half * 0.88f, c.X + half * 0.36f, c.Y + half * 0.88f);
                break;

            case 2: // Pano İçeriğini Analiz Et (Clipboard)
                var board = new RectangleF(c.X - half * 0.78f, c.Y - half * 0.72f, half * 1.56f, half * 1.66f);
                using (var bp = UiTheme.CreateRoundedRectPath(board, 2.5f))
                    g.DrawPath(pen, bp);
                var clip = new RectangleF(c.X - half * 0.36f, c.Y - half * 0.96f, half * 0.72f, half * 0.42f);
                using (var cp = UiTheme.CreateRoundedRectPath(clip, 1.5f))
                using (var fill = new SolidBrush(color))
                    g.FillPath(fill, cp);
                g.DrawLine(pen, c.X - half * 0.38f, c.Y + half * 0.04f, c.X + half * 0.38f, c.Y + half * 0.04f);
                g.DrawLine(pen, c.X - half * 0.38f, c.Y + half * 0.44f, c.X + half * 0.22f, c.Y + half * 0.44f);
                break;

            case 3: // Ana Kontrol Panelini Aç (Home / Panel)
                // Roof
                g.DrawLines(pen,
                [
                    new PointF(c.X - half * 0.92f, c.Y - half * 0.05f),
                    new PointF(c.X, c.Y - half * 0.88f),
                    new PointF(c.X + half * 0.92f, c.Y - half * 0.05f)
                ]);
                // Body
                g.DrawLines(pen,
                [
                    new PointF(c.X - half * 0.64f, c.Y + half * 0.05f),
                    new PointF(c.X - half * 0.64f, c.Y + half * 0.84f),
                    new PointF(c.X + half * 0.64f, c.Y + half * 0.84f),
                    new PointF(c.X + half * 0.64f, c.Y + half * 0.05f)
                ]);
                // Door
                g.DrawLines(pen,
                [
                    new PointF(c.X - half * 0.20f, c.Y + half * 0.84f),
                    new PointF(c.X - half * 0.20f, c.Y + half * 0.36f),
                    new PointF(c.X + half * 0.20f, c.Y + half * 0.36f),
                    new PointF(c.X + half * 0.20f, c.Y + half * 0.84f)
                ]);
                break;

            case 4: // Simgeyi Gizle (Slashed Eye / Hide)
                var rx = half * 0.96f;
                var ry = half * 0.58f;
                using (var eyePath = new GraphicsPath())
                {
                    eyePath.AddBezier(
                        new PointF(c.X - rx, c.Y),
                        new PointF(c.X - rx * 0.45f, c.Y - ry * 1.35f),
                        new PointF(c.X + rx * 0.45f, c.Y - ry * 1.35f),
                        new PointF(c.X + rx, c.Y));
                    eyePath.AddBezier(
                        new PointF(c.X + rx, c.Y),
                        new PointF(c.X + rx * 0.45f, c.Y + ry * 1.35f),
                        new PointF(c.X - rx * 0.45f, c.Y + ry * 1.35f),
                        new PointF(c.X - rx, c.Y));
                    g.DrawPath(pen, eyePath);
                }

                // Pupil
                var pr = half * 0.28f;
                g.DrawEllipse(pen, c.X - pr, c.Y - pr, pr * 2f, pr * 2f);

                // Diagonal hide slash
                g.DrawLine(pen, c.X - rx * 0.85f, c.Y - rx * 0.72f, c.X + rx * 0.85f, c.Y + rx * 0.72f);
                break;
        }
    }

    public static RectangleF ComputeClampedTooltipRect(
        float desiredLocalX,
        float desiredLocalY,
        float pillW,
        float pillH,
        Point orbScreenCenter,
        Rectangle screenArea)
    {
        var winLeft = orbScreenCenter.X - CenterX;
        var winTop = orbScreenCenter.Y - CenterY;

        var screenX = winLeft + desiredLocalX;
        var screenY = winTop + desiredLocalY;

        var maxScreenX = Math.Max(screenArea.Left + 8f, screenArea.Right - pillW - 8f);
        var maxScreenY = Math.Max(screenArea.Top + 8f, screenArea.Bottom - pillH - 8f);

        screenX = Math.Clamp(screenX, screenArea.Left + 8f, maxScreenX);
        screenY = Math.Clamp(screenY, screenArea.Top + 8f, maxScreenY);

        var localX = Math.Clamp(screenX - winLeft, 6f, Math.Max(6f, CanvasWidth - pillW - 6f));
        var localY = Math.Clamp(screenY - winTop, 6f, Math.Max(6f, CanvasHeight - pillH - 6f));

        return new RectangleF(localX, localY, pillW, pillH);
    }

    private void DrawPillTooltip(Graphics g, string text, PointF btnCenter)
    {
        var measured = g.MeasureString(text, TooltipFont);
        var pillW = MathF.Ceiling(measured.Width) + 24f;
        var pillH = MathF.Ceiling(measured.Height) + 10f;

        var screenArea = Screen.FromControl(this).WorkingArea;
        if (screenArea.IsEmpty)
            screenArea = Screen.FromPoint(_orbScreenCenter).WorkingArea;

        var btnR = SubBtnHoverDiameter * 0.5f;
        var vx = btnCenter.X - CenterX;
        var vy = btnCenter.Y - CenterY;
        var dist = MathF.Sqrt(vx * vx + vy * vy);

        float x;
        float y;
        if (dist < 10f)
        {
            // Fallback for non-radial anchors (e.g. voice bubble action tooltips): directly above anchor
            x = btnCenter.X - pillW * 0.5f;
            y = btnCenter.Y - btnR - pillH - 6f;
        }
        else
        {
            // Outward positioning from orb center so tooltip NEVER covers sibling radial buttons
            var nx = vx / dist;
            var ny = vy / dist;
            var gap = 10f;

            if (MathF.Abs(nx) >= MathF.Abs(ny) * 0.85f)
            {
                // Primarily left or right of orb: extend horizontally outward
                x = nx < 0f
                    ? btnCenter.X - btnR - gap - pillW
                    : btnCenter.X + btnR + gap;
                y = btnCenter.Y - pillH * 0.5f;
            }
            else
            {
                // Primarily above or below orb: extend vertically outward (away from sibling arc)
                x = btnCenter.X - pillW * 0.5f;
                y = ny < 0f
                    ? btnCenter.Y - btnR - gap - pillH
                    : btnCenter.Y + btnR + gap;
            }
        }

        var pillRect = ComputeClampedTooltipRect(x, y, pillW, pillH, _orbScreenCenter, screenArea);

        // If tooltip collides with active clipboard notification card, shift opposite side cleanly
        if (_toastProgress > 0.1f && !_toastBodyRect.IsEmpty)
        {
            var toastGuard = RectangleF.Inflate(_toastBodyRect, 6f, 6f);
            if (pillRect.IntersectsWith(toastGuard))
            {
                var altX = vx <= 0f ? btnCenter.X - btnR - 10f - pillW : btnCenter.X + btnR + 10f;
                var altY = btnCenter.Y - pillH * 0.5f;
                var altRect = ComputeClampedTooltipRect(altX, altY, pillW, pillH, _orbScreenCenter, screenArea);
                if (!altRect.IntersectsWith(toastGuard))
                {
                    pillRect = altRect;
                }
                else
                {
                    // Push strictly to the opposite vertical side of the toast card
                    var pushY = btnCenter.Y >= (_toastBodyRect.Top + _toastBodyRect.Height * 0.5f)
                        ? _toastBodyRect.Bottom + 8f
                        : _toastBodyRect.Top - pillH - 8f;
                    pillRect = ComputeClampedTooltipRect(btnCenter.X - pillW * 0.5f, pushY, pillW, pillH, _orbScreenCenter, screenArea);
                }
            }
        }

        // Soft shadow
        var shadowRect = RectangleF.Inflate(pillRect, 1.5f, 1.5f);
        shadowRect.Offset(0, 2f);
        using (var sp = UiTheme.CreateRoundedRectPath(shadowRect, pillH / 2f))
        using (var sb = new SolidBrush(Color.FromArgb(75, 2, 6, 23)))
            g.FillPath(sb, sp);

        using var path = UiTheme.CreateRoundedRectPath(pillRect, pillH / 2f);
        using (var bg = new SolidBrush(Color.FromArgb(245, UiTheme.CardSurface)))
            g.FillPath(bg, path);
        using (var pen = new Pen(UiTheme.Border, 1.1f))
            g.DrawPath(pen, path);

        using var textBrush = new SolidBrush(UiTheme.TextPrimary);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(text, TooltipFont, textBrush, pillRect, sf);
    }

    private void ApplyLayeredBitmap(Bitmap bitmap)
    {
        var screenDc = GetDC(IntPtr.Zero);
        var memDc = CreateCompatibleDC(screenDc);
        var hBitmap = IntPtr.Zero;
        var oldBitmap = IntPtr.Zero;

        try
        {
            hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
            oldBitmap = SelectObject(memDc, hBitmap);

            var size = new WinSize(bitmap.Width, bitmap.Height);
            var pointSource = new WinPoint(0, 0);
            var topPos = new WinPoint(Left, Top);
            var blend = new BlendFunction
            {
                BlendOp = 0x00,            // AC_SRC_OVER
                BlendFlags = 0x00,
                SourceConstantAlpha = 255, // Full per-pixel alpha
                AlphaFormat = 0x01         // AC_SRC_ALPHA
            };

            UpdateLayeredWindow(Handle, screenDc, ref topPos, ref size, memDc, ref pointSource, 0, ref blend, 0x00000002); // ULW_ALPHA
        }
        finally
        {
            if (oldBitmap != IntPtr.Zero) SelectObject(memDc, oldBitmap);
            if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
            if (memDc != IntPtr.Zero) DeleteDC(memDc);
            if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private static float EaseOutCubic(float t)
    {
        var inv = 1f - Math.Clamp(t, 0f, 1f);
        return 1f - inv * inv * inv;
    }

    private static float EaseInOutCubic(float t)
    {
        var x = Math.Clamp(t, 0f, 1f);
        return x < 0.5f ? 4f * x * x * x : 1f - MathF.Pow(-2f * x + 2f, 3f) / 2f;
    }

    private static float DistanceToSegment(PointF p, PointF a, PointF b)
    {
        var abX = b.X - a.X;
        var abY = b.Y - a.Y;
        var lenSq = abX * abX + abY * abY;
        if (lenSq < 0.0001f) return MathF.Sqrt((p.X - a.X) * (p.X - a.X) + (p.Y - a.Y) * (p.Y - a.Y));
        var t = Math.Clamp(((p.X - a.X) * abX + (p.Y - a.Y) * abY) / lenSq, 0f, 1f);
        var projX = a.X + t * abX;
        var projY = a.Y + t * abY;
        return MathF.Sqrt((p.X - projX) * (p.X - projX) + (p.Y - projY) * (p.Y - projY));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            UiTheme.ThemeChanged -= OnThemeChanged;
            LocalizationService.LanguageChanged -= OnLanguageChanged;
            _animTimer.Stop();
            _animTimer.Dispose();
            _sheenTriggerTimer.Stop();
            _sheenTriggerTimer.Dispose();
            _contextMenu.Dispose();
            _renderBuffer.Dispose();
        }
        base.Dispose(disposing);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinPoint(int x, int y)
    {
        public int X = x;
        public int Y = y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinSize(int cx, int cy)
    {
        public int CX = cx;
        public int CY = cy;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(
        IntPtr hwnd,
        IntPtr hdcDst,
        ref WinPoint pptDst,
        ref WinSize psize,
        IntPtr hdcSrc,
        ref WinPoint pptSrc,
        int crKey,
        ref BlendFunction pblend,
        int dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteObject(IntPtr hObject);
}
