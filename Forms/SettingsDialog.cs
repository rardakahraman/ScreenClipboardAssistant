using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Interop;
using ScreenClipboardAssistant.Models;
using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.Shell;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant.Forms;

public sealed class SettingsDialog : Form
{
    private const string ApiStudioKeyUrl = "https://aistudio.google.com/apikey";
    private const string GitHubRepoUrl = "https://github.com/rardakahraman/ScreenClipboardAssistant";
    private const string GitHubIssuesUrl = "https://github.com/rardakahraman/ScreenClipboardAssistant/issues";
    private const string LiveWebAppUrl = "https://screenclipboardassistant.vercel.app";
    private const int WM_NCLBUTTONDBLCLK = 0x00A3;
    private const int WM_SIZING = 0x0214;
    private const int HTTOP = 12;
    private const int HTBOTTOM = 15;
    private const int WMSZ_TOP = 3;
    private const int WMSZ_TOPLEFT = 4;
    private const int WMSZ_TOPRIGHT = 5;
    private const int WMSZ_BOTTOM = 6;
    private const int WMSZ_BOTTOMLEFT = 7;
    private const int WMSZ_BOTTOMRIGHT = 8;

    private readonly SettingsStore _settingsStore;
    private readonly GeminiService _geminiService;
    private readonly HistoryRepository _historyRepository;
    private readonly CloudSyncService _cloudSyncService;
    private readonly Action? _onSettingsChanged;
    private readonly ToolTip _toolTip = new();
    private CancellationTokenSource _cloudCts = new();

    // Segmented Tabs
    private readonly RoundedButton[] _tabButtons = new RoundedButton[4];
    private readonly Panel[] _tabPanels = new Panel[4];
    private readonly Panel _tabHost = new();

    // Tab 1: AI & API
    private readonly PillBadge _apiSourceBadge = new();
    private readonly RoundedInputPanel _apiKeyInput = new(monospace: true);
    private readonly RoundedButton _toggleKeyBtn = new();
    private readonly Label _apiKeyHintLabel = new();
    private readonly Label _modelLabel = new();
    private readonly ThemedComboBox _modelCombo = new();
    private readonly RoundedButton _refreshModelsBtn = new();
    private readonly Label _thinkingLabel = new();
    private readonly ThemedComboBox _thinkingLevelCombo = new();
    private readonly ThemedComboBox _csvDelimiterCombo = new();
    private readonly CheckBox _previewConfirmCheck = new();

    // Tab 1 (Card 2): Privacy Shield
    private readonly CheckBox _enablePrivacyGuardCheck = new();
    private readonly CheckBox _autoMaskBeforeSendCheck = new();
    private readonly CheckBox _privacyAutoScanScreenshotsCheck = new();
    private readonly CheckBox _privacyMaskSecretsCheck = new();
    private readonly CheckBox _privacyMaskFinanceIdCheck = new();
    private readonly CheckBox _privacyMaskContactCheck = new();
    private readonly Label _privacyOcrNoteLabel = new();

    // Tab 1 (Card 3): Optional v3 Cloud Account & Sync
    private readonly PillBadge _cloudStatusBadge = new();
    private readonly RoundedInputPanel _cloudBaseUrlInput = new(monospace: true);
    private readonly RoundedButton _cloudTestHealthBtn = new();
    private readonly RoundedInputPanel _cloudEmailInput = new();
    private readonly RoundedInputPanel _cloudPasswordInput = new();
    private readonly RoundedInputPanel _cloudDisplayNameInput = new();
    private readonly RoundedButton _cloudLoginBtn = new();
    private readonly RoundedButton _cloudRegisterBtn = new();
    private readonly RoundedButton _cloudLogoutBtn = new();
    private readonly RoundedButton _cloudPushLatestBtn = new();
    private readonly RoundedButton _cloudRefreshBtn = new();
    private readonly Label _cloudAccountInfoLabel = new();
    private readonly Label _cloudSyncSummaryLabel = new();
    private readonly Label _cloudOfflineHintLabel = new();

    private static readonly string[] ThinkingLevelKeys = ["Auto", "MINIMAL", "LOW", "MEDIUM", "HIGH"];

    // Tab 2: Shell & Startup
    private readonly PillBadge _menuStatusBadge = new();
    private readonly Label _menuDetailLabel = new();
    private readonly CheckBox _startWithWindowsCheck = new();
    private readonly CheckBox _minimizeToTrayCheck = new();
    private readonly CheckBox _smartClipboardCheck = new();
    private readonly CheckBox _autoSendVoiceCheck = new();
    private readonly CheckBox _autoStopOnSilenceCheck = new();

    // Tab 3: Appearance & Effects
    private readonly ThemedComboBox _themeModeCombo = new();
    private readonly CheckBox _cursorTrailCheck = new();
    private readonly CheckBox _showFloatingWidgetCheck = new();
    private readonly CheckBox _widgetSheenCheck = new();
    private readonly Label _folderSummaryLabel = new();

    // Microphone & Live Detection Test Controls
    private static readonly double[] SilenceDelayOptions = [1.2, 1.7, 2.2, 2.8, 3.5];
    private readonly ThemedComboBox _micDeviceCombo = new();
    private readonly TrackBar _micSensitivityTrack = new();
    private readonly ThemedComboBox _silenceDelayCombo = new();
    private readonly RoundedButton _micTestBtn = new();
    private readonly RoundedButton _micResetDefaultsBtn = new();
    private readonly Label _micResetStatusLabel = new();
    private readonly System.Windows.Forms.Timer _micResetFeedbackTimer = new() { Interval = 2100 };
    private readonly MicTestMeterBar _micTestMeter = new();
    private readonly Label _micTestHintLabel = new();
    private readonly System.Windows.Forms.Timer _micTestTimer = new() { Interval = 50 };
    private readonly float[] _micTestScratch = new float[AudioRecorderInterop.WaveformBarCount];
    private AudioRecorderInterop? _micTestRecorder;
    private IReadOnlyList<AudioInputDeviceInfo> _discoveredMics = [];

    // About Tab Controls & Signature Badge (minimal one-way sheen)
    private readonly DeveloperSignatureBadge _devSignatureBadge = new();
    private readonly PillBadge _aboutVersionBadge = new();
    private readonly RoundedButton _copySystemInfoBtn = new();
    private readonly System.Windows.Forms.Timer _copySystemInfoFeedbackTimer = new() { Interval = 1500 };
    private readonly Label _aboutRuntimeValueLabel = new();
    private readonly Label _aboutActiveModelValueLabel = new();
    private readonly Label _aboutOsValueLabel = new();
    private readonly Label _aboutDpiValueLabel = new();
    private readonly Label _aboutThemeLangValueLabel = new();
    private readonly Label _aboutDependenciesValueLabel = new();
    private readonly List<Label> _aboutSysInfoKeyLabels = [];
    private readonly List<Label> _aboutSysInfoValueLabels = [];
    private Panel? _aboutExtraWhatsNewPanel;
    private RoundedButton? _aboutWhatsNewToggleBtn;
    private bool _aboutWhatsNewExpanded;

