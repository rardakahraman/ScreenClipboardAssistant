using System.Diagnostics;
using System.Drawing.Drawing2D;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Interop;
using ScreenClipboardAssistant.Models;
using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.Shell;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant.Forms;

public sealed class MainControlForm : Form
{
    private const string ControlPanelTabId = "control-panel";
    private const int MaxDynamicTabs = 8;
    private const string LiveWebClientUrl = "https://screenclipboardassistant.vercel.app";

    private readonly SettingsStore _settingsStore = new();
    private readonly HistoryRepository _historyRepository = new();
    private readonly GeminiService _geminiService = new();
    private readonly CloudSyncService _cloudSyncService;
    private readonly CancellationTokenSource _dashboardCloudCts = new();
    private readonly ClipboardWatcherService _clipboardWatcher = new();
    private readonly NotifyIcon _trayIcon;
    private readonly AppCommand? _startupCommand;

    // Chrome/Edge-Style Tabbed Single-Window Host
    private readonly ChromeTabStrip _tabStrip = new();
    private readonly Panel _tabContentHost = new();
    private readonly List<ResultPreviewControl> _openTabs = [];
    private string _activeTabId = ControlPanelTabId;

    private FloatingWidgetForm? _floatingWidget;
    private ToolStripMenuItem? _trayFloatingToggleItem;
    private bool _allowShow;
    private bool _isExiting;

    private enum DashboardSection
    {
        Overview = 0,
        Templates = 1,
        Voice = 2,
        CloudWeb = 3
    }

    // Sidebar + Workspace Dashboard Host
    private DashboardSection _activeDashboardSection = DashboardSection.Overview;
    private readonly Panel _dashboardRoot = new();
    private readonly Panel _sidebarPanel = new();
    private readonly SidebarNavButton _navOverviewBtn = new(SidebarNavIconKind.Overview);
    private readonly SidebarNavButton _navTemplatesBtn = new(SidebarNavIconKind.Templates);
    private readonly SidebarNavButton _navVoiceBtn = new(SidebarNavIconKind.Voice);
    private readonly SidebarNavButton _navCloudBtn = new(SidebarNavIconKind.CloudWeb);
    private readonly Label _sidebarSummaryTitleLabel = new();
    private readonly Label _sidebarTemplatesCountKey = new();
    private readonly Label _sidebarTemplatesCountVal = new();
    private readonly Label _sidebarHistoryCountKey = new();
    private readonly Label _sidebarHistoryCountVal = new();
    private readonly Label _sidebarModeKey = new();
    private readonly Label _sidebarModeVal = new();
    private readonly Label _sidebarCloudKey = new();
    private readonly Label _sidebarCloudVal = new();
    private readonly Label _viewTitleLabel = new();
    private readonly Label _viewSubtitleLabel = new();
    private TableLayoutPanel? _overviewViewPanel;
    private TableLayoutPanel? _templatesViewPanel;
    private TableLayoutPanel? _voiceViewPanel;
    private TableLayoutPanel? _cloudViewPanel;

    // Cloud & Web Section Controls
    private readonly Label _cloudWebCardTitle = new();
    private readonly Label _cloudWebCardDesc = new();
    private readonly RoundedButton _openWebClientBtn = new();
    private readonly Label _cloudSyncCardTitle = new();
    private readonly PillBadge _cloudSyncStatusBadge = new();
    private readonly Label _cloudSyncServerLabel = new();
    private readonly Label _cloudSyncAccountLabel = new();
    private readonly RoundedButton _cloudPushLatestBtn = new();
    private readonly RoundedButton _cloudManageSettingsBtn = new();
    private readonly FlowLayoutPanel _voiceExamplesFlow = new();

    // Header
    private readonly Label _headerTitleLabel = new();
    private readonly PillBadge _headerMenuBadge = new();
    private readonly Label _headerSubtitleLabel = new();
    private LanguageSelectorButton? _langSelectorBtn;
    private readonly RoundedButton _floatingToggleBtn = new();
    private ThemeSelectorButton? _themeSelectorBtn;
    private readonly RoundedButton _settingsBtn = new();

    // Scrollable Main Body & History Card
    private readonly DashboardScrollPanel _mainScrollPanel = new();
    private TableLayoutPanel? _scrollContentRoot;
    private Control? _historyCard;

    // Quick Actions & Active Template Badge
    private readonly Label _quickTitleLabel = new();
    private readonly Label _quickSubLabel = new();
    private readonly RoundedButton _fileQuickBtn = new();
    private readonly RoundedButton _clipQuickBtn = new();
    private readonly RoundedButton _snipQuickBtn = new();
    private readonly FlowLayoutPanel _activeTemplateRow = new();
    private readonly ClosableChipButton _activeTemplateChip = new();

    // Modes & Custom Templates
    private readonly Label _modesTitleLabel = new();
    private readonly Label _modesHintLabel = new();
    private TableLayoutPanel? _modesGrid;
    private readonly Dictionary<AnalysisMode, (RoundedCardPanel Card, Label Title, Label Body, Label Footer, PillBadge DefaultBadge)> _modeCards = [];
    private readonly Label _templatesTitleLabel = new();
    private readonly RoundedButton _addTemplateBtn = new();
    private readonly FlowLayoutPanel _templatesFlow = new();
    private readonly Dictionary<string, ClosableChipButton> _templateChipButtons = new(StringComparer.OrdinalIgnoreCase);
    private CustomPromptTemplate? _activeTemplate;

    // Silent In-Window Toast Bar (Zero Windows Beep)
    private readonly RoundedCardPanel _silentToastBar = new();
    private readonly Label _silentToastLabel = new();
    private readonly RoundedButton _silentToastCloseBtn = new();
    private readonly System.Windows.Forms.Timer _silentToastTimer = new() { Interval = 3200 };

    // Drag & Drop Overlay
    private readonly Panel _dropOverlayPanel = new();

    // Voice Commands Discovery Card & Direct Voice Command Service
    private readonly Label _voiceCardTitleLabel = new();
    private readonly Label _voiceCardSubLabel = new();
    private readonly RoundedButton _voiceTryMicBtn = new();
    private readonly RoundedButton _voiceAliasesBtn = new();
    private readonly PillBadge[] _voiceExampleBadges = [new(), new(), new(), new(), new()];
    private readonly TableLayoutPanel _voiceLiveRow = new();
    private readonly VoiceLevelBar _voiceLevelBar = new();
    private readonly Label _voiceLiveStatusLabel = new();
    private readonly System.Windows.Forms.Timer _panelVoiceMeterTimer = new() { Interval = 50 };
    private readonly System.Windows.Forms.Timer _panelVoiceResetTimer = new() { Interval = 3000 };
    private readonly float[] _panelVoiceBins = new float[AudioRecorderInterop.EnvelopeBinCount];
    private readonly VoiceCommandService _panelVoiceService = new();
    private CancellationTokenSource? _panelVoiceCts;
    private bool _panelVoiceBusy;

    // History
    private static readonly int[] HistoryLimitValues = [0, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50];
    private readonly Label _historyTitleLabel = new();
    private readonly Label _historyCountLabel = new();
    private readonly RoundedInputPanel _historySearchInput = new();
    private readonly DataGridView _historyGrid = new();
    private readonly RoundedButton _openHistBtn = new();
    private readonly RoundedButton _refreshHistBtn = new();
    private readonly RoundedButton _deleteHistBtn = new();
    private readonly RoundedButton _clearHistBtn = new();
    private readonly Label _historyLimitLabel = new();
    private readonly ThemedComboBox _historyLimitCombo = new();
    private Control? _historyFooterBar;
    private bool _isSyncingHistoryLimit;
    private List<HistoryEntry> _cachedHistory = [];
    private List<HistoryEntry> _filteredHistory = [];