    private readonly List<Label> _headerWrappableLabels = [];
    private readonly List<Label>[] _tabWrappableLabels = [[], [], [], []];
    private readonly bool[] _tabWrapDirty = [true, true, true, true];
    private readonly Label _feedbackLabel = new();
    private TableLayoutPanel? _segmentedTabGrid;
    private int _activeTabIndex;
    private bool _isLoadingValues;
    private bool _isUserResizing;
    private Rectangle _boundsBeforeResize;
    private Rectangle? _preVerticalSnapBounds;
    private int _activeSizingEdge;
    private int _lastWrapTabWidth = -1;
    private int _lastWrapFooterWidth = -1;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x02000000; // WS_CLIPCHILDREN
            return cp;
        }
    }

    public SettingsDialog(
        SettingsStore settingsStore,
        GeminiService geminiService,
        Action? onSettingsChanged = null,
        int initialTabIndex = 0,
        HistoryRepository? historyRepository = null)
    {
        _settingsStore = settingsStore;
        _geminiService = geminiService;
        _historyRepository = historyRepository ?? new HistoryRepository();
        _cloudSyncService = new CloudSyncService(settingsStore);
        _onSettingsChanged = onSettingsChanged;

        DoubleBuffered = true;
        Text = LocalizationService.T("SettingsWindowTitle");
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        SizeGripStyle = SizeGripStyle.Hide;
        Size = new Size(720, 660);
        MinimumSize = new Size(640, 560);
        StartPosition = FormStartPosition.CenterParent;
        Icon = AppIconGenerator.GetAppIcon();
        Font = UiTheme.BodyMd;

        BuildLayout();
        LoadValues();
        RefreshMenuStatus();
        SelectTab(Math.Clamp(initialTabIndex, 0, _tabPanels.Length - 1));
        UiTheme.ApplyTheme(this);
        UiTheme.ThemeChanged += OnUiThemeChanged;

        Load += (_, _) =>
        {
            ClampToWorkingArea();
            UpdateWordWrapWidths(force: true);
        };
        SizeChanged += (_, _) =>
        {
            if (!_isUserResizing)
                UpdateWordWrapWidths();
        };
        ResizeBegin += (_, _) =>
        {
            _isUserResizing = true;
            _boundsBeforeResize = Bounds;
            _activeSizingEdge = 0;
            CursorTrailManager.ResetTrail();
        };
        ResizeEnd += (_, _) =>
        {
            _isUserResizing = false;

            if (_activeSizingEdge is WMSZ_TOP or WMSZ_TOPLEFT or WMSZ_TOPRIGHT
                or WMSZ_BOTTOM or WMSZ_BOTTOMLEFT or WMSZ_BOTTOMRIGHT)
            {
                var wa = Screen.FromControl(this).WorkingArea;
                var snapThreshold = (int)Math.Ceiling(12.0 * Math.Max(1.0, DeviceDpi / 96.0));
                var draggedTopToEdge = _activeSizingEdge is WMSZ_TOP or WMSZ_TOPLEFT or WMSZ_TOPRIGHT
                    && Top <= wa.Top + snapThreshold;
                var draggedBottomToEdge = _activeSizingEdge is WMSZ_BOTTOM or WMSZ_BOTTOMLEFT or WMSZ_BOTTOMRIGHT
                    && Bottom >= wa.Bottom - snapThreshold;

                if (draggedTopToEdge || draggedBottomToEdge)
                {
                    _preVerticalSnapBounds ??= _boundsBeforeResize;
                    Bounds = new Rectangle(Left, wa.Top, Width, wa.Height);
                }
                else
                {
                    _preVerticalSnapBounds = null;
                }
            }

            _activeSizingEdge = 0;

            if (_tabHost.ClientSize.Width != _lastWrapTabWidth || ClientSize.Width != _lastWrapFooterWidth)
                UpdateWordWrapWidths(force: true);
        };
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_SIZING)
        {
            _activeSizingEdge = (int)m.WParam.ToInt64();
        }
        else if (m.Msg == WM_NCLBUTTONDBLCLK)
        {
            var hit = (int)m.WParam.ToInt64();
            if (hit is HTTOP or HTBOTTOM)
            {
                ToggleVerticalSnap();
                return;
            }
        }

        base.WndProc(ref m);
    }

    private void ToggleVerticalSnap()
    {
        var wa = Screen.FromControl(this).WorkingArea;
        var isVerticallySnapped = Math.Abs(Top - wa.Top) <= 2 && Math.Abs(Height - wa.Height) <= 2;

        if (isVerticallySnapped && _preVerticalSnapBounds.HasValue)
        {
            var prev = _preVerticalSnapBounds.Value;
            var h = Math.Clamp(prev.Height, MinimumSize.Height, wa.Height);
            var top = Math.Clamp(prev.Top, wa.Top, wa.Bottom - h);
            Bounds = new Rectangle(Left, top, Width, h);
            _preVerticalSnapBounds = null;
            return;
        }

        _preVerticalSnapBounds = Bounds;
        Bounds = new Rectangle(Left, wa.Top, Width, wa.Height);
    }

    private void ClampToWorkingArea()
    {
        var wa = Screen.FromControl(this).WorkingArea;
        var maxW = Math.Max(640, wa.Width - 36);
        var maxH = Math.Max(520, wa.Height - 36);

        var dpiScale = Math.Max(1.0, DeviceDpi / 96.0);
        var minW = Math.Min(maxW, (int)Math.Ceiling(640 * dpiScale));
        var minH = Math.Min(maxH, (int)Math.Ceiling(560 * dpiScale));
        MinimumSize = new Size(minW, minH);

        var targetW = Math.Clamp(Width, minW, maxW);
        var targetH = Math.Clamp(Height, minH, maxH);
        var resized = targetW != Width || targetH != Height;
        if (resized)
            Size = new Size(targetW, targetH);

        if (resized || Left < wa.Left || Top < wa.Top || Right > wa.Right || Bottom > wa.Bottom)
        {
            var x = wa.Left + Math.Max(0, (wa.Width - Width) / 2);
            var y = wa.Top + Math.Max(0, (wa.Height - Height) / 2);
            Location = new Point(x, y);
        }
    }

    private void OnUiThemeChanged()
    {
        if (IsDisposed || Disposing)
            return;

        if (_segmentedTabGrid is not null && !_segmentedTabGrid.IsDisposed)
            _segmentedTabGrid.BackColor = UiTheme.SurfaceContainer;
    }

    private void BuildLayout()
    {
        // 1. Pinned Top Header + 4-Tab Segmented Bar
        var headerContainer = UiTheme.MarkSurface(new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        });

        var headerInner = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(22, 16, 22, 12)
        });
        headerInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        headerInner.Controls.Add(new Label
        {
            Text = LocalizationService.T("SettingsHeaderTitle"),
            Font = UiTheme.HeadlineLg,
            AutoSize = true,
            UseMnemonic = false
        }, 0, 0);

        var headerSub = UiTheme.MarkSecondary(new Label
        {
            Text = LocalizationService.T("SettingsHeaderSub"),
            Font = UiTheme.BodyMd,
            AutoSize = true,
            Margin = new Padding(0, 3, 0, 12)
        });
        _headerWrappableLabels.Add(headerSub);
        headerInner.Controls.Add(headerSub, 0, 1);

        headerInner.Controls.Add(BuildSegmentedTabBar(), 0, 2);

        headerContainer.Controls.Add(headerInner);
        headerContainer.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, Tag = "THEME_DIVIDER", BackColor = UiTheme.Border });

        // 2. Pinned Bottom Footer
        var footerContainer = UiTheme.MarkSurface(new Panel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        });

        var footerInner = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(22, 12, 22, 16)
        });
        footerInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footerInner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _feedbackLabel.Font = UiTheme.MonoSm;
        _feedbackLabel.AutoSize = true;
        _feedbackLabel.UseMnemonic = false;
        _feedbackLabel.Margin = new Padding(0, 0, 0, 10);
        UiTheme.MarkSecondary(_feedbackLabel);
        footerInner.Controls.Add(_feedbackLabel, 0, 0);
        footerInner.SetColumnSpan(_feedbackLabel, 2);

        var verifyBtn = new RoundedButton
        {
            Text = LocalizationService.T("VerifyConnBtn"),
            Variant = StitchButtonVariant.Secondary,
            Height = 36,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0)
        };
        verifyBtn.SizeToContent(146, 24);
        verifyBtn.Click += async (_, _) => await TestConnectionAsync(verifyBtn);

        var rightBtns = UiTheme.MarkSurface(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8, 0, 0, 0)
        });

        var closeBtn = new RoundedButton
        {
            Text = LocalizationService.T("CloseBtn"),
            Variant = StitchButtonVariant.Secondary,
            Height = 36,
            Margin = new Padding(0, 0, 8, 0)
        };
        closeBtn.SizeToContent(84, 22);
        closeBtn.Click += (_, _) => Close();

        var saveBtn = new RoundedButton
        {
            Text = LocalizationService.T("SaveSettingsBtn"),
            Variant = StitchButtonVariant.Primary,
            Height = 36,
            Margin = new Padding(0)
        };
        saveBtn.SizeToContent(140, 24);
        saveBtn.Click += (_, _) =>
        {
            SaveValues();
            SetFeedback(
                LocalizationService.IsEnglish
                    ? $"Settings saved ({DateTime.Now:HH:mm:ss})."
                    : $"Ayarlar kaydedildi ({DateTime.Now:HH:mm:ss}).",
                isError: false);
        };

        rightBtns.Controls.AddRange([closeBtn, saveBtn]);
        footerInner.Controls.Add(verifyBtn, 0, 1);
        footerInner.Controls.Add(rightBtns, 1, 1);

        footerContainer.Controls.Add(footerInner);
        footerContainer.Controls.Add(UiTheme.CreateHorizontalDivider());

        // 3. Center Tab Host (Dock = Fill)
        UiTheme.MarkSurface(_tabHost);
        _tabHost.Dock = DockStyle.Fill;

        _tabPanels[0] = WrapInScrollableTab(BuildAiApiTabContent());
        _tabPanels[1] = WrapInScrollableTab(BuildShellStartupTabContent());
        _tabPanels[2] = WrapInScrollableTab(BuildAppearanceEffectsTabContent());
        _tabPanels[3] = WrapInScrollableTab(BuildAboutTabContent());

        for (var i = _tabPanels.Length - 1; i >= 0; i--)
            _tabHost.Controls.Add(_tabPanels[i]);

        // Correct WinForms Docking Order: Fill first, then Bottom, then Top
        Controls.Add(_tabHost);
        Controls.Add(footerContainer);
        Controls.Add(headerContainer);
    }

    private Control BuildSegmentedTabBar()
    {
        var track = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Track,
            CornerRadius = 10,
            Padding = new Padding(4),
            Margin = new Padding(0)
        };

        var tabGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = UiTheme.SurfaceContainer,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        _segmentedTabGrid = tabGrid;
        for (var i = 0; i < 4; i++)
            tabGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

        string[] titles =
        [
            LocalizationService.T("SettingsTab_Api"),
            LocalizationService.T("SettingsTab_Shell"),
            LocalizationService.T("SettingsTab_Effects"),
            LocalizationService.T("SettingsTab_About")
        ];

        for (var i = 0; i < 4; i++)
        {
            var idx = i;
            var btn = new RoundedButton
            {
                Text = titles[i],
                Variant = StitchButtonVariant.SegmentedTab,
                CornerRadius = 7,
                Font = UiTheme.LabelSm,
                Height = 32,
                Dock = DockStyle.Fill,
                Margin = new Padding(i == 0 ? 0 : 4, 0, 0, 0)
            };
            btn.Click += (_, _) => SelectTab(idx);
            _tabButtons[i] = btn;
            tabGrid.Controls.Add(btn, i, 0);
        }

        track.Controls.Add(tabGrid);
        return track;
    }

    private void SelectTab(int index)
    {
        if (index != 1)
            StopMicTest();

        _activeTabIndex = index;

        for (var i = 0; i < 4; i++)
        {
            _tabButtons[i].IsSelectedTab = i == index;
            _tabPanels[i].Visible = i == index;
        }

        if (index == 3)
            RefreshAboutSystemInfo();

        _devSignatureBadge.SetTabActive(index == 3);
        UiTheme.ApplyScrollbarTheme(_tabPanels[index]);
        if (_tabWrapDirty[index])
            UpdateWordWrapWidths();
    }

    private static Panel WrapInScrollableTab(Control content)
    {
        var panel = UiTheme.MarkSurface(new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(22, 16, 26, 16),
            Visible = false
        });
        panel.Controls.Add(content);
        UiTheme.ApplyScrollbarTheme(panel);
        return panel;
    }

    private Control BuildAiApiTabContent()
    {
        var stack = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3
        });
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var card = CreateSectionCard(bottomMargin: 16);
        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 11
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("CardApiTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 0, 12)
        }, 0, 0);

        _apiSourceBadge.Anchor = AnchorStyles.Right;
        _apiSourceBadge.Margin = new Padding(0, 0, 0, 12);
        grid.Controls.Add(_apiSourceBadge, 1, 0);

        // API Key Label + circular "i" Help Button
        var apiLabelFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0, 2, 0, 5),
            Padding = new Padding(0)
        });
        apiLabelFlow.Controls.Add(new Label
        {
            Text = LocalizationService.T("ApiKeyLabel"),
            Font = UiTheme.LabelLg,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 2, 6, 0)
        });

        var infoBtn = new InfoCircleButton();
        _toolTip.SetToolTip(infoBtn, LocalizationService.T("ApiKeyHelpTooltip"));
        infoBtn.Click += (_, _) => ShowApiKeyGuideDialog();
        apiLabelFlow.Controls.Add(infoBtn);
        grid.Controls.Add(apiLabelFlow, 0, 1);
        grid.SetColumnSpan(apiLabelFlow, 2);

        _apiKeyInput.Dock = DockStyle.Fill;
        _apiKeyInput.Margin = new Padding(0, 0, 8, 4);
        _apiKeyInput.InnerTextBox.UseSystemPasswordChar = true;
        _apiKeyInput.InnerTextBox.PlaceholderText = "AIza... (Windows DPAPI)";

        _toggleKeyBtn.Text = LocalizationService.T("ShowBtn");
        _toggleKeyBtn.Variant = StitchButtonVariant.IconButton;
        _toggleKeyBtn.Height = 36;
        _toggleKeyBtn.SizeToContent(76, 16);
        _toggleKeyBtn.Anchor = AnchorStyles.Right;
        _toggleKeyBtn.Margin = new Padding(0, 0, 0, 4);
        _toggleKeyBtn.Click += (_, _) =>
        {
            _apiKeyInput.InnerTextBox.UseSystemPasswordChar = !_apiKeyInput.InnerTextBox.UseSystemPasswordChar;
            _toggleKeyBtn.Text = _apiKeyInput.InnerTextBox.UseSystemPasswordChar
                ? LocalizationService.T("ShowBtn")
                : LocalizationService.T("HideBtn");
        };

        grid.Controls.Add(_apiKeyInput, 0, 2);
        grid.Controls.Add(_toggleKeyBtn, 1, 2);

        _apiKeyHintLabel.Text = LocalizationService.T("ApiKeyHint");
        _apiKeyHintLabel.Font = UiTheme.LabelSm;
        _apiKeyHintLabel.AutoSize = true;
        _apiKeyHintLabel.Margin = new Padding(0, 0, 0, 14);
        UiTheme.MarkSecondary(_apiKeyHintLabel);
        _tabWrappableLabels[0].Add(_apiKeyHintLabel);
        grid.Controls.Add(_apiKeyHintLabel, 0, 3);
        grid.SetColumnSpan(_apiKeyHintLabel, 2);

        _modelLabel.Text = LocalizationService.T("ModelLabel");
        _modelLabel.Font = UiTheme.LabelLg;
        _modelLabel.AutoSize = true;
        _modelLabel.UseMnemonic = false;
        _modelLabel.Margin = new Padding(0, 2, 0, 5);
        _tabWrappableLabels[0].Add(_modelLabel);
        grid.Controls.Add(_modelLabel, 0, 4);
        grid.SetColumnSpan(_modelLabel, 2);

        _modelCombo.Dock = DockStyle.Fill;
        _modelCombo.DropDownStyle = ComboBoxStyle.DropDown;
        _modelCombo.FlatStyle = FlatStyle.Flat;
        _modelCombo.Font = UiTheme.MonoMd;
        _modelCombo.Height = 36;
        _modelCombo.Margin = new Padding(0, 0, 8, 14);
        _modelCombo.Items.AddRange([.. GeminiService.RecommendedModels]);

        _refreshModelsBtn.Text = LocalizationService.T("RefreshModelsBtn");
        _refreshModelsBtn.Variant = StitchButtonVariant.IconButton;
        _refreshModelsBtn.Height = 36;
        _refreshModelsBtn.SizeToContent(90, 18);
        _refreshModelsBtn.Anchor = AnchorStyles.Right;
        _refreshModelsBtn.Margin = new Padding(0, 0, 0, 14);
        _refreshModelsBtn.Click += async (_, _) => await RefreshModelsFromApiAsync();

        grid.Controls.Add(_modelCombo, 0, 5);
        grid.Controls.Add(_refreshModelsBtn, 1, 5);

        _thinkingLabel.Text = LocalizationService.T("ThinkingLevelLabel");
        _thinkingLabel.Font = UiTheme.LabelLg;
        _thinkingLabel.AutoSize = true;
        _thinkingLabel.UseMnemonic = false;
        _thinkingLabel.Margin = new Padding(0, 2, 0, 5);
        grid.Controls.Add(_thinkingLabel, 0, 6);
        grid.SetColumnSpan(_thinkingLabel, 2);

        _thinkingLevelCombo.Dock = DockStyle.Fill;
        _thinkingLevelCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _thinkingLevelCombo.FlatStyle = FlatStyle.Flat;
        _thinkingLevelCombo.Font = UiTheme.BodyMd;
        _thinkingLevelCombo.Height = 34;
        _thinkingLevelCombo.Margin = new Padding(0, 0, 0, 14);
        _thinkingLevelCombo.Items.AddRange(
        [
            LocalizationService.T("ThinkingAuto"),
            LocalizationService.T("ThinkingMinimal"),
            LocalizationService.T("ThinkingLow"),
            LocalizationService.T("ThinkingMedium"),
            LocalizationService.T("ThinkingHigh")
        ]);
        grid.Controls.Add(_thinkingLevelCombo, 0, 7);
        grid.SetColumnSpan(_thinkingLevelCombo, 2);

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("CsvDelimiterLabel"),
            Font = UiTheme.LabelLg,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 2, 0, 5)
        }, 0, 8);

        _csvDelimiterCombo.Dock = DockStyle.Fill;
        _csvDelimiterCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _csvDelimiterCombo.FlatStyle = FlatStyle.Flat;
        _csvDelimiterCombo.Font = UiTheme.BodyMd;
        _csvDelimiterCombo.Height = 34;
        _csvDelimiterCombo.Margin = new Padding(0, 0, 0, 14);
        _csvDelimiterCombo.Items.AddRange([LocalizationService.T("CsvSemi"), LocalizationService.T("CsvComma")]);
        grid.Controls.Add(_csvDelimiterCombo, 0, 9);
        grid.SetColumnSpan(_csvDelimiterCombo, 2);

        ConfigureWrappedCheckBox(_previewConfirmCheck, LocalizationService.T("PreviewConfirmCheck"), new Padding(0, 2, 0, 4));
        grid.Controls.Add(_previewConfirmCheck, 0, 10);
        grid.SetColumnSpan(_previewConfirmCheck, 2);

        card.Controls.Add(grid);

        var privacyCard = BuildPrivacyGuardCard();
        var cloudCard = BuildCloudSyncCard();
        stack.Controls.Add(card, 0, 0);
        stack.Controls.Add(privacyCard, 0, 1);
        stack.Controls.Add(cloudCard, 0, 2);
        return stack;
    }

    private Control BuildCloudSyncCard()
    {
        var card = CreateSectionCard(bottomMargin: 8);
        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 12
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("CardCloudSyncTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 0, 10)
        }, 0, 0);

        _cloudStatusBadge.ShowDot = true;
        _cloudStatusBadge.Anchor = AnchorStyles.Right;
        _cloudStatusBadge.Margin = new Padding(0, 0, 0, 10);
        grid.Controls.Add(_cloudStatusBadge, 1, 0);

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("CloudBaseUrlLabel"),
            Font = UiTheme.LabelLg,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 2, 0, 4)
        }, 0, 1);

        _cloudBaseUrlInput.Dock = DockStyle.Fill;
        _cloudBaseUrlInput.Margin = new Padding(0, 0, 8, 10);
        _cloudBaseUrlInput.InnerTextBox.PlaceholderText = CloudSyncService.DefaultBaseUrl;

        _cloudTestHealthBtn.Text = LocalizationService.T("CloudTestHealthBtn");
        _cloudTestHealthBtn.Variant = StitchButtonVariant.Secondary;
        _cloudTestHealthBtn.Height = 36;
        _cloudTestHealthBtn.SizeToContent(124, 20);
        _cloudTestHealthBtn.Anchor = AnchorStyles.Right;
        _cloudTestHealthBtn.Margin = new Padding(0, 0, 0, 10);
        _cloudTestHealthBtn.Click += async (_, _) => await TestCloudHealthAsync();

        grid.Controls.Add(_cloudBaseUrlInput, 0, 2);
        grid.Controls.Add(_cloudTestHealthBtn, 1, 2);

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("CloudEmailLabel"),
            Font = UiTheme.LabelLg,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 2, 0, 4)
        }, 0, 3);

        _cloudEmailInput.Dock = DockStyle.Fill;
        _cloudEmailInput.Margin = new Padding(0, 0, 0, 8);
        _cloudEmailInput.InnerTextBox.PlaceholderText = "user@example.com";
        grid.Controls.Add(_cloudEmailInput, 0, 4);
        grid.SetColumnSpan(_cloudEmailInput, 2);

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("CloudPasswordLabel"),
            Font = UiTheme.LabelLg,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 2, 0, 4)
        }, 0, 5);

        _cloudPasswordInput.Dock = DockStyle.Fill;
        _cloudPasswordInput.Margin = new Padding(0, 0, 0, 8);
        _cloudPasswordInput.InnerTextBox.UseSystemPasswordChar = true;
        _cloudPasswordInput.InnerTextBox.PlaceholderText = "••••••••";
        grid.Controls.Add(_cloudPasswordInput, 0, 6);
        grid.SetColumnSpan(_cloudPasswordInput, 2);

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("CloudDisplayNameLabel"),
            Font = UiTheme.LabelLg,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 2, 0, 4)
        }, 0, 7);

        _cloudDisplayNameInput.Dock = DockStyle.Fill;
        _cloudDisplayNameInput.Margin = new Padding(0, 0, 0, 10);
        _cloudDisplayNameInput.InnerTextBox.PlaceholderText = LocalizationService.IsEnglish ? "Optional display name" : "İsteğe bağlı görünen ad";
        grid.Controls.Add(_cloudDisplayNameInput, 0, 8);
        grid.SetColumnSpan(_cloudDisplayNameInput, 2);

        var authBtnFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Dock = DockStyle.Top,
            Margin = new Padding(0, 0, 0, 8)
        });

        _cloudLoginBtn.Text = LocalizationService.T("CloudLoginBtn");
        _cloudLoginBtn.Variant = StitchButtonVariant.Primary;
        _cloudLoginBtn.Height = 34;
        _cloudLoginBtn.SizeToContent(98, 20);
        _cloudLoginBtn.Margin = new Padding(0, 0, 8, 4);
        _cloudLoginBtn.Click += async (_, _) => await CloudLoginAsync();

        _cloudRegisterBtn.Text = LocalizationService.T("CloudRegisterBtn");
        _cloudRegisterBtn.Variant = StitchButtonVariant.Secondary;
        _cloudRegisterBtn.Height = 34;
        _cloudRegisterBtn.SizeToContent(98, 20);
        _cloudRegisterBtn.Margin = new Padding(0, 0, 8, 4);
        _cloudRegisterBtn.Click += async (_, _) => await CloudRegisterAsync();

        _cloudLogoutBtn.Text = LocalizationService.T("CloudLogoutBtn");
        _cloudLogoutBtn.Variant = StitchButtonVariant.Destructive;
        _cloudLogoutBtn.Height = 34;
        _cloudLogoutBtn.SizeToContent(98, 20);
        _cloudLogoutBtn.Margin = new Padding(0, 0, 0, 4);
        _cloudLogoutBtn.Click += async (_, _) => await CloudLogoutAsync();

        authBtnFlow.Controls.AddRange([_cloudLoginBtn, _cloudRegisterBtn, _cloudLogoutBtn]);
        grid.Controls.Add(authBtnFlow, 0, 9);
        grid.SetColumnSpan(authBtnFlow, 2);

        var syncBtnFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Dock = DockStyle.Top,
            Margin = new Padding(0, 0, 0, 8)
        });

        _cloudPushLatestBtn.Text = LocalizationService.T("CloudPushLatestBtn");
        _cloudPushLatestBtn.Variant = StitchButtonVariant.Secondary;
        _cloudPushLatestBtn.Height = 34;
        _cloudPushLatestBtn.SizeToContent(196, 22);
        _cloudPushLatestBtn.Margin = new Padding(0, 0, 8, 4);
        _cloudPushLatestBtn.Click += async (_, _) => await CloudPushLatestAsync();

        _cloudRefreshBtn.Text = LocalizationService.T("CloudRefreshBtn");
        _cloudRefreshBtn.Variant = StitchButtonVariant.Secondary;
        _cloudRefreshBtn.Height = 34;
        _cloudRefreshBtn.SizeToContent(220, 22);
        _cloudRefreshBtn.Margin = new Padding(0, 0, 0, 4);
        _cloudRefreshBtn.Click += async (_, _) => await CloudRefreshAsync();

        syncBtnFlow.Controls.AddRange([_cloudPushLatestBtn, _cloudRefreshBtn]);
        grid.Controls.Add(syncBtnFlow, 0, 10);
        grid.SetColumnSpan(syncBtnFlow, 2);

        var infoStack = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0)
        });
        infoStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _cloudAccountInfoLabel.Font = UiTheme.MonoSm;
        _cloudAccountInfoLabel.AutoSize = true;
        _cloudAccountInfoLabel.UseMnemonic = false;
        _cloudAccountInfoLabel.Margin = new Padding(0, 2, 0, 4);
        UiTheme.MarkSecondary(_cloudAccountInfoLabel);
        _tabWrappableLabels[0].Add(_cloudAccountInfoLabel);

        _cloudSyncSummaryLabel.Font = UiTheme.MonoSm;
        _cloudSyncSummaryLabel.AutoSize = true;
        _cloudSyncSummaryLabel.UseMnemonic = false;
        _cloudSyncSummaryLabel.Margin = new Padding(0, 0, 0, 4);
        UiTheme.MarkSecondary(_cloudSyncSummaryLabel);
        _tabWrappableLabels[0].Add(_cloudSyncSummaryLabel);

        _cloudOfflineHintLabel.Text = LocalizationService.T("CloudOfflineHint");
        _cloudOfflineHintLabel.Font = UiTheme.LabelSm;
        _cloudOfflineHintLabel.AutoSize = true;
        _cloudOfflineHintLabel.UseMnemonic = false;
        _cloudOfflineHintLabel.Margin = new Padding(0, 2, 0, 2);
        UiTheme.MarkSecondary(_cloudOfflineHintLabel);
        _tabWrappableLabels[0].Add(_cloudOfflineHintLabel);

        infoStack.Controls.Add(_cloudAccountInfoLabel, 0, 0);
        infoStack.Controls.Add(_cloudSyncSummaryLabel, 0, 1);
        infoStack.Controls.Add(_cloudOfflineHintLabel, 0, 2);

        grid.Controls.Add(infoStack, 0, 11);
        grid.SetColumnSpan(infoStack, 2);

        card.Controls.Add(grid);
        return card;
    }

    private Control BuildPrivacyGuardCard()
    {
        var card = CreateSectionCard(bottomMargin: 8);
        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 8
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("CardPrivacyGuardTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 10)
        }, 0, 0);

        ConfigureWrappedCheckBox(_enablePrivacyGuardCheck, LocalizationService.T("EnablePrivacyGuardCheck"), new Padding(0, 2, 0, 8));
        _enablePrivacyGuardCheck.Font = UiTheme.LabelLg;
        _enablePrivacyGuardCheck.CheckedChanged += (_, _) => SyncPrivacyGuardChildStates();

        ConfigureWrappedCheckBox(_autoMaskBeforeSendCheck, LocalizationService.T("AutoMaskBeforeSendCheck"), new Padding(20, 2, 0, 6));
        ConfigureWrappedCheckBox(_privacyAutoScanScreenshotsCheck, LocalizationService.T("PrivacyAutoScanScreenshotsCheck"), new Padding(20, 2, 0, 6));
        ConfigureWrappedCheckBox(_privacyMaskSecretsCheck, LocalizationService.T("PrivacyMaskSecretsCheck"), new Padding(20, 2, 0, 6));
        ConfigureWrappedCheckBox(_privacyMaskFinanceIdCheck, LocalizationService.T("PrivacyMaskFinanceIdCheck"), new Padding(20, 2, 0, 6));
        ConfigureWrappedCheckBox(_privacyMaskContactCheck, LocalizationService.T("PrivacyMaskContactCheck"), new Padding(20, 2, 0, 10));

        _privacyOcrNoteLabel.Text = LocalizationService.T("PrivacyOcrDisclaimer");
        _privacyOcrNoteLabel.Font = UiTheme.LabelSm;
        _privacyOcrNoteLabel.AutoSize = true;
        _privacyOcrNoteLabel.UseMnemonic = false;
        _privacyOcrNoteLabel.Margin = new Padding(0, 2, 0, 2);
        UiTheme.MarkSecondary(_privacyOcrNoteLabel);
        _tabWrappableLabels[0].Add(_privacyOcrNoteLabel);

        grid.Controls.Add(_enablePrivacyGuardCheck, 0, 1);
        grid.Controls.Add(_autoMaskBeforeSendCheck, 0, 2);
        grid.Controls.Add(_privacyAutoScanScreenshotsCheck, 0, 3);
        grid.Controls.Add(_privacyMaskSecretsCheck, 0, 4);
        grid.Controls.Add(_privacyMaskFinanceIdCheck, 0, 5);
        grid.Controls.Add(_privacyMaskContactCheck, 0, 6);
        grid.Controls.Add(_privacyOcrNoteLabel, 0, 7);

        card.Controls.Add(grid);
        return card;
    }

    private void SyncPrivacyGuardChildStates()
    {
        var enabled = _enablePrivacyGuardCheck.Checked;
        _autoMaskBeforeSendCheck.Enabled = enabled;
        _privacyAutoScanScreenshotsCheck.Enabled = enabled;
        _privacyMaskSecretsCheck.Enabled = enabled;
        _privacyMaskFinanceIdCheck.Enabled = enabled;
        _privacyMaskContactCheck.Enabled = enabled;
    }

    private Control BuildShellStartupTabContent()
    {
        var stack = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3
        });
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // Card A: Windows 11 Context Menu
        var menuCard = CreateSectionCard(bottomMargin: 16);
        var menuGrid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 3
        });
        menuGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        menuGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        menuGrid.Controls.Add(new Label
        {
            Text = LocalizationService.T("CardContextMenuTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Anchor = AnchorStyles.Left
        }, 0, 0);

        _menuStatusBadge.ShowDot = true;
        _menuStatusBadge.Anchor = AnchorStyles.Right;
        menuGrid.Controls.Add(_menuStatusBadge, 1, 0);

        _menuDetailLabel.Font = UiTheme.MonoSm;
        _menuDetailLabel.AutoSize = true;
        _menuDetailLabel.Margin = new Padding(0, 6, 0, 12);
        UiTheme.MarkSecondary(_menuDetailLabel);
        _tabWrappableLabels[1].Add(_menuDetailLabel);
        menuGrid.Controls.Add(_menuDetailLabel, 0, 1);
        menuGrid.SetColumnSpan(_menuDetailLabel, 2);

        var menuBtns = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Dock = DockStyle.Top,
            Margin = new Padding(0)
        });

        var addMenuBtn = new RoundedButton
        {
            Text = LocalizationService.T("AddMenuBtn"),
            Variant = StitchButtonVariant.Primary,
            Height = 36,
            Margin = new Padding(0, 0, 8, 4)
        };
        addMenuBtn.SizeToContent(174, 24);
        addMenuBtn.Click += (_, _) =>
        {
            try
            {
                ContextMenuRegistrar.RegisterClassicMenu();
                RefreshMenuStatus();
                _onSettingsChanged?.Invoke();
                SetFeedback(
                    LocalizationService.IsEnglish
                        ? "Context menu added under HKCU with custom app.ico."
                        : "Sağ tık menüsü özel app.ico simgesiyle HKCU altına eklendi.",
                    isError: false);
            }
            catch (Exception ex)
            {
                SetFeedback($"Hata: {ex.Message}", isError: true);
            }
        };

        var removeMenuBtn = new RoundedButton
        {
            Text = LocalizationService.T("RemoveMenuBtn"),
            Variant = StitchButtonVariant.Destructive,
            Height = 36,
            Margin = new Padding(0, 0, 0, 4)
        };
        removeMenuBtn.SizeToContent(156, 24);
        removeMenuBtn.Click += (_, _) =>
        {
            ContextMenuRegistrar.UnregisterClassicMenu();
            RefreshMenuStatus();
            _onSettingsChanged?.Invoke();
            SetFeedback(
                LocalizationService.IsEnglish
                    ? "Context menu entries removed cleanly."
                    : "Sağ tık menüsü kayıtları kalıntı bırakmadan kaldırıldı.",
                isError: false);
        };

        menuBtns.Controls.AddRange([addMenuBtn, removeMenuBtn]);
        menuGrid.Controls.Add(menuBtns, 0, 2);
        menuGrid.SetColumnSpan(menuBtns, 2);
        menuCard.Controls.Add(menuGrid);

        // Card B: Startup & Tray Behavior
        var startupCard = CreateSectionCard(bottomMargin: 8);
        var startupGrid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 6
        });
        startupGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        startupGrid.Controls.Add(new Label
        {
            Text = LocalizationService.T("CardStartupTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 12)
        }, 0, 0);

        ConfigureWrappedCheckBox(_startWithWindowsCheck, LocalizationService.T("StartWithWindowsCheck"), new Padding(0, 2, 0, 10));
        ConfigureWrappedCheckBox(_minimizeToTrayCheck, LocalizationService.T("MinimizeToTrayCheck"), new Padding(0, 2, 0, 10));
        ConfigureWrappedCheckBox(_smartClipboardCheck, LocalizationService.T("SmartClipboardCheck"), new Padding(0, 2, 0, 10));
        _smartClipboardCheck.CheckedChanged += (_, _) => OnSmartClipboardChanged();
        ConfigureWrappedCheckBox(_autoStopOnSilenceCheck, LocalizationService.T("AutoStopOnSilenceCheck"), new Padding(0, 2, 0, 10));
        _autoStopOnSilenceCheck.CheckedChanged += (_, _) => _silenceDelayCombo.Enabled = _autoStopOnSilenceCheck.Checked;
        ConfigureWrappedCheckBox(_autoSendVoiceCheck, LocalizationService.T("AutoSendVoiceFollowUpCheck"), new Padding(0, 2, 0, 4));

        startupGrid.Controls.Add(_startWithWindowsCheck, 0, 1);
        startupGrid.Controls.Add(_minimizeToTrayCheck, 0, 2);
        startupGrid.Controls.Add(_smartClipboardCheck, 0, 3);
        startupGrid.Controls.Add(_autoStopOnSilenceCheck, 0, 4);
        startupGrid.Controls.Add(_autoSendVoiceCheck, 0, 5);
        startupCard.Controls.Add(startupGrid);

        var micCard = BuildMicDetectionCard();
        var folderSummaryCard = BuildFolderShortcutsSummaryCard();

        stack.RowCount = 4;
        stack.Controls.Add(menuCard, 0, 0);
        stack.Controls.Add(startupCard, 0, 1);
        stack.Controls.Add(micCard, 0, 2);
        stack.Controls.Add(folderSummaryCard, 0, 3);
        return stack;
    }

    private Control BuildFolderShortcutsSummaryCard()
    {
        var card = CreateSectionCard(bottomMargin: 8);
        var row = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1
        });
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var left = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 12, 0)
        });
        left.Controls.Add(new Label
        {
            Text = LocalizationService.T("CardFolderAliasesTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 3)
        }, 0, 0);

        _folderSummaryLabel.Font = UiTheme.BodyMd;
        _folderSummaryLabel.AutoSize = true;
        _folderSummaryLabel.UseMnemonic = false;
        UiTheme.MarkSecondary(_folderSummaryLabel);
        left.Controls.Add(_folderSummaryLabel, 0, 1);

        var manageBtn = new RoundedButton
        {
            Text = LocalizationService.T("ManageFolderShortcutsBtn"),
            Variant = StitchButtonVariant.Secondary,
            Height = 36,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0)
        };
        manageBtn.SizeToContent(190, 24);
        manageBtn.Click += (_, _) =>
        {
            using var dlg = new FolderShortcutsDialog(_settingsStore, () =>
            {
                RefreshFolderShortcutsSummary();
                _onSettingsChanged?.Invoke();
            });
            dlg.ShowDialog(this);
            RefreshFolderShortcutsSummary();
        };

        row.Controls.Add(left, 0, 0);
        row.Controls.Add(manageBtn, 1, 0);
        card.Controls.Add(row);
        return card;
    }

    private void RefreshFolderShortcutsSummary()
    {
        var count = _settingsStore.Load().FolderAliases?.Count ?? 0;
        _folderSummaryLabel.Text = string.Format(LocalizationService.T("FolderShortcutsSummary"), count);
    }

    private Control BuildMicDetectionCard()
    {
        var card = CreateSectionCard(bottomMargin: 12);
        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 8
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var micHeader = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 10)
        });
        micHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        micHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        micHeader.Controls.Add(new Label
        {
            Text = LocalizationService.T("CardMicDetectionTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 8, 0)
        }, 0, 0);

        var resetFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        _micResetStatusLabel.Font = UiTheme.MonoSm;
        _micResetStatusLabel.AutoSize = true;
        _micResetStatusLabel.UseMnemonic = false;
        _micResetStatusLabel.Visible = false;
        _micResetStatusLabel.Margin = new Padding(0, 6, 8, 0);
        UiTheme.MarkAccentSecondary(_micResetStatusLabel);

        _micResetDefaultsBtn.Text = LocalizationService.T("MicResetDefaultsBtn");
        _micResetDefaultsBtn.Variant = StitchButtonVariant.Secondary;
        _micResetDefaultsBtn.Font = UiTheme.LabelSm;
        _micResetDefaultsBtn.Height = 28;
        _micResetDefaultsBtn.CornerRadius = 6;
        _micResetDefaultsBtn.AutoSize = false;
        _micResetDefaultsBtn.SizeToContent(118, 20);
        _micResetDefaultsBtn.Margin = new Padding(0);
        _micResetDefaultsBtn.Click += (_, _) => ResetMicDefaults();

        _micResetFeedbackTimer.Tick += (_, _) =>
        {
            _micResetFeedbackTimer.Stop();
            if (!IsDisposed && !Disposing)
                _micResetStatusLabel.Visible = false;
        };

        resetFlow.Controls.Add(_micResetStatusLabel);
        resetFlow.Controls.Add(_micResetDefaultsBtn);
        micHeader.Controls.Add(resetFlow, 1, 0);
        grid.Controls.Add(micHeader, 0, 0);

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("MicDeviceLabel"),
            Font = UiTheme.LabelSm,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4)
        }, 0, 1);

        _micDeviceCombo.Dock = DockStyle.Top;
        _micDeviceCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _micDeviceCombo.Margin = new Padding(0, 0, 0, 10);
        _micDeviceCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_micTestRecorder is not null)
            {
                StopMicTest();
                StartMicTest();
            }
        };
        grid.Controls.Add(_micDeviceCombo, 0, 2);

        // Sensitivity slider + Left/Right labels
        var sensPanel = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 3,
            Margin = new Padding(0, 0, 0, 10)
        });
        sensPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        sensPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        var sensTitle = new Label
        {
            Text = LocalizationService.T("MicSensitivityLabel"),
            Font = UiTheme.LabelSm,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4)
        };
        sensPanel.Controls.Add(sensTitle, 0, 0);
        sensPanel.SetColumnSpan(sensTitle, 2);

        _micSensitivityTrack.Minimum = 10;
        _micSensitivityTrack.Maximum = 100;
        _micSensitivityTrack.TickFrequency = 10;
        _micSensitivityTrack.SmallChange = 5;
        _micSensitivityTrack.LargeChange = 10;
        _micSensitivityTrack.Value = 50;
        _micSensitivityTrack.Dock = DockStyle.Top;
        _micSensitivityTrack.Margin = new Padding(0);
        _micSensitivityTrack.ValueChanged += (_, _) => SyncMicTestThresholdMarker();
        sensPanel.Controls.Add(_micSensitivityTrack, 0, 1);
        sensPanel.SetColumnSpan(_micSensitivityTrack, 2);

        var leftLbl = UiTheme.MarkSecondary(new Label
        {
            Text = LocalizationService.T("MicSensLeft"),
            Font = UiTheme.MonoSm,
            AutoSize = true,
            UseMnemonic = false,
            Anchor = AnchorStyles.Left
        });
        var rightLbl = UiTheme.MarkSecondary(new Label
        {
            Text = LocalizationService.T("MicSensRight"),
            Font = UiTheme.MonoSm,
            AutoSize = true,
            UseMnemonic = false,
            Anchor = AnchorStyles.Right
        });
        sensPanel.Controls.Add(leftLbl, 0, 2);
        sensPanel.Controls.Add(rightLbl, 1, 2);
        grid.Controls.Add(sensPanel, 0, 3);

        // Silence auto-send delay selector
        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("SilenceWaitLabel"),
            Font = UiTheme.LabelSm,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4)
        }, 0, 4);

        _silenceDelayCombo.Dock = DockStyle.Top;
        _silenceDelayCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _silenceDelayCombo.Margin = new Padding(0, 0, 0, 12);
        _silenceDelayCombo.Items.Clear();
        var unit = LocalizationService.IsEnglish ? "s" : "sn";
        foreach (var sec in SilenceDelayOptions)
            _silenceDelayCombo.Items.Add($"{sec:0.0} {unit}");
        grid.Controls.Add(_silenceDelayCombo, 0, 5);

        // Live Mic Test Row: [Test Button] + [Live Level Meter with vertical threshold marker]
        var testRow = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 6)
        });
        testRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        testRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _micTestBtn.Text = LocalizationService.T("MicTestStartBtn");
        _micTestBtn.Variant = StitchButtonVariant.Secondary;
        _micTestBtn.Height = 34;
        _micTestBtn.SizeToContent(136, 22);
        _micTestBtn.Margin = new Padding(0, 0, 12, 0);
        _micTestBtn.Click += (_, _) =>
        {
            if (_micTestRecorder is not null) StopMicTest();
            else StartMicTest();
        };

        _micTestMeter.Dock = DockStyle.Fill;
        _micTestMeter.Height = 24;
        _micTestMeter.Margin = new Padding(0, 5, 0, 5);

        testRow.Controls.Add(_micTestBtn, 0, 0);
        testRow.Controls.Add(_micTestMeter, 1, 0);
        grid.Controls.Add(testRow, 0, 6);

        _micTestHintLabel.Text = LocalizationService.T("MicTestHint");
        _micTestHintLabel.Font = UiTheme.MonoSm;
        _micTestHintLabel.AutoSize = true;
        _micTestHintLabel.UseMnemonic = false;
        UiTheme.MarkSecondary(_micTestHintLabel);
        _tabWrappableLabels[1].Add(_micTestHintLabel);
        grid.Controls.Add(_micTestHintLabel, 0, 7);

        _micTestTimer.Tick += OnMicTestTick;
        card.Controls.Add(grid);
        return card;
    }

    private void PopulateMicDevices(int selectedDeviceIndex)
    {
        _discoveredMics = AudioRecorderInterop.GetInputDevices();
        _micDeviceCombo.BeginUpdate();
        try
        {
            _micDeviceCombo.Items.Clear();
            _micDeviceCombo.Items.Add(LocalizationService.T("MicDefaultSystem"));
            var selIdx = 0;
            for (var i = 0; i < _discoveredMics.Count; i++)
            {
                _micDeviceCombo.Items.Add(_discoveredMics[i].Name);
                if (_discoveredMics[i].DeviceIndex == selectedDeviceIndex)
                    selIdx = i + 1;
            }
            _micDeviceCombo.SelectedIndex = selIdx;
        }
        finally
        {
            _micDeviceCombo.EndUpdate();
        }
    }

    private int GetSelectedMicDeviceIndex()
    {
        var idx = _micDeviceCombo.SelectedIndex - 1;
        return idx >= 0 && idx < _discoveredMics.Count ? _discoveredMics[idx].DeviceIndex : -1;
    }

    private void SyncMicTestThresholdMarker()
    {
        var thresholdRms = AudioRecorderInterop.ComputeSpeechThresholdFromSensitivity(_micSensitivityTrack.Value, 0.003f);
        _micTestMeter.ThresholdMarker = Math.Clamp(thresholdRms * 6.0f, 0.04f, 0.94f);
    }

    private void ResetMicDefaults()
    {
        _micDeviceCombo.SelectedIndex = 0; // -1 = Default System Microphone
        _micSensitivityTrack.Value = 50;
        _autoStopOnSilenceCheck.Checked = true;
        _silenceDelayCombo.Enabled = true;

        var defaultDelayIdx = Array.FindIndex(SilenceDelayOptions, v => Math.Abs(v - 1.7) < 0.05);
        _silenceDelayCombo.SelectedIndex = defaultDelayIdx >= 0 ? defaultDelayIdx : 1;

        SyncMicTestThresholdMarker();
        _micResetStatusLabel.Text = LocalizationService.T("MicResetDefaultsDone");
        _micResetStatusLabel.Visible = true;
        _micResetFeedbackTimer.Stop();
        _micResetFeedbackTimer.Start();
    }

    private void StartMicTest()
    {
        StopMicTest();
        var rec = new AudioRecorderInterop();
        var (started, _, detail) = rec.StartRecording(GetSelectedMicDeviceIndex());
        if (!started)
        {
            rec.Dispose();
            SetFeedback(LocalizationService.T("VoiceMicPermissionOrError"), isError: true);
            Debug.WriteLine($"[SettingsDialog.StartMicTest] {detail}");
            return;
        }

        _micTestRecorder = rec;
        SyncMicTestThresholdMarker();
        _micTestBtn.Text = LocalizationService.T("MicTestStopBtn");
        _micTestBtn.Variant = StitchButtonVariant.Destructive;
        _micTestBtn.SizeToContent(136, 22);
        _micTestHintLabel.Text = LocalizationService.T("MicTestActiveHint");
        _micTestTimer.Start();
    }

    private void StopMicTest()
    {
        _micTestTimer.Stop();
        var rec = _micTestRecorder;
        _micTestRecorder = null;
        if (rec is not null)
        {
            rec.StopRecording(discardAudio: true);
            rec.Dispose();
        }

        if (!IsDisposed && !Disposing)
        {
            _micTestMeter.Level = 0f;
            _micTestBtn.Text = LocalizationService.T("MicTestStartBtn");
            _micTestBtn.Variant = StitchButtonVariant.Secondary;
            _micTestBtn.SizeToContent(136, 22);
            _micTestHintLabel.Text = LocalizationService.T("MicTestHint");
        }
    }

    private void OnMicTestTick(object? sender, EventArgs e)
    {
        if (IsDisposed || Disposing || _micTestRecorder is null || !_micTestRecorder.IsRecording)
        {
            StopMicTest();
            return;
        }

        _micTestRecorder.CopyWaveformBarsSnapshot(_micTestScratch, out var rawRms);
        _micTestMeter.Level = Math.Clamp(rawRms * 6.0f, 0f, 1f);
    }

    private Control BuildAppearanceEffectsTabContent()
    {
        var card = CreateSectionCard(bottomMargin: 8);
        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 7
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("CardEffectsTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 12)
        }, 0, 0);

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("ThemeModeLabel"),
            Font = UiTheme.LabelSm,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4)
        }, 0, 1);

        _themeModeCombo.Dock = DockStyle.Top;
        _themeModeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _themeModeCombo.Margin = new Padding(0, 0, 0, 12);
        _themeModeCombo.Items.Clear();
        _themeModeCombo.Items.AddRange(
        [
            LocalizationService.T("ThemeModeLight"),
            LocalizationService.T("ThemeModeDark"),
            LocalizationService.T("ThemeModeSystem")
        ]);
        _themeModeCombo.SelectedIndexChanged += (_, _) => OnThemeModeSelectionChanged();
        grid.Controls.Add(_themeModeCombo, 0, 2);

        ConfigureWrappedCheckBox(_cursorTrailCheck, LocalizationService.T("CursorTrailCheck"), new Padding(0, 2, 0, 10));
        ConfigureWrappedCheckBox(_showFloatingWidgetCheck, LocalizationService.T("ShowFloatingCheck"), new Padding(0, 2, 0, 10));
        ConfigureWrappedCheckBox(_widgetSheenCheck, LocalizationService.T("WidgetSheenCheck"), new Padding(0, 2, 0, 16));

        _cursorTrailCheck.CheckedChanged += (_, _) => OnVisualEffectChanged();
        _showFloatingWidgetCheck.CheckedChanged += (_, _) => OnFloatingOptionChanged();
        _widgetSheenCheck.CheckedChanged += (_, _) => OnFloatingOptionChanged();

        var resetUiBtn = new RoundedButton
        {
            Text = LocalizationService.T("ResetUiSettingsBtn"),
            Variant = StitchButtonVariant.Secondary,
            Height = 36,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0)
        };
        resetUiBtn.SizeToContent(210, 24);
        resetUiBtn.Click += (_, _) => ResetVisualDefaults();

        grid.Controls.Add(_cursorTrailCheck, 0, 3);
        grid.Controls.Add(_showFloatingWidgetCheck, 0, 4);
        grid.Controls.Add(_widgetSheenCheck, 0, 5);
        grid.Controls.Add(resetUiBtn, 0, 6);

        card.Controls.Add(grid);
        return card;
    }

    private Control BuildAboutTabContent()
    {
        var stack = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 7
        });
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // Card 1 — Hero Product Card
        var heroCard = CreateSectionCard(bottomMargin: 12);
        var heroGrid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3
        });
        heroGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var headFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 8),
            Padding = new Padding(0)
        });
        headFlow.Controls.Add(UiTheme.CreateAppLogoTile(44));

        var titleBox = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(10, 1, 0, 0)
        });
        titleBox.Controls.Add(new Label
        {
            Text = LocalizationService.T("AppTitle"),
            Font = UiTheme.HeadlineMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0)
        }, 0, 0);

        var badgesFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0, 5, 0, 0),
            Padding = new Padding(0)
        });
        _aboutVersionBadge.Variant = StitchBadgeVariant.Primary;
        _aboutVersionBadge.Margin = new Padding(0, 0, 6, 4);

        var zeroNuGetBadge = new PillBadge
        {
            Text = LocalizationService.T("AboutBadgeZeroNuGet"),
            Variant = StitchBadgeVariant.Success,
            Margin = new Padding(0, 0, 6, 4)
        };
        var localFirstBadge = new PillBadge
        {
            Text = LocalizationService.T("AboutBadgeLocalFirst"),
            Variant = StitchBadgeVariant.Neutral,
            Margin = new Padding(0, 0, 0, 4)
        };
        badgesFlow.Controls.AddRange([_aboutVersionBadge, zeroNuGetBadge, localFirstBadge]);
        titleBox.Controls.Add(badgesFlow, 0, 1);

        headFlow.Controls.Add(titleBox);
        heroGrid.Controls.Add(headFlow, 0, 0);

        var heroDesc = UiTheme.MarkSecondary(new Label
        {
            Text = LocalizationService.T("AboutHeroDesc"),
            Font = UiTheme.BodyMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 2, 0, 12)
        });
        _tabWrappableLabels[3].Add(heroDesc);
        heroGrid.Controls.Add(heroDesc, 0, 1);

        var heroActions = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        _copySystemInfoBtn.Text = LocalizationService.T("AboutCopySysInfoBtn");
        _copySystemInfoBtn.Variant = StitchButtonVariant.Primary;
        _copySystemInfoBtn.Height = 36;
        _copySystemInfoBtn.SizeToContent(182, 24);
        _copySystemInfoBtn.Margin = new Padding(0, 0, 8, 4);
        _copySystemInfoBtn.Click += (_, _) => CopyAboutSystemInfo();

        _copySystemInfoFeedbackTimer.Tick += (_, _) =>
        {
            _copySystemInfoFeedbackTimer.Stop();
            if (!IsDisposed && !Disposing)
                _copySystemInfoBtn.Text = LocalizationService.T("AboutCopySysInfoBtn");
        };

        var openFolderBtn = new RoundedButton
        {
            Text = LocalizationService.T("OpenDataFolderBtn"),
            Variant = StitchButtonVariant.Secondary,
            Height = 36,
            Margin = new Padding(0, 0, 0, 4)
        };
        openFolderBtn.SizeToContent(174, 24);
        openFolderBtn.Click += (_, _) =>
        {
            if (!AppSystemInfoService.TryOpenDataFolder(out var err))
                SetFeedback(err ?? LocalizationService.T("AboutOpenFolderFailed"), isError: true);
        };

        heroActions.Controls.AddRange([_copySystemInfoBtn, openFolderBtn]);
        heroGrid.Controls.Add(heroActions, 0, 2);
        heroCard.Controls.Add(heroGrid);

        // Card 2 — Technical & System Information (2-Column Compact Key-Value Table)
        var sysInfoCard = BuildAboutSystemInfoCard();

        // Card 3 — Core Capabilities (5 Concise Bullets)
        var capCard = BuildAboutBulletCard(
            "AboutCapTitle",
            ["AboutCap1", "AboutCap2", "AboutCap3", "AboutCap4", "AboutCap5"]);

        // Card 4 — Security, Privacy & Architecture (5 Bullets + 2-Line Data Flow Summary)
        var privCard = BuildAboutPrivacyCard();

        // Card 5 — What's New in This Release (Compact + Expand/Collapse)
        var whatsNewCard = BuildAboutWhatsNewCard();

        // Card 6 — Quick Tips (5 Current Bullets)
        var tipsCard = BuildAboutBulletCard(
            "AboutTipsTitle",
            ["AboutTips1", "AboutTips2", "AboutTips3", "AboutTips4", "AboutTips5"]);

        // Card 7 — Dedicated Developer, Copyright & Third-Party Notice Card
        var devCard = BuildAboutDeveloperCard();

        stack.Controls.Add(heroCard, 0, 0);
        stack.Controls.Add(sysInfoCard, 0, 1);
        stack.Controls.Add(capCard, 0, 2);
        stack.Controls.Add(privCard, 0, 3);
        stack.Controls.Add(whatsNewCard, 0, 4);
        stack.Controls.Add(tipsCard, 0, 5);
        stack.Controls.Add(devCard, 0, 6);
        return stack;
    }

    private Control BuildAboutSystemInfoCard()
    {
        var card = CreateSectionCard(bottomMargin: 12);
        var outer = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2
        });
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        outer.Controls.Add(new Label
        {
            Text = LocalizationService.T("AboutSysInfoTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 10)
        }, 0, 0);

        var kvGrid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 11,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });
        kvGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        kvGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void AddDynamicRow(int rowIndex, string keyLoc, Label valueLabel, bool monospace)
        {
            var keyLbl = UiTheme.MarkSecondary(new Label
            {
                Text = LocalizationService.T(keyLoc),
                Font = UiTheme.LabelSm,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(0, 3, 16, 4)
            });
            valueLabel.Font = monospace ? UiTheme.MonoSm : UiTheme.BodyMd;
            valueLabel.AutoSize = true;
            valueLabel.UseMnemonic = false;
            valueLabel.Margin = new Padding(0, 3, 0, 4);

            _aboutSysInfoKeyLabels.Add(keyLbl);
            _aboutSysInfoValueLabels.Add(valueLabel);
            kvGrid.Controls.Add(keyLbl, 0, rowIndex);
            kvGrid.Controls.Add(valueLabel, 1, rowIndex);
        }

        void AddStaticRow(int rowIndex, string keyLoc, string valLoc, bool monospace)
        {
            var valLbl = new Label { Text = LocalizationService.T(valLoc) };
            AddDynamicRow(rowIndex, keyLoc, valLbl, monospace);
        }

        AddDynamicRow(0, "AboutSysKey_Runtime", _aboutRuntimeValueLabel, monospace: true);
        AddStaticRow(1, "AboutSysKey_Ui", "AboutSysVal_Ui", monospace: false);
        AddStaticRow(2, "AboutSysKey_AiEngine", "AboutSysVal_AiEngine", monospace: true);
        AddDynamicRow(3, "AboutSysKey_Model", _aboutActiveModelValueLabel, monospace: true);
        AddStaticRow(4, "AboutSysKey_Ocr", "AboutSysVal_Ocr", monospace: true);
        AddStaticRow(5, "AboutSysKey_Audio", "AboutSysVal_Audio", monospace: true);
        AddStaticRow(6, "AboutSysKey_Storage", "AboutSysVal_Storage", monospace: true);
        AddDynamicRow(7, "AboutSysKey_Os", _aboutOsValueLabel, monospace: true);
        AddDynamicRow(8, "AboutSysKey_Dpi", _aboutDpiValueLabel, monospace: true);
        AddDynamicRow(9, "AboutSysKey_ThemeLang", _aboutThemeLangValueLabel, monospace: false);
        AddDynamicRow(10, "AboutSysKey_Deps", _aboutDependenciesValueLabel, monospace: false);

        outer.Controls.Add(kvGrid, 0, 1);
        card.Controls.Add(outer);
        return card;
    }

    private Control BuildAboutBulletCard(string titleKey, string[] itemKeys, int bottomMargin = 12)
    {
        var card = CreateSectionCard(bottomMargin: bottomMargin);
        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 1 + itemKeys.Length
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T(titleKey),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 8)
        }, 0, 0);

        for (var i = 0; i < itemKeys.Length; i++)
        {
            var lbl = UiTheme.MarkSecondary(new Label
            {
                Text = LocalizationService.T(itemKeys[i]),
                Font = UiTheme.BodyMd,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(0, 2, 0, i == itemKeys.Length - 1 ? 2 : 6)
            });
            _tabWrappableLabels[3].Add(lbl);
            grid.Controls.Add(lbl, 0, 1 + i);
        }

        card.Controls.Add(grid);
        return card;
    }

    private Control BuildAboutPrivacyCard()
    {
        string[] itemKeys = ["AboutPriv1", "AboutPriv2", "AboutPriv3", "AboutPriv4", "AboutPriv5"];
        var card = CreateSectionCard(bottomMargin: 12);
        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 1 + itemKeys.Length + 3
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("AboutPrivTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 8)
        }, 0, 0);

        for (var i = 0; i < itemKeys.Length; i++)
        {
            var lbl = UiTheme.MarkSecondary(new Label
            {
                Text = LocalizationService.T(itemKeys[i]),
                Font = UiTheme.BodyMd,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(0, 2, 0, i == itemKeys.Length - 1 ? 8 : 6)
            });
            _tabWrappableLabels[3].Add(lbl);
            grid.Controls.Add(lbl, 0, 1 + i);
        }

        var divider = new Panel
        {
            Dock = DockStyle.Top,
            Height = 1,
            Tag = "THEME_DIVIDER",
            BackColor = UiTheme.Border,
            Margin = new Padding(0, 2, 0, 8)
        };
        grid.Controls.Add(divider, 0, 1 + itemKeys.Length);

        var localFlowLbl = new Label
        {
            Text = LocalizationService.T("AboutDataFlowLocal"),
            Font = UiTheme.LabelSm,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4)
        };
        _tabWrappableLabels[3].Add(localFlowLbl);
        grid.Controls.Add(localFlowLbl, 0, 2 + itemKeys.Length);

        var cloudFlowLbl = UiTheme.MarkSecondary(new Label
        {
            Text = LocalizationService.T("AboutDataFlowCloud"),
            Font = UiTheme.LabelSm,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 2)
        });
        _tabWrappableLabels[3].Add(cloudFlowLbl);
        grid.Controls.Add(cloudFlowLbl, 0, 3 + itemKeys.Length);

        card.Controls.Add(grid);
        return card;
    }

    private Control BuildAboutWhatsNewCard()
    {
        string[] primaryKeys = ["AboutWhatsNew1", "AboutWhatsNew2", "AboutWhatsNew3", "AboutWhatsNew4"];
        string[] extraKeys = ["AboutWhatsNew5", "AboutWhatsNew6", "AboutWhatsNew7"];

        var card = CreateSectionCard(bottomMargin: 12);
        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 1 + primaryKeys.Length + 2
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        grid.Controls.Add(new Label
        {
            Text = LocalizationService.T("AboutWhatsNewTitle"),
            Font = UiTheme.TitleMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 8)
        }, 0, 0);

        for (var i = 0; i < primaryKeys.Length; i++)
        {
            var lbl = UiTheme.MarkSecondary(new Label
            {
                Text = LocalizationService.T(primaryKeys[i]),
                Font = UiTheme.BodyMd,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(0, 2, 0, 6)
            });
            _tabWrappableLabels[3].Add(lbl);
            grid.Controls.Add(lbl, 0, 1 + i);
        }

        var extraGrid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = extraKeys.Length,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });
        extraGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        for (var i = 0; i < extraKeys.Length; i++)
        {
            var lbl = UiTheme.MarkSecondary(new Label
            {
                Text = LocalizationService.T(extraKeys[i]),
                Font = UiTheme.BodyMd,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(0, 2, 0, 6)
            });
            _tabWrappableLabels[3].Add(lbl);
            extraGrid.Controls.Add(lbl, 0, i);
        }

        _aboutExtraWhatsNewPanel = UiTheme.MarkCardBg(new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Visible = false,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });
        _aboutExtraWhatsNewPanel.Controls.Add(extraGrid);
        grid.Controls.Add(_aboutExtraWhatsNewPanel, 0, 1 + primaryKeys.Length);

        _aboutWhatsNewToggleBtn = new RoundedButton
        {
            Text = LocalizationService.T("AboutShowAllBtn"),
            Variant = StitchButtonVariant.Secondary,
            Font = UiTheme.LabelSm,
            Height = 28,
            CornerRadius = 6,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 0, 0)
        };
        _aboutWhatsNewToggleBtn.SizeToContent(116, 20);
        _aboutWhatsNewToggleBtn.Click += (_, _) => ToggleAboutWhatsNew();
        grid.Controls.Add(_aboutWhatsNewToggleBtn, 0, 2 + primaryKeys.Length);

        card.Controls.Add(grid);
        return card;
    }

    private void ToggleAboutWhatsNew()
    {
        if (_aboutExtraWhatsNewPanel is null || _aboutWhatsNewToggleBtn is null)
            return;

        _aboutWhatsNewExpanded = !_aboutWhatsNewExpanded;
        var tabPanel = _tabPanels[3];
        tabPanel.SuspendLayout();
        try
        {
            _aboutExtraWhatsNewPanel.Visible = _aboutWhatsNewExpanded;
            _aboutWhatsNewToggleBtn.Text = LocalizationService.T(
                _aboutWhatsNewExpanded ? "AboutCollapseBtn" : "AboutShowAllBtn");
            _aboutWhatsNewToggleBtn.SizeToContent(116, 20);
            UpdateWordWrapWidths(force: true);
        }
        finally
        {
            tabPanel.ResumeLayout(true);
        }
    }

    private Control BuildAboutDeveloperCard()
    {
        var card = CreateSectionCard(bottomMargin: 8);
        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _devSignatureBadge.Dock = DockStyle.Top;
        _devSignatureBadge.Margin = new Padding(0, 0, 0, 10);
        _devSignatureBadge.DeveloperName = "Recep Arda KAHRAMAN";
        _devSignatureBadge.RoleBadgeText = LocalizationService.T("AboutDevRolePill");
        _devSignatureBadge.SubtitleText = LocalizationService.T("AboutTechLineCompact");
        _devSignatureBadge.RecalculateHeight();
        grid.RowCount = 4;
        grid.Controls.Add(_devSignatureBadge, 0, 0);

        var linksFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(0)
        });

        RoundedButton MakeLinkButton(string locKey, string targetUrl, int minWidth)
        {
            var btn = new RoundedButton
            {
                Text = LocalizationService.T(locKey),
                Variant = StitchButtonVariant.Secondary,
                Font = UiTheme.LabelSm,
                Height = 32,
                CornerRadius = 7,
                Margin = new Padding(0, 0, 8, 4)
            };
            btn.SizeToContent(minWidth, 20);
            btn.Click += (_, _) =>
            {
                try
                {
                    using var _ = Process.Start(new ProcessStartInfo(targetUrl) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    SetFeedback(ex.Message, isError: true);
                }
            };
            return btn;
        }

        linksFlow.Controls.AddRange(
        [
            MakeLinkButton("AboutGitHubRepoBtn", GitHubRepoUrl, 126),
            MakeLinkButton("AboutFeedbackBtn", GitHubIssuesUrl, 140),
            MakeLinkButton("AboutWebAppBtn", LiveWebAppUrl, 124)
        ]);
        grid.Controls.Add(linksFlow, 0, 1);

        var copyrightLbl = new Label
        {
            Text = LocalizationService.T("AboutCopyrightLine"),
            Font = UiTheme.LabelSm,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 4)
        };
        _tabWrappableLabels[3].Add(copyrightLbl);
        grid.Controls.Add(copyrightLbl, 0, 2);

        var thirdPartyLbl = UiTheme.MarkSecondary(new Label
        {
            Text = LocalizationService.T("AboutThirdPartyNotice"),
            Font = UiTheme.LabelSm,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 2)
        });
        _tabWrappableLabels[3].Add(thirdPartyLbl);
        grid.Controls.Add(thirdPartyLbl, 0, 3);

        card.Controls.Add(grid);
        return card;
    }

    private AppSettings GetEffectiveSettingsForAbout()
    {
        var settings = _settingsStore.Load();
        if (!string.IsNullOrWhiteSpace(_modelCombo.Text))
            settings.ModelName = _modelCombo.Text.Trim();
        settings.ThemeMode = UiTheme.CurrentThemeMode;
        settings.IsDarkMode = UiTheme.IsDarkMode;
        return settings;
    }

    private void RefreshAboutSystemInfo()
    {
        var snapshot = AppSystemInfoService.Capture(GetEffectiveSettingsForAbout(), DeviceDpi);
        _aboutVersionBadge.Text = $"{snapshot.AppVersion} · .NET 11 WinForms";
        _aboutRuntimeValueLabel.Text = snapshot.RuntimeDescription;
        _aboutActiveModelValueLabel.Text = snapshot.ActiveModel;
        _aboutOsValueLabel.Text = $"{snapshot.OsDescription} ({snapshot.Architecture})";
        _aboutDpiValueLabel.Text = snapshot.DpiDisplay;
        _aboutThemeLangValueLabel.Text = $"{snapshot.ThemeModeDisplay} · {snapshot.LanguageDisplay}";
        _aboutDependenciesValueLabel.Text = snapshot.DependencyStatus;
        _devSignatureBadge.SubtitleText = string.Format(
            LocalizationService.T("AboutDevSubtitleFormat"),
            snapshot.AppVersion);
        _devSignatureBadge.RecalculateHeight();
    }

    private void CopyAboutSystemInfo()
    {
        var ok = AppSystemInfoService.TryCopySystemInfo(GetEffectiveSettingsForAbout(), DeviceDpi);
        if (!ok)
        {
            SetFeedback(LocalizationService.T("AboutCopySysInfoFailed"), isError: true);
            return;
        }

        _copySystemInfoBtn.Text = LocalizationService.T("AboutCopiedBtn");
        _copySystemInfoFeedbackTimer.Stop();
        _copySystemInfoFeedbackTimer.Start();
    }

    private static RoundedCardPanel CreateSectionCard(int bottomMargin) => new()
    {
        Dock = DockStyle.Top,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Role = CardSurfaceRole.Card,
        CornerRadius = 12,
        Padding = new Padding(18, 16, 18, 16),
        Margin = new Padding(0, 0, 0, bottomMargin)
    };

    private static void ConfigureWrappedCheckBox(CheckBox check, string text, Padding margin)
    {
        check.Text = text;
        check.Font = UiTheme.BodyMd;
        check.AutoSize = true;
        check.UseMnemonic = false;
        check.Margin = margin;
    }

    private void ShowApiKeyGuideDialog()
    {
        using var guide = new Form
        {
            Text = LocalizationService.T("ApiGuideTitle"),
            AutoScaleMode = AutoScaleMode.Dpi,
            Size = new Size(560, 380),
            MinimumSize = new Size(540, 350),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            Icon = AppIconGenerator.GetAppIcon(),
            Font = UiTheme.BodyMd
        };

        var footerBar = UiTheme.MarkSurface(new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 54,
            Padding = new Padding(16, 8, 16, 14)
        });

        var okBtn = new RoundedButton
        {
            Text = LocalizationService.T("ApiGuideGotIt"),
            Variant = StitchButtonVariant.Primary,
            Height = 32,
            Dock = DockStyle.Right
        };
        okBtn.SizeToContent(110, 26);
        okBtn.Click += (_, _) => guide.Close();
        footerBar.Controls.Add(okBtn);

        var bodyScroll = UiTheme.MarkSurface(new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(22, 18, 22, 10)
        });
        UiTheme.ApplyScrollbarTheme(bodyScroll);

        var content = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 5
        });
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        const int wrapW = 480;
        content.Controls.Add(new Label
        {
            Text = LocalizationService.T("ApiGuideTitle"),
            Font = UiTheme.HeadlineMd,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 12)
        }, 0, 0);

        content.Controls.Add(new Label
        {
            Text = LocalizationService.T("ApiGuideStep1"),
            Font = UiTheme.BodyMd,
            AutoSize = true,
            UseMnemonic = false,
            MaximumSize = new Size(wrapW, 0),
            Margin = new Padding(0, 0, 0, 4)
        }, 0, 1);

        var link = new LinkLabel
        {
            Text = ApiStudioKeyUrl,
            Font = UiTheme.MonoMd,
            AutoSize = true,
            LinkColor = UiTheme.Primary,
            ActiveLinkColor = UiTheme.PrimaryHover,
            VisitedLinkColor = UiTheme.Primary,
            Margin = new Padding(12, 0, 0, 10)
        };
        link.LinkClicked += (_, _) =>
        {
            Process.Start(new ProcessStartInfo(ApiStudioKeyUrl) { UseShellExecute = true });
        };
        content.Controls.Add(link, 0, 2);

        content.Controls.Add(new Label
        {
            Text = LocalizationService.T("ApiGuideStep2"),
            Font = UiTheme.BodyMd,
            AutoSize = true,
            UseMnemonic = false,
            MaximumSize = new Size(wrapW, 0),
            Margin = new Padding(0, 0, 0, 10)
        }, 0, 3);

        content.Controls.Add(new Label
        {
            Text = LocalizationService.T("ApiGuideStep3"),
            Font = UiTheme.BodyMd,
            AutoSize = true,
            UseMnemonic = false,
            MaximumSize = new Size(wrapW, 0),
            Margin = new Padding(0, 0, 0, 8)
        }, 0, 4);

        bodyScroll.Controls.Add(content);

        // WinForms Dock order: Fill first, then Bottom so footer is always pinned cleanly
        guide.Controls.Add(bodyScroll);
        guide.Controls.Add(footerBar);
        guide.AcceptButton = okBtn;
        guide.CancelButton = okBtn;

        UiTheme.ApplyTheme(guide);
        guide.ShowDialog(this);
    }

    private void OnThemeModeSelectionChanged()
    {
        if (_isLoadingValues) return;
        var mode = _themeModeCombo.SelectedIndex switch
        {
            1 => AppThemeMode.Dark,
            2 => AppThemeMode.System,
            _ => AppThemeMode.Light
        };
        UiTheme.SetThemeMode(mode, _settingsStore);
    }

    private void OnVisualEffectChanged()
    {
        if (_isLoadingValues) return;
        UiTheme.SetCursorTrailEnabled(_cursorTrailCheck.Checked, _settingsStore);
    }

    private void OnSmartClipboardChanged()
    {
        if (_isLoadingValues) return;
        var settings = _settingsStore.Load();
        settings.EnableSmartClipboardMonitor = _smartClipboardCheck.Checked;
        settings.AutoStopOnSilence = _autoStopOnSilenceCheck.Checked;
        settings.AutoSendVoiceFollowUp = _autoSendVoiceCheck.Checked;
        settings.PreferredMicDeviceIndex = GetSelectedMicDeviceIndex();
        settings.MicSensitivity = _micSensitivityTrack.Value;
        var delayIdx = _silenceDelayCombo.SelectedIndex;
        settings.SilenceAutoSendSeconds = delayIdx >= 0 && delayIdx < SilenceDelayOptions.Length
            ? SilenceDelayOptions[delayIdx]
            : 1.7;
        _settingsStore.Save(settings);
        _onSettingsChanged?.Invoke();
    }

    private void OnFloatingOptionChanged()
    {
        if (_isLoadingValues) return;
        var settings = _settingsStore.Load();
        settings.ShowFloatingWidget = _showFloatingWidgetCheck.Checked;
        settings.EnableWidgetSheen = _widgetSheenCheck.Checked;
        _settingsStore.Save(settings);
        _onSettingsChanged?.Invoke();
    }

    private void ResetVisualDefaults()
    {
        if (!AppNoticeDialog.ShowConfirm(this, LocalizationService.T("ConfirmTitle"), LocalizationService.T("ResetUiConfirm"), AppNoticeKind.Warning))
            return;

        var settings = _settingsStore.Load();
        settings.IsDarkMode = false;
        settings.ThemeMode = AppThemeMode.Light;
        settings.EnableCursorTrail = true;
        settings.ShowFloatingWidget = true;
        settings.EnableWidgetSheen = true;
        settings.FloatingWidgetX = null;
        settings.FloatingWidgetY = null;
        settings.MinimizeToTrayOnClose = true;
        settings.RequirePreviewConfirmation = true;
        settings.EnablePrivacyGuard = true;
        settings.AutoMaskBeforeSend = false;
        settings.PrivacyAutoScanScreenshots = true;
        settings.PrivacyMaskSecrets = true;
        settings.PrivacyMaskFinanceId = true;
        settings.PrivacyMaskContact = true;
        settings.AutoSendVoiceFollowUp = false;
        settings.AutoStopOnSilence = true;
        settings.PreferredMicDeviceIndex = -1;
        settings.MicSensitivity = 50;
        settings.SilenceAutoSendSeconds = 1.7;
        settings.CsvDelimiter = ";";
        _settingsStore.Save(settings);

        UiTheme.SetThemeMode(AppThemeMode.Light, _settingsStore);
        UiTheme.SetCursorTrailEnabled(true, _settingsStore);
        LoadValues();
        _onSettingsChanged?.Invoke();
        SetFeedback(LocalizationService.T("ResetUiDone"), isError: false);
    }

    private void UpdateWordWrapWidths(bool force = false)
    {
        var tabWidth = _tabHost.ClientSize.Width;
        var footerWidth = ClientSize.Width;
        var widthChanged = tabWidth != _lastWrapTabWidth || footerWidth != _lastWrapFooterWidth;
        var activeTab = Math.Clamp(_activeTabIndex, 0, _tabPanels.Length - 1);

        if (!force && !widthChanged && !_tabWrapDirty[activeTab])
            return;

        if (widthChanged)
        {
            _lastWrapTabWidth = tabWidth;
            _lastWrapFooterWidth = footerWidth;
            for (var i = 0; i < _tabWrapDirty.Length; i++)
                _tabWrapDirty[i] = true;
        }

        static void SetMaxWidthIfChanged(Control control, int width)
        {
            var target = new Size(width, 0);
            if (control.MaximumSize != target)
                control.MaximumSize = target;
        }

        var activePanel = _tabPanels[activeTab];
        SuspendLayout();
        activePanel?.SuspendLayout();
        try
        {
            var scrollW = Math.Max(320, tabWidth - 108);
            var footerW = Math.Max(320, footerWidth - 52);

            if (widthChanged || force)
            {
                foreach (var lbl in _headerWrappableLabels)
                    SetMaxWidthIfChanged(lbl, footerW);
                SetMaxWidthIfChanged(_feedbackLabel, footerW);
            }

            foreach (var lbl in _tabWrappableLabels[activeTab])
                SetMaxWidthIfChanged(lbl, scrollW);

            var subCheckW = Math.Max(280, scrollW - 24);
            switch (activeTab)
            {
                case 0:
                    SetMaxWidthIfChanged(_previewConfirmCheck, scrollW);
                    SetMaxWidthIfChanged(_enablePrivacyGuardCheck, scrollW);
                    SetMaxWidthIfChanged(_autoMaskBeforeSendCheck, subCheckW);
                    SetMaxWidthIfChanged(_privacyAutoScanScreenshotsCheck, subCheckW);
                    SetMaxWidthIfChanged(_privacyMaskSecretsCheck, subCheckW);
                    SetMaxWidthIfChanged(_privacyMaskFinanceIdCheck, subCheckW);
                    SetMaxWidthIfChanged(_privacyMaskContactCheck, subCheckW);
                    break;
                case 1:
                    SetMaxWidthIfChanged(_startWithWindowsCheck, scrollW);
                    SetMaxWidthIfChanged(_minimizeToTrayCheck, scrollW);
                    SetMaxWidthIfChanged(_smartClipboardCheck, scrollW);
                    SetMaxWidthIfChanged(_autoStopOnSilenceCheck, scrollW);
                    SetMaxWidthIfChanged(_autoSendVoiceCheck, scrollW);
                    break;
                case 2:
                    SetMaxWidthIfChanged(_cursorTrailCheck, scrollW);
                    SetMaxWidthIfChanged(_showFloatingWidgetCheck, scrollW);
                    SetMaxWidthIfChanged(_widgetSheenCheck, scrollW);
                    break;
                case 3:
                    var sysKeyW = Math.Clamp((int)(scrollW * 0.36), 124, 196);
                    var sysValW = Math.Max(150, scrollW - sysKeyW - 24);
                    foreach (var keyLbl in _aboutSysInfoKeyLabels)
                        SetMaxWidthIfChanged(keyLbl, sysKeyW);
                    foreach (var valLbl in _aboutSysInfoValueLabels)
                        SetMaxWidthIfChanged(valLbl, sysValW);
                    break;
            }

            _tabWrapDirty[activeTab] = false;
        }
        finally
        {
            activePanel?.ResumeLayout(performLayout: true);
            ResumeLayout(performLayout: true);
        }
    }

    private void LoadValues()
    {
        _isLoadingValues = true;
        try
        {
            var settings = _settingsStore.Load();
            var hasEnv = _settingsStore.HasEnvironmentApiKey();
            var effectiveKey = _settingsStore.GetEffectiveApiKey();

            if (hasEnv)
            {
                _apiSourceBadge.Text = "GEMINI_API_KEY";
                _apiSourceBadge.Variant = StitchBadgeVariant.Success;
            }
            else if (!string.IsNullOrWhiteSpace(effectiveKey))
            {
                _apiSourceBadge.Text = LocalizationService.IsEnglish ? "DPAPI Encrypted" : "DPAPI Şifreli";
                _apiSourceBadge.Variant = StitchBadgeVariant.Primary;
                _apiKeyInput.InnerTextBox.Text = effectiveKey;
            }
            else
            {
                _apiSourceBadge.Text = LocalizationService.IsEnglish ? "Key Required" : "Anahtar Gerekli";
                _apiSourceBadge.Variant = StitchBadgeVariant.Warning;
            }

            _modelCombo.Text = string.IsNullOrWhiteSpace(settings.ModelName) ? GeminiService.DefaultModel : settings.ModelName;
            var thinkingIdx = Array.FindIndex(ThinkingLevelKeys, k => k.Equals(settings.ThinkingLevel, StringComparison.OrdinalIgnoreCase));
            _thinkingLevelCombo.SelectedIndex = thinkingIdx >= 0 ? thinkingIdx : 0;
            _csvDelimiterCombo.SelectedIndex = settings.CsvDelimiter == "," ? 1 : 0;
            _previewConfirmCheck.Checked = settings.RequirePreviewConfirmation;
            _enablePrivacyGuardCheck.Checked = settings.EnablePrivacyGuard;
            _autoMaskBeforeSendCheck.Checked = settings.AutoMaskBeforeSend;
            _privacyAutoScanScreenshotsCheck.Checked = settings.PrivacyAutoScanScreenshots;
            _privacyMaskSecretsCheck.Checked = settings.PrivacyMaskSecrets;
            _privacyMaskFinanceIdCheck.Checked = settings.PrivacyMaskFinanceId;
            _privacyMaskContactCheck.Checked = settings.PrivacyMaskContact;
            SyncPrivacyGuardChildStates();
            _startWithWindowsCheck.Checked = settings.StartWithWindows || ContextMenuRegistrar.IsStartWithWindowsEnabled();
            _minimizeToTrayCheck.Checked = settings.MinimizeToTrayOnClose;
            _smartClipboardCheck.Checked = settings.EnableSmartClipboardMonitor;
            _autoStopOnSilenceCheck.Checked = settings.AutoStopOnSilence;
            _autoSendVoiceCheck.Checked = settings.AutoSendVoiceFollowUp;

            PopulateMicDevices(settings.PreferredMicDeviceIndex);
            _micSensitivityTrack.Value = Math.Clamp(settings.MicSensitivity, _micSensitivityTrack.Minimum, _micSensitivityTrack.Maximum);
            var closestDelayIdx = 1;
            var bestDiff = double.MaxValue;
            for (var i = 0; i < SilenceDelayOptions.Length; i++)
            {
                var diff = Math.Abs(SilenceDelayOptions[i] - settings.SilenceAutoSendSeconds);
                if (diff < bestDiff) { bestDiff = diff; closestDelayIdx = i; }
            }
            if (closestDelayIdx < _silenceDelayCombo.Items.Count)
                _silenceDelayCombo.SelectedIndex = closestDelayIdx;
            _silenceDelayCombo.Enabled = _autoStopOnSilenceCheck.Checked;
            SyncMicTestThresholdMarker();
            RefreshFolderShortcutsSummary();
            var resolvedThemeMode = settings.ThemeMode ?? (settings.IsDarkMode ? AppThemeMode.Dark : AppThemeMode.Light);
            _themeModeCombo.SelectedIndex = resolvedThemeMode switch
            {
                AppThemeMode.Dark => 1,
                AppThemeMode.System => 2,
                _ => 0
            };
            _cursorTrailCheck.Checked = settings.EnableCursorTrail;
            _showFloatingWidgetCheck.Checked = settings.ShowFloatingWidget;
            _widgetSheenCheck.Checked = settings.EnableWidgetSheen;
            _cloudBaseUrlInput.InnerTextBox.Text = string.IsNullOrWhiteSpace(settings.CloudApiBaseUrl)
                ? CloudSyncService.DefaultBaseUrl
                : settings.CloudApiBaseUrl;
            if (!string.IsNullOrWhiteSpace(settings.CloudUserEmail))
                _cloudEmailInput.InnerTextBox.Text = settings.CloudUserEmail;
            if (!string.IsNullOrWhiteSpace(settings.CloudUserDisplayName))
                _cloudDisplayNameInput.InnerTextBox.Text = settings.CloudUserDisplayName;
            RefreshCloudSessionUi();
            RefreshAboutSystemInfo();
        }
        finally
        {
            _isLoadingValues = false;
        }
    }

    private void SaveValues()
    {
        var settings = _settingsStore.Load();
        settings.ModelName = string.IsNullOrWhiteSpace(_modelCombo.Text) ? GeminiService.DefaultModel : _modelCombo.Text.Trim();
        var tIdx = _thinkingLevelCombo.SelectedIndex;
        settings.ThinkingLevel = tIdx >= 0 && tIdx < ThinkingLevelKeys.Length ? ThinkingLevelKeys[tIdx] : "Auto";
        settings.CsvDelimiter = _csvDelimiterCombo.SelectedIndex == 1 ? "," : ";";
        settings.RequirePreviewConfirmation = _previewConfirmCheck.Checked;
        settings.EnablePrivacyGuard = _enablePrivacyGuardCheck.Checked;
        settings.AutoMaskBeforeSend = _autoMaskBeforeSendCheck.Checked;
        settings.PrivacyAutoScanScreenshots = _privacyAutoScanScreenshotsCheck.Checked;
        settings.PrivacyMaskSecrets = _privacyMaskSecretsCheck.Checked;
        settings.PrivacyMaskFinanceId = _privacyMaskFinanceIdCheck.Checked;
        settings.PrivacyMaskContact = _privacyMaskContactCheck.Checked;
        settings.StartWithWindows = _startWithWindowsCheck.Checked;
        settings.MinimizeToTrayOnClose = _minimizeToTrayCheck.Checked;
        settings.EnableSmartClipboardMonitor = _smartClipboardCheck.Checked;
        settings.AutoStopOnSilence = _autoStopOnSilenceCheck.Checked;
        settings.AutoSendVoiceFollowUp = _autoSendVoiceCheck.Checked;
        settings.PreferredMicDeviceIndex = GetSelectedMicDeviceIndex();
        settings.MicSensitivity = _micSensitivityTrack.Value;
        var delayIdx = _silenceDelayCombo.SelectedIndex;
        settings.SilenceAutoSendSeconds = delayIdx >= 0 && delayIdx < SilenceDelayOptions.Length
            ? SilenceDelayOptions[delayIdx]
            : 1.7;
        settings.ShowFloatingWidget = _showFloatingWidgetCheck.Checked;
        settings.EnableWidgetSheen = _widgetSheenCheck.Checked;
        settings.EnableCursorTrail = _cursorTrailCheck.Checked;
        settings.ThemeMode = UiTheme.CurrentThemeMode;
        settings.IsDarkMode = UiTheme.IsDarkMode;
        settings.CloudApiBaseUrl = string.IsNullOrWhiteSpace(_cloudBaseUrlInput.InnerTextBox.Text)
            ? null
            : CloudSyncService.NormalizeBaseUrl(_cloudBaseUrlInput.InnerTextBox.Text);
        _settingsStore.Save(settings);

        try
        {
            ContextMenuRegistrar.SetStartWithWindows(settings.StartWithWindows);
        }
        catch (Exception ex)
        {
            SetFeedback($"Başlangıç kaydı hatası: {ex.Message}", isError: true);
        }

        if (!_settingsStore.HasEnvironmentApiKey() && !string.IsNullOrWhiteSpace(_apiKeyInput.InnerTextBox.Text))
            _settingsStore.SaveApiKey(_apiKeyInput.InnerTextBox.Text);

        UiTheme.SetCursorTrailEnabled(settings.EnableCursorTrail);
        LoadValues();
        _onSettingsChanged?.Invoke();
    }

    private async Task RefreshModelsFromApiAsync()
    {
        var typedKey = _apiKeyInput.InnerTextBox.Text.Trim();
        var effectiveKey = !string.IsNullOrWhiteSpace(typedKey)
            ? typedKey
            : (_settingsStore.GetEffectiveApiKey() ?? string.Empty);

        _refreshModelsBtn.Enabled = false;
        SetFeedback(LocalizationService.T("RefreshingModelsMsg"), isError: false);
        try
        {
            var (ok, models, message) = await _geminiService.ListAvailableModelsAsync(effectiveKey);
            if (ok && models.Count > 0)
            {
                var currentSelection = _modelCombo.Text.Trim();
                _modelCombo.BeginUpdate();
                try
                {
                    _modelCombo.Items.Clear();
                    _modelCombo.Items.AddRange([.. models]);
                    _modelCombo.Text = string.IsNullOrWhiteSpace(currentSelection)
                        ? models[0]
                        : currentSelection;
                }
                finally
                {
                    _modelCombo.EndUpdate();
                }
            }

            SetFeedback(message, isError: !ok);
        }
        finally
        {
            if (!IsDisposed)
                _refreshModelsBtn.Enabled = true;
        }
    }

    private async Task TestConnectionAsync(RoundedButton btn)
    {
        SaveValues();
        var key = _settingsStore.GetEffectiveApiKey();
        var model = _settingsStore.Load().ModelName;

        btn.Enabled = false;
        SetFeedback($"{model} (maxOutputTokens: 16)...", isError: false);
        try
        {
            var (ok, message, _) = await _geminiService.TestConnectionAsync(key ?? string.Empty, model);
            SetFeedback(message, isError: !ok);
        }
        finally
        {
            btn.Enabled = true;
        }
    }

    private void RefreshMenuStatus()
    {
        var status = ContextMenuRegistrar.GetStatus();
        _menuStatusBadge.Text = status.ClassicMenuRegistered
            ? LocalizationService.T("Win11MenuActive")
            : LocalizationService.T("Win11MenuInactive");
        _menuStatusBadge.Variant = status.ClassicMenuRegistered ? StitchBadgeVariant.Success : StitchBadgeVariant.Warning;
        _menuDetailLabel.Text = status.DetailMessage;
        UpdateWordWrapWidths();
    }

    private void SetFeedback(string message, bool isError)
    {
        RunOnUiThread(() =>
        {
            _feedbackLabel.Text = message;
            _feedbackLabel.ForeColor = isError ? UiTheme.Error : UiTheme.Secondary;
            UpdateWordWrapWidths();
        });
    }

    private void RunOnUiThread(Action action)
    {
        if (IsDisposed || Disposing)
            return;

        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (!IsDisposed && !Disposing)
                        action();
                }));
            }
            catch (ObjectDisposedException)
            {
                // Form disposed while async callback was queued.
            }
            return;
        }

        action();
    }

    private void RefreshCloudSessionUi()
    {
        RunOnUiThread(() =>
        {
            var signedIn = _cloudSyncService.HasActiveSession(out var email, out var roles);
            var settings = _settingsStore.Load();

            if (signedIn && !string.IsNullOrWhiteSpace(email))
            {
                var roleText = string.Join(", ", roles);
                var display = string.IsNullOrWhiteSpace(settings.CloudUserDisplayName)
                    ? email
                    : $"{settings.CloudUserDisplayName} ({email})";

                _cloudStatusBadge.Text = LocalizationService.T("CloudStatusSignedIn");
                _cloudStatusBadge.Variant = StitchBadgeVariant.Success;
                _cloudAccountInfoLabel.Text = LocalizationService.IsEnglish
                    ? $"Active account: {display} · Roles: {roleText}"
                    : $"Aktif hesap: {display} · Roller: {roleText}";
            }
            else
            {
                _cloudStatusBadge.Text = LocalizationService.T("CloudStatusOffline");
                _cloudStatusBadge.Variant = StitchBadgeVariant.Neutral;
                _cloudAccountInfoLabel.Text = LocalizationService.IsEnglish
                    ? "Not signed in — running in local offline mode."
                    : "Oturum açık değil — yerel çevrimdışı modda çalışılıyor.";
                _cloudSyncSummaryLabel.Text = string.Empty;
            }

            _cloudLogoutBtn.Enabled = signedIn;
            _cloudPushLatestBtn.Enabled = signedIn;
            _cloudRefreshBtn.Enabled = signedIn;
            UpdateWordWrapWidths();
        });
    }

    private void SetCloudButtonsBusy(bool busy)
    {
        RunOnUiThread(() =>
        {
            _cloudTestHealthBtn.Enabled = !busy;
            _cloudLoginBtn.Enabled = !busy;
            _cloudRegisterBtn.Enabled = !busy;
            if (busy)
            {
                _cloudLogoutBtn.Enabled = false;
                _cloudPushLatestBtn.Enabled = false;
                _cloudRefreshBtn.Enabled = false;
            }
            else
            {
                RefreshCloudSessionUi();
            }
        });
    }

    private string GetCloudBaseUrlInput()
    {
        var raw = _cloudBaseUrlInput.InnerTextBox.Text.Trim();
        var normalized = CloudSyncService.NormalizeBaseUrl(raw);
        _settingsStore.SaveCloudBaseUrl(normalized);
        return normalized;
    }

    private async Task TestCloudHealthAsync()
    {
        var baseUrl = GetCloudBaseUrlInput();
        SetCloudButtonsBusy(true);
        try
        {
            var result = await _cloudSyncService.TestHealthAsync(baseUrl, _cloudCts.Token);
            if (result.Success)
                SetFeedback($"{LocalizationService.T("CloudHealthOk")} ({baseUrl})", isError: false);
            else
                SetFeedback(result.ErrorMessage ?? LocalizationService.T("CloudUnreachableError"), isError: true);
        }
        catch (OperationCanceledException)
        {
            // Dialog closed during request.
        }
        finally
        {
            SetCloudButtonsBusy(false);
        }
    }

    private async Task CloudLoginAsync()
    {
        var baseUrl = GetCloudBaseUrlInput();
        var email = _cloudEmailInput.InnerTextBox.Text.Trim();
        var password = _cloudPasswordInput.InnerTextBox.Text;

        SetCloudButtonsBusy(true);
        try
        {
            var result = await _cloudSyncService.LoginAsync(baseUrl, email, password, _cloudCts.Token);
            if (result.Success && result.Data is not null)
            {
                RunOnUiThread(() => _cloudPasswordInput.InnerTextBox.Text = string.Empty);
                var roles = string.Join(", ", result.Data.User.Roles);
                SetFeedback(
                    LocalizationService.IsEnglish
                        ? $"Signed in as {result.Data.User.Email} ({roles})."
                        : $"{result.Data.User.Email} ({roles}) olarak giriş yapıldı.",
                    isError: false);
            }
            else
            {
                SetFeedback(result.ErrorMessage ?? LocalizationService.T("CloudUnreachableError"), isError: true);
            }
        }
        catch (OperationCanceledException)
        {
            // Dialog closed during request.
        }
        finally
        {
            SetCloudButtonsBusy(false);
        }
    }

    private async Task CloudRegisterAsync()
    {
        var baseUrl = GetCloudBaseUrlInput();
        var email = _cloudEmailInput.InnerTextBox.Text.Trim();
        var password = _cloudPasswordInput.InnerTextBox.Text;
        var displayName = _cloudDisplayNameInput.InnerTextBox.Text.Trim();

        SetCloudButtonsBusy(true);
        try
        {
            var result = await _cloudSyncService.RegisterAsync(baseUrl, email, password, displayName, _cloudCts.Token);
            if (result.Success && result.Data is not null)
            {
                RunOnUiThread(() => _cloudPasswordInput.InnerTextBox.Text = string.Empty);
                SetFeedback(
                    LocalizationService.IsEnglish
                        ? $"Account registered and signed in: {result.Data.User.Email}."
                        : $"Hesap oluşturuldu ve giriş yapıldı: {result.Data.User.Email}.",
                    isError: false);
            }
            else
            {
                SetFeedback(result.ErrorMessage ?? LocalizationService.T("CloudUnreachableError"), isError: true);
            }
        }
        catch (OperationCanceledException)
        {
            // Dialog closed during request.
        }
        finally
        {
            SetCloudButtonsBusy(false);
        }
    }

    private async Task CloudLogoutAsync()
    {
        var baseUrl = GetCloudBaseUrlInput();
        SetCloudButtonsBusy(true);
        try
        {
            await _cloudSyncService.LogoutAsync(baseUrl, _cloudCts.Token);
            SetFeedback(LocalizationService.T("CloudLogoutDone"), isError: false);
        }
        catch (OperationCanceledException)
        {
            // Dialog closed during request.
        }
        finally
        {
            SetCloudButtonsBusy(false);
        }
    }

    private async Task CloudPushLatestAsync()
    {
        var baseUrl = GetCloudBaseUrlInput();
        SetCloudButtonsBusy(true);
        try
        {
            var entries = await _historyRepository.GetAllAsync();
            var latest = entries.FirstOrDefault();
            if (latest is null)
            {
                SetFeedback(LocalizationService.T("CloudNoLocalHistory"), isError: true);
                return;
            }

            var result = await _cloudSyncService.PushHistoryEntryAsync(baseUrl, latest, _cloudCts.Token);
            if (result.Success && result.Data is not null)
            {
                SetFeedback(
                    $"{LocalizationService.T("CloudPushSuccess")} ({result.Data.Title})",
                    isError: false);
            }
            else
            {
                SetFeedback(result.ErrorMessage ?? LocalizationService.T("CloudUnreachableError"), isError: true);
            }
        }
        catch (OperationCanceledException)
        {
            // Dialog closed during request.
        }
        finally
        {
            SetCloudButtonsBusy(false);
        }
    }

    private async Task CloudRefreshAsync()
    {
        var baseUrl = GetCloudBaseUrlInput();
        SetCloudButtonsBusy(true);
        try
        {
            var meResult = await _cloudSyncService.GetCurrentUserAsync(baseUrl, _cloudCts.Token);
            if (!meResult.Success)
            {
                SetFeedback(meResult.ErrorMessage ?? LocalizationService.T("CloudUnreachableError"), isError: true);
                return;
            }

            var capturesResult = await _cloudSyncService.GetCapturesAsync(baseUrl, page: 1, pageSize: 5, _cloudCts.Token);
            var templatesResult = await _cloudSyncService.GetPromptTemplatesAsync(baseUrl, page: 1, pageSize: 20, _cloudCts.Token);

            if (!capturesResult.Success)
            {
                SetFeedback(capturesResult.ErrorMessage ?? LocalizationService.T("CloudUnreachableError"), isError: true);
                return;
            }

            if (!templatesResult.Success)
            {
                SetFeedback(templatesResult.ErrorMessage ?? LocalizationService.T("CloudUnreachableError"), isError: true);
                return;
            }

            var captureCount = capturesResult.Data?.TotalCount ?? 0;
            var templateCount = templatesResult.Data?.TotalCount ?? 0;
            var latestTitles = capturesResult.Data?.Items.Take(3).Select(c => c.Title).ToArray() ?? [];
            var preview = latestTitles.Length > 0 ? $" · {string.Join(" | ", latestTitles)}" : string.Empty;

            RunOnUiThread(() =>
            {
                _cloudSyncSummaryLabel.Text = LocalizationService.IsEnglish
                    ? $"Cloud: {captureCount} captures, {templateCount} templates{preview}"
                    : $"Bulut: {captureCount} kayıt, {templateCount} şablon{preview}";
                UpdateWordWrapWidths();
            });

            SetFeedback(
                LocalizationService.IsEnglish
                    ? $"Cloud data refreshed ({captureCount} captures, {templateCount} templates)."
                    : $"Bulut verileri yenilendi ({captureCount} kayıt, {templateCount} şablon).",
                isError: false);
        }
        catch (OperationCanceledException)
        {
            // Dialog closed during request.
        }
        finally
        {
            SetCloudButtonsBusy(false);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            UiTheme.ThemeChanged -= OnUiThemeChanged;
            _cloudCts.Cancel();
            _cloudCts.Dispose();
            StopMicTest();
            _micTestTimer.Tick -= OnMicTestTick;
            _micTestTimer.Dispose();
            _micResetFeedbackTimer.Stop();
            _micResetFeedbackTimer.Dispose();
            _copySystemInfoFeedbackTimer.Stop();
            _copySystemInfoFeedbackTimer.Dispose();
            _devSignatureBadge.SetTabActive(false);
            _toolTip.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class MicTestMeterBar : Control
    {
        private float _level;
        private float _thresholdMarker = 0.25f;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public float Level
        {
            get => _level;
            set
            {
                var c = Math.Clamp(value, 0f, 1f);
                if (Math.Abs(_level - c) < 0.01f) return;
                _level = c;
                Invalidate();
            }
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public float ThresholdMarker
        {
            get => _thresholdMarker;
            set
            {
                var c = Math.Clamp(value, 0.04f, 0.94f);
                if (Math.Abs(_thresholdMarker - c) < 0.005f) return;
                _thresholdMarker = c;
                Invalidate();
            }
        }

        public MicTestMeterBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? UiTheme.CardSurface);

            const float barH = 10f;
            var y = (Height - barH) * 0.5f;
            var track = new RectangleF(2f, y, Math.Max(16f, Width - 4f), barH);

            using (var trackPath = UiTheme.CreateRoundedRectPath(track, barH / 2f))
            using (var trackBrush = new SolidBrush(UiTheme.SurfaceHigh))
                g.FillPath(trackBrush, trackPath);

            var fillW = track.Width * _level;
            if (fillW >= 3f)
            {
                var fillRect = new RectangleF(track.Left, track.Top, fillW, barH);
                var crossed = _level >= _thresholdMarker;
                var c1 = crossed ? ColorTranslator.FromHtml("#1E5EFF") : ColorTranslator.FromHtml("#64748B");
                var c2 = crossed ? ColorTranslator.FromHtml("#38BDF8") : ColorTranslator.FromHtml("#94A3B8");
                using var fillPath = UiTheme.CreateRoundedRectPath(fillRect, barH / 2f);
                using var fillBrush = new LinearGradientBrush(fillRect, c1, c2, LinearGradientMode.Horizontal);
                g.FillPath(fillBrush, fillPath);
            }

            // Crisp vertical detection threshold marker line
            var markerX = track.Left + track.Width * _thresholdMarker;
            using var markerPen = new Pen(ColorTranslator.FromHtml("#F59E0B"), 2f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLine(markerPen, markerX, y - 4f, markerX, y + barH + 4f);
        }
    }

    private sealed class DeveloperSignatureBadge : Control
    {
        private static readonly Font DevNameFont = new("Segoe UI Semibold", 11f, FontStyle.Regular);
        private static readonly Font RolePillFont = new("Segoe UI Semibold", 8f, FontStyle.Regular);

        private readonly System.Windows.Forms.Timer _sheenTimer = new() { Interval = 33 };
        private float _sheenProgress = -1f;
        private bool _tabActive;
        private int _lastMeasuredWidth = -1;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string DeveloperName { get; set; } = string.Empty;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string RoleBadgeText { get; set; } = string.Empty;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string SubtitleText { get; set; } = string.Empty;

        public DeveloperSignatureBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            Cursor = Cursors.Default;
            Height = 56;
            _sheenTimer.Tick += (_, _) =>
            {
                if (IsDisposed || Disposing || !_tabActive)
                {
                    StopSheen();
                    return;
                }

                _sheenProgress += 0.032f;
                if (_sheenProgress >= 1.25f)
                {
                    StopSheen();
                    return;
                }
                Invalidate();
            };
        }

        public void SetTabActive(bool active)
        {
            _tabActive = active;
            if (!active)
                StopSheen();
            else
                TriggerSheenOnce();
        }

        public void RecalculateHeight()
        {
            if (IsDisposed || Disposing) return;
            _lastMeasuredWidth = Width;
            var availW = Math.Max(220, (Width > 40 ? Width : 460) - 34);
            var line1H = TextRenderer.MeasureText(
                string.IsNullOrEmpty(DeveloperName) ? "A" : DeveloperName,
                DevNameFont,
                new Size(availW, int.MaxValue),
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Height;
            var line2H = TextRenderer.MeasureText(
                string.IsNullOrEmpty(SubtitleText) ? "A" : SubtitleText,
                UiTheme.MonoSm,
                new Size(availW, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            var desired = Math.Max(54, 10 + line1H + 4 + line2H + 10);
            if (Math.Abs(Height - desired) > 1)
                Height = desired;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width != _lastMeasuredWidth)
                RecalculateHeight();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (_tabActive && !_sheenTimer.Enabled)
                TriggerSheenOnce();
        }

        private void TriggerSheenOnce()
        {
            if (IsDisposed || Disposing || !_tabActive) return;
            _sheenProgress = -0.25f;
            if (!_sheenTimer.Enabled)
                _sheenTimer.Start();
            Invalidate();
        }

        private void StopSheen()
        {
            _sheenTimer.Stop();
            _sheenProgress = -1f;
            if (!IsDisposed && !Disposing)
                Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UiTheme.CardSurface);

            var rect = new RectangleF(1f, 1f, Math.Max(40f, Width - 2f), Math.Max(24f, Height - 2f));
            var bg = UiTheme.IsDarkMode ? UiTheme.SurfaceContainer : UiTheme.SurfaceAlt;
            using var path = UiTheme.CreateRoundedRectPath(rect, 10f);
            using (var bgBrush = new SolidBrush(bg))
                g.FillPath(bgBrush, path);
            using (var borderPen = new Pen(UiTheme.Border, 1f))
                g.DrawPath(borderPen, path);

            // 3 px cobalt-to-cyan left accent bar
            var accentRect = new RectangleF(rect.Left + 8f, rect.Top + 9f, 3f, Math.Max(14f, rect.Height - 18f));
            using (var accentPath = UiTheme.CreateRoundedRectPath(accentRect, 1.5f))
            using (var accentBrush = new LinearGradientBrush(
                accentRect,
                ColorTranslator.FromHtml("#1E5EFF"),
                ColorTranslator.FromHtml("#38BDF8"),
                LinearGradientMode.Vertical))
            {
                g.FillPath(accentBrush, accentPath);
            }

            // Line 1: Compact 11pt SemiBold developer name + refined role pill
            var textLeft = (int)(rect.Left + 20f);
            var textW = Math.Max(60, Width - textLeft - 12);
            var nameSize = TextRenderer.MeasureText(
                DeveloperName,
                DevNameFont,
                new Size(textW, 40),
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            var nameY = 9;
            var nameRect = new Rectangle(textLeft, nameY, Math.Min(textW, nameSize.Width + 4), nameSize.Height);
            TextRenderer.DrawText(g, DeveloperName, DevNameFont, nameRect, UiTheme.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            if (!string.IsNullOrWhiteSpace(RoleBadgeText))
            {
                var pillTextSize = TextRenderer.MeasureText(
                    RoleBadgeText,
                    RolePillFont,
                    new Size(160, 24),
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                var pillW = pillTextSize.Width + 14;
                var pillH = Math.Max(18, pillTextSize.Height + 4);
                var pillX = nameRect.Right + 8;
                if (pillX + pillW <= Width - 12)
                {
                    var pillY = nameY + Math.Max(0, (nameRect.Height - pillH) / 2);
                    var pillRectF = new RectangleF(pillX, pillY, pillW, pillH);
                    var pillBg = UiTheme.IsDarkMode
                        ? Color.FromArgb(44, 56, 189, 248)
                        : Color.FromArgb(26, 37, 99, 235);
                    var pillFg = UiTheme.IsDarkMode
                        ? ColorTranslator.FromHtml("#7DD3FC")
                        : ColorTranslator.FromHtml("#1D4ED8");

                    using (var pillPath = UiTheme.CreateRoundedRectPath(pillRectF, pillH / 2f))
                    using (var pillBrush = new SolidBrush(pillBg))
                        g.FillPath(pillBrush, pillPath);

                    TextRenderer.DrawText(
                        g,
                        RoleBadgeText,
                        RolePillFont,
                        new Rectangle(pillX, pillY, pillW, pillH),
                        pillFg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                }
            }

            // Line 2: Clean wrapping technical subtitle (NEVER truncates with '...')
            var subY = nameRect.Bottom + 4;
            var subRect = new Rectangle(textLeft, subY, textW, Math.Max(18, Height - subY - 8));
            TextRenderer.DrawText(g, SubtitleText, UiTheme.MonoSm, subRect, UiTheme.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

            // Soft angled diagonal sheen clipped to rounded badge (rotated so edges fade strictly to alpha 0)
            if (_sheenProgress >= -0.25f && _sheenProgress <= 1.25f)
            {
                var state = g.Save();
                g.SetClip(path);
                var beamW = Math.Max(90f, rect.Width * 0.28f);
                var beamCenterX = rect.Left - beamW * 0.6f + (rect.Width + beamW * 1.2f) * _sheenProgress;
                var beamCenterY = rect.Top + rect.Height * 0.5f;
                var diagH = rect.Height * 2.4f;
                var maxAlpha = UiTheme.IsDarkMode ? 30 : 36;

                g.TranslateTransform(beamCenterX, beamCenterY);
                g.RotateTransform(-22f);
                var beamRect = new RectangleF(-beamW * 0.5f, -diagH * 0.5f, beamW, diagH);
                using var sheenBrush = new LinearGradientBrush(
                    beamRect,
                    Color.FromArgb(0, 56, 189, 248),
                    Color.FromArgb(0, 56, 189, 248),
                    LinearGradientMode.Horizontal)
                {
                    InterpolationColors = new ColorBlend
                    {
                        Colors =
                        [
                            Color.FromArgb(0, 56, 189, 248),
                            Color.FromArgb(maxAlpha / 2, 56, 189, 248),
                            Color.FromArgb(maxAlpha, Color.White),
                            Color.FromArgb(maxAlpha / 2, 56, 189, 248),
                            Color.FromArgb(0, 56, 189, 248)
                        ],
                        Positions = [0f, 0.28f, 0.50f, 0.72f, 1f]
                    }
                };
                g.FillRectangle(sheenBrush, beamRect);
                g.Restore(state);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _sheenTimer.Stop();
                _sheenTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    private sealed class InfoCircleButton : Control
    {
        private bool _hovered;

        public InfoCircleButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Size = new Size(22, 22);
            Margin = new Padding(0, 1, 0, 0);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            if (Parent is not null)
            {
                var parentBg = Parent is RoundedCardPanel card ? card.GetCurrentFillColor() : Parent.BackColor;
                using var clear = new SolidBrush(parentBg == Color.Transparent ? UiTheme.CardSurface : parentBg);
                g.FillRectangle(clear, ClientRectangle);
            }

            var rect = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);
            var bg = _hovered ? UiTheme.Primary : UiTheme.PrimarySoft;
            var fg = _hovered ? UiTheme.OnPrimary : UiTheme.Primary;

            using var bgBrush = new SolidBrush(bg);
            using var pen = new Pen(UiTheme.Primary, 1.2f);
            g.FillEllipse(bgBrush, rect);
            g.DrawEllipse(pen, rect);

            TextRenderer.DrawText(g, "i", UiTheme.LabelSm, ClientRectangle, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
}