    public MainControlForm(AppCommand? startupCommand)
    {
        SetStyle(
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint,
            true);
        DoubleBuffered = true;

        _startupCommand = startupCommand;
        _cloudSyncService = new CloudSyncService(_settingsStore);
        _allowShow = startupCommand is null || startupCommand.Action == "show";

        Size = new Size(1180, 820);
        MinimumSize = new Size(1000, 680);
        StartPosition = FormStartPosition.CenterScreen;
        Icon = AppIconGenerator.GetAppIcon();
        Font = UiTheme.BodyMd;

        _trayIcon = CreateTrayIcon();
        _historyRepository.MaxEntriesProvider = () => _settingsStore.Load().MaxHistoryEntries;
        BuildLayout();
        BuildDropOverlay();
        ConfigureDragDrop();
        RebuildCustomTemplateChips();
        ApplyLocalization();
        HighlightDefaultModeCard(_settingsStore.Load().DefaultMode);
        _ = RefreshHistoryGridAsync();

        Load += (_, _) =>
        {
            UiTheme.TryEnableDragDrop(this);
            UpdateResponsiveWrapWidths();
        };
        SizeChanged += (_, _) => UpdateResponsiveWrapWidths();

        UiTheme.ThemeChanged += OnGlobalThemeChanged;
        LocalizationService.LanguageChanged += OnGlobalLanguageChanged;
        _panelVoiceService.RecordingTick += OnPanelVoiceRecordingTick;
        _panelVoiceService.MaxDurationReached += OnPanelVoiceMaxDurationReached;
        _panelVoiceService.SilenceAutoStopTriggered += OnPanelVoiceSilenceAutoStop;
        _panelVoiceMeterTimer.Tick += OnPanelVoiceMeterTick;
        _silentToastTimer.Tick += (_, _) =>
        {
            _silentToastTimer.Stop();
            if (!IsDisposed && !Disposing)
                _silentToastBar.Visible = false;
        };
        _panelVoiceResetTimer.Tick += (_, _) =>
        {
            _panelVoiceResetTimer.Stop();
            if (!IsDisposed && !Disposing && !_panelVoiceService.IsRecording && !_panelVoiceBusy)
            {
                _voiceLiveRow.Visible = false;
                _voiceLevelBar.Level = 0f;
            }
        };
        CreateHandle();
        UiTheme.TryEnableDragDrop(this);
        UiTheme.ApplyTheme(this);
        _tabStrip.ApplyTheme();
        InitializeFloatingWidget();
        InitializeClipboardWatcher();

        if (_startupCommand is not null && _startupCommand.Action != "show" && _startupCommand.Action != "minimized")
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing)
                    ExecuteCommand(_startupCommand);
            });
        }
    }

    protected override void SetVisibleCore(bool value)
    {
        if (!_allowShow && value)
        {
            base.SetVisibleCore(false);
            return;
        }

        base.SetVisibleCore(value);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_isExiting && e.CloseReason == CloseReason.UserClosing)
        {
            var minimizeToTray = _settingsStore.Load().MinimizeToTrayOnClose;
            if (minimizeToTray)
            {
                StopAllActiveVoiceRecordings();
                e.Cancel = true;
                Hide();
                MemoryTrimHelper.TrimBackgroundWorkingSet();
                _trayIcon.ShowBalloonTip(
                    2000,
                    LocalizationService.T("TrayMinimizedTitle"),
                    LocalizationService.T("TrayMinimizedBody"),
                    ToolTipIcon.Info);
                return;
            }

            _isExiting = true;
            StopAllActiveVoiceRecordings();
            _trayIcon.Visible = false;
        }

        base.OnFormClosing(e);
    }

    public void DispatchExternalCommand(AppCommand command)
    {
        if (IsDisposed || Disposing) return;

        if (InvokeRequired)
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing)
                    ExecuteCommand(command);
            });
            return;
        }

        ExecuteCommand(command);
    }

    private void ExecuteCommand(AppCommand command)
    {
        switch (command.Action.ToLowerInvariant())
        {
            case "show":
                ActivateTab(ControlPanelTabId);
                ShowAndActivate();
                break;
            case "snip":
                _ = RunSnipWorkflowAsync();
                break;
            case "clipboard":
                RunClipboardWorkflow();
                break;
            case "file":
                _ = RunFileWorkflowAsync(command.Argument);
                break;
        }
    }

    private async Task RunSnipWorkflowAsync(
        string? initialCustomPrompt = null,
        bool autoAnalyze = false,
        bool startVoiceImmediately = false,
        AnalysisMode? forcedMode = null)
    {
        if (IsDisposed || Disposing) return;

        var effectivePrompt = initialCustomPrompt ?? _activeTemplate?.PromptText;
        var wasVisible = Visible;
        var widgetWasVisible = _floatingWidget is { IsDisposed: false, Disposing: false, Visible: true };
        try
        {
            StopAllActiveVoiceRecordings();
            if (wasVisible) Hide();
            if (widgetWasVisible) _floatingWidget?.Hide();

            await Task.Delay(160);
            if (IsDisposed || Disposing) return;

            AnalysisInput? captured = null;
            ContextRouteResult? route = null;
            AudioCaptureResult? capturedVoice = null;
            string? extractedOcr = null;
            string? ocrNotice = null;
            var ocrNoticeIsWarning = false;
            var tooSmall = false;
            DialogResult dialogResult;
            using (var snipForm = new OverlaySnipForm(autoStartVoiceOnSelection: startVoiceImmediately))
            {
                dialogResult = snipForm.ShowDialog();
                captured = snipForm.CapturedInput;
                route = snipForm.DetectedRoute;
                capturedVoice = snipForm.CapturedVoiceAudio;
                extractedOcr = snipForm.ExtractedOcrText;
                ocrNotice = snipForm.OcrNotice;
                ocrNoticeIsWarning = snipForm.OcrNoticeIsWarning;
                tooSmall = snipForm.WasTooSmallSelection;
            }

            if (IsDisposed || Disposing) return;

            MemoryTrimHelper.TrimBackgroundWorkingSet();

            if (widgetWasVisible && _settingsStore.Load().ShowFloatingWidget && _floatingWidget is { IsDisposed: false, Disposing: false })
                _floatingWidget.Show();

            if (dialogResult == DialogResult.OK && captured is not null)
            {
                ClipboardWatcherService.SuppressNotificationsFor(TimeSpan.FromMilliseconds(1500));

                if (capturedVoice is not null)
                {
                    await HandleVoiceSnipResultAsync(captured, capturedVoice);
                    return;
                }

                var resolvedMode = forcedMode ?? (route is { AutoDetected: true } && string.IsNullOrWhiteSpace(effectivePrompt) ? route.Mode : null);
                OpenResultPopup(captured, effectivePrompt, autoAnalyze: autoAnalyze,
                    detectedMode: resolvedMode,
                    initialOcrText: extractedOcr,
                    initialOcrWarning: ocrNoticeIsWarning ? ocrNotice : null);
                return;
            }

            if (tooSmall)
                ShowUserNotice(
                    LocalizationService.IsEnglish
                        ? "Selection area is too small or empty. Analysis cancelled."
                        : "Seçim alanı çok küçük veya boş. Analiz başlatılmadı.",
                    ToolTipIcon.Warning);

            if (wasVisible)
                ShowAndActivate();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MainControlForm.RunSnipWorkflowAsync] {ex.Message}");
            if (IsDisposed || Disposing) return;

            if (widgetWasVisible && _floatingWidget is { IsDisposed: false, Disposing: false })
                _floatingWidget.Show();
            if (wasVisible)
                ShowAndActivate();

            ShowUserNotice(
                LocalizationService.IsEnglish
                    ? $"Screen capture failed: {ex.Message}"
                    : $"Ekran yakalama başarısız oldu: {ex.Message}",
                ToolTipIcon.Error);
        }
    }

    private void RunClipboardWorkflow(string? initialCustomPrompt = null, bool autoAnalyze = false)
    {
        var effectivePrompt = initialCustomPrompt ?? _activeTemplate?.PromptText;
        var (input, error) = ClipboardService.ReadClipboardAsInput();
        if (input is null)
        {
            ShowUserNotice(error ?? (LocalizationService.IsEnglish ? "Clipboard is empty." : "Panoda analiz edilecek içerik bulunamadı."), ToolTipIcon.Warning);
            return;
        }

        OpenResultPopup(input, effectivePrompt, autoAnalyze: false);
    }

    private async Task RunFileWorkflowAsync(string? filePath, string? initialCustomPrompt = null, bool autoAnalyze = false)
    {
        if (IsDisposed || Disposing) return;

        try
        {
            var effectivePrompt = initialCustomPrompt ?? _activeTemplate?.PromptText;
            if (string.IsNullOrWhiteSpace(filePath))
            {
                using var dialog = new OpenFileDialog
                {
                    Title = LocalizationService.IsEnglish ? "Select File to Analyze" : "Analiz Edilecek Dosyayı Seçin",
                    Filter = "Desteklenen Dosyalar|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.pdf;*.cs;*.log;*.txt;*.json;*.xml;*.md;*.csv;*.py;*.js;*.ts;*.sql|PDF Belgesi (*.pdf)|*.pdf|Tüm Dosyalar|*.*"
                };

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                filePath = dialog.FileName;
            }

            var (input, error) = await ScreenCaptureService.LoadFileAsInputAsync(filePath);
            if (IsDisposed || Disposing) return;

            if (input is null)
            {
                ShowUserNotice(error ?? (LocalizationService.IsEnglish ? "Failed to read file." : "Dosya okunamadı."), ToolTipIcon.Error);
                return;
            }

            OpenResultPopup(input, effectivePrompt, autoAnalyze: false);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MainControlForm.RunFileWorkflowAsync] {ex.Message}");
            if (!IsDisposed && !Disposing)
            {
                ShowUserNotice(
                    LocalizationService.IsEnglish
                        ? $"File analysis could not be started: {ex.Message}"
                        : $"Dosya analizi başlatılamadı: {ex.Message}",
                    ToolTipIcon.Error);
            }
        }
    }

    private void OpenResultPopup(
        AnalysisInput input,
        string? initialCustomPrompt = null,
        bool autoAnalyze = false,
        AnalysisMode? detectedMode = null,
        string? initialOcrText = null,
        string? initialOcrWarning = null)
    {
        if (!EnsureTabCapacityForNewTab())
        {
            ShowAndActivate();
            return;
        }

        var tabControl = new ResultPreviewControl(
            input,
            _geminiService,
            _settingsStore,
            _historyRepository,
            onHistoryChanged: () =>
            {
                if (!IsDisposed && !Disposing && IsHandleCreated)
                {
                    BeginInvoke(() =>
                    {
                        if (!IsDisposed && !Disposing)
                            _ = RefreshHistoryGridAsync();
                    });
                }
            },
            onOpenSettings: OpenSettingsDialog,
            initialCustomPrompt: initialCustomPrompt,
            autoAnalyze: autoAnalyze,
            detectedMode: detectedMode,
            initialOcrText: initialOcrText,
            initialOcrWarning: initialOcrWarning);

        AddAndActivateResultTab(tabControl);
        tabControl.StartInitialAnalysisIfNeeded();
    }

    private bool EnsureTabCapacityForNewTab()
    {
        if (_openTabs.Count < MaxDynamicTabs)
            return true;

        // Priority: recycle oldest idle, completed tab that has no unsaved drafts or table edits
        var candidate = _openTabs.FirstOrDefault(t =>
            !t.IsBusy &&
            t.HasCompletedOutput &&
            !t.HasUnsavedDraftOrEdits);

        if (candidate is not null)
        {
            CloseTab(candidate.TabId, trimMemory: false);
            return true;
        }

        ShowUserNotice(LocalizationService.T("TabLimitReachedNotice"), ToolTipIcon.Warning);
        return false;
    }

    private void AddAndActivateResultTab(ResultPreviewControl tabControl)
    {
        tabControl.Dock = DockStyle.Fill;
        tabControl.Visible = false;
        tabControl.ApplyExternalTheme();
        tabControl.TabMetadataChanged += OnResultTabMetadataChanged;
        tabControl.CloseRequested += id => CloseTab(id, trimMemory: true);

        _openTabs.Add(tabControl);
        _tabContentHost.Controls.Add(tabControl);

        _tabStrip.AddTab(new BrowserTabItem
        {
            Id = tabControl.TabId,
            Title = tabControl.TabTitle,
            TooltipText = tabControl.TabTooltip,
            IsPinned = false,
            Status = tabControl.TabStatus,
            Tag = tabControl
        }, activate: true);

        ActivateTab(tabControl.TabId);
        ShowAndActivate();
    }

    private void OnResultTabMetadataChanged(string tabId, string title, string tooltip, TabStatusIndicator status)
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing)
                    _tabStrip.UpdateTab(tabId, title, tooltip, status);
            });
            return;
        }

        _tabStrip.UpdateTab(tabId, title, tooltip, status);
    }

    private void ActivateTab(string tabId)
    {
        if (IsDisposed || Disposing) return;

        var previous = _openTabs.FirstOrDefault(t => t.TabId == _activeTabId);
        _activeTabId = tabId;
        CursorTrailManager.ResetTrail();

        _tabContentHost.SuspendLayout();
        try
        {
            previous?.OnTabDeactivated();

            var showControlPanel = tabId == ControlPanelTabId;
            _dashboardRoot.Visible = showControlPanel;

            ResultPreviewControl? nextActive = null;
            foreach (var tab in _openTabs)
            {
                var isTarget = !showControlPanel && tab.TabId == tabId;
                tab.Visible = isTarget;
                if (isTarget)
                {
                    nextActive = tab;
                    tab.BringToFront();
                }
            }

            if (showControlPanel)
            {
                _dashboardRoot.BringToFront();
                UpdateResponsiveWrapWidths();
            }
            else
            {
                nextActive?.OnTabActivated();
            }

            _tabStrip.SetActiveTab(tabId);
        }
        finally
        {
            _tabContentHost.ResumeLayout(true);
        }
    }

    private void CloseTab(string tabId, bool trimMemory)
    {
        if (tabId == ControlPanelTabId || IsDisposed || Disposing)
            return;

        var tab = _openTabs.FirstOrDefault(t => t.TabId == tabId);
        if (tab is null)
            return;

        _openTabs.Remove(tab);
        tab.TabMetadataChanged -= OnResultTabMetadataChanged;
        _tabContentHost.Controls.Remove(tab);
        tab.Dispose();

        _tabStrip.RemoveTab(tabId);
        var nextId = _tabStrip.ActiveTabId ?? ControlPanelTabId;
        ActivateTab(nextId);

        if (trimMemory)
            MemoryTrimHelper.TrimBackgroundWorkingSet();
    }

    private void ShowNewTabQuickMenu(Point screenAnchor)
    {
        if (IsDisposed || Disposing) return;

        var menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            Font = UiTheme.BodyMd,
            BackColor = UiTheme.CardSurface,
            ForeColor = UiTheme.TextPrimary
        };

        menu.Items.Add(LocalizationService.T("TraySnip"), null, async (_, _) => await RunSnipWorkflowAsync());
        menu.Items.Add(LocalizationService.T("VoiceDirectCommandMenu"), null, async (_, _) => await TogglePanelVoiceCommandAsync());
        menu.Items.Add(LocalizationService.T("SnipSpeakBtn"), null, async (_, _) => await RunSnipWorkflowAsync(startVoiceImmediately: true));
        menu.Items.Add(LocalizationService.T("TrayClip"), null, (_, _) => RunClipboardWorkflow());
        menu.Items.Add(LocalizationService.T("TrayFile"), null, async (_, _) => await RunFileWorkflowAsync(null));
        menu.Closed += (_, _) =>
        {
            if (!IsDisposed && !Disposing && IsHandleCreated)
                BeginInvoke(menu.Dispose);
            else
                menu.Dispose();
        };

        menu.Show(screenAnchor);
    }

    private void OpenSettingsDialog() => OpenSettingsDialogAtTab(0);

    private void OpenSettingsDialogAtTab(int initialTabIndex)
    {
        using var dialog = new SettingsDialog(
            _settingsStore,
            _geminiService,
            onSettingsChanged: () =>
            {
                RefreshContextMenuStatus();
                SyncFloatingWidgetFromSettings();
                SyncClipboardWatcherFromSettings();
                ApplyLocalization();
            },
            initialTabIndex: initialTabIndex,
            historyRepository: _historyRepository);

        dialog.ShowDialog(Visible ? this : null);
        RefreshCloudPanelState();
        UpdateSidebarSummary();
    }

    private void InitializeFloatingWidget()
    {
        _floatingWidget = new FloatingWidgetForm(
            _settingsStore,
            onSnip: () => _ = RunSnipWorkflowAsync(),
            onClipboard: () => RunClipboardWorkflow(),
            onOpenControlPanel: ShowAndActivate,
            onOpenSettings: OpenSettingsDialog,
            onHideRequested: () => SetFloatingWidgetVisible(false),
            onFileDropped: file => _ = RunFileWorkflowAsync(file),
            onClipboardMonitorToggled: enabled => _clipboardWatcher.SetEnabled(enabled),
            onSnipAndSpeak: () => _ = RunSnipWorkflowAsync(startVoiceImmediately: true),
            onVoiceCommand: () => _ = TogglePanelVoiceCommandAsync(),
            onVoiceCancel: StopAllActiveVoiceRecordings);

        SyncFloatingWidgetFromSettings();
    }

    private void InitializeClipboardWatcher()
    {
        _clipboardWatcher.MeaningfulClipboardChanged += () =>
        {
            if (IsDisposed) return;
            if (_floatingWidget is { IsDisposed: false, Visible: true })
            {
                _floatingWidget.ShowClipboardSuggestionToast();
            }
            else
            {
                _trayIcon.ShowBalloonTip(
                    5000,
                    LocalizationService.T("AppTitle"),
                    LocalizationService.T("ClipboardToastText"),
                    ToolTipIcon.Info);
            }
        };
        SyncClipboardWatcherFromSettings();
    }

    private void SyncClipboardWatcherFromSettings()
    {
        var enabled = _settingsStore.Load().EnableSmartClipboardMonitor;
        _clipboardWatcher.SetEnabled(enabled);
        _floatingWidget?.SyncClipboardMonitorMenuState(enabled);
    }

    private void SetFloatingWidgetVisible(bool visible)
    {
        var settings = _settingsStore.Load();
        settings.ShowFloatingWidget = visible;
        _settingsStore.Save(settings);
        SyncFloatingWidgetFromSettings();
    }

    private void SyncFloatingWidgetFromSettings()
    {
        var settings = _settingsStore.Load();
        var show = settings.ShowFloatingWidget;

        if (_floatingWidget is { IsDisposed: false })
        {
            _floatingWidget.SetSheenEnabled(settings.EnableWidgetSheen);
            if (show && !_floatingWidget.Visible)
                _floatingWidget.Show();
            else if (!show && _floatingWidget.Visible)
                _floatingWidget.Hide();
        }

        _floatingToggleBtn.Text = show ? LocalizationService.T("HideWidgetShort") : LocalizationService.T("ShowWidgetShort");
        _floatingToggleBtn.Invalidate();

        if (_trayFloatingToggleItem is not null)
            _trayFloatingToggleItem.Text = show ? LocalizationService.T("HideWidgetFull") : LocalizationService.T("ShowWidgetFull");
    }

    private NotifyIcon CreateTrayIcon()
    {
        var icon = new NotifyIcon
        {
            Icon = AppIconGenerator.GetAppIcon(),
            Text = LocalizationService.T("AppTitle"),
            ContextMenuStrip = new ContextMenuStrip(),
            Visible = true
        };
        RebuildTrayMenu(icon.ContextMenuStrip);
        icon.DoubleClick += (_, _) => ShowAndActivate();
        return icon;
    }

    private void RebuildTrayMenu(ContextMenuStrip menu)
    {
        menu.Items.Clear();
        menu.Items.Add(LocalizationService.T("TraySnip"), null, async (_, _) => await RunSnipWorkflowAsync());
        menu.Items.Add(LocalizationService.T("VoiceDirectCommandMenu"), null, async (_, _) => await TogglePanelVoiceCommandAsync());
        menu.Items.Add(LocalizationService.T("SnipSpeakBtn"), null, async (_, _) => await RunSnipWorkflowAsync(startVoiceImmediately: true));
        menu.Items.Add(LocalizationService.T("TrayClip"), null, (_, _) => RunClipboardWorkflow());
        menu.Items.Add(LocalizationService.T("TrayFile"), null, async (_, _) => await RunFileWorkflowAsync(null));
        menu.Items.Add(new ToolStripSeparator());

        var showWidget = _settingsStore.Load().ShowFloatingWidget;
        _trayFloatingToggleItem = new ToolStripMenuItem(
            showWidget ? LocalizationService.T("HideWidgetFull") : LocalizationService.T("ShowWidgetFull"),
            null,
            (_, _) => SetFloatingWidgetVisible(!_settingsStore.Load().ShowFloatingWidget));
        menu.Items.Add(_trayFloatingToggleItem);

        menu.Items.Add(LocalizationService.T("TrayOpenPanel"), null, (_, _) => ShowAndActivate());
        menu.Items.Add(LocalizationService.T("TraySettings"), null, (_, _) => OpenSettingsDialog());
        menu.Items.Add(LocalizationService.T("TrayExit"), null, (_, _) => ExitApplication());
    }

    private void BuildLayout()
    {
        // 0. Chrome/Edge-Style Top Tab Strip (Pinned Control Panel + up to 8 dynamic analysis tabs + '+')
        _tabStrip.Dock = DockStyle.Top;
        _tabStrip.AddTab(new BrowserTabItem
        {
            Id = ControlPanelTabId,
            Title = LocalizationService.T("ControlPanelShort"),
            TooltipText = LocalizationService.T("MainWindowTitle"),
            IsPinned = true,
            Status = TabStatusIndicator.None
        }, activate: true);
        _tabStrip.TabSelected += ActivateTab;
        _tabStrip.TabCloseRequested += id => CloseTab(id, trimMemory: true);
        _tabStrip.NewTabButtonClicked += ShowNewTabQuickMenu;

        // 1. Tab Content Host (holds 2-column Kontrol Paneli dashboard + open ResultPreviewControl tabs)
        UiTheme.MarkSurface(_tabContentHost);
        _tabContentHost.Dock = DockStyle.Fill;

        // 2. Dashboard Root (Left Fixed 240px Sidebar + 1px Vertical Divider + Right Workspace)
        UiTheme.MarkSurface(_dashboardRoot);
        _dashboardRoot.Dock = DockStyle.Fill;

        var sidebar = BuildSidebarPanel();
        var sidebarDivider = new Panel
        {
            Dock = DockStyle.Left,
            Width = 1,
            Tag = "THEME_DIVIDER",
            BackColor = UiTheme.Border
        };

        var workspacePanel = UiTheme.MarkSurface(new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });
        CursorTrailManager.EnableDoubleBuffering(workspacePanel);

        var workspaceTopBar = BuildWorkspaceTopBar();

        // 3. Smooth Scrollable Workspace Body (DoubleBuffered + visible dot-grid & radial edge glow)
        _mainScrollPanel.Dock = DockStyle.Fill;
        _mainScrollPanel.AutoScroll = true;
        _mainScrollPanel.Padding = new Padding(24, 18, 24, 20);
        CursorTrailManager.EnableDoubleBuffering(_mainScrollPanel);
        UiTheme.ApplyScrollbarTheme(_mainScrollPanel);

        _historyCard = BuildHistoryCard();

        // Section 1: Overview (Quick Launch + 2x2 Analysis Modes + Recent History)
        _overviewViewPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        CursorTrailManager.EnableDoubleBuffering(_overviewViewPanel);
        _overviewViewPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _overviewViewPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _overviewViewPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _overviewViewPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _overviewViewPanel.Controls.Add(BuildQuickActionsCard(), 0, 0);
        _overviewViewPanel.Controls.Add(BuildModesSection(), 0, 1);
        _overviewViewPanel.Controls.Add(_historyCard, 0, 2);
        _scrollContentRoot = _overviewViewPanel;

        // Section 2: Prompt Templates
        _templatesViewPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            ColumnCount = 1,
            RowCount = 1,
            Visible = false,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        CursorTrailManager.EnableDoubleBuffering(_templatesViewPanel);
        _templatesViewPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _templatesViewPanel.Controls.Add(BuildCustomTemplatesBar(), 0, 0);

        // Section 3: Voice Commands
        _voiceViewPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            ColumnCount = 1,
            RowCount = 1,
            Visible = false,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        CursorTrailManager.EnableDoubleBuffering(_voiceViewPanel);
        _voiceViewPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _voiceViewPanel.Controls.Add(BuildVoiceCommandsCard(), 0, 0);

        // Section 4: Cloud & Web
        _cloudViewPanel = BuildCloudWebSection();

        _mainScrollPanel.Controls.Add(_cloudViewPanel);
        _mainScrollPanel.Controls.Add(_voiceViewPanel);
        _mainScrollPanel.Controls.Add(_templatesViewPanel);
        _mainScrollPanel.Controls.Add(_overviewViewPanel);

        // Dock order in workspacePanel: Fill first, then Top
        workspacePanel.Controls.Add(_mainScrollPanel);
        workspacePanel.Controls.Add(workspaceTopBar);

        // Dock order in _dashboardRoot: Fill first, then inner Left divider, then outer Left sidebar
        _dashboardRoot.Controls.Add(workspacePanel);
        _dashboardRoot.Controls.Add(sidebarDivider);
        _dashboardRoot.Controls.Add(sidebar);

        _tabContentHost.Controls.Add(_dashboardRoot);

        // Silent in-window toast bar (docked at bottom of window, hidden when idle)
        BuildSilentToastBar();

        // WinForms Dock order: Fill first, then Bottom (toast), then Top (tab strip)
        Controls.Add(_tabContentHost);
        Controls.Add(_silentToastBar);
        Controls.Add(_tabStrip);

        SelectDashboardSection(DashboardSection.Overview);
    }

    private void BuildSilentToastBar()
    {
        _silentToastBar.Dock = DockStyle.Bottom;
        _silentToastBar.Height = 40;
        _silentToastBar.Visible = false;
        _silentToastBar.Role = CardSurfaceRole.Card;
        _silentToastBar.CornerRadius = 8;
        _silentToastBar.Padding = new Padding(16, 4, 12, 4);
        _silentToastBar.Margin = new Padding(12, 0, 12, 6);

        var row = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        });
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _silentToastLabel.Dock = DockStyle.Fill;
        _silentToastLabel.Font = UiTheme.BodyMd;
        _silentToastLabel.AutoEllipsis = true;
        _silentToastLabel.TextAlign = ContentAlignment.MiddleLeft;
        _silentToastLabel.UseMnemonic = false;

        _silentToastCloseBtn.Text = "×";
        _silentToastCloseBtn.Variant = StitchButtonVariant.Secondary;
        _silentToastCloseBtn.Size = new Size(28, 28);
        _silentToastCloseBtn.Margin = new Padding(8, 2, 0, 2);
        _silentToastCloseBtn.Click += (_, _) =>
        {
            _silentToastTimer.Stop();
            _silentToastBar.Visible = false;
        };

        row.Controls.Add(_silentToastLabel, 0, 0);
        row.Controls.Add(_silentToastCloseBtn, 1, 0);
        _silentToastBar.Controls.Add(row);
    }

    private void BuildDropOverlay()
    {
        _dropOverlayPanel.Visible = false;
        _dropOverlayPanel.Dock = DockStyle.Top;
        _dropOverlayPanel.Height = 52;
        _dropOverlayPanel.Padding = new Padding(12);
        _dropOverlayPanel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.Clear(UiTheme.Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(24f, 6f, _dropOverlayPanel.Width - 48f, _dropOverlayPanel.Height - 12f);
            using var path = UiTheme.CreateRoundedRectPath(rect, 10f);
            using var bg = new SolidBrush(UiTheme.PrimarySoft);
            using var pen = new Pen(UiTheme.Primary, 2f) { DashStyle = DashStyle.Dash };
            g.FillPath(bg, path);
            g.DrawPath(pen, path);

            TextRenderer.DrawText(
                g,
                LocalizationService.T("DropZoneBanner"),
                UiTheme.LabelLg,
                Rectangle.Round(rect),
                UiTheme.Primary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        };
        Controls.Add(_dropOverlayPanel);
        _dropOverlayPanel.BringToFront();
    }

    private void ConfigureDragDrop()
    {
        DragEnter += (_, e) =>
        {
            var file = ExtractFirstSupportedDropFile(e.Data);
            if (file is not null)
            {
                e.Effect = DragDropEffects.Copy;
                _dropOverlayPanel.Visible = true;
                _dropOverlayPanel.BringToFront();
                _dropOverlayPanel.Invalidate();
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        };

        DragLeave += (_, _) => _dropOverlayPanel.Visible = false;

        DragDrop += (_, e) =>
        {
            _dropOverlayPanel.Visible = false;
            var file = ExtractFirstSupportedDropFile(e.Data);
            if (file is not null)
                _ = RunFileWorkflowAsync(file);
        };
    }

    internal static string? ExtractFirstSupportedDropFile(IDataObject? data)
    {
        if (data is null || !data.GetDataPresent(DataFormats.FileDrop))
            return null;

        if (data.GetData(DataFormats.FileDrop) is not string[] files)
            return null;

        foreach (var f in files)
        {
            if (ScreenCaptureService.IsSupportedDropFile(f))
                return f;
        }

        return null;
    }

    private void UpdateResponsiveWrapWidths()
    {
        var viewportW = Math.Max(520, _mainScrollPanel.ClientSize.Width - 52);
        var cardContentW = Math.Max(320, viewportW - 36);
        var activeTemplateW = _activeTemplateRow.Visible ? Math.Min(300, _activeTemplateRow.PreferredSize.Width + 16) : 0;
        var quickAvail = Math.Max(260, viewportW - 44 - activeTemplateW);
        _quickSubLabel.MaximumSize = new Size(quickAvail, 0);
        _voiceCardSubLabel.MaximumSize = new Size(cardContentW, 0);
        _cloudWebCardDesc.MaximumSize = new Size(cardContentW, 0);
        _cloudSyncServerLabel.MaximumSize = new Size(cardContentW, 0);
        _cloudSyncAccountLabel.MaximumSize = new Size(cardContentW, 0);
        _voiceExamplesFlow.MaximumSize = new Size(cardContentW, 0);
        _templatesFlow.MaximumSize = new Size(cardContentW, 0);

        var cardInnerW = Math.Max(220, (viewportW - 16) / 2 - 32);
        foreach (var entry in _modeCards.Values)
        {
            entry.Body.MaximumSize = new Size(cardInnerW, 0);
            entry.Footer.MaximumSize = new Size(cardInnerW, 0);
        }

        // Keep History card comfortably sized on Overview without horizontal overflow
        if (_historyCard is not null && _overviewViewPanel is not null && _activeDashboardSection == DashboardSection.Overview && !IsDisposed)
        {
            var topCardsH = 0;
            for (var i = 0; i < 2 && i < _overviewViewPanel.Controls.Count; i++)
            {
                var c = _overviewViewPanel.Controls[i];
                topCardsH += c.Height + c.Margin.Vertical;
            }

            var dpiScale = Math.Max(1f, DeviceDpi / 96f);
            var footerH = _historyFooterBar is { IsDisposed: false }
                ? Math.Max((int)Math.Ceiling(48 * dpiScale), _historyFooterBar.PreferredSize.Height + _historyFooterBar.Margin.Vertical)
                : (int)Math.Ceiling(52 * dpiScale);
            var minHistoryH = Math.Max((int)Math.Ceiling(300 * dpiScale), (int)Math.Ceiling(240 * dpiScale) + footerH);
            var availableForHistory = _mainScrollPanel.ClientSize.Height - topCardsH - _mainScrollPanel.Padding.Vertical - 8;
            var targetHistoryH = Math.Max(minHistoryH, availableForHistory);
            if (Math.Abs(_historyCard.Height - targetHistoryH) > 4)
            {
                _historyCard.Height = targetHistoryH;
            }
        }
    }

    private Control BuildSidebarPanel()
    {
        UiTheme.MarkSidebar(_sidebarPanel);
        _sidebarPanel.Dock = DockStyle.Left;
        _sidebarPanel.Width = 240;
        _sidebarPanel.Padding = new Padding(14, 16, 14, 14);
        CursorTrailManager.EnableDoubleBuffering(_sidebarPanel);

        // Top: Brand logo + app title + Win11 status pill + active model
        var brandBox = UiTheme.MarkSidebar(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0),
            Padding = new Padding(0, 0, 0, 14)
        });
        brandBox.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var logoRow = UiTheme.MarkSidebar(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 8)
        });
        logoRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42f));
        logoRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        var logo = UiTheme.CreateAppLogoTile(34);
        logo.Anchor = AnchorStyles.Left;
        logo.Margin = new Padding(0);

        _headerTitleLabel.Font = UiTheme.TitleMd;
        _headerTitleLabel.AutoSize = true;
        _headerTitleLabel.MaximumSize = new Size(166, 0);
        _headerTitleLabel.Anchor = AnchorStyles.Left;
        _headerTitleLabel.UseMnemonic = false;
        _headerTitleLabel.Margin = new Padding(2, 0, 0, 0);

        logoRow.Controls.Add(logo, 0, 0);
        logoRow.Controls.Add(_headerTitleLabel, 1, 0);

        _headerMenuBadge.ShowDot = true;
        _headerMenuBadge.Margin = new Padding(0, 0, 0, 6);

        _headerSubtitleLabel.Font = UiTheme.MonoSm;
        _headerSubtitleLabel.AutoSize = true;
        _headerSubtitleLabel.MaximumSize = new Size(208, 0);
        _headerSubtitleLabel.Margin = new Padding(0, 0, 0, 2);
        UiTheme.MarkSecondary(_headerSubtitleLabel);

        brandBox.Controls.Add(logoRow, 0, 0);
        brandBox.Controls.Add(_headerMenuBadge, 0, 1);
        brandBox.Controls.Add(_headerSubtitleLabel, 0, 2);

        var topDivider = UiTheme.CreateHorizontalDivider();
        topDivider.Margin = new Padding(0, 0, 0, 12);

        // Middle: Vertical navigation buttons (Overview / Prompt Templates / Voice Commands)
        var navStack = UiTheme.MarkSidebar(new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(0, 12, 0, 12)
        });

        _navOverviewBtn.Dock = DockStyle.Top;
        _navOverviewBtn.Click += (_, _) => SelectDashboardSection(DashboardSection.Overview);

        _navTemplatesBtn.Dock = DockStyle.Top;
        _navTemplatesBtn.Click += (_, _) => SelectDashboardSection(DashboardSection.Templates);

        _navVoiceBtn.Dock = DockStyle.Top;
        _navVoiceBtn.Click += (_, _) => SelectDashboardSection(DashboardSection.Voice);

        _navCloudBtn.Dock = DockStyle.Top;
        _navCloudBtn.Click += (_, _) => SelectDashboardSection(DashboardSection.CloudWeb);

        navStack.Controls.Add(_navCloudBtn);
        navStack.Controls.Add(_navVoiceBtn);
        navStack.Controls.Add(_navTemplatesBtn);
        navStack.Controls.Add(_navOverviewBtn);

        // Bottom: Quick Overview Summary Card + Hide Widget / Settings buttons
        var bottomDock = UiTheme.MarkSidebar(new Panel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(0, 8, 0, 0)
        });

        var summaryCard = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 10,
            Padding = new Padding(12, 10, 12, 10),
            Margin = new Padding(0, 0, 0, 10)
        };

        var summaryGrid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 5,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });
        summaryGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        summaryGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _sidebarSummaryTitleLabel.Font = UiTheme.LabelSm;
        _sidebarSummaryTitleLabel.AutoSize = true;
        _sidebarSummaryTitleLabel.Margin = new Padding(0, 0, 0, 8);
        UiTheme.MarkSecondary(_sidebarSummaryTitleLabel);
        summaryGrid.Controls.Add(_sidebarSummaryTitleLabel, 0, 0);
        summaryGrid.SetColumnSpan(_sidebarSummaryTitleLabel, 2);

        static void StyleSummaryRow(Label keyLbl, Label valLbl)
        {
            keyLbl.Font = UiTheme.LabelSm;
            keyLbl.AutoSize = true;
            keyLbl.Margin = new Padding(0, 2, 6, 4);
            UiTheme.MarkSecondary(keyLbl);

            valLbl.Font = UiTheme.LabelSm;
            valLbl.AutoSize = true;
            valLbl.Anchor = AnchorStyles.Right;
            valLbl.Margin = new Padding(0, 2, 0, 4);
        }

        StyleSummaryRow(_sidebarTemplatesCountKey, _sidebarTemplatesCountVal);
        StyleSummaryRow(_sidebarHistoryCountKey, _sidebarHistoryCountVal);
        StyleSummaryRow(_sidebarModeKey, _sidebarModeVal);
        StyleSummaryRow(_sidebarCloudKey, _sidebarCloudVal);
        _sidebarCloudKey.Cursor = Cursors.Hand;
        _sidebarCloudVal.Cursor = Cursors.Hand;
        _sidebarCloudKey.Click += (_, _) => SelectDashboardSection(DashboardSection.CloudWeb);
        _sidebarCloudVal.Click += (_, _) => SelectDashboardSection(DashboardSection.CloudWeb);

        summaryGrid.Controls.Add(_sidebarTemplatesCountKey, 0, 1);
        summaryGrid.Controls.Add(_sidebarTemplatesCountVal, 1, 1);
        summaryGrid.Controls.Add(_sidebarHistoryCountKey, 0, 2);
        summaryGrid.Controls.Add(_sidebarHistoryCountVal, 1, 2);
        summaryGrid.Controls.Add(_sidebarModeKey, 0, 3);
        summaryGrid.Controls.Add(_sidebarModeVal, 1, 3);
        summaryGrid.Controls.Add(_sidebarCloudKey, 0, 4);
        summaryGrid.Controls.Add(_sidebarCloudVal, 1, 4);
        summaryCard.Controls.Add(summaryGrid);

        var actionsGap = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = Color.Transparent };

        _floatingToggleBtn.Variant = StitchButtonVariant.Secondary;
        _floatingToggleBtn.Dock = DockStyle.Top;
        _floatingToggleBtn.Height = 34;
        _floatingToggleBtn.CornerRadius = 8;
        _floatingToggleBtn.Margin = new Padding(0, 0, 0, 6);
        _floatingToggleBtn.Click += (_, _) => SetFloatingWidgetVisible(!_settingsStore.Load().ShowFloatingWidget);

        var btnSpacer = new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Color.Transparent };

        _settingsBtn.Variant = StitchButtonVariant.Secondary;
        _settingsBtn.Dock = DockStyle.Top;
        _settingsBtn.Height = 34;
        _settingsBtn.CornerRadius = 8;
        _settingsBtn.Margin = new Padding(0);
        _settingsBtn.Click += (_, _) => OpenSettingsDialog();

        bottomDock.Controls.Add(_settingsBtn);
        bottomDock.Controls.Add(btnSpacer);
        bottomDock.Controls.Add(_floatingToggleBtn);
        bottomDock.Controls.Add(actionsGap);
        bottomDock.Controls.Add(summaryCard);

        // WinForms Dock order inside sidebar: Bottom first, then inner Top nav, divider, outer Top brand
        _sidebarPanel.Controls.Add(bottomDock);
        _sidebarPanel.Controls.Add(navStack);
        _sidebarPanel.Controls.Add(topDivider);
        _sidebarPanel.Controls.Add(brandBox);

        return _sidebarPanel;
    }

    private Control BuildWorkspaceTopBar()
    {
        var wrapper = UiTheme.MarkSurface(new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        var row = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(24, 12, 24, 12),
            Margin = new Padding(0)
        });
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var leftStack = UiTheme.MarkSurface(new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Left,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 12, 0),
            Padding = new Padding(0)
        });

        _viewTitleLabel.Font = UiTheme.HeadlineLg;
        _viewTitleLabel.AutoSize = true;
        _viewTitleLabel.UseMnemonic = false;
        _viewTitleLabel.Margin = new Padding(0);

        _viewSubtitleLabel.Font = UiTheme.BodyMd;
        _viewSubtitleLabel.AutoSize = true;
        _viewSubtitleLabel.UseMnemonic = false;
        _viewSubtitleLabel.Margin = new Padding(0, 2, 0, 0);
        UiTheme.MarkSecondary(_viewSubtitleLabel);

        leftStack.Controls.Add(_viewTitleLabel, 0, 0);
        leftStack.Controls.Add(_viewSubtitleLabel, 0, 1);

        var rightControls = UiTheme.MarkSurface(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        _langSelectorBtn = new LanguageSelectorButton(_settingsStore)
        {
            Height = 36,
            Margin = new Padding(0, 0, 8, 0)
        };

        _themeSelectorBtn = new ThemeSelectorButton(_settingsStore)
        {
            Height = 36,
            Margin = new Padding(0)
        };

        rightControls.Controls.AddRange([_langSelectorBtn, _themeSelectorBtn]);

        row.Controls.Add(leftStack, 0, 0);
        row.Controls.Add(rightControls, 1, 0);

        var divider = UiTheme.CreateHorizontalDivider();
        wrapper.Controls.Add(divider);
        wrapper.Controls.Add(row);
        return wrapper;
    }

    private void SelectDashboardSection(DashboardSection section)
    {
        _activeDashboardSection = section;

        _navOverviewBtn.IsActive = section == DashboardSection.Overview;
        _navTemplatesBtn.IsActive = section == DashboardSection.Templates;
        _navVoiceBtn.IsActive = section == DashboardSection.Voice;
        _navCloudBtn.IsActive = section == DashboardSection.CloudWeb;

        _mainScrollPanel.SuspendLayout();
        try
        {
            if (_overviewViewPanel is not null) _overviewViewPanel.Visible = section == DashboardSection.Overview;
            if (_templatesViewPanel is not null) _templatesViewPanel.Visible = section == DashboardSection.Templates;
            if (_voiceViewPanel is not null) _voiceViewPanel.Visible = section == DashboardSection.Voice;
            if (_cloudViewPanel is not null) _cloudViewPanel.Visible = section == DashboardSection.CloudWeb;
            _mainScrollPanel.AutoScrollPosition = Point.Empty;
        }
        finally
        {
            _mainScrollPanel.ResumeLayout(true);
        }

        if (section == DashboardSection.CloudWeb)
            RefreshCloudPanelState();

        SyncWorkspaceViewHeaderTexts();
        UpdateResponsiveWrapWidths();
        _mainScrollPanel.Invalidate(true);
    }

    private void SyncWorkspaceViewHeaderTexts()
    {
        var isEn = LocalizationService.IsEnglish;
        (_viewTitleLabel.Text, _viewSubtitleLabel.Text) = _activeDashboardSection switch
        {
            DashboardSection.Templates => (
                isEn ? "Prompt Templates" : "Prompt Şablonları",
                isEn ? "Save and reuse your favorite custom instructions in one click." : "Sık kullandığınız özel analiz talimatlarını kaydedin ve tek tıkla seçin."
            ),
            DashboardSection.Voice => (
                isEn ? "Voice Commands" : "Sesli Komutlar",
                isEn ? "Trigger screen analysis or find local files directly with your microphone." : "Mikrofonla anında ekran analizi başlatın veya yerel dosyalarınızı bulun."
            ),
            DashboardSection.CloudWeb => (
                LocalizationService.T("NavCloudWeb"),
                LocalizationService.T("CloudWebViewSubtitle")
            ),
            _ => (
                isEn ? "Overview" : "Genel Bakış",
                isEn ? "Capture a screen region, clipboard, or file and pick your default analysis mode." : "Ekran bölgesi, pano veya dosya yakalayın; varsayılan analiz modunuzu seçin."
            )
        };
    }

    private void UpdateSidebarSummary()
    {
        var isEn = LocalizationService.IsEnglish;
        _sidebarSummaryTitleLabel.Text = isEn ? "QUICK OVERVIEW" : "HIZLI ÖZET";
        _sidebarTemplatesCountKey.Text = isEn ? "Templates" : "Şablonlar";
        _sidebarHistoryCountKey.Text = isEn ? "History" : "Geçmiş";
        _sidebarModeKey.Text = isEn ? "Mode" : "Aktif Mod";
        _sidebarCloudKey.Text = LocalizationService.T("CloudSummaryKey");

        var settings = _settingsStore.Load();
        var tplCount = settings.GetOrInitTemplates().Count;
        _sidebarTemplatesCountVal.Text = tplCount.ToString();
        _sidebarHistoryCountVal.Text = _cachedHistory.Count.ToString();
        _sidebarModeVal.Text = settings.DefaultMode switch
        {
            AnalysisMode.ErrorAndCodeDebugger => isEn ? "Code" : "Kod",
            AnalysisMode.TableAndChartExtractor => isEn ? "Table" : "Tablo",
            AnalysisMode.AcademicSummaryAndTranslation => isEn ? "Summary" : "Özet",
            _ => isEn ? "Q&A" : "Soru-Cevap"
        };

        var cloudConnected = _cloudSyncService.HasActiveSession(out _, out _);
        _sidebarCloudVal.Text = cloudConnected
            ? LocalizationService.T("CloudSummaryConnected")
            : LocalizationService.T("CloudSummaryNotConfigured");
        _sidebarCloudVal.ForeColor = cloudConnected ? UiTheme.Secondary : UiTheme.TextSecondary;
    }

    private TableLayoutPanel BuildCloudWebSection()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            ColumnCount = 1,
            RowCount = 2,
            Visible = false,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        CursorTrailManager.EnableDoubleBuffering(panel);
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // Card 1: Web Client
        var webCard = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 12,
            Padding = new Padding(16, 14, 16, 14),
            Margin = new Padding(0, 0, 0, 14)
        };

        var webGrid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });
        webGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _cloudWebCardTitle.Font = UiTheme.TitleMd;
        _cloudWebCardTitle.AutoSize = true;
        _cloudWebCardTitle.UseMnemonic = false;
        _cloudWebCardTitle.Margin = new Padding(0, 0, 0, 6);

        _cloudWebCardDesc.Font = UiTheme.BodyMd;
        _cloudWebCardDesc.AutoSize = true;
        _cloudWebCardDesc.UseMnemonic = false;
        _cloudWebCardDesc.Margin = new Padding(0, 0, 0, 12);
        UiTheme.MarkSecondary(_cloudWebCardDesc);

        _openWebClientBtn.Variant = StitchButtonVariant.Primary;
        _openWebClientBtn.Height = 36;
        _openWebClientBtn.CornerRadius = 8;
        _openWebClientBtn.Anchor = AnchorStyles.Left;
        _openWebClientBtn.Margin = new Padding(0);
        _openWebClientBtn.Click += (_, _) =>
        {
            try
            {
                using var _ = Process.Start(new ProcessStartInfo(LiveWebClientUrl) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowSilentToast(ex.Message, AppNoticeKind.Error);
            }
        };

        webGrid.Controls.Add(_cloudWebCardTitle, 0, 0);
        webGrid.Controls.Add(_cloudWebCardDesc, 0, 1);
        webGrid.Controls.Add(_openWebClientBtn, 0, 2);
        webCard.Controls.Add(webGrid);

        // Card 2: Cloud Synchronization
        var syncCard = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 12,
            Padding = new Padding(16, 14, 16, 14),
            Margin = new Padding(0)
        };

        var syncGrid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 4,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });
        syncGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        syncGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _cloudSyncCardTitle.Font = UiTheme.TitleMd;
        _cloudSyncCardTitle.AutoSize = true;
        _cloudSyncCardTitle.UseMnemonic = false;
        _cloudSyncCardTitle.Anchor = AnchorStyles.Left;
        _cloudSyncCardTitle.Margin = new Padding(0, 0, 0, 8);

        _cloudSyncStatusBadge.ShowDot = true;
        _cloudSyncStatusBadge.Anchor = AnchorStyles.Right;
        _cloudSyncStatusBadge.Margin = new Padding(8, 0, 0, 8);

        _cloudSyncServerLabel.Font = UiTheme.MonoSm;
        _cloudSyncServerLabel.AutoSize = true;
        _cloudSyncServerLabel.UseMnemonic = false;
        _cloudSyncServerLabel.Margin = new Padding(0, 0, 0, 4);
        UiTheme.MarkSecondary(_cloudSyncServerLabel);

        _cloudSyncAccountLabel.Font = UiTheme.BodyMd;
        _cloudSyncAccountLabel.AutoSize = true;
        _cloudSyncAccountLabel.UseMnemonic = false;
        _cloudSyncAccountLabel.Margin = new Padding(0, 0, 0, 12);
        UiTheme.MarkSecondary(_cloudSyncAccountLabel);

        var syncBtns = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Dock = DockStyle.Top,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        _cloudPushLatestBtn.Variant = StitchButtonVariant.Primary;
        _cloudPushLatestBtn.Height = 36;
        _cloudPushLatestBtn.CornerRadius = 8;
        _cloudPushLatestBtn.Margin = new Padding(0, 0, 8, 4);
        _cloudPushLatestBtn.Click += async (_, _) => await PushLatestFromCloudPanelAsync();

        _cloudManageSettingsBtn.Variant = StitchButtonVariant.Secondary;
        _cloudManageSettingsBtn.Height = 36;
        _cloudManageSettingsBtn.CornerRadius = 8;
        _cloudManageSettingsBtn.Margin = new Padding(0, 0, 0, 4);
        _cloudManageSettingsBtn.Click += (_, _) => OpenSettingsDialogAtTab(0);

        syncBtns.Controls.AddRange([_cloudPushLatestBtn, _cloudManageSettingsBtn]);

        syncGrid.Controls.Add(_cloudSyncCardTitle, 0, 0);
        syncGrid.Controls.Add(_cloudSyncStatusBadge, 1, 0);
        syncGrid.Controls.Add(_cloudSyncServerLabel, 0, 1);
        syncGrid.SetColumnSpan(_cloudSyncServerLabel, 2);
        syncGrid.Controls.Add(_cloudSyncAccountLabel, 0, 2);
        syncGrid.SetColumnSpan(_cloudSyncAccountLabel, 2);
        syncGrid.Controls.Add(syncBtns, 0, 3);
        syncGrid.SetColumnSpan(syncBtns, 2);
        syncCard.Controls.Add(syncGrid);

        panel.Controls.Add(webCard, 0, 0);
        panel.Controls.Add(syncCard, 0, 1);
        return panel;
    }

    private void RefreshCloudPanelState()
    {
        if (IsDisposed || Disposing) return;

        var settings = _settingsStore.Load();
        var baseUrl = string.IsNullOrWhiteSpace(settings.CloudApiBaseUrl)
            ? CloudSyncService.DefaultBaseUrl
            : settings.CloudApiBaseUrl;
        var signedIn = _cloudSyncService.HasActiveSession(out var email, out var roles);

        _cloudSyncServerLabel.Text = LocalizationService.IsEnglish
            ? $"Server: {baseUrl}"
            : $"Sunucu: {baseUrl}";

        if (signedIn && !string.IsNullOrWhiteSpace(email))
        {
            _cloudSyncStatusBadge.Text = LocalizationService.T("CloudStatusSignedIn");
            _cloudSyncStatusBadge.Variant = StitchBadgeVariant.Success;
            _cloudSyncAccountLabel.Text = LocalizationService.IsEnglish
                ? $"Signed in as {email} ({string.Join(", ", roles)})"
                : $"Aktif oturum: {email} ({string.Join(", ", roles)})";
        }
        else
        {
            _cloudSyncStatusBadge.Text = LocalizationService.T("CloudStatusNotConfiguredBadge");
            _cloudSyncStatusBadge.Variant = StitchBadgeVariant.Neutral;
            _cloudSyncAccountLabel.Text = LocalizationService.T("CloudOfflineHint");
        }

        _cloudPushLatestBtn.Enabled = signedIn;
    }

    private async Task PushLatestFromCloudPanelAsync()
    {
        if (IsDisposed || Disposing) return;

        var settings = _settingsStore.Load();
        var baseUrl = string.IsNullOrWhiteSpace(settings.CloudApiBaseUrl)
            ? CloudSyncService.DefaultBaseUrl
            : settings.CloudApiBaseUrl;

        _cloudPushLatestBtn.Enabled = false;
        try
        {
            var entries = await _historyRepository.GetAllAsync();
            var latest = entries.FirstOrDefault();
            if (latest is null)
            {
                ShowSilentToast(LocalizationService.T("CloudNoLocalHistory"), AppNoticeKind.Warning);
                return;
            }

            var result = await _cloudSyncService.PushHistoryEntryAsync(baseUrl, latest, _dashboardCloudCts.Token);
            if (IsDisposed || Disposing) return;

            if (result.Success && result.Data is not null)
                ShowSilentToast($"{LocalizationService.T("CloudPushSuccess")} ({result.Data.Title})", AppNoticeKind.Info);
            else
                ShowSilentToast(result.ErrorMessage ?? LocalizationService.T("CloudUnreachableError"), AppNoticeKind.Error);
        }
        catch (OperationCanceledException)
        {
            // Form closed during request.
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                RefreshCloudPanelState();
                UpdateSidebarSummary();
            }
        }
    }

    private Control BuildQuickActionsCard()
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 12,
            Padding = new Padding(16, 12, 16, 12),
            Margin = new Padding(0, 0, 0, 14)
        };

        var rootGrid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(0),
            ColumnCount = 1,
            RowCount = 2
        });
        rootGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rootGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Top Row: Title + description (left) | Active Template badge (right)
        rootGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Bottom Row: Right-aligned single-row action buttons

        // Top Row (2 columns)
        var topRow = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        });
        topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        topRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var leftText = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 12, 0)
        });
        leftText.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _quickTitleLabel.Font = UiTheme.HeadlineMd;
        _quickTitleLabel.AutoSize = true;
        _quickTitleLabel.UseMnemonic = false;
        _quickTitleLabel.Margin = new Padding(0);

        _quickSubLabel.Font = UiTheme.BodyMd;
        _quickSubLabel.AutoSize = true;
        _quickSubLabel.MaximumSize = new Size(640, 0);
        _quickSubLabel.Margin = new Padding(0, 4, 0, 0);
        UiTheme.MarkSecondary(_quickSubLabel);

        leftText.Controls.Add(_quickTitleLabel, 0, 0);
        leftText.Controls.Add(_quickSubLabel, 0, 1);

        // Top-right Active Template Badge (visible only when a custom template is selected)
        UiTheme.MarkCardBg(_activeTemplateRow);
        _activeTemplateRow.AutoSize = true;
        _activeTemplateRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _activeTemplateRow.WrapContents = false;
        _activeTemplateRow.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _activeTemplateRow.Margin = new Padding(8, 2, 0, 0);
        _activeTemplateRow.Padding = new Padding(0);
        _activeTemplateRow.Visible = false;

        _activeTemplateChip.IsSelected = true;
        _activeTemplateChip.ShowDot = true;
        _activeTemplateChip.Height = 30;
        _activeTemplateChip.CornerRadius = 8;
        _activeTemplateChip.Font = UiTheme.LabelSm;
        _activeTemplateChip.Margin = new Padding(0);
        _activeTemplateChip.CloseClicked += (_, _) => SetActiveTemplate(null);

        _activeTemplateRow.Controls.Add(_activeTemplateChip);

        topRow.Controls.Add(leftText, 0, 0);
        topRow.Controls.Add(_activeTemplateRow, 1, 0);

        // Bottom Row: Right-aligned single-row FlowLayoutPanel with equal 36px height buttons
        var btns = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0, 10, 0, 0),
            Padding = new Padding(0)
        });

        _fileQuickBtn.Variant = StitchButtonVariant.Secondary;
        _fileQuickBtn.Height = 36;
        _fileQuickBtn.Margin = new Padding(0, 0, 8, 0);
        _fileQuickBtn.Click += async (_, _) => await RunFileWorkflowAsync(null);

        _clipQuickBtn.Variant = StitchButtonVariant.Secondary;
        _clipQuickBtn.Height = 36;
        _clipQuickBtn.Margin = new Padding(0, 0, 8, 0);
        _clipQuickBtn.Click += (_, _) => RunClipboardWorkflow();

        _snipQuickBtn.Variant = StitchButtonVariant.Primary;
        _snipQuickBtn.Height = 36;
        _snipQuickBtn.Margin = new Padding(0);
        _snipQuickBtn.Click += async (_, _) => await RunSnipWorkflowAsync();

        btns.Controls.AddRange([_fileQuickBtn, _clipQuickBtn, _snipQuickBtn]);

        rootGrid.Controls.Add(topRow, 0, 0);
        rootGrid.Controls.Add(btns, 0, 1);
        card.Controls.Add(rootGrid);
        return card;
    }

    private Control BuildModesSection()
    {
        var section = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 12)
        };
        CursorTrailManager.EnableDoubleBuffering(section);
        section.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var headRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            ColumnCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        };
        CursorTrailManager.EnableDoubleBuffering(headRow);
        headRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _modesTitleLabel.Font = UiTheme.HeadlineMd;
        _modesTitleLabel.AutoSize = true;
        _modesTitleLabel.UseMnemonic = false;
        _modesTitleLabel.BackColor = Color.Transparent;

        _modesHintLabel.Font = UiTheme.LabelSm;
        _modesHintLabel.AutoSize = true;
        _modesHintLabel.Anchor = AnchorStyles.Right;
        _modesHintLabel.BackColor = Color.Transparent;
        UiTheme.MarkSecondary(_modesHintLabel);

        headRow.Controls.Add(_modesTitleLabel, 0, 0);
        headRow.Controls.Add(_modesHintLabel, 1, 0);

        _modesGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 296,
            MinimumSize = new Size(0, 296),
            BackColor = Color.Transparent,
            ColumnCount = 2,
            RowCount = 2
        };
        CursorTrailManager.EnableDoubleBuffering(_modesGrid);
        var grid = _modesGrid;
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        AnalysisMode[] modes =
        [
            AnalysisMode.ErrorAndCodeDebugger,
            AnalysisMode.TableAndChartExtractor,
            AnalysisMode.AcademicSummaryAndTranslation,
            AnalysisMode.FreeformQA
        ];

        for (var i = 0; i < modes.Length; i++)
        {
            var mode = modes[i];
            var margin = new Padding(i % 2 == 0 ? 0 : 6, 0, i % 2 == 0 ? 6 : 0, i < 2 ? 10 : 0);
            grid.Controls.Add(BuildInteractiveModeCard(mode, margin), i % 2, i / 2);
        }

        section.Controls.Add(headRow, 0, 0);
        section.Controls.Add(grid, 0, 1);
        return section;
    }

    private Control BuildInteractiveModeCard(AnalysisMode mode, Padding margin)
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(0, 96),
            Role = CardSurfaceRole.Card,
            CornerRadius = 12,
            InteractiveHover = true,
            Cursor = Cursors.Hand,
            Padding = new Padding(14, 10, 14, 10),
            Margin = margin
        };

        var cardLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        cardLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cardLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Row 0: Title + Default badge
        cardLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Row 1: Wrapping description
        cardLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Row 2: Output footer

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 6)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40f));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var modeIcon = new ModeIconBadge(mode)
        {
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 8, 0)
        };
        header.Controls.Add(modeIcon, 0, 0);

        var title = new Label
        {
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Anchor = AnchorStyles.Left,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        header.Controls.Add(title, 1, 0);

        var badge = new PillBadge { Variant = StitchBadgeVariant.Primary, Visible = false, Anchor = AnchorStyles.Right, Margin = new Padding(6, 0, 0, 0) };
        header.Controls.Add(badge, 2, 0);

        var body = UiTheme.MarkSecondary(new Label
        {
            Font = UiTheme.BodyMd,
            AutoSize = true,
            UseMnemonic = false,
            MaximumSize = new Size(420, 0),
            Anchor = AnchorStyles.Top | AnchorStyles.Left,
            Margin = new Padding(0, 2, 0, 4),
            BackColor = Color.Transparent
        });

        var footer = UiTheme.MarkSecondary(new Label
        {
            Font = UiTheme.LabelSm,
            AutoSize = true,
            UseMnemonic = false,
            MaximumSize = new Size(420, 0),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
            Margin = new Padding(0, 2, 0, 0),
            BackColor = Color.Transparent
        });

        cardLayout.Controls.Add(header, 0, 0);
        cardLayout.Controls.Add(body, 0, 1);
        cardLayout.Controls.Add(footer, 0, 2);
        card.Controls.Add(cardLayout);

        void OnSelect(object? s, EventArgs e)
        {
            var settings = _settingsStore.Load();
            settings.DefaultMode = mode;
            _settingsStore.Save(settings);
            HighlightDefaultModeCard(mode);
        }

        void BindHoverAndClick(Control ctrl)
        {
            ctrl.Click += OnSelect;
            ctrl.MouseEnter += (_, _) => card.SetInteractiveHovered(true);
            ctrl.MouseLeave += (_, _) => card.SetInteractiveHovered(false);
            foreach (Control child in ctrl.Controls)
                BindHoverAndClick(child);
        }

        BindHoverAndClick(card);
        _modeCards[mode] = (card, title, body, footer, badge);
        return card;
    }

    private Control BuildCustomTemplatesBar()
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 10,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 0, 12)
        };

        var row = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 2
        });
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _templatesTitleLabel.Font = UiTheme.TitleMd;
        _templatesTitleLabel.AutoSize = true;
        _templatesTitleLabel.UseMnemonic = false;
        _templatesTitleLabel.Anchor = AnchorStyles.Left;

        _addTemplateBtn.Variant = StitchButtonVariant.Secondary;
        _addTemplateBtn.Font = UiTheme.LabelSm;
        _addTemplateBtn.Height = 28;
        _addTemplateBtn.CornerRadius = 8;
        _addTemplateBtn.Anchor = AnchorStyles.Right;
        _addTemplateBtn.Click += (_, _) => OpenAddTemplateDialog();

        _templatesFlow.Dock = DockStyle.Top;
        _templatesFlow.AutoSize = true;
        _templatesFlow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _templatesFlow.WrapContents = true;
        _templatesFlow.Margin = new Padding(0, 6, 0, 0);
        _templatesFlow.Padding = new Padding(0);
        UiTheme.MarkCardBg(_templatesFlow);

        row.Controls.Add(_templatesTitleLabel, 0, 0);
        row.Controls.Add(_addTemplateBtn, 1, 0);
        row.Controls.Add(_templatesFlow, 0, 1);
        row.SetColumnSpan(_templatesFlow, 2);

        card.Controls.Add(row);
        return card;
    }

    private void RebuildCustomTemplateChips()
    {
        _templatesFlow.SuspendLayout();
        try
        {
            _templateChipButtons.Clear();
            while (_templatesFlow.Controls.Count > 0)
            {
                var c = _templatesFlow.Controls[0];
                _templatesFlow.Controls.RemoveAt(0);
                c.Dispose();
            }

            var templates = _settingsStore.Load().GetOrInitTemplates();
            if (_activeTemplate is not null && !templates.Any(t => t.Id.Equals(_activeTemplate.Id, StringComparison.OrdinalIgnoreCase)))
                _activeTemplate = null;

            foreach (var tpl in templates)
            {
                var capturedTpl = tpl;
                var isSelected = _activeTemplate is not null &&
                    _activeTemplate.Id.Equals(capturedTpl.Id, StringComparison.OrdinalIgnoreCase);

                var chip = new ClosableChipButton
                {
                    Text = isSelected ? $"✓ {capturedTpl.Title}" : $"✨ {capturedTpl.Title}",
                    IsSelected = isSelected,
                    ShowDot = false,
                    Font = UiTheme.LabelSm,
                    Height = 30,
                    CornerRadius = 8,
                    Tag = capturedTpl.Title,
                    Margin = new Padding(0, 0, 8, 4)
                };
                chip.SizeToContent();
                chip.ChipClicked += (_, _) => ToggleActiveTemplate(capturedTpl);
                chip.CloseClicked += (_, _) => DeleteCustomTemplate(capturedTpl.Id);
                _templateChipButtons[capturedTpl.Id] = chip;
                _templatesFlow.Controls.Add(chip);
            }

            SyncActiveTemplateBadge();
            UpdateSidebarSummary();
        }
        finally
        {
            _templatesFlow.ResumeLayout();
        }
    }

    private void ToggleActiveTemplate(CustomPromptTemplate template)
    {
        var alreadySelected = _activeTemplate is not null &&
            _activeTemplate.Id.Equals(template.Id, StringComparison.OrdinalIgnoreCase);
        SetActiveTemplate(alreadySelected ? null : template);
    }

    private void SetActiveTemplate(CustomPromptTemplate? template)
    {
        _activeTemplate = template;

        foreach (var (id, chip) in _templateChipButtons)
        {
            var isSelected = _activeTemplate is not null &&
                id.Equals(_activeTemplate.Id, StringComparison.OrdinalIgnoreCase);
            var rawTitle = chip.Tag as string ?? chip.Text.TrimStart('✨', '✓', ' ');
            chip.Text = isSelected ? $"✓ {rawTitle}" : $"✨ {rawTitle}";
            chip.IsSelected = isSelected;
            chip.Invalidate();
        }

        SyncActiveTemplateBadge();
        UpdateResponsiveWrapWidths();
    }

    private void SyncActiveTemplateBadge()
    {
        if (_activeTemplate is null)
        {
            _activeTemplateRow.Visible = false;
            return;
        }

        _activeTemplateChip.Text = $"{LocalizationService.T("ActiveTemplatePrefix")} {_activeTemplate.Title}";
        _activeTemplateChip.SizeToContent(96, 360);
        _activeTemplateRow.Visible = true;
        _activeTemplateChip.Invalidate();
    }

    private void DeleteCustomTemplate(string templateId)
    {
        var settings = _settingsStore.Load();
        var list = settings.GetOrInitTemplates();
        list.RemoveAll(t => t.Id.Equals(templateId, StringComparison.OrdinalIgnoreCase));
        settings.CustomTemplates = list;
        _settingsStore.Save(settings);
        if (_activeTemplate is not null && _activeTemplate.Id.Equals(templateId, StringComparison.OrdinalIgnoreCase))
            _activeTemplate = null;
        RebuildCustomTemplateChips();
    }

    private static (string Title, string Prompt)[] GetSuggestedTemplates() => LocalizationService.IsEnglish
        ?
        [
            ("SQL Query & Schema Design", "Design an optimized SQL query and normalized table schema (with indexes and primary/foreign keys) for this content, and briefly explain performance trade-offs."),
            ("Debug & Fix Error", "Diagnose the root cause of this error or stack trace, explain why it happens in plain terms, and provide a clean drop-in code fix."),
            ("Formal Email / Reply Draft", "Draft a polite, concise, and professional email reply based on this content with a clear subject line and actionable closing."),
            ("Extract Invoice / Receipt Items", "Extract every line item, quantity, unit price, tax, and total from this invoice or receipt in a structured table format."),
            ("Step-by-Step Algorithm & Math", "Solve this algorithm or math problem step by step, clearly showing intermediate steps, time/space complexity, and the final answer."),
            ("Code Review & Refactor", "Perform a thorough code review: list bugs, edge cases, security/performance risks, and provide a cleaner refactored version."),
            ("Meeting / Lecture Notes Summary", "Turn this content into structured meeting or lecture notes with key takeaways, definitions, action items, and review questions."),
            ("English Grammar & Fluency Polish", "Proofread this English text for grammar, clarity, and natural academic/professional tone, then list the key improvements made.")
        ]
        :
        [
            ("SQL Sorgusu & Tablo Tasarımı", "Bu içerik için optimize edilmiş SQL sorgusu ve normalleştirilmiş tablo şeması (birincil/yabancı anahtarlar ve indeks önerileriyle) tasarla ve kısaca açıkla."),
            ("Hata Ayıkla & Çözüm Üret", "Bu hata mesajının veya yığın izinin kök nedenini sade Türkçe ile açıkla, adım adım çözüm sun ve doğrudan kopyalanabilir düzeltilmiş kodu yaz."),
            ("Resmi E-posta / Yanıt Taslağı", "Bu içeriğe dayanarak nazik, net ve kurumsal üslupta bir konu başlığı ve resmi e-posta yanıt taslağı hazırla."),
            ("Fatura / Fiş Kalemlerini Çıkar", "Bu fatura veya fişteki tüm ürün/hizmet kalemlerini, adet, birim fiyat, KDV ve genel toplam bilgilerini düzenli tablo halinde çıkar."),
            ("Algoritma & Matematik Adım Adım Çöz", "Bu algoritma veya matematik sorusunu her ara adımı açıkça göstererek, karmaşıklık/formül açıklamasıyla birlikte adım adım çöz."),
            ("Kod İncelemesi (Code Review)", "Bu kodu kıdemli mühendis gözüyle incele: olası hataları, uç durumları, performans/güvenlik risklerini listele ve iyileştirilmiş sürümünü yaz."),
            ("Toplantı / Ders Notu Özeti", "Bu içeriği düzenli başlıklar, anahtar kavramlar, kararlar/aksiyon maddeleri ve kısa özet notları halinde yapılandır."),
            ("İngilizce Dilbilgisi & Akıcılık Düzelt", "Bu İngilizce metnin dilbilgisi, noktalama ve akıcılık hatalarını doğal ve profesyonel tonda düzelt; yapılan temel düzeltmeleri kısaca maddeler halinde belirt.")
        ];

    private void OpenAddTemplateDialog()
    {
        using var dlg = new Form
        {
            Text = LocalizationService.T("TemplateDialogTitle"),
            AutoScaleMode = AutoScaleMode.Dpi,
            Size = new Size(580, 520),
            MinimumSize = new Size(540, 480),
            FormBorderStyle = FormBorderStyle.Sizable,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            Icon = AppIconGenerator.GetAppIcon(),
            Font = UiTheme.BodyMd
        };

        var footer = UiTheme.MarkSurface(new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            Padding = new Padding(18, 10, 18, 12)
        });

        var saveBtn = new RoundedButton
        {
            Text = LocalizationService.T("TemplateSaveBtn"),
            Variant = StitchButtonVariant.Primary,
            Height = 34,
            Dock = DockStyle.Right
        };
        saveBtn.SizeToContent(130, 24);

        var cancelBtn = new RoundedButton
        {
            Text = LocalizationService.T("CancelBtn"),
            Variant = StitchButtonVariant.Secondary,
            Height = 34,
            Dock = DockStyle.Right
        };
        cancelBtn.SizeToContent(84, 20);
        cancelBtn.Click += (_, _) => { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };

        var spacer = UiTheme.MarkSurface(new Panel { Dock = DockStyle.Right, Width = 8 });
        footer.Controls.Add(cancelBtn);
        footer.Controls.Add(spacer);
        footer.Controls.Add(saveBtn);
        footer.Controls.Add(UiTheme.CreateHorizontalDivider());

        var body = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20, 14, 20, 10),
            ColumnCount = 1,
            RowCount = 5
        });
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // 0: Suggested Templates card
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // 1: Title label
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // 2: Title input
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // 3: Prompt label
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // 4: Prompt multiline input

        var titleInput = new RoundedInputPanel { Dock = DockStyle.Top, Height = 34, Margin = new Padding(0, 0, 0, 10) };
        var promptInput = new RoundedInputPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        promptInput.InnerTextBox.Multiline = true;
        promptInput.InnerTextBox.ScrollBars = ScrollBars.Vertical;
        UiTheme.ApplyScrollbarTheme(promptInput.InnerTextBox);

        // Suggested Templates Chip Card (8 TR/EN presets)
        var suggestCard = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 10,
            Padding = new Padding(12, 10, 12, 8),
            Margin = new Padding(0, 0, 0, 12)
        };

        var suggestLayout = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2
        });
        suggestLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        suggestLayout.Controls.Add(UiTheme.MarkAccentPrimary(new Label
        {
            Text = LocalizationService.T("SuggestedTemplatesHeader"),
            Font = UiTheme.LabelLg,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 8)
        }), 0, 0);

        var chipFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        foreach (var (sTitle, sPrompt) in GetSuggestedTemplates())
        {
            var capturedTitle = sTitle;
            var capturedPrompt = sPrompt;
            var chip = new RoundedButton
            {
                Text = capturedTitle,
                Variant = StitchButtonVariant.Secondary,
                Font = UiTheme.LabelSm,
                Height = 28,
                CornerRadius = 7,
                Margin = new Padding(0, 0, 6, 6)
            };
            chip.SizeToContent(96, 18);
            chip.Click += (_, _) =>
            {
                titleInput.InnerTextBox.Text = capturedTitle;
                promptInput.InnerTextBox.Text = capturedPrompt;
                promptInput.InnerTextBox.Focus();
                promptInput.InnerTextBox.SelectionStart = promptInput.InnerTextBox.TextLength;
            };
            chipFlow.Controls.Add(chip);
        }

        suggestLayout.Controls.Add(chipFlow, 0, 1);
        suggestCard.Controls.Add(suggestLayout);

        body.Controls.Add(suggestCard, 0, 0);
        body.Controls.Add(new Label { Text = LocalizationService.T("TemplateTitleLabel"), Font = UiTheme.LabelLg, AutoSize = true, Margin = new Padding(0, 0, 0, 4) }, 0, 1);
        body.Controls.Add(titleInput, 0, 2);
        body.Controls.Add(new Label { Text = LocalizationService.T("TemplatePromptLabel"), Font = UiTheme.LabelLg, AutoSize = true, Margin = new Padding(0, 0, 0, 4) }, 0, 3);
        body.Controls.Add(promptInput, 0, 4);

        saveBtn.Click += (_, _) =>
        {
            var title = titleInput.InnerTextBox.Text.Trim();
            var prompt = promptInput.InnerTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(prompt))
                return;

            var settings = _settingsStore.Load();
            var list = settings.GetOrInitTemplates();
            list.Add(new CustomPromptTemplate { Title = title, PromptText = prompt });
            settings.CustomTemplates = list;
            _settingsStore.Save(settings);
            dlg.DialogResult = DialogResult.OK;
            dlg.Close();
        };

        dlg.Controls.Add(body);
        dlg.Controls.Add(footer);
        UiTheme.ApplyTheme(dlg);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            RebuildCustomTemplateChips();
    }

    private Control BuildVoiceCommandsCard()
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 12,
            Padding = new Padding(16, 12, 16, 12),
            Margin = new Padding(0, 0, 0, 14)
        };

        var root = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(0),
            ColumnCount = 1,
            RowCount = 3
        });
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var headerRow = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 10)
        });
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var textStack = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 10)
        });
        textStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _voiceCardTitleLabel.Font = UiTheme.TitleMd;
        _voiceCardTitleLabel.AutoSize = true;
        _voiceCardTitleLabel.UseMnemonic = false;
        _voiceCardTitleLabel.Margin = new Padding(0);

        _voiceCardSubLabel.Font = UiTheme.BodyMd;
        _voiceCardSubLabel.AutoSize = true;
        _voiceCardSubLabel.UseMnemonic = false;
        _voiceCardSubLabel.Margin = new Padding(0, 4, 0, 0);
        UiTheme.MarkSecondary(_voiceCardSubLabel);

        textStack.Controls.Add(_voiceCardTitleLabel, 0, 0);
        textStack.Controls.Add(_voiceCardSubLabel, 0, 1);

        var actionsFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        _voiceTryMicBtn.Variant = StitchButtonVariant.Primary;
        _voiceTryMicBtn.AutoSize = true;
        _voiceTryMicBtn.Height = 34;
        _voiceTryMicBtn.MinimumSize = new Size(128, 34);
        _voiceTryMicBtn.Padding = new Padding(12, 0, 12, 0);
        _voiceTryMicBtn.Margin = new Padding(0, 0, 8, 4);
        _voiceTryMicBtn.Click += async (_, _) => await TogglePanelVoiceCommandAsync();

        _voiceAliasesBtn.Variant = StitchButtonVariant.Secondary;
        _voiceAliasesBtn.AutoSize = true;
        _voiceAliasesBtn.Height = 34;
        _voiceAliasesBtn.MinimumSize = new Size(136, 34);
        _voiceAliasesBtn.Padding = new Padding(12, 0, 12, 0);
        _voiceAliasesBtn.Margin = new Padding(0, 0, 0, 4);
        _voiceAliasesBtn.Click += (_, _) => OpenFolderShortcutsDialog();

        actionsFlow.Controls.AddRange([_voiceTryMicBtn, _voiceAliasesBtn]);
        headerRow.Controls.Add(textStack, 0, 0);
        headerRow.Controls.Add(actionsFlow, 0, 1);

        // Live audio level meter + status row (strictly hidden when idle -> 0% CPU)
        UiTheme.MarkCardBg(_voiceLiveRow);
        _voiceLiveRow.Dock = DockStyle.Top;
        _voiceLiveRow.AutoSize = true;
        _voiceLiveRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _voiceLiveRow.ColumnCount = 2;
        _voiceLiveRow.RowCount = 1;
        _voiceLiveRow.Margin = new Padding(0, 0, 0, 8);
        _voiceLiveRow.Visible = false;
        _voiceLiveRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140f));
        _voiceLiveRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        _voiceLevelBar.Dock = DockStyle.Fill;
        _voiceLevelBar.Height = 14;
        _voiceLevelBar.Margin = new Padding(0, 3, 12, 3);

        _voiceLiveStatusLabel.Dock = DockStyle.Fill;
        _voiceLiveStatusLabel.Font = UiTheme.MonoSm;
        _voiceLiveStatusLabel.AutoEllipsis = true;
        _voiceLiveStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _voiceLiveStatusLabel.UseMnemonic = false;
        _voiceLiveStatusLabel.Margin = new Padding(0);
        UiTheme.MarkSecondary(_voiceLiveStatusLabel);

        _voiceLiveRow.Controls.Add(_voiceLevelBar, 0, 0);
        _voiceLiveRow.Controls.Add(_voiceLiveStatusLabel, 1, 0);

        UiTheme.MarkCardBg(_voiceExamplesFlow);
        _voiceExamplesFlow.Dock = DockStyle.Top;
        _voiceExamplesFlow.AutoSize = true;
        _voiceExamplesFlow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _voiceExamplesFlow.WrapContents = true;
        _voiceExamplesFlow.Margin = new Padding(0, 2, 0, 0);
        _voiceExamplesFlow.Padding = new Padding(0, 0, 0, 4);

        for (var i = 0; i < _voiceExampleBadges.Length; i++)
        {
            var badge = _voiceExampleBadges[i];
            badge.Variant = StitchBadgeVariant.Neutral;
            badge.Margin = new Padding(0, 0, 8, 8);
            _voiceExamplesFlow.Controls.Add(badge);
        }

        root.Controls.Add(headerRow, 0, 0);
        root.Controls.Add(_voiceLiveRow, 0, 1);
        root.Controls.Add(_voiceExamplesFlow, 0, 2);
        card.Controls.Add(root);
        return card;
    }

    private Control BuildHistoryCard()
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            Height = 365,
            MinimumSize = new Size(0, 345),
            Role = CardSurfaceRole.Card,
            CornerRadius = 12,
            Padding = new Padding(18, 12, 18, 12),
            Margin = new Padding(0)
        };

        var layout = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });
        CursorTrailManager.EnableDoubleBuffering(card);
        CursorTrailManager.EnableDoubleBuffering(layout);
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Row 0: Header + Search
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Row 1: DataGridView
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // Row 2: Footer Action Buttons + Auto Limit

        var header = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 8)
        });
        CursorTrailManager.EnableDoubleBuffering(header);
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240f));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _historyTitleLabel.Font = UiTheme.HeadlineMd;
        _historyTitleLabel.AutoSize = true;
        _historyTitleLabel.UseMnemonic = false;
        _historyTitleLabel.Anchor = AnchorStyles.Left;
        header.Controls.Add(_historyTitleLabel, 0, 0);

        _historyCountLabel.Font = UiTheme.MonoSm;
        _historyCountLabel.AutoSize = true;
        _historyCountLabel.UseMnemonic = false;
        _historyCountLabel.Anchor = AnchorStyles.Left;
        _historyCountLabel.Margin = new Padding(12, 4, 8, 0);
        UiTheme.MarkSecondary(_historyCountLabel);
        header.Controls.Add(_historyCountLabel, 1, 0);

        _historySearchInput.Dock = DockStyle.Fill;
        _historySearchInput.Height = 30;
        _historySearchInput.Padding = new Padding(8, 5, 8, 4);
        _historySearchInput.Margin = new Padding(0);
        _historySearchInput.InnerTextBox.PlaceholderText = LocalizationService.T("HistorySearchPlaceholder");
        _historySearchInput.InnerTextBox.TextChanged += (_, _) => ApplyHistoryFilter();
        header.Controls.Add(_historySearchInput, 2, 0);

        var gridFrame = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(0, 140),
            Role = CardSurfaceRole.Card,
            CornerRadius = 8,
            Padding = new Padding(2),
            Margin = new Padding(0),
            BackColor = UiTheme.CardSurface
        };
        UiTheme.MarkCardBg(gridFrame);
        CursorTrailManager.EnableDoubleBuffering(gridFrame);

        _historyGrid.Dock = DockStyle.Fill;
        _historyGrid.MinimumSize = new Size(0, 136);
        _historyGrid.MultiSelect = false;
        _historyGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        CursorTrailManager.EnableDoubleBuffering(_historyGrid);
        UiTheme.StyleDataGridView(_historyGrid);
        _historyGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _historyGrid.ColumnHeadersHeight = 34;
        _historyGrid.RowTemplate.Height = 32;
        UiTheme.ApplyScrollbarTheme(_historyGrid);
        _historyGrid.CellDoubleClick += (_, _) => OpenSelectedHistoryEntry();
        _historyGrid.CellPainting += OnHistoryGridCellPainting;
        gridFrame.Controls.Add(_historyGrid);

        var footer = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Padding = new Padding(0),
            Margin = new Padding(0)
        });

        _openHistBtn.Variant = StitchButtonVariant.Primary;
        _openHistBtn.Height = 34;
        _openHistBtn.Margin = new Padding(0, 0, 8, 4);
        _openHistBtn.Click += (_, _) => OpenSelectedHistoryEntry();

        _refreshHistBtn.Variant = StitchButtonVariant.Secondary;
        _refreshHistBtn.Height = 34;
        _refreshHistBtn.Margin = new Padding(0, 0, 8, 4);
        _refreshHistBtn.Click += async (_, _) => await RefreshHistoryGridAsync();

        _deleteHistBtn.Variant = StitchButtonVariant.Secondary;
        _deleteHistBtn.Height = 34;
        _deleteHistBtn.Margin = new Padding(0, 0, 8, 4);
        _deleteHistBtn.Click += (_, _) => DeleteSelectedHistoryEntry();

        _clearHistBtn.Variant = StitchButtonVariant.Destructive;
        _clearHistBtn.Height = 34;
        _clearHistBtn.Margin = new Padding(0, 0, 0, 4);
        _clearHistBtn.Click += (_, _) =>
        {
            if (AppNoticeDialog.ShowConfirm(this, LocalizationService.T("ConfirmTitle"), LocalizationService.T("ClearHistoryConfirm"), AppNoticeKind.Warning))
            {
                _historyRepository.ClearAll();
                _ = RefreshHistoryGridAsync();
            }
        };

        footer.Controls.AddRange([_openHistBtn, _refreshHistBtn, _deleteHistBtn, _clearHistBtn]);

        var footerBar = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(0, 44),
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 8, 0, 0),
            Padding = new Padding(0)
        });
        footerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footerBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var limitFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Margin = new Padding(12, 2, 0, 0),
            Padding = new Padding(0)
        });

        _historyLimitLabel.Font = UiTheme.LabelSm;
        _historyLimitLabel.AutoSize = true;
        _historyLimitLabel.UseMnemonic = false;
        _historyLimitLabel.Margin = new Padding(0, 8, 6, 0);
        UiTheme.MarkSecondary(_historyLimitLabel);

        _historyLimitCombo.Width = 92;
        _historyLimitCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _historyLimitCombo.Font = UiTheme.BodyMd;
        _historyLimitCombo.Margin = new Padding(0, 2, 0, 0);
        _historyLimitCombo.SelectedIndexChanged += (_, _) => OnHistoryLimitSelectionChanged();

        limitFlow.Controls.AddRange([_historyLimitLabel, _historyLimitCombo]);
        footerBar.Controls.Add(footer, 0, 0);
        footerBar.Controls.Add(limitFlow, 1, 0);
        _historyFooterBar = footerBar;

        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(gridFrame, 0, 1);
        layout.Controls.Add(footerBar, 0, 2);
        card.Controls.Add(layout);
        return card;
    }

    private void OpenFolderShortcutsDialog()
    {
        using var dlg = new FolderShortcutsDialog(_settingsStore);
        dlg.ShowDialog(Visible ? this : null);
    }

    private void SyncHistoryLimitCombo()
    {
        _isSyncingHistoryLimit = true;
        try
        {
            var currentLimit = _settingsStore.Load().MaxHistoryEntries;
            _historyLimitLabel.Text = LocalizationService.T("HistoryLimitLabel");
            _historyLimitCombo.BeginUpdate();
            _historyLimitCombo.Items.Clear();
            var selectedIdx = 0;
            for (var i = 0; i < HistoryLimitValues.Length; i++)
            {
                var val = HistoryLimitValues[i];
                _historyLimitCombo.Items.Add(val == 0 ? LocalizationService.T("HistoryLimitOff") : val.ToString());
                if (val == currentLimit)
                    selectedIdx = i;
            }
            _historyLimitCombo.SelectedIndex = selectedIdx;
            _historyLimitCombo.EndUpdate();
        }
        finally
        {
            _isSyncingHistoryLimit = false;
        }
    }

    private void OnHistoryLimitSelectionChanged()
    {
        if (_isSyncingHistoryLimit || IsDisposed || Disposing)
            return;

        var idx = _historyLimitCombo.SelectedIndex;
        if (idx < 0 || idx >= HistoryLimitValues.Length)
            return;

        var newLimit = HistoryLimitValues[idx];
        var settings = _settingsStore.Load();
        if (newLimit == settings.MaxHistoryEntries)
            return;

        if (newLimit > 0 && _cachedHistory.Count > newLimit)
        {
            var toDelete = _cachedHistory.Count - newLimit;
            var msg = string.Format(LocalizationService.T("HistoryLimitConfirmBody"), toDelete, newLimit);
            if (!AppNoticeDialog.ShowConfirm(this, LocalizationService.T("HistoryLimitConfirmTitle"), msg, AppNoticeKind.Warning))
            {
                SyncHistoryLimitCombo();
                return;
            }
        }

        settings.MaxHistoryEntries = newLimit;
        _settingsStore.Save(settings);

        if (newLimit > 0)
            _historyRepository.PruneToLimit(newLimit);

        _ = RefreshHistoryGridAsync();
    }

    private void ApplyLocalization()
    {
        Text = LocalizationService.T("MainWindowTitle");
        _headerTitleLabel.Text = LocalizationService.T("AppTitle");
        _headerSubtitleLabel.Text = _settingsStore.Load().ModelName;

        var isEn = LocalizationService.IsEnglish;
        _navOverviewBtn.Text = isEn ? "Overview" : "Genel Bakış";
        _navTemplatesBtn.Text = isEn ? "Prompt Templates" : "Prompt Şablonları";
        _navVoiceBtn.Text = isEn ? "Voice Commands" : "Sesli Komutlar";
        _navCloudBtn.Text = LocalizationService.T("NavCloudWeb");

        _cloudWebCardTitle.Text = LocalizationService.T("CloudWebClientCardTitle");
        _cloudWebCardDesc.Text = LocalizationService.T("CloudWebClientCardDesc");
        _openWebClientBtn.Text = LocalizationService.T("OpenWebClientBtn");
        _openWebClientBtn.SizeToContent(168, 26);

        _cloudSyncCardTitle.Text = LocalizationService.T("CloudSyncPanelCardTitle");
        _cloudPushLatestBtn.Text = LocalizationService.T("CloudPushLatestBtn");
        _cloudPushLatestBtn.SizeToContent(196, 26);
        _cloudManageSettingsBtn.Text = LocalizationService.T("CloudManageSettingsBtn");
        _cloudManageSettingsBtn.SizeToContent(174, 24);
        RefreshCloudPanelState();

        SyncWorkspaceViewHeaderTexts();
        UpdateSidebarSummary();

        _settingsBtn.Text = LocalizationService.T("SettingsBtn");
        _settingsBtn.Invalidate();

        SyncThemeButtonText();
        RefreshContextMenuStatus();
        SyncFloatingWidgetFromSettings();

        _quickTitleLabel.Text = LocalizationService.T("QuickLaunchTitle");
        _quickSubLabel.Text = LocalizationService.T("QuickLaunchSub");

        _fileQuickBtn.Text = LocalizationService.T("SelectFile");
        _fileQuickBtn.SizeToContent(98, 22);
        _clipQuickBtn.Text = LocalizationService.T("AnalyzeClipboard");
        _clipQuickBtn.SizeToContent(156, 24);
        _snipQuickBtn.Text = LocalizationService.T("SelectScreenRegion");
        _snipQuickBtn.SizeToContent(156, 26);

        _modesTitleLabel.Text = LocalizationService.T("DefaultModesTitle");
        _modesHintLabel.Text = LocalizationService.T("DefaultModesHint");

        UpdateModeCardTexts(AnalysisMode.ErrorAndCodeDebugger, "Mode_Error_Name", "Mode_Error_Desc", "Mode_Error_Out");
        UpdateModeCardTexts(AnalysisMode.TableAndChartExtractor, "Mode_Table_Name", "Mode_Table_Desc", "Mode_Table_Out");
        UpdateModeCardTexts(AnalysisMode.AcademicSummaryAndTranslation, "Mode_Academic_Name", "Mode_Academic_Desc", "Mode_Academic_Out");
        UpdateModeCardTexts(AnalysisMode.FreeformQA, "Mode_QA_Name", "Mode_QA_Desc", "Mode_QA_Out");

        _templatesTitleLabel.Text = $"{LocalizationService.T("TemplatesTitle")}  ·  {LocalizationService.T("TemplatesHint")}";
        _addTemplateBtn.Text = LocalizationService.T("AddTemplateBtn");
        _addTemplateBtn.SizeToContent(116, 20);
        SyncActiveTemplateBadge();

        _voiceCardTitleLabel.Text = LocalizationService.T("VoiceCommandsCardTitle");
        _voiceCardSubLabel.Text = LocalizationService.T("VoiceCommandsCardSub");
        SyncPanelVoiceMicButtonText();
        _voiceAliasesBtn.Text = LocalizationService.T("VoiceAliasesBtn");
        _voiceAliasesBtn.SizeToContent(136, 28);
        string[] exKeys = ["VoiceEx1", "VoiceEx2", "VoiceEx3", "VoiceEx4", "VoiceEx5"];
        for (var i = 0; i < _voiceExampleBadges.Length && i < exKeys.Length; i++)
            _voiceExampleBadges[i].Text = LocalizationService.T(exKeys[i]);

        _historyTitleLabel.Text = LocalizationService.T("HistoryTitle");
        _historySearchInput.InnerTextBox.PlaceholderText = LocalizationService.T("HistorySearchPlaceholder");
        _historyCountLabel.Text = $"{_filteredHistory.Count} / {_cachedHistory.Count} {LocalizationService.T("HistoryCountSuffix")}";
        UpdateSidebarSummary();
        _openHistBtn.Text = LocalizationService.T("OpenSelected");
        _openHistBtn.SizeToContent(124, 22);
        _refreshHistBtn.Text = LocalizationService.T("Refresh");
        _refreshHistBtn.SizeToContent(80, 20);
        _deleteHistBtn.Text = LocalizationService.T("DeleteSelected");
        _deleteHistBtn.SizeToContent(118, 20);
        _clearHistBtn.Text = LocalizationService.T("ClearHistory");
        _clearHistBtn.SizeToContent(140, 22);
        SyncHistoryLimitCombo();

        if (_trayIcon.ContextMenuStrip is not null)
            RebuildTrayMenu(_trayIcon.ContextMenuStrip);
        _trayIcon.Text = LocalizationService.T("AppTitle");

        _tabStrip.UpdateTab(ControlPanelTabId, LocalizationService.T("ControlPanelShort"), LocalizationService.T("MainWindowTitle"));

        foreach (var tab in _openTabs)
            tab.ApplyExternalLocalization();

        UpdateResponsiveWrapWidths();
        _ = RefreshHistoryGridAsync();
        PerformLayout();
        Invalidate(true);
    }

    private void UpdateModeCardTexts(AnalysisMode mode, string nameKey, string descKey, string outKey)
    {
        if (!_modeCards.TryGetValue(mode, out var entry)) return;
        entry.Title.Text = LocalizationService.T(nameKey);
        entry.Body.Text = LocalizationService.T(descKey);
        entry.Footer.Text = LocalizationService.T(outKey);
        entry.DefaultBadge.Text = LocalizationService.T("DefaultBadge");
    }

    private void HighlightDefaultModeCard(AnalysisMode activeMode)
    {
        foreach (var (mode, entry) in _modeCards)
        {
            var selected = mode == activeMode;
            entry.Card.IsHighlighted = selected;
            entry.DefaultBadge.Visible = selected;
            entry.Card.Invalidate();
        }
        UpdateSidebarSummary();
    }

    private void RefreshContextMenuStatus()
    {
        var status = ContextMenuRegistrar.GetStatus();
        _headerMenuBadge.Text = status.ClassicMenuRegistered
            ? LocalizationService.T("Win11MenuActive")
            : LocalizationService.T("Win11MenuInactive");
        _headerMenuBadge.Variant = status.ClassicMenuRegistered ? StitchBadgeVariant.Success : StitchBadgeVariant.Warning;
    }

    private async Task RefreshHistoryGridAsync()
    {
        if (IsDisposed || Disposing) return;

        try
        {
            var entries = await _historyRepository.GetAllAsync();
            if (IsDisposed || Disposing) return;

            _cachedHistory = [.. entries];
            ApplyHistoryFilter();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MainControlForm.RefreshHistoryGridAsync] {ex.Message}");
            if (!IsDisposed && !Disposing)
            {
                ShowUserNotice(
                    LocalizationService.IsEnglish
                        ? $"History could not be refreshed: {ex.Message}"
                        : $"Geçmiş yenilenemedi: {ex.Message}",
                    ToolTipIcon.Warning);
            }
        }
    }

    private void ApplyHistoryFilter()
    {
        var query = _historySearchInput.InnerTextBox.Text.Trim();
        _filteredHistory = string.IsNullOrWhiteSpace(query)
            ? [.. _cachedHistory]
            : [.. _cachedHistory.Where(e =>
                e.SourceLabel.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.InputPreview.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                PromptTemplates.GetDisplayName(e.Mode).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.ResponseText.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.CustomPrompt.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.ContentHash.Contains(query, StringComparison.OrdinalIgnoreCase))];

        var maxLimit = _settingsStore.Load().MaxHistoryEntries;
        if (string.IsNullOrWhiteSpace(query))
        {
            _historyCountLabel.Text = maxLimit > 0
                ? $"{_cachedHistory.Count} / {maxLimit} {LocalizationService.T("HistoryCountSuffix")} · {LocalizationService.T("HistoryAutoSuffix")}"
                : $"{_cachedHistory.Count} {LocalizationService.T("HistoryCountSuffix")}";
        }
        else
        {
            _historyCountLabel.Text = $"{_filteredHistory.Count} / {_cachedHistory.Count} {LocalizationService.T("HistoryCountSuffix")}";
        UpdateSidebarSummary();
        }

        _historyGrid.SuspendLayout();
        try
        {
            _historyGrid.Columns.Clear();
            _historyGrid.Rows.Clear();

            var dpiScale = Math.Max(1f, DeviceDpi / 96f);
            var cellFont = _historyGrid.Font ?? UiTheme.BodyMd;
            var headerFont = _historyGrid.ColumnHeadersDefaultCellStyle.Font ?? UiTheme.LabelSm;

            var dateMinW = Math.Max(
                (int)Math.Ceiling(98 * dpiScale),
                TextRenderer.MeasureText($"{LocalizationService.T("HistoryToday")} 23:59", cellFont, Size.Empty, TextFormatFlags.NoPrefix).Width + 22);
            var sourceMinW = Math.Max(
                (int)Math.Ceiling(78 * dpiScale),
                TextRenderer.MeasureText(LocalizationService.T("SourceBadgeClipboard"), UiTheme.LabelSm, Size.Empty, TextFormatFlags.NoPrefix).Width + 30);
            var hashMinW = Math.Max(
                (int)Math.Ceiling(96 * dpiScale),
                Math.Max(
                    TextRenderer.MeasureText("SHA-256", headerFont, Size.Empty, TextFormatFlags.NoPrefix).Width,
                    TextRenderer.MeasureText("7d1f8666", cellFont, Size.Empty, TextFormatFlags.NoPrefix).Width) + 26);

            _historyGrid.RowHeadersVisible = false;
            _historyGrid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            _historyGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            var colDate = new DataGridViewTextBoxColumn
            {
                Name = "colDate",
                HeaderText = LocalizationService.T("ColDate"),
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = dateMinW,
                FillWeight = 12f
            };
            var colMode = new DataGridViewTextBoxColumn
            {
                Name = "colMode",
                HeaderText = LocalizationService.T("ColMode"),
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = (int)Math.Ceiling(130 * dpiScale),
                FillWeight = 28f
            };
            var colSource = new DataGridViewTextBoxColumn
            {
                Name = "colSource",
                HeaderText = LocalizationService.T("ColSource"),
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = sourceMinW,
                FillWeight = 11f
            };
            var colPreview = new DataGridViewTextBoxColumn
            {
                Name = "colPreview",
                HeaderText = LocalizationService.T("ColPreview"),
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = (int)Math.Ceiling(140 * dpiScale),
                FillWeight = 36f
            };
            var colHash = new DataGridViewTextBoxColumn
            {
                Name = "colHash",
                HeaderText = "SHA-256",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = hashMinW,
                FillWeight = 13f
            };

            _historyGrid.Columns.AddRange([colDate, colMode, colSource, colPreview, colHash]);

            foreach (var item in _filteredHistory)
            {
                var relDate = FormatRelativeHistoryDate(item.CreatedAt);
                var badgeText = FormatCompactSourceBadge(item.SourceLabel);
                var cleanSummary = CleanHistoryInputSummary(item.SourceLabel, item.InputPreview);

                var rowIndex = _historyGrid.Rows.Add(
                    relDate,
                    PromptTemplates.GetDisplayName(item.Mode),
                    badgeText,
                    cleanSummary,
                    item.ContentHash.Length >= 8 ? item.ContentHash[..8] : item.ContentHash);

                var row = _historyGrid.Rows[rowIndex];
                row.Cells[0].ToolTipText = item.CreatedAt.LocalDateTime.ToString("dd.MM.yyyy HH:mm:ss");
                row.Cells[2].ToolTipText = item.SourceLabel;
                if (!string.IsNullOrWhiteSpace(item.InputPreview))
                    row.Cells[3].ToolTipText = item.InputPreview;
            }
        }
        finally
        {
            _historyGrid.ResumeLayout();
            UiTheme.ApplyScrollbarTheme(_historyGrid);
        }
    }

    private static string FormatRelativeHistoryDate(DateTimeOffset createdAt)
    {
        var local = createdAt.LocalDateTime;
        var today = DateTime.Today;
        if (local.Date == today)
            return $"{LocalizationService.T("HistoryToday")} {local:HH:mm}";
        if (local.Date == today.AddDays(-1))
            return $"{LocalizationService.T("HistoryYesterday")} {local:HH:mm}";
        return local.ToString("dd.MM HH:mm");
    }

    private static string FormatCompactSourceBadge(string? sourceLabel)
    {
        var s = sourceLabel ?? string.Empty;
        if (s.Contains("PDF", StringComparison.OrdinalIgnoreCase))
            return LocalizationService.T("SourceBadgePdf");
        if (s.Contains("Ses", StringComparison.OrdinalIgnoreCase) || s.Contains("Voice", StringComparison.OrdinalIgnoreCase) || s.Contains("Söyle", StringComparison.OrdinalIgnoreCase))
            return LocalizationService.T("SourceBadgeVoice");
        if (s.Contains("Pano", StringComparison.OrdinalIgnoreCase) || s.Contains("Clipboard", StringComparison.OrdinalIgnoreCase))
            return LocalizationService.T("SourceBadgeClipboard");
        if (s.Contains("Ekran", StringComparison.OrdinalIgnoreCase) || s.Contains("Screen", StringComparison.OrdinalIgnoreCase) || s.Contains("Bölge", StringComparison.OrdinalIgnoreCase))
            return LocalizationService.T("SourceBadgeScreen");
        if (s.Contains("Görsel", StringComparison.OrdinalIgnoreCase) || s.Contains("Image", StringComparison.OrdinalIgnoreCase) || s.Contains(".png", StringComparison.OrdinalIgnoreCase) || s.Contains(".jpg", StringComparison.OrdinalIgnoreCase) || s.Contains(".webp", StringComparison.OrdinalIgnoreCase))
            return LocalizationService.T("SourceBadgeImage");
        return LocalizationService.T("SourceBadgeFile");
    }

    private static string CleanHistoryInputSummary(string? sourceLabel, string? inputPreview)
    {
        var raw = (inputPreview ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
        string[] redundantPrefixes =
        [
            "Ekran Bölgesi (",
            "Ekran Bölgesi -",
            "Ekran Bölgesi:",
            "Ekran Bölgesi",
            "Screen Region (",
            "Screen Region -",
            "Screen Region:",
            "Screen Region",
            "Pano Metni:",
            "Pano Görseli:",
            "Pano:",
            "Clipboard Text:",
            "Clipboard Image:",
            "Clipboard:"
        ];

        foreach (var prefix in redundantPrefixes)
        {
            if (raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                raw = raw[prefix.Length..].Trim();
                if (prefix.EndsWith('(') && raw.EndsWith(')'))
                    raw = raw[..^1].Trim();
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(raw) && !string.IsNullOrWhiteSpace(sourceLabel))
            raw = sourceLabel.Trim();

        return raw.Length > 120 ? raw[..117].TrimEnd() + "..." : raw;
    }

    private void OnHistoryGridCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.ColumnIndex >= _historyGrid.Columns.Count)
            return;
        if (_historyGrid.Columns[e.ColumnIndex].Name != "colSource")
            return;

        e.PaintBackground(e.CellBounds, true);
        var text = e.FormattedValue?.ToString() ?? string.Empty;
        if (!string.IsNullOrEmpty(text))
        {
            var g = e.Graphics!;
            var prevSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var (bgCol, fgCol) = GetSourceBadgeColors(text);
            var pillW = Math.Min(e.CellBounds.Width - 10, Math.Max(54, TextRenderer.MeasureText(text, UiTheme.LabelSm).Width + 14));
            var pillH = 20;
            var pillX = e.CellBounds.Left + Math.Max(4, (e.CellBounds.Width - pillW) / 2);
            var pillY = e.CellBounds.Top + (e.CellBounds.Height - pillH) / 2;
            var pillRect = new RectangleF(pillX, pillY, pillW, pillH);

            using (var path = UiTheme.CreateRoundedRectPath(pillRect, pillH / 2f))
            using (var bgBrush = new SolidBrush(bgCol))
                g.FillPath(bgBrush, path);

            TextRenderer.DrawText(
                g,
                text,
                UiTheme.LabelSm,
                new Rectangle(pillX, pillY, pillW, pillH),
                fgCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            g.SmoothingMode = prevSmooth;
        }

        e.Paint(e.ClipBounds, DataGridViewPaintParts.Border);
        e.Handled = true;
    }

    private static (Color Bg, Color Fg) GetSourceBadgeColors(string badgeText)
    {
        if (badgeText.Equals("PDF", StringComparison.OrdinalIgnoreCase))
            return UiTheme.IsDarkMode ? (Color.FromArgb(60, 239, 68, 68), ColorTranslator.FromHtml("#FCA5A5")) : (ColorTranslator.FromHtml("#FEE2E2"), ColorTranslator.FromHtml("#B91C1C"));
        if (badgeText.Equals(LocalizationService.T("SourceBadgeVoice"), StringComparison.OrdinalIgnoreCase))
            return UiTheme.IsDarkMode ? (Color.FromArgb(60, 168, 85, 247), ColorTranslator.FromHtml("#D8B4FE")) : (ColorTranslator.FromHtml("#F3E8FF"), ColorTranslator.FromHtml("#7E22CE"));
        if (badgeText.Equals(LocalizationService.T("SourceBadgeClipboard"), StringComparison.OrdinalIgnoreCase))
            return UiTheme.IsDarkMode ? (Color.FromArgb(55, 20, 184, 166), ColorTranslator.FromHtml("#5EEAD4")) : (ColorTranslator.FromHtml("#CCFBF1"), ColorTranslator.FromHtml("#0F766E"));
        if (badgeText.Equals(LocalizationService.T("SourceBadgeImage"), StringComparison.OrdinalIgnoreCase))
            return UiTheme.IsDarkMode ? (Color.FromArgb(55, 245, 158, 11), ColorTranslator.FromHtml("#FCD34D")) : (ColorTranslator.FromHtml("#FEF3C7"), ColorTranslator.FromHtml("#B45309"));
        // Screen / File default cobalt-blue tint
        return UiTheme.IsDarkMode ? (Color.FromArgb(55, 59, 130, 246), ColorTranslator.FromHtml("#93C5FD")) : (ColorTranslator.FromHtml("#DBEAFE"), ColorTranslator.FromHtml("#1D4ED8"));
    }

    private void OpenSelectedHistoryEntry()
    {
        if (_historyGrid.CurrentRow is null) return;
        var index = _historyGrid.CurrentRow.Index;
        if (index < 0 || index >= _filteredHistory.Count) return;

        if (!EnsureTabCapacityForNewTab())
            return;

        var tabControl = new ResultPreviewControl(
            _filteredHistory[index],
            _geminiService,
            _settingsStore,
            _historyRepository,
            onOpenSettings: OpenSettingsDialog);

        AddAndActivateResultTab(tabControl);
    }

    private void DeleteSelectedHistoryEntry()
    {
        if (_historyGrid.CurrentRow is null) return;
        var index = _historyGrid.CurrentRow.Index;
        if (index < 0 || index >= _filteredHistory.Count) return;

        _historyRepository.DeleteById(_filteredHistory[index].Id);
        _ = RefreshHistoryGridAsync();
    }

    private void OnGlobalThemeChanged()
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing)
                    ApplyGlobalThemeToAllTabs();
            });
            return;
        }

        ApplyGlobalThemeToAllTabs();
    }

    private void ApplyGlobalThemeToAllTabs()
    {
        SuspendLayout();
        try
        {
            SyncThemeButtonText();
            _tabStrip.ApplyTheme();
            _mainScrollPanel.InvalidateAtmosphereCache();
            foreach (var tab in _openTabs)
                tab.ApplyExternalTheme();
        }
        finally
        {
            ResumeLayout(true);
        }
    }

    private void OnGlobalLanguageChanged()
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing)
                    ApplyGlobalLocalizationToAllTabs();
            });
            return;
        }

        ApplyGlobalLocalizationToAllTabs();
    }

    private void ApplyGlobalLocalizationToAllTabs()
    {
        SuspendLayout();
        try
        {
            ApplyLocalization();
        }
        finally
        {
            ResumeLayout(true);
        }
    }

    private void SyncThemeButtonText()
    {
        _themeSelectorBtn?.RefreshVisualState();
    }

    public void ShowAndActivate()
    {
        _allowShow = true;
        Show();
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Activate();
    }

    private void ShowSilentToast(string message, AppNoticeKind kind = AppNoticeKind.Info)
    {
        if (IsDisposed || Disposing) return;
        _silentToastTimer.Stop();
        _silentToastLabel.Text = message;
        _silentToastLabel.ForeColor = kind switch
        {
            AppNoticeKind.Error => UiTheme.Error,
            AppNoticeKind.Warning => UiTheme.OnWarningContainer,
            _ => UiTheme.TextPrimary
        };
        if (Visible)
        {
            _silentToastBar.Visible = true;
            _silentToastBar.BringToFront();
            _silentToastTimer.Start();
        }
    }

    private void ShowUserNotice(string message, ToolTipIcon icon)
    {
        var kind = icon switch
        {
            ToolTipIcon.Error => AppNoticeKind.Error,
            ToolTipIcon.Warning => AppNoticeKind.Warning,
            _ => AppNoticeKind.Info
        };
        ShowSilentToast(message, kind);
    }

    private void SyncPanelVoiceMicButtonText(int? elapsedSec = null)
    {
        if (_panelVoiceService.IsRecording)
        {
            var sec = elapsedSec ?? 0;
            _voiceTryMicBtn.Variant = StitchButtonVariant.Destructive;
            _voiceTryMicBtn.Text = string.Format(LocalizationService.T("VoicePanelListeningBtn"), sec / 60, sec % 60);
            _voiceTryMicBtn.SizeToContent(230, 28);
        }
        else
        {
            _voiceTryMicBtn.Variant = StitchButtonVariant.Primary;
            _voiceTryMicBtn.Text = LocalizationService.T("VoiceTryMicBtn");
            _voiceTryMicBtn.SizeToContent(132, 28);
        }
    }

    private void SetPanelVoiceLiveBanner(string text, bool showMeter, bool autoResetAfterDelay)
    {
        if (IsDisposed || Disposing) return;
        _panelVoiceResetTimer.Stop();
        _voiceLevelBar.Visible = showMeter;
        if (!showMeter)
            _voiceLevelBar.Level = 0f;
        _voiceLiveStatusLabel.Text = text;
        _voiceLiveRow.Visible = true;
        if (autoResetAfterDelay)
            _panelVoiceResetTimer.Start();
    }

    private void OnPanelVoiceMeterTick(object? sender, EventArgs e)
    {
        if (IsDisposed || Disposing || !_panelVoiceService.IsRecording)
        {
            _panelVoiceMeterTimer.Stop();
            if (!IsDisposed && !Disposing)
                _voiceLevelBar.Level = 0f;
            return;
        }

        if (_panelVoiceService.TryCopyEnvelopeSnapshot(_panelVoiceBins, out var rms))
            _voiceLevelBar.Level = rms;
    }

    private async Task TogglePanelVoiceCommandAsync()
    {
        if (IsDisposed || Disposing || _panelVoiceBusy)
            return;

        if (!_panelVoiceService.IsRecording)
        {
            StopAllActiveVoiceRecordings();
            var micSettings = _settingsStore.Load();
            var (started, error) = _panelVoiceService.StartRecording(
                autoStopOnSilence: micSettings.AutoStopOnSilence,
                deviceIndex: micSettings.PreferredMicDeviceIndex,
                micSensitivity: micSettings.MicSensitivity,
                silenceAutoSendSeconds: micSettings.SilenceAutoSendSeconds);
            if (!started)
            {
                var errMsg = error ?? LocalizationService.T("VoiceMicFailed");
                _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Error, errMsg, autoHideMs: 2800);
                SetPanelVoiceLiveBanner(errMsg, showMeter: false, autoResetAfterDelay: true);
                ShowSilentToast(errMsg, AppNoticeKind.Warning);
                return;
            }

            SyncPanelVoiceMicButtonText(0);
            SetPanelVoiceLiveBanner(LocalizationService.T("VoicePanelEscHint"), showMeter: true, autoResetAfterDelay: false);
            _panelVoiceMeterTimer.Start();
            _floatingWidget?.SetVoiceVisualState(
                WidgetVoiceVisualState.Listening,
                LocalizationService.T("VoiceBubbleListening"),
                _panelVoiceService);
            return;
        }

        await StopAndExecutePanelVoiceCommandAsync();
    }

    private void OnPanelVoiceSilenceAutoStop(bool hasSpeech)
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => OnPanelVoiceSilenceAutoStop(hasSpeech));
            return;
        }

        if (!_panelVoiceService.IsRecording)
            return;

        if (!hasSpeech)
        {
            _panelVoiceMeterTimer.Stop();
            _panelVoiceService.CancelRecording();
            SyncPanelVoiceMicButtonText();
            var msg = LocalizationService.T("VoiceNoSpeechDetected");
            _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Warning, msg, autoHideMs: 2500);
            SetPanelVoiceLiveBanner(msg, showMeter: false, autoResetAfterDelay: true);
            ShowSilentToast(msg, AppNoticeKind.Info);
            return;
        }

        _ = StopAndExecutePanelVoiceCommandAsync();
    }

    private void OnPanelVoiceRecordingTick(int elapsedSec, int maxSec)
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing && _panelVoiceService.IsRecording)
                {
                    SyncPanelVoiceMicButtonText(elapsedSec);
                    _floatingWidget?.SetVoiceVisualState(
                        WidgetVoiceVisualState.Listening,
                        $"{LocalizationService.T("VoiceBubbleListening")}  {elapsedSec / 60:00}:{elapsedSec % 60:00}",
                        _panelVoiceService);
                }
            });
            return;
        }

        if (_panelVoiceService.IsRecording)
        {
            SyncPanelVoiceMicButtonText(elapsedSec);
            _floatingWidget?.SetVoiceVisualState(
                WidgetVoiceVisualState.Listening,
                $"{LocalizationService.T("VoiceBubbleListening")}  {elapsedSec / 60:00}:{elapsedSec % 60:00}",
                _panelVoiceService);
        }
    }

    private void OnPanelVoiceMaxDurationReached()
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing && _panelVoiceService.IsRecording)
                    _ = StopAndExecutePanelVoiceCommandAsync();
            });
            return;
        }

        if (_panelVoiceService.IsRecording)
            _ = StopAndExecutePanelVoiceCommandAsync();
    }

    private async Task StopAndExecutePanelVoiceCommandAsync()
    {
        if (IsDisposed || Disposing || _panelVoiceBusy)
            return;

        _panelVoiceBusy = true;
        _panelVoiceMeterTimer.Stop();
        _voiceTryMicBtn.Enabled = false;
        SetPanelVoiceLiveBanner(LocalizationService.T("VoicePanelProcessing"), showMeter: false, autoResetAfterDelay: false);
        _floatingWidget?.SetVoiceVisualState(
            WidgetVoiceVisualState.Processing,
            LocalizationService.T("VoiceBubbleProcessing"));

        _panelVoiceCts?.Dispose();
        var cts = new CancellationTokenSource();
        _panelVoiceCts = cts;

        try
        {
            var outcome = await _panelVoiceService.StopAndTranscribeAsync(_geminiService, _settingsStore, cts.Token);
            if (IsDisposed || Disposing) return;

            SyncPanelVoiceMicButtonText();

            if (!outcome.Success || string.IsNullOrWhiteSpace(outcome.Transcript))
            {
                var notice = outcome.Notice ?? LocalizationService.T("VoiceTranscribeFailed");
                _floatingWidget?.SetVoiceVisualState(
                    outcome.IsWarning ? WidgetVoiceVisualState.Warning : WidgetVoiceVisualState.Idle,
                    notice,
                    autoHideMs: 2600);
                SetPanelVoiceLiveBanner(notice, showMeter: false, autoResetAfterDelay: true);
                ShowUserNotice(notice, outcome.IsWarning ? ToolTipIcon.Warning : ToolTipIcon.Info);
                return;
            }

            await ExecuteDirectVoiceTranscriptAsync(outcome.Transcript, cts.Token);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MainControlForm.StopAndExecutePanelVoiceCommandAsync] {ex.Message}");
            if (!IsDisposed && !Disposing)
            {
                var err = $"{LocalizationService.T("VoiceTranscribeFailed")} ({ex.Message})";
                _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Error, err, autoHideMs: 2800);
                SetPanelVoiceLiveBanner(err, showMeter: false, autoResetAfterDelay: true);
                ShowUserNotice(err, ToolTipIcon.Error);
            }
        }
        finally
        {
            _panelVoiceBusy = false;
            if (ReferenceEquals(_panelVoiceCts, cts))
            {
                _panelVoiceCts.Dispose();
                _panelVoiceCts = null;
            }
            if (!IsDisposed && !Disposing)
            {
                SyncPanelVoiceMicButtonText();
                _voiceTryMicBtn.Enabled = true;
            }
        }
    }

    private async Task ExecuteDirectVoiceTranscriptAsync(string transcript, CancellationToken cancellationToken)
    {
        var search = await SmartFileFinderService.ResolveAsync(transcript, _settingsStore, _historyRepository, cancellationToken);
        if (IsDisposed || Disposing) return;

        if (!search.IsFileOrHistoryIntent)
        {
            // Non-file visual command (e.g. "bu hatayı çöz") -> launch snip overlay with routed mode ready
            var defaultMode = _settingsStore.Load().DefaultMode;
            var voiceRoute = ContextRoutingService.RouteVoiceCommand(transcript, defaultMode);
            var modeLabel = PromptTemplates.GetDisplayName(voiceRoute.Mode);
            var hint = string.Format(LocalizationService.T("VoiceNeedsVisualHint"), modeLabel);
            _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Completed, hint, autoHideMs: 2400);
            SetPanelVoiceLiveBanner(hint, showMeter: false, autoResetAfterDelay: true);

            await RunSnipWorkflowAsync(
                initialCustomPrompt: voiceRoute.CustomPrompt,
                autoAnalyze: voiceRoute.AutoAnalyze,
                startVoiceImmediately: false,
                forcedMode: voiceRoute.Mode);
            return;
        }

        switch (search.Action)
        {
            case VoiceFileAction.OpenFolder when !string.IsNullOrWhiteSpace(search.TargetFolderPath):
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{search.TargetFolderPath}\"") { UseShellExecute = true });
                var folderMsg = string.Format(LocalizationService.T("VoiceFolderOpenedNotice"), Path.GetFileName(search.TargetFolderPath));
                _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Completed, folderMsg, autoHideMs: 2400);
                SetPanelVoiceLiveBanner(folderMsg, showMeter: false, autoResetAfterDelay: true);
                return;

            case VoiceFileAction.OpenHistoryEntry:
                if (search.MatchedHistoryEntry is null)
                {
                    var notFound = LocalizationService.T("VoiceFileNotFoundNotice");
                    _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Warning, notFound, autoHideMs: 2600);
                    SetPanelVoiceLiveBanner(notFound, showMeter: false, autoResetAfterDelay: true);
                    ShowUserNotice(notFound, ToolTipIcon.Warning);
                    return;
                }
                if (!EnsureTabCapacityForNewTab())
                    return;
                var histTab = new ResultPreviewControl(search.MatchedHistoryEntry, _geminiService, _settingsStore, _historyRepository, onOpenSettings: OpenSettingsDialog);
                AddAndActivateResultTab(histTab);
                var histMsg = string.Format(LocalizationService.T("VoiceHistoryOpenedNotice"), search.MatchedHistoryEntry.SourceLabel);
                _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Completed, histMsg, autoHideMs: 2400);
                SetPanelVoiceLiveBanner(histMsg, showMeter: false, autoResetAfterDelay: true);
                return;

            case VoiceFileAction.CompareInBasket:
                await OpenComparisonBasketFromCandidatesAsync(search);
                return;
        }

        if (search.Candidates.Count == 0)
        {
            var notFound = LocalizationService.T("VoiceFileNotFoundNotice");
            _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Warning, notFound, autoHideMs: 2600);
            SetPanelVoiceLiveBanner(notFound, showMeter: false, autoResetAfterDelay: true);
            ShowUserNotice(notFound, ToolTipIcon.Warning);
            return;
        }

        var chosen = search.Candidates[0];
        if (search.RequiresDisambiguation && search.Candidates.Count >= 2)
        {
            var pickMsg = LocalizationService.T("VoiceBubbleMultipleMatches");
            _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Warning, pickMsg, autoHideMs: 2800);
            SetPanelVoiceLiveBanner(pickMsg, showMeter: false, autoResetAfterDelay: true);

            using var picker = new VoiceFilePickerDialog(search.Candidates);
            if (picker.ShowDialog(Visible ? this : null) != DialogResult.OK || picker.SelectedCandidate is null)
                return;
            chosen = picker.SelectedCandidate;
        }

        if (search.Action == VoiceFileAction.RevealInFolder)
        {
            RevealFileInExplorer(chosen.FilePath);
            var revMsg = string.Format(LocalizationService.T("VoiceFileRevealedNotice"), chosen.DisplayName);
            _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Completed, revMsg, autoHideMs: 2400);
            SetPanelVoiceLiveBanner(revMsg, showMeter: false, autoResetAfterDelay: true);
            return;
        }

        if (search.Action == VoiceFileAction.OpenFile)
        {
            if (SmartFileFinderService.IsBlockedExecutable(chosen.FilePath))
            {
                RevealFileInExplorer(chosen.FilePath);
                var secMsg = string.Format(LocalizationService.T("VoiceExecBlockedNotice"), chosen.DisplayName);
                _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Warning, secMsg, autoHideMs: 3000);
                SetPanelVoiceLiveBanner(secMsg, showMeter: false, autoResetAfterDelay: true);
                AppNoticeDialog.ShowNotice(Visible ? this : null, LocalizationService.T("AppTitle"), secMsg, AppNoticeKind.Warning);
                return;
            }

            Process.Start(new ProcessStartInfo(chosen.FilePath) { UseShellExecute = true });
            var openMsg = string.Format(LocalizationService.T("VoiceFileOpenedNotice"), chosen.DisplayName);
            _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Completed, openMsg, autoHideMs: 2400);
            SetPanelVoiceLiveBanner(openMsg, showMeter: false, autoResetAfterDelay: true);
            return;
        }

        if (search.Action == VoiceFileAction.AnalyzeInTab)
        {
            var (input, error) = await ScreenCaptureService.LoadFileAsInputAsync(chosen.FilePath);
            if (IsDisposed || Disposing) return;
            if (input is null)
            {
                var errMsg = error ?? LocalizationService.T("VoiceFileNotFoundNotice");
                _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Warning, errMsg, autoHideMs: 2600);
                SetPanelVoiceLiveBanner(errMsg, showMeter: false, autoResetAfterDelay: true);
                ShowUserNotice(errMsg, ToolTipIcon.Warning);
                return;
            }

            var analyzeMsg = string.Format(LocalizationService.T("VoiceFileOpenedNotice"), chosen.DisplayName);
            _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Completed, analyzeMsg, autoHideMs: 2400);
            SetPanelVoiceLiveBanner(analyzeMsg, showMeter: false, autoResetAfterDelay: true);

            OpenResultPopup(
                input,
                initialCustomPrompt: search.CustomPrompt,
                autoAnalyze: true,
                detectedMode: search.RequestedAnalysisMode);
        }
    }

    private async Task OpenComparisonBasketFromCandidatesAsync(SmartFileSearchResult search)
    {
        if (search.Candidates.Count == 0)
        {
            var notFound = LocalizationService.T("VoiceFileNotFoundNotice");
            _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Warning, notFound, autoHideMs: 2600);
            SetPanelVoiceLiveBanner(notFound, showMeter: false, autoResetAfterDelay: true);
            ShowUserNotice(notFound, ToolTipIcon.Warning);
            return;
        }

        var loaded = new List<AnalysisInput>();
        foreach (var cand in search.Candidates.Take(GeminiService.MaxImagesPerRequest))
        {
            var (inp, _) = await ScreenCaptureService.LoadFileAsInputAsync(cand.FilePath);
            if (IsDisposed || Disposing) return;
            if (inp is { HasImage: true })
                loaded.Add(inp);
        }

        if (loaded.Count == 0)
        {
            var notFound = LocalizationService.T("VoiceFileNotFoundNotice");
            _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Warning, notFound, autoHideMs: 2600);
            SetPanelVoiceLiveBanner(notFound, showMeter: false, autoResetAfterDelay: true);
            ShowUserNotice(notFound, ToolTipIcon.Warning);
            return;
        }

        var primary = loaded[0];
        var combined = loaded.Count == 1
            ? primary
            : primary with
            {
                SourceLabel = $"{loaded.Count} {(LocalizationService.IsEnglish ? "images comparison" : "görsel karşılaştırması")}",
                AdditionalImages = loaded.Skip(1).ToList()
            };

        var basketMsg = string.Format(LocalizationService.T("VoiceBasketAddedNotice"), loaded.Count);
        _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Completed, basketMsg, autoHideMs: 2600);
        SetPanelVoiceLiveBanner(basketMsg, showMeter: false, autoResetAfterDelay: true);

        OpenResultPopup(
            combined,
            initialCustomPrompt: search.CustomPrompt,
            autoAnalyze: true,
            detectedMode: search.RequestedAnalysisMode ?? AnalysisMode.FreeformQA);
    }

    private static void RevealFileInExplorer(string filePath)
    {
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"") { UseShellExecute = true });
    }

    private async Task HandleVoiceSnipResultAsync(AnalysisInput captured, AudioCaptureResult capturedVoice)
    {
        var outcome = await VoiceCommandService.TranscribeCapturedAudioAsync(capturedVoice, _geminiService, _settingsStore);
        if (IsDisposed || Disposing) return;

        if (!outcome.Success || string.IsNullOrWhiteSpace(outcome.Transcript))
        {
            var notice = outcome.Notice ?? LocalizationService.T("VoiceTranscribeFailed");
            ShowUserNotice(notice, outcome.IsWarning ? ToolTipIcon.Warning : ToolTipIcon.Info);
            OpenResultPopup(captured, initialCustomPrompt: null, autoAnalyze: false);
            return;
        }

        var defaultMode = _settingsStore.Load().DefaultMode;
        var voiceRoute = ContextRoutingService.RouteVoiceCommand(outcome.Transcript, defaultMode);
        if (voiceRoute.RunOfflineOcr && captured.ImageBytes is { Length: > 0 })
        {
            var ocrResult = await LocalOcrService.RecognizeAsync(captured.ImageBytes);
            if (IsDisposed || Disposing) return;

            if (ocrResult.HasText)
            {
                ClipboardWatcherService.SuppressNotificationsFor(TimeSpan.FromMilliseconds(1500));
                ClipboardService.TrySetText(ocrResult.Text);
                OpenResultPopup(captured, initialCustomPrompt: null, autoAnalyze: false,
                    initialOcrText: ocrResult.Text,
                    initialOcrWarning: null);
            }
            else
            {
                OpenResultPopup(captured, initialCustomPrompt: null, autoAnalyze: false,
                    initialOcrText: string.Empty,
                    initialOcrWarning: ocrResult.Warning ?? LocalizationService.T("OcrNoTextNotice"));
            }
            return;
        }

        OpenResultPopup(
            captured,
            initialCustomPrompt: voiceRoute.CustomPrompt,
            autoAnalyze: voiceRoute.AutoAnalyze,
            detectedMode: voiceRoute.Mode);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && _panelVoiceService.IsRecording)
        {
            StopAllActiveVoiceRecordings();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void StopAllActiveVoiceRecordings()
    {
        _panelVoiceMeterTimer.Stop();
        _panelVoiceResetTimer.Stop();
        if (_panelVoiceService.IsRecording)
        {
            _panelVoiceService.CancelRecording();
            if (!IsDisposed && !Disposing)
            {
                SyncPanelVoiceMicButtonText();
                _voiceLevelBar.Level = 0f;
                _voiceLiveRow.Visible = false;
            }
        }
        _panelVoiceCts?.Cancel();
        _floatingWidget?.SetVoiceVisualState(WidgetVoiceVisualState.Idle);

        foreach (var tab in _openTabs)
            tab.StopVoiceRecordingIfActive();
    }

    private void ExitApplication()
    {
        _isExiting = true;
        StopAllActiveVoiceRecordings();
        _trayIcon.Visible = false;
        Close();
        Application.Exit();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            UiTheme.ThemeChanged -= OnGlobalThemeChanged;
            LocalizationService.LanguageChanged -= OnGlobalLanguageChanged;
            _panelVoiceService.RecordingTick -= OnPanelVoiceRecordingTick;
            _panelVoiceService.MaxDurationReached -= OnPanelVoiceMaxDurationReached;
            _panelVoiceService.SilenceAutoStopTriggered -= OnPanelVoiceSilenceAutoStop;
            _panelVoiceMeterTimer.Tick -= OnPanelVoiceMeterTick;
            _panelVoiceMeterTimer.Stop();
            _panelVoiceMeterTimer.Dispose();
            _panelVoiceResetTimer.Stop();
            _panelVoiceResetTimer.Dispose();
            _silentToastTimer.Stop();
            _silentToastTimer.Dispose();
            _dashboardCloudCts.Cancel();
            _dashboardCloudCts.Dispose();
            _panelVoiceService.Dispose();
            _panelVoiceCts?.Cancel();
            _panelVoiceCts?.Dispose();
            _panelVoiceCts = null;
            foreach (var tab in _openTabs)
            {
                tab.TabMetadataChanged -= OnResultTabMetadataChanged;
                tab.Dispose();
            }
            _openTabs.Clear();
            _clipboardWatcher.Dispose();
            _floatingWidget?.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _geminiService.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class VoiceLevelBar : Control
    {
        private float _level;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public float Level
        {
            get => _level;
            set
            {
                var clamped = Math.Clamp(value, 0f, 1f);
                if (Math.Abs(_level - clamped) < 0.01f)
                    return;
                _level = clamped;
                Invalidate();
            }
        }

        public VoiceLevelBar()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.ResolveOpaqueParentBackColor(this));

            const float barH = 6f;
            var y = Math.Max(0f, (Height - barH) * 0.5f);
            var trackRect = new RectangleF(0f, y, Math.Max(8f, Width - 1f), barH);

            using (var trackPath = UiTheme.CreateRoundedRectPath(trackRect, barH / 2f))
            using (var trackBrush = new SolidBrush(UiTheme.SurfaceHigh))
                g.FillPath(trackBrush, trackPath);

            var fillW = Math.Max(0f, trackRect.Width * _level);
            if (fillW < 3f)
                return;

            var fillRect = new RectangleF(trackRect.Left, trackRect.Top, fillW, barH);
            using var fillPath = UiTheme.CreateRoundedRectPath(fillRect, barH / 2f);
            using var fillBrush = new LinearGradientBrush(
                fillRect,
                ColorTranslator.FromHtml("#1E5EFF"),
                ColorTranslator.FromHtml("#38BDF8"),
                LinearGradientMode.Horizontal);
            g.FillPath(fillBrush, fillPath);
        }
    }

    private sealed class DashboardScrollPanel : Panel
    {
        private const int WM_HSCROLL = 0x0114;
        private const int WM_VSCROLL = 0x0115;
        private const int WM_MOUSEWHEEL = 0x020A;
        private Point _lastScrollPos;
        private Bitmap? _atmosphereCache;
        private Size _cachedSize;
        private bool _cachedDarkMode;

        public DashboardScrollPanel()
        {
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
        }

        public void InvalidateAtmosphereCache()
        {
            _atmosphereCache?.Dispose();
            _atmosphereCache = null;
            _cachedSize = Size.Empty;
            if (IsHandleCreated && !IsDisposed)
                Invalidate(true);
        }

        private void EnsureAtmosphereCache()
        {
            var size = ClientSize;
            if (size.Width <= 0 || size.Height <= 0)
                return;

            var dark = UiTheme.IsDarkMode;
            if (_atmosphereCache is not null && _cachedSize == size && _cachedDarkMode == dark)
                return;

            _atmosphereCache?.Dispose();
            _atmosphereCache = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(_atmosphereCache);
            UiTheme.DrawDashboardAtmosphere(g, new Rectangle(Point.Empty, size), Point.Empty);
            _cachedSize = size;
            _cachedDarkMode = dark;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            EnsureAtmosphereCache();
            if (_atmosphereCache is not null)
                e.Graphics.DrawImageUnscaled(_atmosphereCache, 0, 0);
            else
                UiTheme.DrawDashboardAtmosphere(e.Graphics, ClientRectangle, Point.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg is WM_VSCROLL or WM_HSCROLL or WM_MOUSEWHEEL)
            {
                RedrawAfterScroll();
            }
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            RedrawAfterScroll();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            RedrawAfterScroll();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            InvalidateAtmosphereCache();
        }

        private void RedrawAfterScroll()
        {
            var current = AutoScrollPosition;
            if (current == _lastScrollPos)
                return;

            _lastScrollPos = current;
            if (!IsHandleCreated || IsDisposed)
                return;

            Invalidate(true);
            Update();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _atmosphereCache?.Dispose();
                _atmosphereCache = null;
            }
            base.Dispose(disposing);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        UiTheme.DrawDashboardAtmosphere(e.Graphics, ClientRectangle, Point.Empty);
        base.OnPaint(e);
    }
}
