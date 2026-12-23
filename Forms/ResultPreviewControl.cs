using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Interop;
using ScreenClipboardAssistant.Models;
using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant.Forms;

public sealed class ResultPreviewControl : UserControl
{
    private static readonly JsonSerializerOptions RelaxedJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public string TabId { get; } = Guid.NewGuid().ToString("N")[..8];
    public string TabTitle { get; private set; } = string.Empty;
    public string TabTooltip { get; private set; } = string.Empty;
    public TabStatusIndicator TabStatus { get; private set; } = TabStatusIndicator.Idle;
    public bool IsBusy => _cts is not null || _ocrBusy || _addImageBusy || _voiceService.IsRecording || _voiceBusy;
    public bool HasCompletedOutput => _hasCompletedOutput;
    public bool HasUnsavedDraftOrEdits =>
        !string.IsNullOrWhiteSpace(_followUpInput.InnerTextBox.Text) ||
        (!_hasCompletedOutput && !string.IsNullOrWhiteSpace(_customPromptInput.InnerTextBox.Text)) ||
        _hasTableEdits;

    public event Action<string, string, string, TabStatusIndicator>? TabMetadataChanged;
    public event Action<string>? CloseRequested;

    private AnalysisInput? _input;
    private readonly GeminiService _geminiService;
    private readonly SettingsStore _settingsStore;
    private readonly HistoryRepository _historyRepository;
    private readonly Action? _onHistoryChanged;
    private readonly Action? _onOpenSettings;

    // Scrollable Body Container
    private readonly Panel _bodyScrollPanel = new();
    private TableLayoutPanel? _scrollBodyGrid;
    private Control? _mainOutputCard;
    private bool _isLoadingTemplates;
    private bool _pendingAutoAnalyze;
    private bool _hasTableEdits;

    // Table Edit Toolbar Buttons
    private RoundedButton? _addRowBtn;
    private RoundedButton? _delRowBtn;
    private RoundedButton? _addColBtn;
    private RoundedButton? _renameColBtn;
    private RoundedButton? _resetTableBtn;
    private Label? _tableHintLabel;

    // Compact Top Strip (Segmented Switcher + ModernProgressBar + Model/Hash Pill)
    private readonly RoundedCardPanel _tabTrack = new();
    private readonly RoundedButton _textViewTabBtn = new();
    private readonly RoundedButton _tableViewTabBtn = new();
    private readonly ModernProgressBar _progressBar = new();
    private readonly PillBadge _modelHashBadge = new();

    // Pre-analysis Confirmation Strip
    private readonly RoundedCardPanel _confirmCard = new();
    private readonly PictureBox _thumbnailBox = new();
    private bool _thumbnailHovered;
    private readonly Panel _docIconTile = new();
    private readonly Label _sourceInfoLabel = new();
    private readonly Label _metaHashLabel = new();
    private readonly ThemedComboBox _modeCombo = new();
    private readonly ThemedComboBox _templateCombo = new();
    private readonly ToolTip _toolTip = new();
    private readonly RoundedButton _cropButton = new();
    private readonly RoundedButton _ocrButton = new();
    private readonly RoundedButton _addImageButton = new();
    private readonly ImageBasketStrip _basketStrip = new();
    private readonly List<AnalysisInput> _extraImages = [];
    private AnalysisMode? _autoDetectedMode;
    private bool _ocrBusy;
    private bool _addImageBusy;
    private readonly PillBadge _ocrBannerBadge = new();
    private readonly RoundedButton _copyEditedTextBtn = new();
    private bool _showingOcrInEditor;
    private readonly RoundedButton _toggleTextEditorBtn = new();
    private readonly RoundedInputPanel _customPromptInput = new();
    private readonly RoundedButton _analyzeButton = new();
    private readonly RoundedButton _cancelButton = new();
    private List<CustomPromptTemplate> _loadedTemplates = [];

    // Spacious Source Text Viewer / Editor (Clipboard & Text files)
    private readonly RoundedCardPanel _sourceEditorCard = new();
    private readonly Label _sourceEditorTitleLabel = new();
    private readonly Label _sourceCharCountLabel = new();
    private readonly TextBox _sourceTextEditor = new();
    private bool _isPopulatingSourceEditor;

    // Main Output Card (>= 60-65% window height)
    private readonly Label _cardTitleLabel = new();
    private readonly Label _cardSubtitleLabel = new();
    private readonly PillBadge _privacyMaskedBadge = new();
    private readonly PillBadge _cardMetricBadge = new();
    private IReadOnlyDictionary<PrivacyCategory, int>? _lastMaskedCategoryCounts;
    private readonly RoundedCardPanel _tableContainer = new();
    private readonly DataGridView _tableGrid = new();
    private readonly RoundedCardPanel _codeCardContainer = new();
    private readonly ChatConversationPanel _chatPanel = new();

    // Pinned Bottom Composer & Status Bar (Dock = Bottom)
    private readonly RoundedInputPanel _followUpInput = new();
    private readonly VoiceMicButton _voiceMicBtn = new();
    private readonly VoiceCommandService _voiceService = new();
    private CancellationTokenSource? _voiceCts;
    private bool _voiceBusy;
    private TabStatusIndicator _statusBeforeVoice = TabStatusIndicator.Completed;
    private readonly RoundedButton _aiEditTableButton = new();
    private readonly RoundedButton _followUpSendButton = new();
    private readonly Label _footerStatusLabel = new();
    private readonly RoundedButton _retryButton = new();
    private string? _lastFailedFollowUpQuestion;
    private readonly RoundedButton _refreshButton = new();
    private readonly RoundedButton _copyCodeButton = new();
    private readonly RoundedButton _copyAllButton = new();
    private readonly PillBadge _copiedToastBadge = new();
    private readonly RoundedButton _saveTextFileButton = new();
    private readonly RoundedButton _exportCsvOnlyButton = new();
    private readonly RoundedButton _exportCsvButton = new();
    private readonly System.Windows.Forms.Timer _copiedToastTimer = new() { Interval = 2000 };
    private readonly System.Windows.Forms.Timer _streamFlushTimer = new() { Interval = 70 };
    private readonly object _streamLock = new();
    private readonly System.Text.StringBuilder _streamPendingBuffer = new();
    private bool _streamReceivedFirstChunk;
    private bool _isStreamingTableMode;
    private int _streamReceivedBytes;
    private readonly System.Text.StringBuilder _streamTableBuilder = new();
    private bool _hasCompletedOutput;

    private CancellationTokenSource? _cts;
    private Image? _previewImage;
    private TableData? _originalTable;
    private TableData? _currentTable;
    private string _currentContentHash = string.Empty;
    private string _currentHistoryId = string.Empty;
    private string _currentSourceLabel = string.Empty;
    private string _currentInputPreview = string.Empty;
    private List<ConversationTurn> _conversation = [];
    private string? _detectedCodeBlock;
    private bool _showingTableTab;
    private bool _isBindingGrid;

    public ResultPreviewControl(
        AnalysisInput input,
        GeminiService geminiService,
        SettingsStore settingsStore,
        HistoryRepository historyRepository,
        Action? onHistoryChanged = null,
        Action? onOpenSettings = null,
        string? initialCustomPrompt = null,
        bool autoAnalyze = false,
        AnalysisMode? detectedMode = null,
        string? initialOcrText = null,
        string? initialOcrWarning = null)
    {
        _input = input;
        _geminiService = geminiService;
        _settingsStore = settingsStore;
        _historyRepository = historyRepository;
        _onHistoryChanged = onHistoryChanged;
        _onOpenSettings = onOpenSettings;

        InitializeLayout();
        PopulateInputPreview(input);

        var settings = _settingsStore.Load();
        var suggested = PromptTemplates.SuggestMode(input, settings.DefaultMode);
        if (detectedMode.HasValue && string.IsNullOrWhiteSpace(initialCustomPrompt))
        {
            _autoDetectedMode = detectedMode;
            suggested = detectedMode.Value;
        }

        _modeCombo.SelectedIndex = !string.IsNullOrWhiteSpace(initialCustomPrompt)
            ? (int)AnalysisMode.FreeformQA
            : (int)suggested;

        if (!string.IsNullOrWhiteSpace(initialCustomPrompt))
            _customPromptInput.InnerTextBox.Text = initialCustomPrompt;

        LoadCustomTemplatesIntoCombo();
        UpdateModelAndCacheHints();
        ApplyLocalization();
        UpdateTabMetadata(TabStatusIndicator.Idle);

        if (initialOcrText is not null)
        {
            ShowExtractedOcrText(initialOcrText, initialOcrWarning);
            UpdateTabMetadata(TabStatusIndicator.Completed);
            return;
        }

        _pendingAutoAnalyze = autoAnalyze || (string.IsNullOrWhiteSpace(initialCustomPrompt) && !settings.RequirePreviewConfirmation);
    }

    public ResultPreviewControl(
        HistoryEntry entry,
        GeminiService geminiService,
        SettingsStore settingsStore,
        HistoryRepository historyRepository,
        Action? onOpenSettings = null)
    {
        _geminiService = geminiService;
        _settingsStore = settingsStore;
        _historyRepository = historyRepository;
        _onOpenSettings = onOpenSettings;

        InitializeLayout();
        LoadCustomTemplatesIntoCombo();

        _confirmCard.Visible = false;
        _modeCombo.SelectedIndex = (int)entry.Mode;
        _currentHistoryId = entry.Id;
        _currentContentHash = entry.ContentHash;
        _currentSourceLabel = entry.SourceLabel;
        _currentInputPreview = entry.InputPreview;
        _modelHashBadge.Text = $"sha256:{ShortHash(entry.ContentHash)} · {entry.CreatedAt.LocalDateTime:dd.MM HH:mm}";

        TableData? parsed = null;
        if (!string.IsNullOrWhiteSpace(entry.RawJsonTable))
            CsvExportService.TryParseTableJson(entry.RawJsonTable, out parsed, out _);

        _conversation = entry.Conversation is { Count: >= 2 }
            ? [.. entry.Conversation]
            :
            [
                new("user", $"{entry.SourceLabel}\n{entry.InputPreview}\n{entry.CustomPrompt}"),
                new("model", entry.ResponseText)
            ];

        DisplayResult(new AnalysisResult
        {
            Success = true,
            Mode = entry.Mode,
            ResponseText = entry.ResponseText,
            ParsedTable = parsed,
            RawJsonTable = entry.RawJsonTable,
            FromCache = true,
            ContentHash = entry.ContentHash,
            Conversation = _conversation
        },
        isStreamingFinalize: false,
        customUserBubbleText: string.IsNullOrWhiteSpace(entry.CustomPrompt) ? entry.InputPreview : entry.CustomPrompt,
        customContextTag: $"{entry.SourceLabel} · {PromptTemplates.GetDisplayName(entry.Mode)}",
        customAssistantMeta: $"{(LocalizationService.IsEnglish ? "SHA-256 Cache" : "SHA-256 Önbellek")} · {entry.CreatedAt.LocalDateTime:dd.MM HH:mm}");

        // Restore any saved follow-up Q&A turns visually into ChatConversationPanel
        if (_conversation.Count > 2)
        {
            var followUpMeta = LocalizationService.IsEnglish ? "Saved Follow-up" : "Kayıtlı Takip Yanıtı";
            for (var i = 2; i + 1 < _conversation.Count; i += 2)
            {
                if (_conversation[i].Role == "user" && _conversation[i + 1].Role == "model")
                {
                    _chatPanel.AddUserMessage(_conversation[i].Text);
                    _chatPanel.AddAssistantMessage(_conversation[i + 1].Text, followUpMeta);
                }
            }
        }

        ApplyLocalization();
        UpdateTabMetadata(TabStatusIndicator.Completed);
    }

    public void StartInitialAnalysisIfNeeded()
    {
        if (!_pendingAutoAnalyze || IsDisposed || Disposing)
            return;

        _pendingAutoAnalyze = false;
        _ = RunAnalysisAsync(forceRefresh: false);
    }

    public void OnTabActivated()
    {
        if (IsDisposed || Disposing)
            return;

        FlushPendingStreamBuffer(forceWhileHidden: true);
        AdjustOutputCardHeight();
    }

    public void OnTabDeactivated()
    {
        // Background SSE chunks remain buffered in _streamPendingBuffer without UI layout/repaint churn.
    }

    public void ApplyExternalTheme()
    {
        if (IsDisposed || Disposing)
            return;

        SuspendLayout();
        try
        {
            BackColor = UiTheme.Surface;
            ForeColor = UiTheme.TextPrimary;
            UiTheme.ApplyTheme(this);
            _chatPanel.ApplyTheme();
            _progressBar.ApplyTheme();
            _basketStrip.Invalidate();
            _voiceMicBtn.Invalidate();
        }
        finally
        {
            ResumeLayout(true);
        }
    }

    public void ApplyExternalLocalization()
    {
        if (IsDisposed || Disposing)
            return;

        SuspendLayout();
        try
        {
            ApplyLocalization();
            UpdateTabMetadata(TabStatus);
        }
        finally
        {
            ResumeLayout(true);
        }
    }

    private void UpdateTabMetadata(TabStatusIndicator status)
    {
        TabStatus = status;

        var rawTitle = !string.IsNullOrWhiteSpace(_currentSourceLabel)
            ? _currentSourceLabel
            : (_input is not null && !string.IsNullOrWhiteSpace(_input.SourceLabel)
                ? _input.SourceLabel
                : LocalizationService.T("TabUntitled"));

        var modeName = _modeCombo.SelectedIndex >= 0
            ? PromptTemplates.GetDisplayName((AnalysisMode)_modeCombo.SelectedIndex)
            : string.Empty;

        var statusLabel = status switch
        {
            TabStatusIndicator.Streaming => LocalizationService.T("TabStatusStreaming"),
            TabStatusIndicator.Recording => LocalizationService.T("TabStatusRecording"),
            TabStatusIndicator.Completed => LocalizationService.T("TabStatusCompleted"),
            TabStatusIndicator.Error => LocalizationService.T("TabStatusError"),
            _ => LocalizationService.T("TabStatusReady")
        };

        TabTitle = rawTitle;
        TabTooltip = string.IsNullOrWhiteSpace(modeName)
            ? $"{rawTitle} · {statusLabel}"
            : $"{rawTitle} — {modeName} ({statusLabel})";

        TabMetadataChanged?.Invoke(TabId, TabTitle, TabTooltip, TabStatus);
    }

    private void InitializeLayout()
    {
        Dock = DockStyle.Fill;
        Font = UiTheme.BodyMd;
        DoubleBuffered = true;
        BackColor = UiTheme.Surface;

        // 1. Pinned Bottom Composer & Status Bar (never pushed off-screen when top cards expand)
        var pinnedBottomBar = BuildPinnedBottomBar();

        // 2. Smooth Scrollable Body Panel (AutoScroll = true, Dark/Light themed scrollbar)
        UiTheme.MarkSurface(_bodyScrollPanel);
        _bodyScrollPanel.Dock = DockStyle.Fill;
        _bodyScrollPanel.AutoScroll = true;
        _bodyScrollPanel.Padding = new Padding(22, 10, 22, 12);
        UiTheme.ApplyScrollbarTheme(_bodyScrollPanel);

        _scrollBodyGrid = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 4,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });
        _scrollBodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _scrollBodyGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 0: Segmented Switcher + ModernProgressBar + Pill
        _scrollBodyGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 1: Compact Input Preview + Crop + Mode
        _scrollBodyGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 2: Spacious Collapsible Source Text Editor
        _scrollBodyGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // 3: Wide Chat / Table Output Card

        _mainOutputCard = BuildMainOutputCard();
        _mainOutputCard.Dock = DockStyle.Top;
        _mainOutputCard.MinimumSize = new Size(0, 300);
        _mainOutputCard.Height = 420;

        _scrollBodyGrid.Controls.Add(BuildTopStatusStrip(), 0, 0);
        _scrollBodyGrid.Controls.Add(BuildConfirmationHost(), 0, 1);
        _scrollBodyGrid.Controls.Add(BuildSourceTextEditorCard(), 0, 2);
        _scrollBodyGrid.Controls.Add(_mainOutputCard, 0, 3);

        _bodyScrollPanel.Controls.Add(_scrollBodyGrid);

        // WinForms Dock order: Fill first, then Bottom (Unified header lives in MainControlForm)
        Controls.Add(_bodyScrollPanel);
        Controls.Add(pinnedBottomBar);

        Load += (_, _) => AdjustOutputCardHeight();
        SizeChanged += (_, _) => AdjustOutputCardHeight();

        SwitchOutputTab(showTable: false);
    }

    private void AdjustOutputCardHeight()
    {
        if (_mainOutputCard is null || _scrollBodyGrid is null || IsDisposed)
            return;

        var topSectionsH = 0;
        for (var i = 0; i < 3 && i < _scrollBodyGrid.Controls.Count; i++)
        {
            var c = _scrollBodyGrid.Controls[i];
            if (c.Visible)
                topSectionsH += c.Height + c.Margin.Vertical;
        }

        var available = _bodyScrollPanel.ClientSize.Height - topSectionsH - _bodyScrollPanel.Padding.Vertical - 4;
        var targetH = Math.Max(300, available);
        if (Math.Abs(_mainOutputCard.Height - targetH) > 4)
            _mainOutputCard.Height = targetH;
    }

    private Control BuildTopStatusStrip()
    {
        var strip = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 10)
        });
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        strip.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _tabTrack.AutoSize = true;
        _tabTrack.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _tabTrack.MaximumSize = new Size(420, 36);
        _tabTrack.Role = CardSurfaceRole.Track;
        _tabTrack.CornerRadius = 17;
        _tabTrack.Padding = new Padding(3);
        _tabTrack.Anchor = AnchorStyles.Left;
        _tabTrack.Margin = new Padding(0, 0, 14, 0);

        var tabFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        _textViewTabBtn.Text = "Kod / Metin Çıktısı";
        _textViewTabBtn.Variant = StitchButtonVariant.SegmentedTab;
        _textViewTabBtn.CornerRadius = 14;
        _textViewTabBtn.Font = UiTheme.LabelSm;
        _textViewTabBtn.Height = 28;
        _textViewTabBtn.SizeToContent(134, 20);
        _textViewTabBtn.Margin = new Padding(0);
        _textViewTabBtn.Click += (_, _) => SwitchOutputTab(showTable: false);

        _tableViewTabBtn.Text = "Tablo → CSV Önizleme";
        _tableViewTabBtn.Variant = StitchButtonVariant.SegmentedTab;
        _tableViewTabBtn.CornerRadius = 14;
        _tableViewTabBtn.Font = UiTheme.LabelSm;
        _tableViewTabBtn.Height = 28;
        _tableViewTabBtn.SizeToContent(148, 20);
        _tableViewTabBtn.Margin = new Padding(4, 0, 0, 0);
        _tableViewTabBtn.Visible = false;
        _tableViewTabBtn.Click += (_, _) => SwitchOutputTab(showTable: true);

        tabFlow.Controls.AddRange([_textViewTabBtn, _tableViewTabBtn]);
        _tabTrack.Controls.Add(tabFlow);

        _progressBar.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _progressBar.Height = 34;
        _progressBar.Margin = new Padding(0, 1, 14, 1);

        _modelHashBadge.Text = _settingsStore.Load().ModelName;
        _modelHashBadge.Variant = StitchBadgeVariant.Neutral;
        _modelHashBadge.UseMonospace = true;
        _modelHashBadge.Anchor = AnchorStyles.Right;
        _modelHashBadge.Margin = new Padding(0);

        strip.Controls.Add(_tabTrack, 0, 0);
        strip.Controls.Add(_progressBar, 1, 0);
        strip.Controls.Add(_modelHashBadge, 2, 0);
        return strip;
    }

    /// <summary>Source card plus the progressive-disclosure image basket strip (hidden while only one image exists).</summary>
    private Control BuildConfirmationHost()
    {
        var host = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });
        host.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        host.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        host.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _basketStrip.Dock = DockStyle.Top;
        _basketStrip.Height = 54;
        _basketStrip.Margin = new Padding(0, 0, 0, 10);
        _basketStrip.Visible = false;
        _basketStrip.ItemClicked += OnBasketItemClicked;
        _basketStrip.ItemRemoveClicked += RemoveBasketImage;
        _basketStrip.AddClicked += () => ShowAddImageMenu(_basketStrip, _basketStrip.AddButtonScreenAnchor());
        _basketStrip.CompareClicked += OpenSideBySideCompareDialog;

        host.Controls.Add(BuildConfirmationStrip(), 0, 0);
        host.Controls.Add(_basketStrip, 0, 1);
        return host;
    }

    private Control BuildConfirmationStrip()
    {
        _confirmCard.Dock = DockStyle.Top;
        _confirmCard.AutoSize = true;
        _confirmCard.Role = CardSurfaceRole.Card;
        _confirmCard.CornerRadius = 12;
        _confirmCard.Padding = new Padding(14, 10, 14, 10);
        _confirmCard.Margin = new Padding(0, 0, 0, 10);

        // Two airy rows: [thumbnail | title + meta | Analyze/Cancel] and [custom prompt | mode/tools/template]
        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 8)
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Preview thumbnail/snippet
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); // Full-width title + metadata
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Analyze + Cancel

        var promptRow = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        });
        promptRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); // Custom prompt
        promptRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Mode + Crop + Extract + Image + Template

        var primaryFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0)
        });

        var previewFrame = new RoundedCardPanel
        {
            Size = new Size(92, 68),
            Role = CardSurfaceRole.Inset,
            CornerRadius = 8,
            Padding = new Padding(3),
            Margin = new Padding(0, 0, 12, 0)
        };

        _thumbnailBox.Dock = DockStyle.Fill;
        _thumbnailBox.SizeMode = PictureBoxSizeMode.Zoom;
        _thumbnailBox.Visible = false;
        _thumbnailBox.Cursor = Cursors.Hand;
        _thumbnailBox.MouseEnter += (_, _) => { _thumbnailHovered = true; _thumbnailBox.Invalidate(); };
        _thumbnailBox.MouseLeave += (_, _) => { _thumbnailHovered = false; _thumbnailBox.Invalidate(); };
        _thumbnailBox.Click += (_, _) => OpenImagePreviewLightbox();
        _thumbnailBox.Paint += (_, e) =>
        {
            if (!_thumbnailHovered || _input is not { HasImage: true }) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using var dim = new SolidBrush(Color.FromArgb(165, 15, 23, 42));
            g.FillRectangle(dim, _thumbnailBox.ClientRectangle);

            var pillRect = new RectangleF(4f, (_thumbnailBox.Height - 22f) / 2f, Math.Max(20f, _thumbnailBox.Width - 8f), 22f);
            using var pillPath = UiTheme.CreateRoundedRectPath(pillRect, 11f);
            using var pillBg = new SolidBrush(Color.FromArgb(225, 37, 99, 235));
            g.FillPath(pillBg, pillPath);

            TextRenderer.DrawText(
                g,
                LocalizationService.T("PreviewHoverLabel"),
                UiTheme.LabelSm,
                Rectangle.Round(pillRect),
                Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        };

        _docIconTile.Dock = DockStyle.Fill;
        _docIconTile.BackColor = Color.Transparent;
        _docIconTile.Visible = false;
        _docIconTile.Paint += (_, e) => DrawSourceDocIcon(e.Graphics, _docIconTile.ClientRectangle);

        previewFrame.Controls.Add(_docIconTile);
        previewFrame.Controls.Add(_thumbnailBox);

        var infoStack = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
            Margin = new Padding(0, 0, 12, 4)
        });
        _sourceInfoLabel.Font = UiTheme.TitleMd;
        _sourceInfoLabel.AutoSize = true;
        _sourceInfoLabel.UseMnemonic = false;

        _metaHashLabel.Font = UiTheme.MonoSm;
        _metaHashLabel.AutoSize = true;
        _metaHashLabel.UseMnemonic = false;
        UiTheme.MarkSecondary(_metaHashLabel);

        infoStack.Controls.Add(_sourceInfoLabel, 0, 0);
        infoStack.Controls.Add(_metaHashLabel, 0, 1);

        var actionsFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0, 0, 0, 4)
        });

        _modeCombo.Width = 196;
        _modeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _modeCombo.FlatStyle = FlatStyle.Flat;
        _modeCombo.Font = UiTheme.BodyMd;
        _modeCombo.Margin = new Padding(0, 4, 8, 0);
        foreach (AnalysisMode mode in Enum.GetValues<AnalysisMode>())
            _modeCombo.Items.Add(PromptTemplates.GetDisplayName(mode));
        _modeCombo.SelectedIndexChanged += (_, _) => OnModeSelectionChanged();

        _cropButton.Text = "✂️ Kırp";
        _cropButton.Variant = StitchButtonVariant.Secondary;
        _cropButton.Height = 34;
        _cropButton.SizeToContent(84, 20);
        _cropButton.Margin = new Padding(0, 0, 8, 0);
        _cropButton.Visible = false;
        _cropButton.Click += (_, _) => OpenImageCropDialog();

        _ocrButton.Text = LocalizationService.T("OcrBtn");
        _ocrButton.Variant = StitchButtonVariant.Secondary;
        _ocrButton.Height = 34;
        _ocrButton.SizeToContent(116, 18);
        _toolTip.SetToolTip(_ocrButton, LocalizationService.T("OcrTooltip"));
        _ocrButton.Margin = new Padding(0, 0, 8, 0);
        _ocrButton.Visible = false;
        _ocrButton.Click += async (_, _) => await RunLocalOcrAsync();

        _addImageButton.Text = LocalizationService.T("AddImageBtn");
        _addImageButton.Variant = StitchButtonVariant.Secondary;
        _addImageButton.Height = 34;
        _addImageButton.SizeToContent(78, 18);
        _addImageButton.Margin = new Padding(0, 0, 8, 0);
        _addImageButton.Visible = false;
        _addImageButton.Click += (_, _) => ShowAddImageMenu(_addImageButton, new Point(0, _addImageButton.Height + 2));

        _toggleTextEditorBtn.Text = LocalizationService.T("ViewEditTextBtn");
        _toggleTextEditorBtn.Variant = StitchButtonVariant.Secondary;
        _toggleTextEditorBtn.Height = 34;
        _toggleTextEditorBtn.SizeToContent(182, 22);
        _toggleTextEditorBtn.Margin = new Padding(0, 0, 8, 0);
        _toggleTextEditorBtn.Visible = false;
        _toggleTextEditorBtn.Click += (_, _) => ToggleSourceTextEditor();

        _analyzeButton.Text = "Analiz Et";
        _analyzeButton.Variant = StitchButtonVariant.Primary;
        _analyzeButton.Height = 34;
        _analyzeButton.SizeToContent(98, 24);
        _analyzeButton.Margin = new Padding(0, 0, 8, 0);
        _analyzeButton.Click += async (_, _) => await RunAnalysisAsync(forceRefresh: false);

        _cancelButton.Text = "İptal";
        _cancelButton.Variant = StitchButtonVariant.Secondary;
        _cancelButton.Height = 34;
        _cancelButton.SizeToContent(68, 20);
        _cancelButton.Margin = new Padding(0);
        _cancelButton.Click += (_, _) =>
        {
            if (_cts is not null) _cts.Cancel();
            else CloseRequested?.Invoke(TabId);
        };

        actionsFlow.Controls.AddRange([_modeCombo, _cropButton, _ocrButton, _addImageButton, _toggleTextEditorBtn, _templateCombo]);

        _customPromptInput.Dock = DockStyle.Fill;
        _customPromptInput.Height = 32;
        _customPromptInput.Margin = new Padding(0, 2, 8, 0);
        _customPromptInput.InnerTextBox.PlaceholderText = "İsteğe bağlı özel soru veya ek analiz talimatı...";
        _customPromptInput.InnerTextBox.TextChanged += (_, _) => UpdateModelAndCacheHints();

        _templateCombo.Width = 190;
        _templateCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _templateCombo.FlatStyle = FlatStyle.Flat;
        _templateCombo.Font = UiTheme.BodyMd;
        _templateCombo.Anchor = AnchorStyles.Right;
        _templateCombo.Margin = new Padding(0, 4, 0, 0);
        _toggleTextEditorBtn.Margin = new Padding(0, 0, 8, 0);
        _templateCombo.SelectedIndexChanged += (_, _) => OnTemplateSelected();

        primaryFlow.Controls.AddRange([_analyzeButton, _cancelButton]);
        grid.Controls.Add(previewFrame, 0, 0);
        grid.Controls.Add(infoStack, 1, 0);
        grid.Controls.Add(primaryFlow, 2, 0);

        _templateCombo.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        promptRow.Controls.Add(_customPromptInput, 0, 0);
        promptRow.Controls.Add(actionsFlow, 1, 0);

        var cardStack = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        });
        cardStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cardStack.Controls.Add(grid, 0, 0);
        cardStack.Controls.Add(promptRow, 0, 1);

        _confirmCard.Controls.Add(cardStack);
        return _confirmCard;
    }

    private Control BuildSourceTextEditorCard()
    {
        _sourceEditorCard.Dock = DockStyle.Top;
        _sourceEditorCard.Height = 166;
        _sourceEditorCard.Role = CardSurfaceRole.Card;
        _sourceEditorCard.CornerRadius = 12;
        _sourceEditorCard.Padding = new Padding(14, 10, 14, 10);
        _sourceEditorCard.Margin = new Padding(0, 0, 0, 10);
        _sourceEditorCard.Visible = false;

        var layout = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        });
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var head = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Margin = new Padding(0, 0, 0, 6)
        });
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var headLeft = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        _sourceEditorTitleLabel.Text = LocalizationService.T("SourceTextEditorTitle");
        _sourceEditorTitleLabel.Font = UiTheme.LabelLg;
        _sourceEditorTitleLabel.AutoSize = true;
        _sourceEditorTitleLabel.UseMnemonic = false;
        _sourceEditorTitleLabel.Margin = new Padding(0, 5, 10, 0);

        _ocrBannerBadge.Text = LocalizationService.T("OcrBannerBadge");
        _ocrBannerBadge.Variant = StitchBadgeVariant.Success;
        _ocrBannerBadge.Margin = new Padding(0, 2, 0, 0);
        _ocrBannerBadge.Visible = false;

        headLeft.Controls.AddRange([_sourceEditorTitleLabel, _ocrBannerBadge]);

        var headRight = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        _copyEditedTextBtn.Text = LocalizationService.T("OcrCopyEditedBtn");
        _copyEditedTextBtn.Variant = StitchButtonVariant.Primary;
        _copyEditedTextBtn.Font = UiTheme.LabelSm;
        _copyEditedTextBtn.Height = 28;
        _copyEditedTextBtn.SizeToContent(206, 18);
        _copyEditedTextBtn.Margin = new Padding(0, 0, 10, 0);
        _copyEditedTextBtn.Visible = false;
        _copyEditedTextBtn.Click += (_, _) => CopySelectedOrEditedOcrText();

        _sourceCharCountLabel.Font = UiTheme.MonoSm;
        _sourceCharCountLabel.AutoSize = true;
        _sourceCharCountLabel.UseMnemonic = false;
        _sourceCharCountLabel.Margin = new Padding(0, 6, 0, 0);
        UiTheme.MarkSecondary(_sourceCharCountLabel);

        headRight.Controls.AddRange([_copyEditedTextBtn, _sourceCharCountLabel]);

        head.Controls.Add(headLeft, 0, 0);
        head.Controls.Add(headRight, 1, 0);

        var editorBoxFrame = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Role = CardSurfaceRole.Inset,
            CornerRadius = 8,
            Padding = new Padding(10, 7, 10, 7)
        };

        _sourceTextEditor.Dock = DockStyle.Fill;
        _sourceTextEditor.Multiline = true;
        _sourceTextEditor.WordWrap = true;
        _sourceTextEditor.ScrollBars = ScrollBars.Vertical;
        _sourceTextEditor.BorderStyle = BorderStyle.None;
        _sourceTextEditor.Font = UiTheme.MonoMd;
        _sourceTextEditor.AcceptsReturn = true;
        _sourceTextEditor.AcceptsTab = true;
        _sourceTextEditor.TextChanged += (_, _) => OnSourceTextEditorChanged();
        UiTheme.ApplyScrollbarTheme(_sourceTextEditor);

        editorBoxFrame.Controls.Add(_sourceTextEditor);
        layout.Controls.Add(head, 0, 0);
        layout.Controls.Add(editorBoxFrame, 0, 1);
        _sourceEditorCard.Controls.Add(layout);
        return _sourceEditorCard;
    }

    private void ToggleSourceTextEditor()
    {
        _sourceEditorCard.Visible = !_sourceEditorCard.Visible;
        SyncSourceEditorToggleButtonText();
        PerformLayout();
        AdjustOutputCardHeight();
    }

    private void SyncSourceEditorToggleButtonText()
    {
        _toggleTextEditorBtn.Text = _sourceEditorCard.Visible
            ? LocalizationService.T("HideTextEditorBtn")
            : LocalizationService.T("ViewEditTextBtn");
        _toggleTextEditorBtn.SizeToContent(168, 22);
    }

    private void OnSourceTextEditorChanged()
    {
        if (_isPopulatingSourceEditor || _input is null)
            return;

        if (_showingOcrInEditor)
        {
            _sourceCharCountLabel.Text = $"{_sourceTextEditor.TextLength:N0} {LocalizationService.T("CharCountSuffix")}";
            return;
        }

        if (_input.HasImage || _input.IsPdf)
            return;

        var edited = _sourceTextEditor.Text;
        var updatedLabel = _input.SourceKind == InputSourceKind.ClipboardText
            ? $"{(LocalizationService.IsEnglish ? "Clipboard Text" : "Pano Metni")} ({edited.Length:N0} {LocalizationService.T("CharCountSuffix")})"
            : _input.SourceLabel;

        _input = _input with
        {
            TextContent = edited,
            SourceLabel = updatedLabel
        };

        _sourceInfoLabel.Text = updatedLabel;
        _sourceCharCountLabel.Text = $"{edited.Length:N0} {LocalizationService.T("CharCountSuffix")}";
        UpdateModelAndCacheHints();
    }

    private void DrawSourceDocIcon(Graphics g, Rectangle bounds)
    {
        g.Clear(UiTheme.SurfaceLow);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var cx = bounds.Width / 2f;
        var cy = bounds.Height / 2f;
        var isPdf = _input is { IsPdf: true };
        var accent = isPdf ? UiTheme.Error : UiTheme.Primary;

        // Crisp page silhouette
        var pageRect = new RectangleF(cx - 16f, cy - 20f, 32f, 40f);
        using (var pagePath = UiTheme.CreateRoundedRectPath(pageRect, 5f))
        using (var fill = new SolidBrush(UiTheme.CardSurface))
        using (var pen = new Pen(accent, 1.8f))
        {
            g.FillPath(fill, pagePath);
            g.DrawPath(pen, pagePath);
        }

        if (isPdf)
        {
            var tagRect = new RectangleF(cx - 14f, cy - 6f, 28f, 15f);
            using var tagPath = UiTheme.CreateRoundedRectPath(tagRect, 3f);
            using var tagBrush = new SolidBrush(accent);
            g.FillPath(tagBrush, tagPath);
            TextRenderer.DrawText(g, "PDF", UiTheme.LabelSm, Rectangle.Round(tagRect), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
        else
        {
            // Clipboard clip tab + text lines
            using var clipBrush = new SolidBrush(accent);
            using var clipPath = UiTheme.CreateRoundedRectPath(new RectangleF(cx - 7f, cy - 23f, 14f, 6f), 2.5f);
            g.FillPath(clipBrush, clipPath);

            using var linePen = new Pen(UiTheme.TextSecondary, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(linePen, cx - 9f, cy - 8f, cx + 9f, cy - 8f);
            g.DrawLine(linePen, cx - 9f, cy - 1f, cx + 9f, cy - 1f);
            g.DrawLine(linePen, cx - 9f, cy + 6f, cx + 4f, cy + 6f);
        }
    }

    private Control BuildMainOutputCard()
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Role = CardSurfaceRole.Card,
            CornerRadius = 12,
            Padding = new Padding(16, 12, 16, 12)
        };

        var layout = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        });
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // 0: Card Header
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // 1: Main Wide Chat / Table Area

        // 0: Card Header
        var headerRow = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        });
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var headText = UiTheme.MarkCardBg(new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1 });
        _cardTitleLabel.Text = LocalizationService.T("ChatAssistantName");
        _cardTitleLabel.Font = UiTheme.HeadlineMd;
        _cardTitleLabel.AutoSize = true;
        _cardTitleLabel.UseMnemonic = false;

        _cardSubtitleLabel.Text = "Önizlemeyi kontrol edip 'Analiz Et' düğmesine basın; yanıtlar bu sohbet alanında görüntülenecektir.";
        _cardSubtitleLabel.Font = UiTheme.BodyMd;
        _cardSubtitleLabel.AutoSize = true;
        _cardSubtitleLabel.Margin = new Padding(0, 2, 0, 0);
        UiTheme.MarkSecondary(_cardSubtitleLabel);

        headText.Controls.Add(_cardTitleLabel, 0, 0);
        headText.Controls.Add(_cardSubtitleLabel, 0, 1);

        var headerBadgesFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Margin = new Padding(8, 0, 0, 0),
            Padding = new Padding(0)
        });

        _privacyMaskedBadge.Variant = StitchBadgeVariant.Warning;
        _privacyMaskedBadge.ShowDot = true;
        _privacyMaskedBadge.Visible = false;
        _privacyMaskedBadge.MaximumSize = new Size(340, 24);
        _privacyMaskedBadge.Margin = new Padding(0, 0, 6, 0);

        _cardMetricBadge.Text = "Önizleme Hazır";
        _cardMetricBadge.Variant = StitchBadgeVariant.Neutral;
        _cardMetricBadge.Margin = new Padding(0);

        headerBadgesFlow.Controls.AddRange([_privacyMaskedBadge, _cardMetricBadge]);

        headerRow.Controls.Add(headText, 0, 0);
        headerRow.Controls.Add(headerBadgesFlow, 1, 0);

        // 1: Output Host (Chat Conversation Panel or DataGridView Table)
        var outputHost = UiTheme.MarkCardBg(new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        });

        _tableContainer.Dock = DockStyle.Fill;
        _tableContainer.Role = CardSurfaceRole.Card;
        _tableContainer.CornerRadius = 8;
        _tableContainer.Padding = new Padding(4);
        _tableContainer.Visible = false;

        var tableLayout = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        });
        tableLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tableLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        tableLayout.Controls.Add(BuildTableEditToolbar(), 0, 0);

        _tableGrid.Dock = DockStyle.Fill;
        _tableGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        UiTheme.StyleDataGridView(_tableGrid, multiLineTable: true);
        UiTheme.ApplyScrollbarTheme(_tableGrid);
        _tableGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0)
                _tableGrid.BeginEdit(selectAll: false);
        };
        _tableGrid.EditingControlShowing += OnTableEditingControlShowing;
        _tableGrid.CellEndEdit += (_, e) =>
        {
            if (_isBindingGrid) return;
            SyncTableDataFromGrid(updateFooter: true);
            if (e.RowIndex >= 0 && e.RowIndex < _tableGrid.Rows.Count)
                _tableGrid.AutoResizeRow(e.RowIndex, DataGridViewAutoSizeRowMode.AllCells);
        };
        tableLayout.Controls.Add(_tableGrid, 0, 1);
        _tableContainer.Controls.Add(tableLayout);

        _codeCardContainer.Dock = DockStyle.Fill;
        _codeCardContainer.Role = CardSurfaceRole.Inset;
        _codeCardContainer.CornerRadius = 10;
        _codeCardContainer.Padding = new Padding(2);

        _chatPanel.Dock = DockStyle.Fill;
        _chatPanel.StatusNotification += msg =>
        {
            if (IsDisposed) return;
            _footerStatusLabel.Text = msg;
            if (msg == LocalizationService.T("CopiedToastBadge"))
                ShowCopiedToastBadge();
        };

        _codeCardContainer.Controls.Add(_chatPanel);

        outputHost.Controls.Add(_codeCardContainer);
        outputHost.Controls.Add(_tableContainer);

        layout.Controls.Add(headerRow, 0, 0);
        layout.Controls.Add(outputHost, 0, 1);

        card.Controls.Add(layout);
        return card;
    }

    private Control BuildPinnedBottomBar()
    {
        var host = UiTheme.MarkSurface(new Panel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(22, 0, 22, 12)
        });

        var wrapper = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        });
        wrapper.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        wrapper.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        wrapper.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var topDivider = UiTheme.CreateHorizontalDivider();
        topDivider.Margin = new Padding(0, 0, 0, 8);

        var bottomCard = new RoundedCardPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Role = CardSurfaceRole.Card,
            CornerRadius = 12,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0)
        };

        var grid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        });
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Row 0: Modern Rounded Chat Composer + Voice Mic + AI Table Edit + Send + Re-analyze
        var composerGrid = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 5,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 8)
        });
        composerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        composerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        composerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        composerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        composerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _followUpInput.Dock = DockStyle.Fill;
        _followUpInput.Height = 38;
        _followUpInput.Margin = new Padding(0, 0, 8, 0);
        _followUpInput.InnerTextBox.PlaceholderText = LocalizationService.T("ChatInputPlaceholder");
        _followUpInput.InnerTextBox.Enabled = false;
        _followUpInput.InnerTextBox.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Escape && _voiceService.IsRecording)
            {
                e.SuppressKeyPress = true;
                CancelVoiceFollowUp();
                return;
            }
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                if (_showingTableTab && _aiEditTableButton.Visible && _aiEditTableButton.Enabled)
                    await EditTableWithAiAsync();
                else if (_followUpSendButton.Enabled)
                    await SendFollowUpAsync();
            }
        };

        _voiceMicBtn.Size = new Size(38, 38);
        _voiceMicBtn.Margin = new Padding(0, 0, 8, 0);
        _voiceMicBtn.Enabled = false;
        _toolTip.SetToolTip(_voiceMicBtn, LocalizationService.T("VoiceMicTooltip"));
        _voiceMicBtn.Click += async (_, _) => await ToggleVoiceFollowUpAsync();
        _voiceService.RecordingTick += OnVoiceRecordingTick;
        _voiceService.MaxDurationReached += OnVoiceMaxDurationReached;
        _voiceService.SilenceAutoStopTriggered += OnVoiceSilenceAutoStop;

        _aiEditTableButton.Text = LocalizationService.T("UpdateTableAiBtn");
        _aiEditTableButton.Variant = StitchButtonVariant.Primary;
        _aiEditTableButton.Height = 38;
        _aiEditTableButton.SizeToContent(158, 24);
        _aiEditTableButton.Visible = false;
        _aiEditTableButton.Enabled = false;
        _aiEditTableButton.Margin = new Padding(0, 0, 8, 0);
        _aiEditTableButton.Click += async (_, _) => await EditTableWithAiAsync();

        _followUpSendButton.Text = LocalizationService.T("ChatSendBtn");
        _followUpSendButton.Variant = StitchButtonVariant.Primary;
        _followUpSendButton.Height = 38;
        _followUpSendButton.SizeToContent(94, 24);
        _followUpSendButton.Enabled = false;
        _followUpSendButton.Margin = new Padding(0, 0, 8, 0);
        _followUpSendButton.Click += async (_, _) => await SendFollowUpAsync();

        _refreshButton.Text = LocalizationService.T("ReanalyzeBtn");
        _refreshButton.Variant = StitchButtonVariant.Secondary;
        _refreshButton.Height = 38;
        _refreshButton.SizeToContent(124, 22);
        _refreshButton.Visible = false;
        _refreshButton.Margin = new Padding(0);
        _refreshButton.Click += async (_, _) => await RunAnalysisAsync(forceRefresh: true);

        composerGrid.Controls.Add(_followUpInput, 0, 0);
        composerGrid.Controls.Add(_voiceMicBtn, 1, 0);
        composerGrid.Controls.Add(_aiEditTableButton, 2, 0);
        composerGrid.Controls.Add(_followUpSendButton, 3, 0);
        composerGrid.Controls.Add(_refreshButton, 4, 0);

        // Row 1: Single-line AutoEllipsis Status Label + Quick Action Buttons
        var statusRow = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 34,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        });
        statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        // Strictly single-line with AutoEllipsis so "history.json içine kaydedildi" never wraps into "his / tor"
        _footerStatusLabel.Text = "history.json yerel önbellek hazır";
        _footerStatusLabel.Font = UiTheme.MonoSm;
        _footerStatusLabel.AutoSize = false;
        _footerStatusLabel.Dock = DockStyle.Fill;
        _footerStatusLabel.AutoEllipsis = true;
        _footerStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _footerStatusLabel.UseMnemonic = false;
        _footerStatusLabel.Margin = new Padding(2, 0, 12, 0);
        UiTheme.MarkSecondary(_footerStatusLabel);

        var actionFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0)
        });

        _copiedToastBadge.Text = LocalizationService.T("CopiedToastBadge");
        _copiedToastBadge.Variant = StitchBadgeVariant.Success;
        _copiedToastBadge.Visible = false;
        _copiedToastBadge.Margin = new Padding(0, 4, 8, 0);

        _copiedToastTimer.Tick += (_, _) =>
        {
            _copiedToastTimer.Stop();
            if (!IsDisposed && !Disposing)
                _copiedToastBadge.Visible = false;
        };

        _streamFlushTimer.Tick += (_, _) => FlushPendingStreamBuffer();

        _copyCodeButton.Text = LocalizationService.T("CopyCodeBtn");
        _copyCodeButton.Variant = StitchButtonVariant.Secondary;
        _copyCodeButton.Height = 32;
        _copyCodeButton.SizeToContent(114, 20);
        _copyCodeButton.Visible = false;
        _copyCodeButton.Margin = new Padding(0, 0, 8, 0);
        _copyCodeButton.Click += (_, _) => CopyCodeToClipboard();

        _copyAllButton.Text = LocalizationService.T("CopyAllBtn");
        _copyAllButton.Variant = StitchButtonVariant.Secondary;
        _copyAllButton.Height = 32;
        _copyAllButton.SizeToContent(124, 22);
        _copyAllButton.Enabled = false;
        _copyAllButton.Margin = new Padding(0, 0, 8, 0);
        _copyAllButton.Click += (_, _) => CopyResultToClipboard();

        _saveTextFileButton.Text = LocalizationService.T("SaveTextFileBtn");
        _saveTextFileButton.Variant = StitchButtonVariant.Primary;
        _saveTextFileButton.Height = 32;
        _saveTextFileButton.SizeToContent(206, 24);
        _saveTextFileButton.Visible = false;
        _saveTextFileButton.Margin = new Padding(0);
        _saveTextFileButton.Click += async (_, _) => await SaveTextOutputToFileAsync();

        _exportCsvOnlyButton.Text = LocalizationService.T("ExportCsvBtn");
        _exportCsvOnlyButton.Variant = StitchButtonVariant.Secondary;
        _exportCsvOnlyButton.Height = 32;
        _exportCsvOnlyButton.SizeToContent(192, 22);
        _exportCsvOnlyButton.Visible = false;
        _exportCsvOnlyButton.Margin = new Padding(0, 0, 8, 0);
        _exportCsvOnlyButton.Click += async (_, _) => await ExportTableToExcelOrCsvAsync(preferCsv: true);

        _exportCsvButton.Text = LocalizationService.T("ExportExcelBtn");
        _exportCsvButton.Variant = StitchButtonVariant.Primary;
        _exportCsvButton.Height = 32;
        _exportCsvButton.SizeToContent(206, 24);
        _exportCsvButton.Visible = false;
        _exportCsvButton.Margin = new Padding(0);
        _exportCsvButton.Click += async (_, _) => await ExportTableToExcelOrCsvAsync(preferCsv: false);

        _retryButton.Text = LocalizationService.T("RetryBtn");
        _retryButton.Variant = StitchButtonVariant.Primary;
        _retryButton.Height = 32;
        _retryButton.SizeToContent(116, 22);
        _retryButton.Visible = false;
        _retryButton.Margin = new Padding(0, 0, 8, 0);
        _retryButton.Click += async (_, _) => await RetryLastFailedRequestAsync();

        actionFlow.Controls.AddRange([_copiedToastBadge, _retryButton, _copyCodeButton, _copyAllButton, _saveTextFileButton, _exportCsvOnlyButton, _exportCsvButton]);

        statusRow.Controls.Add(_footerStatusLabel, 0, 0);
        statusRow.Controls.Add(actionFlow, 1, 0);

        grid.Controls.Add(composerGrid, 0, 0);
        grid.Controls.Add(statusRow, 0, 1);
        bottomCard.Controls.Add(grid);

        wrapper.Controls.Add(topDivider, 0, 0);
        wrapper.Controls.Add(bottomCard, 0, 1);
        host.Controls.Add(wrapper);
        return host;
    }

    private void OnModeSelectionChanged()
    {
        // Manual override: the "auto-detected" hint only stays while the detected mode is still selected.
        if (_autoDetectedMode is { } detected && _modeCombo.SelectedIndex >= 0 && _modeCombo.SelectedIndex != (int)detected)
            _autoDetectedMode = null;

        var hasTable = _currentTable is { IsEmpty: false };
        _tableViewTabBtn.Visible = hasTable;
        if (!hasTable)
            SwitchOutputTab(showTable: false);

        UpdateModelAndCacheHints();
    }

    private void SwitchOutputTab(bool showTable)
    {
        var hasTable = _currentTable is { IsEmpty: false };
        _showingTableTab = showTable;

        _tableViewTabBtn.IsSelectedTab = _showingTableTab;
        _textViewTabBtn.IsSelectedTab = !_showingTableTab;

        _tableContainer.Visible = _showingTableTab;
        _codeCardContainer.Visible = !_showingTableTab;

        _exportCsvButton.Visible = _showingTableTab && hasTable;
        _exportCsvOnlyButton.Visible = _showingTableTab && hasTable;
        _saveTextFileButton.Visible = !_showingTableTab && _hasCompletedOutput;

        UpdatePromptBarForActiveView();
        PerformLayout();
        Invalidate(true);
    }

    private void UpdatePromptBarForActiveView()
    {
        var tableActive = _showingTableTab && _currentTable is { IsEmpty: false };
        _aiEditTableButton.Visible = tableActive;
        _aiEditTableButton.Enabled = tableActive && _followUpInput.InnerTextBox.Enabled;
        _followUpSendButton.Variant = tableActive ? StitchButtonVariant.Secondary : StitchButtonVariant.Primary;

        _followUpInput.InnerTextBox.PlaceholderText = tableActive
            ? LocalizationService.T("FollowUpTablePlaceholder")
            : LocalizationService.T("ChatInputPlaceholder");
    }

    private Control BuildTableEditToolbar()
    {
        var flow = UiTheme.MarkInsetBg(new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 36,
            WrapContents = false,
            Padding = new Padding(8, 4, 8, 4),
            Margin = new Padding(0, 0, 0, 4)
        });

        RoundedButton MakeToolBtn(string text, int minW, Action onClick)
        {
            var b = new RoundedButton
            {
                Text = text,
                Variant = StitchButtonVariant.Secondary,
                Font = UiTheme.LabelSm,
                Height = 28,
                CornerRadius = 6,
                Margin = new Padding(0, 0, 6, 0)
            };
            b.SizeToContent(minW, 18);
            b.Click += (_, _) => onClick();
            return b;
        }

        _addRowBtn = MakeToolBtn(LocalizationService.T("AddRowBtn"), 88, AddTableRow);
        _delRowBtn = MakeToolBtn(LocalizationService.T("DelRowBtn"), 78, RemoveSelectedTableRow);
        _addColBtn = MakeToolBtn(LocalizationService.T("AddColBtn"), 96, AddTableColumn);
        _renameColBtn = MakeToolBtn(LocalizationService.T("RenameColBtn"), 104, RenameSelectedColumnHeader);
        _resetTableBtn = MakeToolBtn(LocalizationService.T("ResetTableBtn"), 124, ResetTableToOriginal);

        _tableHintLabel = UiTheme.MarkSecondary(new Label
        {
            Text = LocalizationService.T("TableEditHintSimple"),
            Font = UiTheme.MonoSm,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = new Padding(10, 6, 0, 0)
        });

        flow.Controls.AddRange([_addRowBtn, _delRowBtn, _addColBtn, _renameColBtn, _resetTableBtn, _tableHintLabel]);
        return flow;
    }

    private void OnTableEditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e)
    {
        if (e.Control is not TextBox tb) return;

        tb.Multiline = true;
        tb.WordWrap = true;
        tb.BackColor = UiTheme.InputSurface;
        tb.ForeColor = UiTheme.TextPrimary;
        tb.Font = UiTheme.BodyMd;
        tb.KeyDown -= OnCellEditorKeyDown;
        tb.KeyDown += OnCellEditorKeyDown;
    }

    private static void OnCellEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is TextBox tb && e.KeyCode == Keys.Enter && (e.Shift || e.Alt))
        {
            var pos = tb.SelectionStart;
            tb.Text = tb.Text.Insert(pos, Environment.NewLine);
            tb.SelectionStart = pos + Environment.NewLine.Length;
            e.SuppressKeyPress = true;
            e.Handled = true;
        }
    }

    private void AddTableRow()
    {
        if (_currentTable is null || _tableGrid.Columns.Count == 0) return;
        _tableGrid.EndEdit();

        var emptyRow = new object[_tableGrid.Columns.Count];
        Array.Fill(emptyRow, string.Empty);
        var idx = _tableGrid.Rows.Add(emptyRow);
        _tableGrid.CurrentCell = _tableGrid.Rows[idx].Cells[0];
        SyncTableDataFromGrid(updateFooter: true);
        _footerStatusLabel.Text = "Yeni satır eklendi";
    }

    private void RemoveSelectedTableRow()
    {
        if (_currentTable is null || _tableGrid.Rows.Count == 0) return;
        _tableGrid.EndEdit();

        var rowIndices = _tableGrid.SelectedCells
            .Cast<DataGridViewCell>()
            .Select(c => c.RowIndex)
            .Distinct()
            .OrderByDescending(i => i)
            .ToList();

        if (rowIndices.Count == 0 && _tableGrid.CurrentCell is not null)
            rowIndices.Add(_tableGrid.CurrentCell.RowIndex);

        if (rowIndices.Count == 0) return;

        foreach (var rowIdx in rowIndices)
        {
            if (rowIdx >= 0 && rowIdx < _tableGrid.Rows.Count)
                _tableGrid.Rows.RemoveAt(rowIdx);
        }

        SyncTableDataFromGrid(updateFooter: true);
        _footerStatusLabel.Text = $"{rowIndices.Count} satır silindi";
    }

    private void AddTableColumn()
    {
        if (_currentTable is null) return;
        _tableGrid.EndEdit();

        var newHeader = PromptInlineText("Yeni Sütun Ekle", "Sütun başlığını girin:", $"Sütun {_tableGrid.Columns.Count + 1}");
        if (string.IsNullOrWhiteSpace(newHeader)) return;

        var col = new DataGridViewTextBoxColumn
        {
            Name = $"col_{Guid.NewGuid():N}",
            HeaderText = newHeader.Trim(),
            MinimumWidth = 150,
            Width = 170,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };
        col.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _tableGrid.Columns.Add(col);

        SyncTableDataFromGrid(updateFooter: true);
        _footerStatusLabel.Text = $"Yeni sütun eklendi: {newHeader.Trim()}";
    }

    private void RenameSelectedColumnHeader()
    {
        if (_currentTable is null || _tableGrid.Columns.Count == 0) return;
        _tableGrid.EndEdit();

        var colIdx = _tableGrid.CurrentCell?.ColumnIndex ?? 0;
        if (colIdx < 0 || colIdx >= _tableGrid.Columns.Count) colIdx = 0;

        var currentTitle = _tableGrid.Columns[colIdx].HeaderText;
        var updatedTitle = PromptInlineText("Sütun Başlığını Düzenle", "Yeni sütun başlığı:", currentTitle);
        if (string.IsNullOrWhiteSpace(updatedTitle)) return;

        _tableGrid.Columns[colIdx].HeaderText = updatedTitle.Trim();
        SyncTableDataFromGrid(updateFooter: true);
        _footerStatusLabel.Text = $"Başlık güncellendi: {updatedTitle.Trim()}";
    }

    private void ResetTableToOriginal()
    {
        if (_originalTable is null || _originalTable.IsEmpty) return;
        _tableGrid.EndEdit();

        _currentTable = CloneTable(_originalTable);
        _hasTableEdits = false;
        BindTableToGrid(_currentTable);
        RefreshTableIndicators("Tablo ilk hâline sıfırlandı");
    }

    private void SyncTableDataFromGrid(bool updateFooter)
    {
        if (_isBindingGrid || _tableGrid.Columns.Count == 0) return;
        _hasTableEdits = true;

        var headers = new List<string>(_tableGrid.Columns.Count);
        foreach (DataGridViewColumn col in _tableGrid.Columns)
            headers.Add(col.HeaderText ?? string.Empty);

        var rows = new List<IReadOnlyList<string>>(_tableGrid.Rows.Count);
        foreach (DataGridViewRow gridRow in _tableGrid.Rows)
        {
            var cells = new List<string>(_tableGrid.Columns.Count);
            for (var c = 0; c < _tableGrid.Columns.Count; c++)
            {
                var raw = gridRow.Cells[c].Value?.ToString() ?? string.Empty;
                cells.Add(raw.Replace("\r\n", "\n").Replace('\r', '\n'));
            }
            rows.Add(cells);
        }

        _currentTable = new TableData(headers, rows);
        RefreshTableIndicators(updateFooter
            ? (LocalizationService.IsEnglish ? "Table updated (saved & ready for Excel/CSV)" : "Tablo güncellendi (Excel/CSV aktarımına hazır)")
            : null);

        if (updateFooter)
            _ = PersistCurrentTableToHistoryAsync();
    }

    private string FormatTableReadyText(TableData table) =>
        LocalizationService.IsEnglish
            ? $"Table ready ({table.Rows.Count} rows, {table.Headers.Count} columns)"
            : $"Tablo hazır ({table.Rows.Count} satır, {table.Headers.Count} sütun)";

    private string BuildTableSummaryMarkdown(TableData table)
    {
        var rawCsv = CsvExportService.ToCsvString(table, _settingsStore.Load().CsvDelimiter);
        var colsPreview = string.Join(", ", table.Headers.Take(8));
        if (table.Headers.Count > 8) colsPreview += " …";

        return LocalizationService.IsEnglish
            ? $"### Table Summary\n- **Rows:** {table.Rows.Count}\n- **Columns:** {table.Headers.Count} ({colsPreview})\n\n```csv\n{rawCsv.TrimEnd()}\n```"
            : $"### Tablo Özeti\n- **Satır Sayısı:** {table.Rows.Count}\n- **Sütun Sayısı:** {table.Headers.Count} ({colsPreview})\n\n```csv\n{rawCsv.TrimEnd()}\n```";
    }

    private void RefreshTableIndicators(string? footerNote)
    {
        if (_currentTable is null) return;

        var readyText = FormatTableReadyText(_currentTable);
        _progressBar.StatusText = readyText;
        _cardMetricBadge.Text = $"{_currentTable.Rows.Count} Satır · {_currentTable.Headers.Count} Sütun";
        _cardSubtitleLabel.Text = $"{_currentTable.Headers.Count} sütun ve {_currentTable.Rows.Count} satır — manuel veya AI ile düzenlenebilir, Excel (.xlsx) / CSV aktarımına hazır.";

        var summaryMd = BuildTableSummaryMarkdown(_currentTable);
        var meta = readyText;
        if (_chatPanel.MessageCount == 0)
        {
            _chatPanel.AddUserMessage(
                BuildInitialUserBubbleText(AnalysisMode.TableAndChartExtractor, _customPromptInput.InnerTextBox.Text.Trim()),
                BuildInitialContextTag(AnalysisMode.TableAndChartExtractor));
            _chatPanel.AddAssistantMessage(summaryMd, meta);
        }
        else if (_chatPanel.MessageCount <= 2)
        {
            _chatPanel.ClearMessages();
            _chatPanel.AddUserMessage(
                BuildInitialUserBubbleText(AnalysisMode.TableAndChartExtractor, _customPromptInput.InnerTextBox.Text.Trim()),
                BuildInitialContextTag(AnalysisMode.TableAndChartExtractor));
            _chatPanel.AddAssistantMessage(summaryMd, meta);
        }

        if (!string.IsNullOrEmpty(footerNote))
            _footerStatusLabel.Text = footerNote;
    }

    private string? PromptInlineText(string title, string labelText, string initialValue)
    {
        using var dlg = new Form
        {
            Text = title,
            Size = new Size(420, 175),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            Icon = AppIconGenerator.GetAppIcon(),
            Font = UiTheme.BodyMd
        };

        var root = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 14, 16, 14),
            ColumnCount = 1,
            RowCount = 3
        });
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(new Label { Text = labelText, Font = UiTheme.LabelLg, AutoSize = true, UseMnemonic = false, Margin = new Padding(0, 0, 0, 6) }, 0, 0);

        var input = new RoundedInputPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
        input.InnerTextBox.Text = initialValue;
        input.InnerTextBox.SelectAll();
        root.Controls.Add(input, 0, 1);

        var btns = UiTheme.MarkSurface(new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Anchor = AnchorStyles.Right, Margin = new Padding(0) });
        var cancelBtn = new RoundedButton { Text = "İptal", Variant = StitchButtonVariant.Secondary, Height = 32, Margin = new Padding(0, 0, 8, 0) };
        cancelBtn.SizeToContent(74, 18);
        cancelBtn.Click += (_, _) => { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };

        var okBtn = new RoundedButton { Text = "Uygula", Variant = StitchButtonVariant.Primary, Height = 32, Margin = new Padding(0) };
        okBtn.SizeToContent(84, 20);
        okBtn.Click += (_, _) => { dlg.DialogResult = DialogResult.OK; dlg.Close(); };

        input.InnerTextBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; dlg.DialogResult = DialogResult.OK; dlg.Close(); }
            else if (e.KeyCode == Keys.Escape) { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); }
        };

        btns.Controls.AddRange([cancelBtn, okBtn]);
        root.Controls.Add(btns, 0, 2);
        dlg.Controls.Add(root);
        UiTheme.ApplyTheme(dlg);

        return dlg.ShowDialog(FindForm()) == DialogResult.OK ? input.InnerTextBox.Text : null;
    }

    private static TableData CloneTable(TableData source) =>
        new([.. source.Headers], [.. source.Rows.Select(r => (IReadOnlyList<string>)[.. r])]);

    private void LoadCustomTemplatesIntoCombo()
    {
        _isLoadingTemplates = true;
        _loadedTemplates = _settingsStore.Load().GetOrInitTemplates();
        _templateCombo.BeginUpdate();
        try
        {
            _templateCombo.Items.Clear();
            _templateCombo.Items.Add(LocalizationService.T("TemplateNoneOption"));
            var matchedIdx = 0;
            var currentPrompt = _customPromptInput.InnerTextBox.Text.Trim();
            for (var i = 0; i < _loadedTemplates.Count; i++)
            {
                var tpl = _loadedTemplates[i];
                _templateCombo.Items.Add(tpl.Title);
                if (!string.IsNullOrEmpty(currentPrompt) &&
                    string.Equals(tpl.PromptText.Trim(), currentPrompt, StringComparison.Ordinal))
                {
                    matchedIdx = i + 1;
                }
            }
            _templateCombo.SelectedIndex = matchedIdx;
        }
        finally
        {
            _templateCombo.EndUpdate();
            _isLoadingTemplates = false;
        }
    }

    private void OnTemplateSelected()
    {
        if (_isLoadingTemplates) return;
        var idx = _templateCombo.SelectedIndex - 1;
        if (idx < 0 || idx >= _loadedTemplates.Count) return;

        var tpl = _loadedTemplates[idx];
        _customPromptInput.InnerTextBox.Text = tpl.PromptText;
        _modeCombo.SelectedIndex = (int)AnalysisMode.FreeformQA;
        UpdateModelAndCacheHints();
    }

    private void PopulateInputPreview(AnalysisInput input)
    {
        _sourceInfoLabel.Text = input.SourceLabel;
        _cropButton.Visible = input.HasImage;
        _ocrButton.Visible = input.HasImage;
        _addImageButton.Visible = input.HasImage;

        var isEditableText = !input.HasImage && !input.IsPdf;
        _toggleTextEditorBtn.Visible = isEditableText;

        if (input.HasImage && input.ImageBytes is { Length: > 0 })
        {
            _previewImage?.Dispose();
            _previewImage = ThumbnailCache.GetOrCreateThumbnail(input.ImageBytes, 220, 140);
            _thumbnailBox.Image = _previewImage;
            _thumbnailBox.Visible = _previewImage is not null;
            _docIconTile.Visible = false;
            _sourceEditorCard.Visible = false;

            if (input.AdditionalImages is { Count: > 0 })
            {
                _extraImages.Clear();
                foreach (var extra in input.AdditionalImages.Where(i => i.HasImage).Take(GeminiService.MaxImagesPerRequest - 1))
                    _extraImages.Add(extra);
                RefreshBasketUi();
            }
        }
        else if (input.IsPdf)
        {
            _thumbnailBox.Visible = false;
            _docIconTile.Visible = true;
            _docIconTile.Invalidate();
            _sourceEditorCard.Visible = false;
        }
        else
        {
            _thumbnailBox.Visible = false;
            _docIconTile.Visible = true;
            _docIconTile.Invalidate();

            var text = input.TextContent ?? string.Empty;
            _isPopulatingSourceEditor = true;
            try
            {
                _sourceTextEditor.Text = text;
                _sourceCharCountLabel.Text = $"{text.Length:N0} {LocalizationService.T("CharCountSuffix")}";
            }
            finally
            {
                _isPopulatingSourceEditor = false;
            }

            _sourceEditorCard.Visible = true;
            SyncSourceEditorToggleButtonText();
        }

        RefreshBasketUi();
    }

    private void OpenImagePreviewLightbox()
    {
        if (_input is null || !_input.HasImage) return;

        using var lightbox = new ImagePreviewLightboxForm(_input);
        lightbox.ShowDialog(FindForm());
        if (lightbox.UpdatedInput is not null)
        {
            _input = lightbox.UpdatedInput;
            PopulateInputPreview(_input);
            UpdateModelAndCacheHints();
            _footerStatusLabel.Text = LocalizationService.IsEnglish
                ? $"Image cropped: {_input.SourceLabel}"
                : $"Görsel kırpıldı: {_input.SourceLabel}";
        }
    }

    // ───────────────────────── Offline OCR ─────────────────────────

    private async Task RunLocalOcrAsync()
    {
        if (_ocrBusy || _input is not { HasImage: true })
            return;

        var images = new List<AnalysisInput> { _input };
        images.AddRange(_extraImages);

        _ocrBusy = true;
        _ocrButton.Enabled = false;
        _footerStatusLabel.Text = LocalizationService.T("OcrRunning");
        try
        {
            var sb = new System.Text.StringBuilder();
            string? warning = null;
            for (var i = 0; i < images.Count; i++)
            {
                var bytes = images[i].ImageBytes;
                if (bytes is not { Length: > 0 })
                    continue;

                var result = await LocalOcrService.RecognizeAsync(bytes);
                if (!result.HasText)
                {
                    warning ??= result.Warning;
                    continue;
                }

                if (images.Count > 1)
                    sb.AppendLine($"--- {(LocalizationService.IsEnglish ? "Image" : "Görsel")} {i + 1} ---");
                sb.AppendLine(result.Text);
                sb.AppendLine();
            }

            if (IsDisposed)
                return;

            var text = sb.ToString().Trim();
            SwitchOutputTab(showTable: false);

            if (text.Length == 0)
            {
                ShowExtractedOcrText(string.Empty, warning ?? LocalizationService.T("OcrNoTextNotice"));
                return;
            }

            ClipboardWatcherService.SuppressNotificationsFor(TimeSpan.FromMilliseconds(1500));
            ClipboardService.TrySetText(text);
            ShowExtractedOcrText(text, warning: null);
            ShowCopiedToastBadge();
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                _footerStatusLabel.Text = ex.Message;
        }
        finally
        {
            _ocrBusy = false;
            if (!IsDisposed)
                _ocrButton.Enabled = _cts is null && _input is { HasImage: true };
        }
    }

    private void ShowExtractedOcrText(string text, string? warning)
    {
        _showingOcrInEditor = true;
        _isPopulatingSourceEditor = true;
        try
        {
            _sourceTextEditor.Text = text;
            _sourceCharCountLabel.Text = $"{text.Length:N0} {LocalizationService.T("CharCountSuffix")}";
        }
        finally
        {
            _isPopulatingSourceEditor = false;
        }

        var hasText = !string.IsNullOrWhiteSpace(text);
        _ocrBannerBadge.Text = hasText
            ? LocalizationService.T("OcrBannerBadge")
            : (warning ?? LocalizationService.T("OcrNoTextNotice"));
        _ocrBannerBadge.Variant = hasText ? StitchBadgeVariant.Success : StitchBadgeVariant.Warning;
        _ocrBannerBadge.Visible = true;
        _copyEditedTextBtn.Visible = hasText;
        _sourceEditorCard.Height = 200;
        _sourceEditorCard.Visible = true;
        PerformLayout();
        AdjustOutputCardHeight();

        _footerStatusLabel.Text = hasText
            ? string.Format(LocalizationService.T("OcrCopiedNotice"), text.Length)
            : (warning ?? LocalizationService.T("OcrNoTextNotice"));
    }

    private void CopySelectedOrEditedOcrText()
    {
        var text = _sourceTextEditor.SelectionLength > 0
            ? _sourceTextEditor.SelectedText
            : _sourceTextEditor.Text;

        if (string.IsNullOrWhiteSpace(text))
            return;

        ClipboardWatcherService.SuppressNotificationsFor(TimeSpan.FromMilliseconds(1500));
        if (ClipboardService.TrySetText(text))
        {
            _footerStatusLabel.Text = string.Format(LocalizationService.T("OcrCopiedNotice"), text.Length);
            ShowCopiedToastBadge();
        }
    }

    // ───────────────────────── Image basket (multi-image comparison) ─────────────────────────

    private AnalysisInput? GetEffectiveInput()
    {
        if (_input is null)
            return null;
        if (!_input.HasImage || _extraImages.Count == 0)
            return _input;

        return _input with
        {
            SourceLabel = string.Format(LocalizationService.T("BasketCountLabel"), _extraImages.Count + 1),
            AdditionalImages = [.. _extraImages]
        };
    }

    private void RefreshBasketUi()
    {
        var total = (_input is { HasImage: true } ? 1 : 0) + _extraImages.Count;
        var showStrip = total >= 2;

        if (showStrip)
        {
            var items = new List<AnalysisInput> { _input! };
            items.AddRange(_extraImages);
            _basketStrip.SetItems(items, canAdd: total < GeminiService.MaxImagesPerRequest);
            _sourceInfoLabel.Text = string.Format(LocalizationService.T("BasketCountLabel"), total);
        }
        else
        {
            _basketStrip.SetItems([], canAdd: false);
            if (_input is not null)
                _sourceInfoLabel.Text = _input.SourceLabel;
        }

        if (_basketStrip.Visible != showStrip)
        {
            _basketStrip.Visible = showStrip;
            _confirmCard.Margin = new Padding(0, 0, 0, showStrip ? 4 : 10);
            AdjustOutputCardHeight();
        }
    }

    private void OnBasketItemClicked(int index, Point clientLocation)
    {
        ShowThemedMenu(
            _basketStrip,
            clientLocation,
            (LocalizationService.T("BasketPreview"), () => PreviewBasketImage(index)),
            (LocalizationService.T("BasketCrop"), () => CropBasketImage(index)));
    }

    private AnalysisInput? GetBasketImage(int index)
    {
        if (index == 0)
            return _input is { HasImage: true } ? _input : null;
        return index - 1 < _extraImages.Count ? _extraImages[index - 1] : null;
    }

    private void ReplaceBasketImage(int index, AnalysisInput replacement)
    {
        if (index == 0)
        {
            _input = replacement;
            PopulateInputPreview(replacement);
        }
        else if (index - 1 < _extraImages.Count)
        {
            _extraImages[index - 1] = replacement;
        }

        RefreshBasketUi();
        UpdateModelAndCacheHints();
        _footerStatusLabel.Text = LocalizationService.IsEnglish ? "Image updated." : "Görsel güncellendi.";
    }

    private void PreviewBasketImage(int index)
    {
        var target = GetBasketImage(index);
        if (target is null || IsDisposed) return;

        using var lightbox = new ImagePreviewLightboxForm(target);
        lightbox.ShowDialog(FindForm());
        if (lightbox.UpdatedInput is not null)
            ReplaceBasketImage(index, lightbox.UpdatedInput);
    }

    private void CropBasketImage(int index)
    {
        var target = GetBasketImage(index);
        if (target is null || IsDisposed) return;

        using var cropDialog = new ImageCropDialog(target);
        if (cropDialog.ShowDialog(FindForm()) == DialogResult.OK && cropDialog.CroppedInput is not null)
            ReplaceBasketImage(index, cropDialog.CroppedInput);
    }

    private void RemoveBasketImage(int index)
    {
        if (index < 0 || index > _extraImages.Count)
            return;

        if (index == 0)
        {
            if (_extraImages.Count == 0)
                return;
            _input = _extraImages[0];
            _extraImages.RemoveAt(0);
            PopulateInputPreview(_input);
        }
        else
        {
            _extraImages.RemoveAt(index - 1);
        }

        RefreshBasketUi();
        UpdateModelAndCacheHints();
    }

    private void ShowAddImageMenu(Control anchor, Point location)
    {
        if (_input is not { HasImage: true } || _addImageBusy)
            return;

        if (1 + _extraImages.Count >= GeminiService.MaxImagesPerRequest)
        {
            _footerStatusLabel.Text = string.Format(LocalizationService.T("BasketFull"), GeminiService.MaxImagesPerRequest);
            return;
        }

        ShowThemedMenu(
            anchor,
            location,
            (LocalizationService.T("BasketAddRegion"), () => _ = AddImageFromRegionAsync()),
            (LocalizationService.T("BasketAddClipboard"), AddImageFromClipboard),
            (LocalizationService.T("BasketAddFile"), () => _ = AddImageFromFileAsync()));
    }

    private void AddToBasket(AnalysisInput? added, string? error = null)
    {
        if (IsDisposed) return;

        if (added is null)
        {
            if (!string.IsNullOrWhiteSpace(error))
                _footerStatusLabel.Text = error;
            return;
        }

        if (!added.HasImage)
        {
            _footerStatusLabel.Text = LocalizationService.IsEnglish
                ? "Only images can be added to the comparison."
                : "Karşılaştırmaya yalnızca görsel eklenebilir.";
            return;
        }

        if (_input is not { HasImage: true })
            return;

        if (1 + _extraImages.Count >= GeminiService.MaxImagesPerRequest)
        {
            _footerStatusLabel.Text = string.Format(LocalizationService.T("BasketFull"), GeminiService.MaxImagesPerRequest);
            return;
        }

        _extraImages.Add(added);
        RefreshBasketUi();
        UpdateModelAndCacheHints();
        _footerStatusLabel.Text = string.Format(LocalizationService.T("BasketCountLabel"), 1 + _extraImages.Count);
    }

    private async Task AddImageFromRegionAsync()
    {
        if (_addImageBusy || IsDisposed) return;
        _addImageBusy = true;

        AnalysisInput? captured = null;
        string? notice = null;
        var ownerForm = FindForm();
        var ownerWasVisible = ownerForm is { IsDisposed: false, Disposing: false, Visible: true };
        try
        {
            if (ownerWasVisible)
                ownerForm?.Hide();
            await Task.Delay(160);

            using (var snip = new OverlaySnipForm())
            {
                var result = snip.ShowDialog();
                if (result == DialogResult.OK)
                    captured = snip.CapturedInput;
                notice = snip.OcrNotice;
            }

            MemoryTrimHelper.TrimBackgroundWorkingSet();
        }
        finally
        {
            _addImageBusy = false;
            if (ownerWasVisible && ownerForm is { IsDisposed: false, Disposing: false })
            {
                ownerForm.Show();
                ownerForm.Activate();
            }
        }

        if (IsDisposed || Disposing)
            return;

        if (captured is not null)
            AddToBasket(captured);
        else if (!string.IsNullOrWhiteSpace(notice))
            _footerStatusLabel.Text = notice;
    }

    private void AddImageFromClipboard()
    {
        var (input, error) = ClipboardService.ReadClipboardAsInput();
        if (input is null || !input.HasImage)
        {
            _footerStatusLabel.Text = input is null && !string.IsNullOrWhiteSpace(error)
                ? error
                : LocalizationService.T("BasketNoImageInClipboard");
            return;
        }

        AddToBasket(input);
    }

    private async Task AddImageFromFileAsync()
    {
        if (_addImageBusy || IsDisposed) return;

        using var dialog = new OpenFileDialog
        {
            Title = LocalizationService.IsEnglish ? "Select Image to Add" : "Eklenecek Görseli Seçin",
            Filter = LocalizationService.IsEnglish
                ? "Images|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.gif;*.tif;*.tiff|All Files|*.*"
                : "Görseller|*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.gif;*.tif;*.tiff|Tüm Dosyalar|*.*"
        };

        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;

        _addImageBusy = true;
        try
        {
            var (input, error) = await ScreenCaptureService.LoadFileAsInputAsync(dialog.FileName);
            AddToBasket(input, error);
        }
        finally
        {
            _addImageBusy = false;
        }
    }

    private void ShowThemedMenu(Control anchor, Point location, params (string Text, Action Action)[] items)
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new ThemedMenuRenderer(),
            Font = UiTheme.BodyMd,
            ShowImageMargin = false,
            BackColor = UiTheme.CardSurface,
            ForeColor = UiTheme.TextPrimary
        };

        foreach (var (text, action) in items)
        {
            var captured = action;
            var item = new ToolStripMenuItem(text)
            {
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.CardSurface,
                Padding = new Padding(6, 5, 6, 5)
            };
            item.Click += (_, _) => BeginInvoke(captured);
            menu.Items.Add(item);
        }

        menu.Closed += (_, _) =>
        {
            if (!IsDisposed && IsHandleCreated)
                BeginInvoke(menu.Dispose);
            else
                menu.Dispose();
        };
        menu.Show(anchor, location);
    }

    private sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        public ThemedMenuRenderer() => RoundedEdges = false;

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(UiTheme.CardSurface);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(UiTheme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var rect = new Rectangle(2, 1, e.Item.Width - 4, e.Item.Height - 2);
            using var brush = new SolidBrush(e.Item.Selected ? UiTheme.SecondaryButtonHoverBg : UiTheme.CardSurface);
            e.Graphics.FillRectangle(brush, rect);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = UiTheme.TextPrimary;
            base.OnRenderItemText(e);
        }
    }

    /// <summary>Slim (54 px) thumbnail strip: [1] [2 ×] [+ Ekle]. Painted with the active light/dark theme.</summary>
    private sealed class ImageBasketStrip : Control
    {
        private const int ThumbW = 72;
        private const int ThumbH = 46;
        private const int Gap = 10;
        private const int AddW = 82;
        private const int AddH = 34;
        private const int RemoveSize = 16;

        private readonly List<Image?> _thumbs = [];
        private bool _canAdd;
        private int _hoverItem = -1;
        private bool _hoverRemove;
        private bool _hoverAdd;
        private bool _hoverCompare;

        public event Action<int, Point>? ItemClicked;
        public event Action<int>? ItemRemoveClicked;
        public event Action? AddClicked;
        public event Action? CompareClicked;

        public ImageBasketStrip()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Default;
            Height = 54;
            UiTheme.ThemeChanged += OnThemeChanged;
        }

        private void OnThemeChanged()
        {
            if (!IsDisposed && IsHandleCreated)
                BeginInvoke(Invalidate);
        }

        public void SetItems(IReadOnlyList<AnalysisInput> inputs, bool canAdd)
        {
            DisposeThumbs();
            foreach (var input in inputs)
            {
                var thumb = ThumbnailCache.GetOrCreateThumbnail(input.ImageBytes, ThumbW * 2, ThumbH * 2);
                _thumbs.Add(thumb);
            }

            _canAdd = canAdd;
            _hoverItem = -1;
            _hoverAdd = false;
            _hoverCompare = false;
            _hoverRemove = false;
            Invalidate();
        }

        public Point AddButtonScreenAnchor()
        {
            var r = AddRect();
            return new Point(r.Left, r.Bottom + 2);
        }

        private Rectangle ItemRect(int i) => new(i * (ThumbW + Gap), (Height - ThumbH) / 2, ThumbW, ThumbH);

        private Rectangle RemoveRect(int i)
        {
            var r = ItemRect(i);
            return new Rectangle(r.Right - RemoveSize - 3, r.Top + 3, RemoveSize, RemoveSize);
        }

        private Rectangle AddRect() => new(_thumbs.Count * (ThumbW + Gap), (Height - AddH) / 2, AddW, AddH);

        private Rectangle CompareRect()
        {
            var left = _canAdd ? AddRect().Right + Gap : _thumbs.Count * (ThumbW + Gap);
            var text = LocalizationService.T("CompareSideBySideBtn");
            var w = Math.Max(118, TextRenderer.MeasureText(text, UiTheme.LabelSm, Size.Empty, TextFormatFlags.NoPrefix).Width + 22);
            return new Rectangle(left, (Height - AddH) / 2, w, AddH);
        }

        private (int Item, bool Remove, bool Add, bool Compare) HitTest(Point p)
        {
            for (var i = 0; i < _thumbs.Count; i++)
            {
                if (RemoveRect(i).Contains(p))
                    return (i, true, false, false);
                if (ItemRect(i).Contains(p))
                    return (i, false, false, false);
            }

            if (_canAdd && AddRect().Contains(p))
                return (-1, false, true, false);
            if (_thumbs.Count >= 2 && CompareRect().Contains(p))
                return (-1, false, false, true);

            return (-1, false, false, false);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var (item, remove, add, compare) = HitTest(e.Location);
            if (item != _hoverItem || remove != _hoverRemove || add != _hoverAdd || compare != _hoverCompare)
            {
                _hoverItem = item;
                _hoverRemove = remove;
                _hoverAdd = add;
                _hoverCompare = compare;
                Cursor = item >= 0 || add || compare ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverItem = -1;
            _hoverRemove = false;
            _hoverAdd = false;
            _hoverCompare = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || !Enabled)
                return;

            var (item, remove, add, compare) = HitTest(e.Location);
            if (item >= 0 && remove)
                ItemRemoveClicked?.Invoke(item);
            else if (item >= 0)
                ItemClicked?.Invoke(item, new Point(ItemRect(item).Left, ItemRect(item).Bottom + 2));
            else if (add)
                AddClicked?.Invoke();
            else if (compare)
                CompareClicked?.Invoke();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(UiTheme.ResolveOpaqueParentBackColor(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            for (var i = 0; i < _thumbs.Count; i++)
            {
                var rect = ItemRect(i);
                var hovered = i == _hoverItem;
                using var path = UiTheme.CreateRoundedRectPath(rect, 8f);

                using (var bg = new SolidBrush(UiTheme.SurfaceContainer))
                    g.FillPath(bg, path);

                if (_thumbs[i] is { } thumb)
                {
                    var state = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    var scale = Math.Min((float)rect.Width / thumb.Width, (float)rect.Height / thumb.Height);
                    var w = thumb.Width * scale;
                    var h = thumb.Height * scale;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(thumb, rect.Left + (rect.Width - w) / 2f, rect.Top + (rect.Height - h) / 2f, w, h);
                    g.Restore(state);
                }

                using (var border = new Pen(hovered ? UiTheme.Accent : UiTheme.Border, hovered ? 2f : 1f))
                    g.DrawPath(border, path);

                // Index chip (bottom-left)
                var chip = new Rectangle(rect.Left + 4, rect.Bottom - 19, 20, 15);
                using (var chipPath = UiTheme.CreateRoundedRectPath(chip, 5f))
                using (var chipBg = new SolidBrush(Color.FromArgb(205, 15, 23, 42)))
                    g.FillPath(chipBg, chipPath);
                TextRenderer.DrawText(g, (i + 1).ToString(), UiTheme.LabelSm, chip, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                // Remove chip (top-right)
                var rm = RemoveRect(i);
                var rmHot = hovered && _hoverRemove;
                using (var rmBg = new SolidBrush(rmHot ? UiTheme.Error : Color.FromArgb(205, 15, 23, 42)))
                    g.FillEllipse(rmBg, rm);
                TextRenderer.DrawText(g, "×", UiTheme.LabelSm, rm, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            if (_canAdd)
            {
                var add = AddRect();
                using var addPath = UiTheme.CreateRoundedRectPath(add, 10f);
                using (var addBg = new SolidBrush(_hoverAdd ? UiTheme.SecondaryButtonHoverBg : UiTheme.SecondaryButtonBg))
                    g.FillPath(addBg, addPath);
                using (var addBorder = new Pen(_hoverAdd ? UiTheme.Accent : UiTheme.Border, 1f))
                    g.DrawPath(addBorder, addPath);
                TextRenderer.DrawText(g, LocalizationService.T("BasketAddBtn"), UiTheme.LabelSm, add, UiTheme.TextPrimary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }

            if (_thumbs.Count >= 2)
            {
                var cmp = CompareRect();
                using var cmpPath = UiTheme.CreateRoundedRectPath(cmp, 10f);
                using (var cmpBg = new SolidBrush(_hoverCompare ? UiTheme.PrimaryHover : UiTheme.PrimarySoft))
                    g.FillPath(cmpBg, cmpPath);
                using (var cmpBorder = new Pen(_hoverCompare ? UiTheme.PrimaryHover : UiTheme.Primary, 1f))
                    g.DrawPath(cmpBorder, cmpPath);
                var cmpFg = _hoverCompare ? Color.White : (UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#93C5FD") : UiTheme.Primary);
                TextRenderer.DrawText(g, LocalizationService.T("CompareSideBySideBtn"), UiTheme.LabelSm, cmp, cmpFg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }

        private void DisposeThumbs()
        {
            foreach (var t in _thumbs)
                t?.Dispose();
            _thumbs.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UiTheme.ThemeChanged -= OnThemeChanged;
                DisposeThumbs();
            }

            base.Dispose(disposing);
        }
    }

    private void OpenSideBySideCompareDialog()
    {
        if (_input is not { HasImage: true } || _extraImages.Count == 0)
            return;

        var all = new List<AnalysisInput> { _input };
        all.AddRange(_extraImages);
        using var dlg = new ImageCompareDialog(all);
        dlg.ShowDialog(FindForm());
    }

    private void OpenImageCropDialog()
    {
        if (_input is null || !_input.HasImage) return;

        using var cropDialog = new ImageCropDialog(_input);
        if (cropDialog.ShowDialog(FindForm()) == DialogResult.OK && cropDialog.CroppedInput is not null)
        {
            _input = cropDialog.CroppedInput;
            PopulateInputPreview(_input);
            UpdateModelAndCacheHints();
            _footerStatusLabel.Text = $"Görsel kırpıldı: {_input.SourceLabel}";
        }
    }

    private void OpenSettings()
    {
        if (_onOpenSettings is not null)
        {
            _onOpenSettings();
        }
        else
        {
            using var dlg = new SettingsDialog(_settingsStore, _geminiService, UpdateModelAndCacheHints);
            dlg.ShowDialog(FindForm());
        }
        UpdateModelAndCacheHints();
    }

    private void UpdateModelAndCacheHints()
    {
        var model = _settingsStore.Load().ModelName;

        if (_input is null || _modeCombo.SelectedIndex < 0)
        {
            _modelHashBadge.Text = model;
            return;
        }

        var mode = (AnalysisMode)_modeCombo.SelectedIndex;
        var hash = HistoryRepository.ComputeContentHash(mode, _customPromptInput.InnerTextBox.Text, GetEffectiveInput() ?? _input);
        var cached = _historyRepository.TryFindByHash(hash);

        _modelHashBadge.Text = $"{model} · sha256:{ShortHash(hash)}";

        var sizeSuffix = _previewImage is not null ? $"{_previewImage.Width}×{_previewImage.Height} px · " : string.Empty;
        _metaHashLabel.Text = cached is not null
            ? $"{sizeSuffix}SHA-256 önbellekte mevcut ({cached.CreatedAt.LocalDateTime:dd.MM HH:mm}) — anında açılacak"
            : $"{sizeSuffix}sha256:{ShortHash(hash)} · {PromptTemplates.GetShortDescription(mode)}";

        if (_autoDetectedMode == mode)
            _metaHashLabel.Text += $" · ✨ {LocalizationService.T("AutoDetectedHint")}";
    }

    private string BuildInitialContextTag(AnalysisMode mode)
    {
        var source = GetEffectiveInput()?.SourceLabel ?? _currentSourceLabel;
        var modeName = PromptTemplates.GetDisplayName(mode);
        return string.IsNullOrWhiteSpace(source) ? modeName : $"{source} · {modeName}";
    }

    private string BuildInitialUserBubbleText(AnalysisMode mode, string customPrompt)
    {
        if (!string.IsNullOrWhiteSpace(customPrompt))
            return customPrompt;

        if (_input is not null)
        {
            if (_input.HasImage && _extraImages.Count > 0)
                return LocalizationService.IsEnglish
                    ? $"Compare and analyze these {_extraImages.Count + 1} images together ({PromptTemplates.GetDisplayName(mode)})."
                    : $"Bu {_extraImages.Count + 1} görseli birlikte karşılaştırarak analiz et ({PromptTemplates.GetDisplayName(mode)}).";

            if (_input.HasImage)
                return LocalizationService.IsEnglish
                    ? $"Analyze this captured image ({PromptTemplates.GetDisplayName(mode)})."
                    : $"Bu görseli analiz et ({PromptTemplates.GetDisplayName(mode)}).";

            if (_input.IsPdf)
                return LocalizationService.IsEnglish
                    ? $"Analyze this PDF document ({PromptTemplates.GetDisplayName(mode)})."
                    : $"Bu PDF belgesini analiz et ({PromptTemplates.GetDisplayName(mode)}).";

            var preview = HistoryRepository.BuildInputPreview(_input);
            if (!string.IsNullOrWhiteSpace(preview))
                return preview.Length > 260 ? preview[..260] + "…" : preview;
        }

        return !string.IsNullOrWhiteSpace(_currentInputPreview)
            ? _currentInputPreview
            : PromptTemplates.GetDisplayName(mode);
    }

    private static string FormatAssistantMetaBadge(string modelName, long elapsedMs, bool fromCache, bool cancelledPartial = false)
    {
        if (fromCache)
            return LocalizationService.IsEnglish ? "SHA-256 Cache · 0 ms" : "SHA-256 Önbellek · 0 ms";

        var secUnit = LocalizationService.IsEnglish ? "s" : "sn";
        var duration = $"{elapsedMs / 1000.0:0.0} {secUnit}";
        var suffix = cancelledPartial
            ? (LocalizationService.IsEnglish ? " · Partial" : " · Kısmi")
            : string.Empty;
        return $"{modelName} · {duration}{suffix}";
    }

    private async Task RunAnalysisAsync(bool forceRefresh)
    {
        if (_input is null) return;
        var effectiveInput = GetEffectiveInput()!;

        var mode = (AnalysisMode)Math.Max(0, _modeCombo.SelectedIndex);
        var customPrompt = _customPromptInput.InnerTextBox.Text.Trim();
        var settings = _settingsStore.Load();

        if (!TryApplyPrivacyGuardForAnalysis(settings, ref effectiveInput, ref customPrompt, out var privacyMaskedSummary, out var privacyMaskedCounts))
            return;

        UpdatePrivacyMaskedBadge(privacyMaskedCounts);

        if (!string.IsNullOrWhiteSpace(privacyMaskedSummary))
            _footerStatusLabel.Text = string.Format(LocalizationService.T("PrivacyMaskedStatus"), privacyMaskedSummary);

        var hash = await _historyRepository.ComputeContentHashAsync(mode, customPrompt, effectiveInput);

        if (!forceRefresh)
        {
            var cached = await _historyRepository.TryFindByHashAsync(hash);
            if (cached is not null)
            {
                TableData? parsed = null;
                if (!string.IsNullOrWhiteSpace(cached.RawJsonTable))
                    CsvExportService.TryParseTableJson(cached.RawJsonTable, out parsed, out _);

                var initialPrompt = PromptTemplates.BuildUserPrompt(mode, effectiveInput, customPrompt);
                _conversation = cached.Conversation is { Count: >= 2 }
                    ? [.. cached.Conversation]
                    :
                    [
                        GeminiService.BuildFirstTurn(effectiveInput, initialPrompt),
                        new("model", cached.ResponseText)
                    ];

                DisplayResult(new AnalysisResult
                {
                    Success = true,
                    Mode = mode,
                    ResponseText = cached.ResponseText,
                    ParsedTable = parsed,
                    RawJsonTable = cached.RawJsonTable,
                    FromCache = true,
                    ElapsedMs = 0,
                    ContentHash = hash,
                    Conversation = _conversation
                },
                isStreamingFinalize: false,
                customUserBubbleText: BuildInitialUserBubbleText(mode, customPrompt),
                customContextTag: BuildInitialContextTag(mode),
                customAssistantMeta: $"{(LocalizationService.IsEnglish ? "SHA-256 Cache" : "SHA-256 Önbellek")} · {cached.CreatedAt.LocalDateTime:dd.MM HH:mm}");

                if (_conversation.Count > 2)
                {
                    var followUpMeta = LocalizationService.IsEnglish ? "Saved Follow-up" : "Kayıtlı Takip Yanıtı";
                    for (var i = 2; i + 1 < _conversation.Count; i += 2)
                    {
                        if (_conversation[i].Role == "user" && _conversation[i + 1].Role == "model")
                        {
                            _chatPanel.AddUserMessage(_conversation[i].Text);
                            _chatPanel.AddAssistantMessage(_conversation[i + 1].Text, followUpMeta);
                        }
                    }
                }
                if (!string.IsNullOrWhiteSpace(privacyMaskedSummary))
                    _footerStatusLabel.Text = $"{_footerStatusLabel.Text} · {string.Format(LocalizationService.T("PrivacyMaskedStatus"), privacyMaskedSummary)}";
                return;
            }
        }

        var apiKey = _settingsStore.GetEffectiveApiKey();
        var isTableMode = mode == AnalysisMode.TableAndChartExtractor;

        var initialStatus = isTableMode
            ? (LocalizationService.IsEnglish ? $"Parsing table... ({settings.ModelName})" : $"Tablo ayrıştırılıyor... ({settings.ModelName})")
            : $"{settings.ModelName} {(LocalizationService.IsEnglish ? "analyzing..." : "analiz ediyor...")}";

        SetLoadingState(true, initialStatus);
        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        // Always show user's request bubble immediately upon pressing "Analiz Et"
        SwitchOutputTab(showTable: false);
        _chatPanel.ClearMessages();
        _chatPanel.AddUserMessage(BuildInitialUserBubbleText(mode, customPrompt), BuildInitialContextTag(mode));
        if (!isTableMode)
        {
            _chatPanel.BeginStreamingAssistantMessage($"{settings.ModelName} · {LocalizationService.T("StreamingResponse")}");
        }
        StartStreamFlusher(isTableMode);

        _retryButton.Visible = false;
        _lastFailedFollowUpQuestion = null;
        var cts = _cts;
        try
        {
            var result = await _geminiService.AnalyzeStreamingAsync(
                effectiveInput,
                mode,
                customPrompt,
                apiKey ?? string.Empty,
                settings.ModelName,
                onChunk: EnqueueStreamChunk,
                cancellationToken: cts.Token,
                thinkingLevel: settings.ThinkingLevel,
                onRetryStatus: ReportTransientRetryStatus);

            if (IsDisposed || Disposing)
                return;

            StopAndFlushStream();

            TableData? parsedTable = null;
            if (result.Success && isTableMode)
            {
                string accumulated;
                lock (_streamLock) accumulated = _streamTableBuilder.ToString();
                if (!CsvExportService.TryParseTableJson(accumulated, out parsedTable, out _) || parsedTable is null)
                    CsvExportService.TryParseTableJson(result.ResponseText, out parsedTable, out _);
            }

            var enriched = result with { ParsedTable = parsedTable, ContentHash = hash };
            _conversation = [.. enriched.Conversation];

            // Cache into history.json ONLY when stream completed cleanly and was NOT cancelled/truncated
            var canPersistToCache = enriched.Success &&
                                    enriched.IsStreamComplete &&
                                    !enriched.WasCancelledPartial &&
                                    !cts.IsCancellationRequested;

            if (canPersistToCache)
            {
                _currentHistoryId = Guid.NewGuid().ToString("N")[..12];
                _currentContentHash = hash;
                _currentSourceLabel = effectiveInput.SourceLabel;
                _currentInputPreview = HistoryRepository.BuildInputPreview(effectiveInput);

                await _historyRepository.SaveEntryAsync(new HistoryEntry
                {
                    Id = _currentHistoryId,
                    CreatedAt = DateTimeOffset.Now,
                    ContentHash = hash,
                    Mode = mode,
                    SourceLabel = _currentSourceLabel,
                    InputPreview = _currentInputPreview,
                    CustomPrompt = customPrompt,
                    ResponseText = enriched.ResponseText,
                    RawJsonTable = enriched.RawJsonTable,
                    Conversation = StripInlinePayloads(_conversation)
                });
                if (IsDisposed || Disposing)
                    return;

                _onHistoryChanged?.Invoke();
            }

            DisplayResult(
                enriched,
                isStreamingFinalize: !isTableMode,
                customUserBubbleText: BuildInitialUserBubbleText(mode, customPrompt),
                customContextTag: BuildInitialContextTag(mode));

            if (enriched.WasCancelledPartial || !enriched.IsStreamComplete)
            {
                _progressBar.Complete(LocalizationService.T("StreamingCancelledPartial"), enriched.ElapsedMs);
                _footerStatusLabel.Text = LocalizationService.T("StreamingCancelledPartial");
            }
            else if (!string.IsNullOrWhiteSpace(privacyMaskedSummary))
            {
                _footerStatusLabel.Text = $"{_footerStatusLabel.Text} · {string.Format(LocalizationService.T("PrivacyMaskedStatus"), privacyMaskedSummary)}";
            }
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                StopAndFlushStream();
                SetLoadingState(false);
            }
            if (ReferenceEquals(_cts, cts))
            {
                _cts.Dispose();
                _cts = null;
            }
        }
    }

    private void StartStreamFlusher(bool isTableMode = false)
    {
        lock (_streamLock)
        {
            _streamPendingBuffer.Clear();
            _streamReceivedFirstChunk = false;
            _isStreamingTableMode = isTableMode;
            _streamReceivedBytes = 0;
            _streamTableBuilder.Clear();
        }
        _streamFlushTimer.Start();
    }

    private void EnqueueStreamChunk(string chunk)
    {
        var byteCount = System.Text.Encoding.UTF8.GetByteCount(chunk);
        lock (_streamLock)
        {
            _streamReceivedBytes += byteCount;
            if (_isStreamingTableMode)
                _streamTableBuilder.Append(chunk);
            else
                _streamPendingBuffer.Append(chunk);
        }
    }

    private void FlushPendingStreamBuffer(bool forceWhileHidden = false)
    {
        if (IsDisposed || Disposing) return;
        if (!Visible && !forceWhileHidden) return;

        string delta;
        bool isFirstChunk;
        bool isTable;
        int totalBytes;
        lock (_streamLock)
        {
            isTable = _isStreamingTableMode;
            totalBytes = _streamReceivedBytes;

            if (isTable)
            {
                if (totalBytes <= 0)
                    return;
                delta = string.Empty;
                isFirstChunk = false;
            }
            else
            {
                if (_streamPendingBuffer.Length == 0)
                    return;
                delta = _streamPendingBuffer.ToString();
                _streamPendingBuffer.Clear();
                isFirstChunk = !_streamReceivedFirstChunk;
                _streamReceivedFirstChunk = true;
            }
        }

        if (isTable)
        {
            var tableMsg = LocalizationService.IsEnglish
                ? $"Parsing table... ({totalBytes:N0} bytes received)"
                : $"Tablo ayrıştırılıyor... ({totalBytes:N0} bayt alındı)";
            _progressBar.StatusText = tableMsg;
            _footerStatusLabel.Text = tableMsg;
            return;
        }

        if (isFirstChunk)
        {
            var streamingMsg = LocalizationService.T("StreamingResponse");
            _progressBar.StatusText = streamingMsg;
            _footerStatusLabel.Text = streamingMsg;
        }

        _chatPanel.AppendStreamingDelta(delta);
    }

    private void StopAndFlushStream()
    {
        _streamFlushTimer.Stop();
        FlushPendingStreamBuffer(forceWhileHidden: true);
    }

    private async Task EditTableWithAiAsync()
    {
        if (_currentTable is null || _currentTable.IsEmpty)
            return;

        var instruction = _followUpInput.InnerTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(instruction))
            return;

        var settings = _settingsStore.Load();
        if (!TryApplyPrivacyGuardForFollowUp(settings, ref instruction, out var privacyMaskedSummary, out var privacyMaskedCounts))
            return;

        if (!string.IsNullOrWhiteSpace(privacyMaskedSummary))
        {
            UpdatePrivacyMaskedBadge(privacyMaskedCounts);
            _footerStatusLabel.Text = string.Format(LocalizationService.T("PrivacyMaskedStatus"), privacyMaskedSummary);
        }

        // Commit any active cell edit before sending to Gemini
        _tableGrid.EndEdit();
        SyncTableDataFromGrid(updateFooter: false);

        var apiKey = _settingsStore.GetEffectiveApiKey();

        SetLoadingState(true, "Tablo yapay zeka ile güncelleniyor...");
        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        var cts = _cts;
        try
        {
            var result = await _geminiService.EditTableAsync(
                _currentTable!,
                instruction,
                apiKey ?? string.Empty,
                settings.ModelName,
                cts.Token,
                thinkingLevel: settings.ThinkingLevel);

            if (IsDisposed || Disposing)
                return;

            if (!result.Success)
            {
                _progressBar.Fail("Tablo Düzenleme Hatası");
                _footerStatusLabel.Text = result.ErrorMessage ?? "Tablo güncellenemedi.";
                return;
            }

            if (!CsvExportService.TryParseTableJson(result.ResponseText, out var updatedTable, out var parseError) ||
                updatedTable is null || updatedTable.IsEmpty)
            {
                _progressBar.Fail("JSON Ayrıştırma Hatası");
                _footerStatusLabel.Text = parseError ?? "Güncellenen tablo JSON formatı okunamadı.";
                return;
            }

            _currentTable = updatedTable;
            BindTableToGrid(_currentTable);
            SwitchOutputTab(showTable: true);
            var tableStatus = $"Tablo AI ile güncellendi · {result.ElapsedMs / 1000.0:0.0} sn";
            if (!string.IsNullOrWhiteSpace(privacyMaskedSummary))
                tableStatus = $"{tableStatus} · {string.Format(LocalizationService.T("PrivacyMaskedStatus"), privacyMaskedSummary)}";
            RefreshTableIndicators(tableStatus);

            var activeModel = string.IsNullOrWhiteSpace(result.UsedModel) ? settings.ModelName : result.UsedModel;
            _progressBar.Complete($"Tablo Güncellendi ({activeModel})", result.ElapsedMs);
            _followUpInput.InnerTextBox.Clear();

            // Persist updated table JSON into history.json asynchronously
            await PersistCurrentTableToHistoryAsync(result.ResponseText, instruction);
        }
        finally
        {
            if (!IsDisposed && !Disposing)
                SetLoadingState(false);
            if (ReferenceEquals(_cts, cts))
            {
                _cts.Dispose();
                _cts = null;
            }
        }
    }

    private async Task PersistCurrentTableToHistoryAsync(string? rawTableJson = null, string? editNote = null)
    {
        if (_currentTable is null || _currentTable.IsEmpty) return;

        var json = rawTableJson ?? JsonSerializer.Serialize(
            new { headers = _currentTable.Headers, rows = _currentTable.Rows },
            RelaxedJsonOptions);

        var hash = string.IsNullOrWhiteSpace(_currentContentHash)
            ? Guid.NewGuid().ToString("N")
            : _currentContentHash;

        await _historyRepository.SaveEntryAsync(new HistoryEntry
        {
            Id = string.IsNullOrWhiteSpace(_currentHistoryId) ? Guid.NewGuid().ToString("N")[..12] : _currentHistoryId,
            CreatedAt = DateTimeOffset.Now,
            ContentHash = hash,
            Mode = AnalysisMode.TableAndChartExtractor,
            SourceLabel = string.IsNullOrWhiteSpace(_currentSourceLabel) ? (_input?.SourceLabel ?? "Düzenlenmiş Tablo") : _currentSourceLabel,
            InputPreview = string.IsNullOrWhiteSpace(_currentInputPreview) ? (_input is not null ? HistoryRepository.BuildInputPreview(_input) : "Tablo") : _currentInputPreview,
            CustomPrompt = editNote ?? _customPromptInput.InnerTextBox.Text.Trim(),
            ResponseText = json,
            RawJsonTable = json,
            Conversation = StripInlinePayloads(_conversation)
        });
        _onHistoryChanged?.Invoke();
    }

    private static List<ConversationTurn> StripInlinePayloads(IReadOnlyList<ConversationTurn> turns) =>
        [.. turns.Select(t => new ConversationTurn(t.Role, t.Text))];

    private void UpdatePrivacyMaskedBadge(IReadOnlyDictionary<PrivacyCategory, int>? categoryCounts)
    {
        _lastMaskedCategoryCounts = categoryCounts is { Count: > 0 }
            ? new Dictionary<PrivacyCategory, int>(categoryCounts)
            : null;

        if (_lastMaskedCategoryCounts is null)
        {
            _privacyMaskedBadge.Visible = false;
            _privacyMaskedBadge.Text = string.Empty;
            _toolTip.SetToolTip(_privacyMaskedBadge, string.Empty);
            return;
        }

        var totalCount = 0;
        var categories = new List<string>(_lastMaskedCategoryCounts.Count);
        foreach (PrivacyCategory cat in Enum.GetValues<PrivacyCategory>())
        {
            if (_lastMaskedCategoryCounts.TryGetValue(cat, out var count) && count > 0)
            {
                totalCount += count;
                categories.Add(PrivacyGuardService.GetCategoryDisplayName(cat));
            }
        }

        if (totalCount == 0 || categories.Count == 0)
        {
            _privacyMaskedBadge.Visible = false;
            _privacyMaskedBadge.Text = string.Empty;
            _toolTip.SetToolTip(_privacyMaskedBadge, string.Empty);
            return;
        }

        var categoryList = string.Join(", ", categories);
        var badgeText = totalCount == 1
            ? string.Format(LocalizationService.T("PrivacyMaskedBadgeSingle"), categoryList)
            : string.Format(LocalizationService.T("PrivacyMaskedBadgePlural"), totalCount, categoryList);

        _privacyMaskedBadge.Text = badgeText;
        _privacyMaskedBadge.Visible = true;
        _toolTip.SetToolTip(_privacyMaskedBadge, badgeText);
    }

    private bool TryApplyPrivacyGuardForAnalysis(
        AppSettings settings,
        ref AnalysisInput effectiveInput,
        ref string customPrompt,
        out string? maskedSummary,
        out IReadOnlyDictionary<PrivacyCategory, int>? maskedCounts)
    {
        maskedSummary = null;
        maskedCounts = null;
        if (!settings.EnablePrivacyGuard)
            return true;

        var textScan = PrivacyGuardService.ScanText(effectiveInput.TextContent, settings);
        var promptScan = PrivacyGuardService.ScanText(customPrompt, settings);
        if (!textScan.HasFindings && !promptScan.HasFindings)
            return true;

        var combinedCounts = new Dictionary<PrivacyCategory, int>();
        foreach (var kv in textScan.CategoryCounts)
        {
            combinedCounts.TryGetValue(kv.Key, out var cur);
            combinedCounts[kv.Key] = cur + kv.Value;
        }
        foreach (var kv in promptScan.CategoryCounts)
        {
            combinedCounts.TryGetValue(kv.Key, out var cur);
            combinedCounts[kv.Key] = cur + kv.Value;
        }

        var summary = PrivacyGuardService.FormatSummary(combinedCounts);
        var shouldMask = settings.AutoMaskBeforeSend;
        if (!shouldMask)
        {
            var action = AppNoticeDialog.ShowPrivacyConfirm(
                FindForm(),
                LocalizationService.T("PrivacyConfirmTitle"),
                string.Format(LocalizationService.T("PrivacyConfirmBody"), summary));

            if (action == PrivacyNoticeAction.Cancel)
                return false;

            shouldMask = action == PrivacyNoticeAction.MaskAndSend;
        }

        if (!shouldMask)
            return true;

        if (textScan.HasFindings && effectiveInput.TextContent is not null)
        {
            var maskedText = PrivacyGuardService.MaskText(effectiveInput.TextContent, settings, out _);
            if (_input is not null)
                _input = _input with { TextContent = maskedText };
            effectiveInput = GetEffectiveInput() ?? (effectiveInput with { TextContent = maskedText });

            _isPopulatingSourceEditor = true;
            try
            {
                _sourceTextEditor.Text = maskedText;
            }
            finally
            {
                _isPopulatingSourceEditor = false;
            }
            _sourceCharCountLabel.Text = $"{_sourceTextEditor.TextLength:N0} {LocalizationService.T("CharCountSuffix")}";
            UpdateModelAndCacheHints();
        }

        if (promptScan.HasFindings && !string.IsNullOrEmpty(customPrompt))
        {
            customPrompt = PrivacyGuardService.MaskText(customPrompt, settings, out _);
            _customPromptInput.InnerTextBox.Text = customPrompt;
        }

        maskedSummary = summary;
        maskedCounts = combinedCounts;
        return true;
    }

    private bool TryApplyPrivacyGuardForFollowUp(
        AppSettings settings,
        ref string question,
        out string? maskedSummary,
        out IReadOnlyDictionary<PrivacyCategory, int>? maskedCounts)
    {
        maskedSummary = null;
        maskedCounts = null;
        if (!settings.EnablePrivacyGuard)
            return true;

        var scan = PrivacyGuardService.ScanText(question, settings);
        if (!scan.HasFindings)
            return true;

        var summary = PrivacyGuardService.FormatSummary(scan);
        var shouldMask = settings.AutoMaskBeforeSend;
        if (!shouldMask)
        {
            var action = AppNoticeDialog.ShowPrivacyConfirm(
                FindForm(),
                LocalizationService.T("PrivacyConfirmTitle"),
                string.Format(LocalizationService.T("PrivacyConfirmBody"), summary));

            if (action == PrivacyNoticeAction.Cancel)
                return false;

            shouldMask = action == PrivacyNoticeAction.MaskAndSend;
        }

        if (!shouldMask)
            return true;

        question = PrivacyGuardService.MaskText(question, settings, out _);
        maskedSummary = summary;
        maskedCounts = scan.CategoryCounts;
        return true;
    }

    private async Task SendFollowUpAsync()
    {
        var question = _followUpInput.InnerTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(question) || _conversation.Count == 0)
            return;

        var settings = _settingsStore.Load();
        if (!TryApplyPrivacyGuardForFollowUp(settings, ref question, out var privacyMaskedSummary, out var privacyMaskedCounts))
            return;

        UpdatePrivacyMaskedBadge(privacyMaskedCounts);

        if (!string.IsNullOrWhiteSpace(privacyMaskedSummary))
            _footerStatusLabel.Text = string.Format(LocalizationService.T("PrivacyMaskedStatus"), privacyMaskedSummary);

        var apiKey = _settingsStore.GetEffectiveApiKey();
        var mode = (AnalysisMode)Math.Max(0, _modeCombo.SelectedIndex);

        _followUpInput.InnerTextBox.Clear();
        SetLoadingState(true, LocalizationService.IsEnglish ? "Streaming follow-up..." : "Takip sorusu yanıtlanıyor...");
        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        SwitchOutputTab(showTable: false);
        _chatPanel.AddUserMessage(question);
        _chatPanel.BeginStreamingAssistantMessage($"{settings.ModelName} · {LocalizationService.T("StreamingResponse")}");
        StartStreamFlusher();

        _retryButton.Visible = false;
        _lastFailedFollowUpQuestion = null;
        var cts = _cts;
        try
        {
            var result = await _geminiService.AskFollowUpStreamingAsync(
                _conversation,
                question,
                mode,
                apiKey ?? string.Empty,
                settings.ModelName,
                onChunk: EnqueueStreamChunk,
                cancellationToken: cts.Token,
                thinkingLevel: settings.ThinkingLevel,
                onRetryStatus: ReportTransientRetryStatus);

            if (IsDisposed || Disposing)
                return;

            StopAndFlushStream();

            if (result.Success)
            {
                _conversation = [.. result.Conversation];
                var activeModel = string.IsNullOrWhiteSpace(result.UsedModel) ? settings.ModelName : result.UsedModel;
                var metaText = FormatAssistantMetaBadge(activeModel, result.ElapsedMs, fromCache: false, cancelledPartial: result.WasCancelledPartial);
                _chatPanel.FinalizeStreamingAssistantMessage(result.ResponseText, metaText, isError: false);

                if (!result.WasCancelledPartial && result.IsStreamComplete && !cts.IsCancellationRequested && !string.IsNullOrWhiteSpace(_currentContentHash))
                {
                    await _historyRepository.SaveEntryAsync(new HistoryEntry
                    {
                        Id = string.IsNullOrWhiteSpace(_currentHistoryId) ? Guid.NewGuid().ToString("N")[..12] : _currentHistoryId,
                        CreatedAt = DateTimeOffset.Now,
                        ContentHash = _currentContentHash,
                        Mode = mode,
                        SourceLabel = string.IsNullOrWhiteSpace(_currentSourceLabel) ? (_input?.SourceLabel ?? "Analiz") : _currentSourceLabel,
                        InputPreview = string.IsNullOrWhiteSpace(_currentInputPreview) ? (_input is not null ? HistoryRepository.BuildInputPreview(_input) : string.Empty) : _currentInputPreview,
                        CustomPrompt = _customPromptInput.InnerTextBox.Text.Trim(),
                        ResponseText = _conversation.Count >= 2 ? _conversation[1].Text : result.ResponseText,
                        RawJsonTable = _currentTable is { IsEmpty: false }
                            ? JsonSerializer.Serialize(new { headers = _currentTable.Headers, rows = _currentTable.Rows }, RelaxedJsonOptions)
                            : null,
                        Conversation = StripInlinePayloads(_conversation)
                    });
                    if (IsDisposed || Disposing)
                        return;

                    _onHistoryChanged?.Invoke();
                }

                var doneText = result.WasCancelledPartial
                    ? LocalizationService.T("StreamingCancelledPartial")
                    : (LocalizationService.IsEnglish ? "Follow-up Complete" : "Takip Yanıtı Tamamlandı");
                _progressBar.Complete(doneText, result.ElapsedMs);
                var statusText = result.WasCancelledPartial
                    ? doneText
                    : $"{doneText} · {result.ElapsedMs / 1000.0:0.0} {(LocalizationService.IsEnglish ? "s" : "sn")}";
                if (!string.IsNullOrWhiteSpace(privacyMaskedSummary))
                    statusText = $"{statusText} · {string.Format(LocalizationService.T("PrivacyMaskedStatus"), privacyMaskedSummary)}";
                _footerStatusLabel.Text = statusText;
                UpdateTabMetadata(TabStatusIndicator.Completed);
            }
            else
            {
                var errMeta = LocalizationService.IsEnglish ? "Follow-up Error" : "Takip Sorusu Hatası";
                var errText = result.ErrorMessage ?? (LocalizationService.IsEnglish ? "Could not send follow-up." : "Takip sorusu gönderilemedi.");
                _chatPanel.FinalizeStreamingAssistantMessage(errText, errMeta, isError: true);
                _progressBar.Fail(errMeta);
                _footerStatusLabel.Text = errText;
                _lastFailedFollowUpQuestion = question;
                _retryButton.Text = LocalizationService.T("RetryBtn");
                _retryButton.SizeToContent(116, 22);
                _retryButton.Visible = true;
                UpdateTabMetadata(TabStatusIndicator.Error);
            }
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                StopAndFlushStream();
                SetLoadingState(false);
            }
            if (ReferenceEquals(_cts, cts))
            {
                _cts.Dispose();
                _cts = null;
            }
        }
    }

    private void DisplayResult(
        AnalysisResult result,
        bool isStreamingFinalize = false,
        string? customUserBubbleText = null,
        string? customContextTag = null,
        string? customAssistantMeta = null)
    {
        var configuredModel = _settingsStore.Load().ModelName;
        var activeModel = string.IsNullOrWhiteSpace(result.UsedModel) ? configuredModel : result.UsedModel;

        if (!result.Success)
        {
            _hasCompletedOutput = false;
            _currentTable = null;
            _tableViewTabBtn.Visible = false;
            _progressBar.Fail(result.HttpStatusCode == 429 ? "HTTP 429 Kota Sınırı" : "Analiz Başarısız");
            _cardTitleLabel.Text = LocalizationService.IsEnglish ? "Analysis Failed" : "Analiz Tamamlanamadı";
            _cardSubtitleLabel.Text = LocalizationService.IsEnglish
                ? "Review the error details and verify your API key or network connection in Settings."
                : "Hata detayını inceleyip Ayarlar penceresinden API anahtarınızı veya bağlantınızı kontrol edin.";
            _cardMetricBadge.Text = result.HttpStatusCode is > 0 ? $"HTTP {result.HttpStatusCode}" : (LocalizationService.IsEnglish ? "Error" : "Hata");
            _cardMetricBadge.Variant = StitchBadgeVariant.Error;

            var errorMd = $"### {(LocalizationService.IsEnglish ? "Analysis Error" : "Analiz Hatası")}\n\n{result.ErrorMessage ?? (LocalizationService.IsEnglish ? "An unknown error occurred." : "Bilinmeyen bir hata oluştu.")}";
            var errorMeta = result.HttpStatusCode is > 0 ? $"{activeModel} · HTTP {result.HttpStatusCode}" : activeModel;

            if (isStreamingFinalize)
            {
                _chatPanel.FinalizeStreamingAssistantMessage(errorMd, errorMeta, isError: true);
            }
            else
            {
                _chatPanel.ClearMessages();
                _chatPanel.AddUserMessage(
                    customUserBubbleText ?? BuildInitialUserBubbleText(result.Mode, _customPromptInput.InnerTextBox.Text.Trim()),
                    customContextTag ?? BuildInitialContextTag(result.Mode));
                _chatPanel.AddAssistantMessage(errorMd, errorMeta, isError: true);
            }

            SwitchOutputTab(showTable: false);

            _copyAllButton.Enabled = true;
            _copyCodeButton.Visible = false;
            _exportCsvButton.Visible = false;
            _exportCsvOnlyButton.Visible = false;
            _saveTextFileButton.Visible = false;
            _footerStatusLabel.Text = LocalizationService.IsEnglish ? "Analysis finished with an error" : "İşlem hata ile sonlandı";
            _lastFailedFollowUpQuestion = null;
            _retryButton.Text = LocalizationService.T("RetryBtn");
            _retryButton.SizeToContent(116, 22);
            _retryButton.Visible = _input is not null;
            UpdateTabMetadata(TabStatusIndicator.Error);
            return;
        }

        _hasCompletedOutput = true;
        _hasTableEdits = false;
        UpdateTabMetadata(TabStatusIndicator.Completed);

        var resolvedTable = result.ParsedTable;
        if (resolvedTable is null && result.Mode == AnalysisMode.TableAndChartExtractor)
            CsvExportService.TryParseTableJson(result.ResponseText, out resolvedTable, out _);

        _currentTable = resolvedTable;
        _detectedCodeBlock = CsvExportService.ExtractFirstCodeBlock(result.ResponseText);

        var usedFallback = !string.IsNullOrWhiteSpace(result.UsedModel) &&
                           !result.UsedModel.Equals(configuredModel, StringComparison.OrdinalIgnoreCase);

        _modelHashBadge.Text = $"{activeModel} · sha256:{ShortHash(result.ContentHash)}";
        var assistantMeta = customAssistantMeta ?? FormatAssistantMetaBadge(activeModel, result.ElapsedMs, result.FromCache, result.WasCancelledPartial);
        var hasValidTable = result.Mode == AnalysisMode.TableAndChartExtractor && _currentTable is { IsEmpty: false };
        _tableViewTabBtn.Visible = hasValidTable;

        if (hasValidTable && _currentTable is not null)
        {
            var tableReadyText = FormatTableReadyText(_currentTable);
            _progressBar.Complete(tableReadyText, result.ElapsedMs, result.FromCache);
            _footerStatusLabel.Text = tableReadyText;

            _originalTable = CloneTable(_currentTable);
            BindTableToGrid(_currentTable);
            _cardTitleLabel.Text = $"{PromptTemplates.GetDisplayName(result.Mode)} (Excel .xlsx / CSV)";
            _cardSubtitleLabel.Text = $"{_currentTable.Headers.Count} sütun ve {_currentTable.Rows.Count} satır — manuel veya AI ile düzenlenebilir, Excel (.xlsx) / CSV aktarımına hazır.";
            _cardMetricBadge.Text = $"{_currentTable.Rows.Count} Satır · {_currentTable.Headers.Count} Sütun";
            _cardMetricBadge.Variant = StitchBadgeVariant.Success;

            var summaryMd = BuildTableSummaryMarkdown(_currentTable);
            _chatPanel.ClearMessages();
            _chatPanel.AddUserMessage(
                customUserBubbleText ?? BuildInitialUserBubbleText(result.Mode, _customPromptInput.InnerTextBox.Text.Trim()),
                customContextTag ?? BuildInitialContextTag(result.Mode));
            _chatPanel.AddAssistantMessage(summaryMd, assistantMeta);

            _exportCsvButton.Visible = true;
            _exportCsvOnlyButton.Visible = true;
            _copyAllButton.Variant = StitchButtonVariant.Secondary;
            SwitchOutputTab(showTable: true);
        }
        else
        {
            _progressBar.Complete(
                result.FromCache
                    ? (LocalizationService.IsEnglish ? "Loaded from SHA-256 Cache" : "SHA-256 Önbellekten Getirildi")
                    : usedFallback ? $"Analiz Tamamlandı (Yedek: {activeModel})" : (LocalizationService.IsEnglish ? "Analysis Complete" : "Analiz Tamamlandı"),
                result.ElapsedMs,
                result.FromCache);

            _cardTitleLabel.Text = $"{PromptTemplates.GetDisplayName(result.Mode)} · {LocalizationService.T("ChatAssistantName")}";
            _cardSubtitleLabel.Text = _input is not null
                ? $"{_input.SourceLabel} {(LocalizationService.IsEnglish ? "analyzed." : "içeriği analiz edildi.")}"
                : (LocalizationService.IsEnglish ? "History record loaded." : "Geçmiş kaydı yüklendi.");
            _cardMetricBadge.Text = result.Mode == AnalysisMode.ErrorAndCodeDebugger
                ? (LocalizationService.IsEnglish ? "Root Cause Solved" : "Kök Neden Çözüldü")
                : (LocalizationService.IsEnglish ? "Analysis Ready" : "Analiz Hazır");
            _cardMetricBadge.Variant = result.Mode == AnalysisMode.ErrorAndCodeDebugger
                ? StitchBadgeVariant.Primary
                : StitchBadgeVariant.Success;

            if (isStreamingFinalize)
            {
                _chatPanel.FinalizeStreamingAssistantMessage(result.ResponseText, assistantMeta, isError: false);
            }
            else
            {
                _chatPanel.ClearMessages();
                _chatPanel.AddUserMessage(
                    customUserBubbleText ?? BuildInitialUserBubbleText(result.Mode, _customPromptInput.InnerTextBox.Text.Trim()),
                    customContextTag ?? BuildInitialContextTag(result.Mode));
                _chatPanel.AddAssistantMessage(result.ResponseText, assistantMeta);
            }

            _exportCsvButton.Visible = false;
            _exportCsvOnlyButton.Visible = false;
            _copyAllButton.Variant = string.IsNullOrWhiteSpace(_detectedCodeBlock)
                ? StitchButtonVariant.Primary
                : StitchButtonVariant.Secondary;
            SwitchOutputTab(showTable: false);
        }

        _copyAllButton.Enabled = true;
        _copyCodeButton.Visible = !string.IsNullOrWhiteSpace(_detectedCodeBlock);
        if (_copyCodeButton.Visible)
        {
            _copyCodeButton.Variant = StitchButtonVariant.Secondary;
            _copyCodeButton.Text = LocalizationService.T("CopyCodeBtn");
            _copyCodeButton.SizeToContent(160, 22);
        }

        _refreshButton.Visible = _input is not null;
        _followUpInput.InnerTextBox.Enabled = true;
        _followUpInput.ApplyThemeColors();
        _followUpSendButton.Enabled = true;
        _voiceMicBtn.Enabled = !_voiceBusy;
        UpdatePromptBarForActiveView();
        _footerStatusLabel.Text = _currentTable is { IsEmpty: false }
            ? FormatTableReadyText(_currentTable)
            : result.FromCache
            ? (LocalizationService.IsEnglish ? "Loaded from history.json cache" : "history.json önbelleğinden getirildi")
            : (LocalizationService.IsEnglish ? "Saved to history.json" : "history.json içine kaydedildi");
    }

    private void BindTableToGrid(TableData table)
    {
        _isBindingGrid = true;
        _tableGrid.SuspendLayout();
        try
        {
            _tableGrid.Columns.Clear();
            _tableGrid.Rows.Clear();

            var colCount = table.Headers.Count;
            var preferredWidths = new int[colCount];
            var totalPreferred = 0;

            for (var c = 0; c < colCount; c++)
            {
                var maxChars = LongestLineLen(table.Headers[c]);
                foreach (var row in table.Rows)
                {
                    if (c < row.Count)
                        maxChars = Math.Max(maxChars, LongestLineLen(row[c]));
                }

                // Minimum 150px per column, expandable up to 300px for readable multi-line cells
                preferredWidths[c] = Math.Clamp(maxChars * 8 + 32, 150, 300);
                totalPreferred += preferredWidths[c];
            }

            var viewportW = Math.Max(400, _tableGrid.ClientSize.Width - 22);
            var stretchBonus = (colCount > 0 && totalPreferred < viewportW)
                ? (viewportW - totalPreferred) / colCount
                : 0;

            for (var i = 0; i < colCount; i++)
            {
                var col = new DataGridViewTextBoxColumn
                {
                    Name = $"col_{i}",
                    HeaderText = table.Headers[i],
                    MinimumWidth = 150,
                    Width = preferredWidths[i] + stretchBonus,
                    SortMode = DataGridViewColumnSortMode.NotSortable
                };
                col.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                _tableGrid.Columns.Add(col);
            }

            foreach (var row in table.Rows)
            {
                var formatted = new object[row.Count];
                for (var c = 0; c < row.Count; c++)
                    formatted[c] = (row[c] ?? string.Empty).Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
                _tableGrid.Rows.Add(formatted);
            }

            UiTheme.StyleDataGridView(_tableGrid, multiLineTable: true);
            _tableGrid.AutoResizeRows(DataGridViewAutoSizeRowsMode.AllCells);
        }
        finally
        {
            _isBindingGrid = false;
            _tableGrid.ResumeLayout();
            UiTheme.ApplyScrollbarTheme(_tableGrid);
        }
    }

    private static int LongestLineLen(string? text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var max = 0;
        foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
            if (line.Length > max) max = line.Length;
        return max;
    }

    private void CopyResultToClipboard()
    {
        if (_showingTableTab && _currentTable is { IsEmpty: false })
        {
            _tableGrid.EndEdit();
            SyncTableDataFromGrid(updateFooter: false);
        }

        var text = _showingTableTab && _currentTable is { IsEmpty: false }
            ? CsvExportService.ToTsvString(_currentTable)
            : _chatPanel.GetLatestAssistantPlainText();

        if (!ClipboardService.TrySetText(text)) return;

        _footerStatusLabel.Text = LocalizationService.T("CopiedToastBadge");
        ShowCopiedToastBadge();
    }

    private void CopyCodeToClipboard()
    {
        if (string.IsNullOrWhiteSpace(_detectedCodeBlock) || !ClipboardService.TrySetText(_detectedCodeBlock))
            return;

        _footerStatusLabel.Text = LocalizationService.T("CopiedToastBadge");
        ShowCopiedToastBadge();
    }

    private void ShowCopiedToastBadge()
    {
        _copiedToastBadge.Text = LocalizationService.T("CopiedToastBadge");
        _copiedToastBadge.Visible = true;
        _copiedToastTimer.Stop();
        _copiedToastTimer.Start();
    }

    private async Task SaveTextOutputToFileAsync()
    {
        var rawMd = _chatPanel.GetLatestAssistantRawMarkdown();
        var cleanTxt = _chatPanel.GetLatestAssistantPlainText();
        if (string.IsNullOrWhiteSpace(rawMd) && string.IsNullOrWhiteSpace(cleanTxt))
            return;

        using var dialog = new SaveFileDialog
        {
            Title = LocalizationService.T("SaveTextFileBtn"),
            Filter = "Markdown (*.md)|*.md|Metin Dosyası (*.txt)|*.txt",
            DefaultExt = "md",
            FileName = $"Analiz_Ciktisi_{DateTime.Now:yyyyMMdd_HHmmss}.md"
        };

        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        var isTxt = dialog.FilterIndex == 2 ||
                    Path.GetExtension(dialog.FileName).Equals(".txt", StringComparison.OrdinalIgnoreCase);

        _saveTextFileButton.Enabled = false;
        try
        {
            var content = isTxt ? cleanTxt : rawMd;
            await File.WriteAllTextAsync(dialog.FileName, content, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            _settingsStore.RecordRecentExport(dialog.FileName, Path.GetExtension(dialog.FileName).TrimStart('.'));
            _footerStatusLabel.Text = LocalizationService.IsEnglish
                ? $"Saved: {Path.GetFileName(dialog.FileName)}"
                : $"Kaydedildi: {Path.GetFileName(dialog.FileName)}";
        }
        catch (Exception ex)
        {
            _footerStatusLabel.Text = ex.Message;
            AppNoticeDialog.ShowNotice(FindForm(), LocalizationService.T("SaveTextFileBtn"), ex.Message, AppNoticeKind.Error);
        }
        finally
        {
            if (!IsDisposed)
                _saveTextFileButton.Enabled = true;
        }
    }

    private async Task ExportTableToExcelOrCsvAsync(bool preferCsv = false)
    {
        _tableGrid.EndEdit();
        SyncTableDataFromGrid(updateFooter: false);

        if (_currentTable is null || _currentTable.IsEmpty) return;

        using var dialog = new SaveFileDialog
        {
            Title = preferCsv
                ? (LocalizationService.IsEnglish ? "Save as CSV (.csv)" : "CSV Dosyası Olarak Kaydet (.csv)")
                : (LocalizationService.IsEnglish ? "Save as Excel Workbook (.xlsx)" : "Excel Çalışma Kitabı (.xlsx) veya CSV Kaydet"),
            Filter = preferCsv
                ? "CSV Dosyası (*.csv)|*.csv|Excel Çalışma Kitabı (*.xlsx)|*.xlsx"
                : "Excel Çalışma Kitabı (*.xlsx)|*.xlsx|CSV Dosyası (*.csv)|*.csv",
            DefaultExt = preferCsv ? "csv" : "xlsx",
            FileName = $"Tablo_Analizi_{DateTime.Now:yyyyMMdd_HHmmss}.{(preferCsv ? "csv" : "xlsx")}"
        };

        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        var isCsv = Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase) ||
                    (preferCsv && dialog.FilterIndex == 1) ||
                    (!preferCsv && dialog.FilterIndex == 2);

        _exportCsvButton.Enabled = false;
        _exportCsvOnlyButton.Enabled = false;
        _footerStatusLabel.Text = isCsv ? "CSV kaydediliyor..." : "Excel (.xlsx) oluşturuluyor ve doğrulanıyor...";

        try
        {
            var tableSnapshot = CloneTable(_currentTable);
            var targetFile = dialog.FileName;

            if (isCsv)
            {
                var delimiter = _settingsStore.Load().CsvDelimiter;
                await Task.Run(() => CsvExportService.SaveToUtf8BomCsv(tableSnapshot, targetFile, delimiter));
                _settingsStore.RecordRecentExport(targetFile, "csv");
                _footerStatusLabel.Text = $"CSV kaydedildi (UTF-8 BOM): {Path.GetFileName(targetFile)}";
            }
            else
            {
                await XlsxExportService.SaveToXlsxAsync(tableSnapshot, targetFile);
                _settingsStore.RecordRecentExport(targetFile, "xlsx");
                _footerStatusLabel.Text = $"Excel kaydedildi (.xlsx): {Path.GetFileName(targetFile)}";
            }

            var openNow = AppNoticeDialog.ShowConfirm(
                FindForm(),
                LocalizationService.T("ExportSuccessTitle"),
                isCsv ? LocalizationService.T("ExportOpenCsvConfirm") : LocalizationService.T("ExportOpenXlsxConfirm"),
                AppNoticeKind.Info);

            if (openNow)
                Process.Start(new ProcessStartInfo(targetFile) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _footerStatusLabel.Text = $"Dışa aktarma hatası: {ex.Message}";
            AppNoticeDialog.ShowNotice(
                FindForm(),
                LocalizationService.T("ExportErrorTitle"),
                string.Format(LocalizationService.T("ExportErrorBody"), ex.Message),
                AppNoticeKind.Error);
        }
        finally
        {
            if (!IsDisposed)
            {
                _exportCsvButton.Enabled = true;
                _exportCsvOnlyButton.Enabled = true;
            }
        }
    }

    private void ReportTransientRetryStatus(string statusText)
    {
        if (IsDisposed || Disposing)
            return;

        if (InvokeRequired)
        {
            BeginInvoke(() => ReportTransientRetryStatus(statusText));
            return;
        }

        _footerStatusLabel.Text = statusText;
    }

    private async Task RetryLastFailedRequestAsync()
    {
        if (IsDisposed || Disposing || _cts is not null)
            return;

        _retryButton.Visible = false;
        if (!string.IsNullOrWhiteSpace(_lastFailedFollowUpQuestion))
        {
            var q = _lastFailedFollowUpQuestion;
            _lastFailedFollowUpQuestion = null;
            _followUpInput.InnerTextBox.Text = q;
            await SendFollowUpAsync();
            return;
        }

        await RunAnalysisAsync(forceRefresh: true);
    }

    private void SetLoadingState(bool loading, string? message = null)
    {
        _analyzeButton.Enabled = !loading && _input is not null;
        _cropButton.Enabled = !loading && _input is { HasImage: true };
        _ocrButton.Enabled = !loading && !_ocrBusy && _input is { HasImage: true };
        _addImageButton.Enabled = !loading && _input is { HasImage: true };
        _basketStrip.Enabled = !loading;
        _followUpSendButton.Enabled = !loading && _conversation.Count > 0;
        _voiceMicBtn.Enabled = !loading && !_voiceBusy && _conversation.Count > 0;
        _aiEditTableButton.Enabled = !loading && _showingTableTab && _currentTable is { IsEmpty: false };
        if (loading)
        {
            _progressBar.Start(message ?? "Analiz ediliyor...");
            UpdateTabMetadata(TabStatusIndicator.Streaming);
        }
    }

    private void ApplyLocalization()
    {
        _textViewTabBtn.Text = LocalizationService.T("TabCodeText");
        _textViewTabBtn.SizeToContent(132, 20);
        _tableViewTabBtn.Text = LocalizationService.T("TabTableCsv");
        _tableViewTabBtn.SizeToContent(146, 20);

        _cropButton.Text = LocalizationService.T("CropBtn");
        _cropButton.SizeToContent(82, 20);
        _ocrButton.Text = LocalizationService.T("OcrBtn");
        _ocrButton.SizeToContent(116, 18);
        _toolTip.SetToolTip(_ocrButton, LocalizationService.T("OcrTooltip"));
        _copyEditedTextBtn.Text = LocalizationService.T("OcrCopyEditedBtn");
        _copyEditedTextBtn.SizeToContent(206, 18);
        if (_showingOcrInEditor && _ocrBannerBadge.Variant == StitchBadgeVariant.Success)
            _ocrBannerBadge.Text = LocalizationService.T("OcrBannerBadge");
        _addImageButton.Text = LocalizationService.T("AddImageBtn");
        _addImageButton.SizeToContent(78, 18);
        _basketStrip.Invalidate();
        if (_input is { HasImage: true })
            RefreshBasketUi();
        SyncSourceEditorToggleButtonText();
        _sourceEditorTitleLabel.Text = LocalizationService.T("SourceTextEditorTitle");
        if (_input is { HasImage: false, IsPdf: false })
            _sourceCharCountLabel.Text = $"{_sourceTextEditor.TextLength:N0} {LocalizationService.T("CharCountSuffix")}";
        _analyzeButton.Text = LocalizationService.T("AnalyzeBtn");
        _analyzeButton.SizeToContent(94, 24);
        _cancelButton.Text = LocalizationService.T("CancelBtn");
        _cancelButton.SizeToContent(68, 20);
        _customPromptInput.InnerTextBox.PlaceholderText = LocalizationService.T("CustomPromptPlaceholder");

        var prevIndex = _modeCombo.SelectedIndex;
        _modeCombo.BeginUpdate();
        _modeCombo.Items.Clear();
        foreach (AnalysisMode mode in Enum.GetValues<AnalysisMode>())
            _modeCombo.Items.Add(PromptTemplates.GetDisplayName(mode));
        if (prevIndex >= 0 && prevIndex < _modeCombo.Items.Count)
            _modeCombo.SelectedIndex = prevIndex;
        _modeCombo.EndUpdate();

        _aiEditTableButton.Text = LocalizationService.T("UpdateTableAiBtn");
        _aiEditTableButton.SizeToContent(148, 24);
        _followUpSendButton.Text = LocalizationService.T("ChatSendBtn");
        _followUpSendButton.SizeToContent(88, 24);
        _toolTip.SetToolTip(_voiceMicBtn, _voiceService.IsRecording
            ? LocalizationService.T("VoiceStopTooltip")
            : LocalizationService.T("VoiceMicTooltip"));
        _refreshButton.Text = LocalizationService.T("ReanalyzeBtn");
        _refreshButton.SizeToContent(116, 22);
        _copyAllButton.Text = LocalizationService.T("CopyAllBtn");
        _copyAllButton.SizeToContent(124, 22);
        _copiedToastBadge.Text = LocalizationService.T("CopiedToastBadge");
        if (_lastMaskedCategoryCounts is { Count: > 0 })
            UpdatePrivacyMaskedBadge(_lastMaskedCategoryCounts);
        _copyCodeButton.Text = LocalizationService.T("CopyCodeBtn");
        _copyCodeButton.SizeToContent(160, 22);
        _saveTextFileButton.Text = LocalizationService.T("SaveTextFileBtn");
        _saveTextFileButton.SizeToContent(206, 24);
        _exportCsvOnlyButton.Text = LocalizationService.T("ExportCsvBtn");
        _exportCsvOnlyButton.SizeToContent(192, 22);
        _exportCsvButton.Text = LocalizationService.T("ExportExcelBtn");
        _exportCsvButton.SizeToContent(206, 24);
        _chatPanel.ApplyTheme();
        LoadCustomTemplatesIntoCombo();

        if (_addRowBtn is not null) { _addRowBtn.Text = LocalizationService.T("AddRowBtn"); _addRowBtn.SizeToContent(84, 18); }
        if (_delRowBtn is not null) { _delRowBtn.Text = LocalizationService.T("DelRowBtn"); _delRowBtn.SizeToContent(76, 18); }
        if (_addColBtn is not null) { _addColBtn.Text = LocalizationService.T("AddColBtn"); _addColBtn.SizeToContent(92, 18); }
        if (_renameColBtn is not null) { _renameColBtn.Text = LocalizationService.T("RenameColBtn"); _renameColBtn.SizeToContent(104, 18); }
        if (_resetTableBtn is not null) { _resetTableBtn.Text = LocalizationService.T("ResetTableBtn"); _resetTableBtn.SizeToContent(118, 18); }
        if (_tableHintLabel is not null) _tableHintLabel.Text = LocalizationService.T("TableEditHintSimple");

        UpdatePromptBarForActiveView();
        PerformLayout();
        Invalidate(true);
    }

    public void StopVoiceRecordingIfActive()
    {
        if (IsDisposed || Disposing)
            return;

        if (_voiceService.IsRecording)
            CancelVoiceFollowUp();

        _voiceCts?.Cancel();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && _voiceService.IsRecording)
        {
            CancelVoiceFollowUp();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private async Task ToggleVoiceFollowUpAsync()
    {
        if (IsDisposed || Disposing || _voiceBusy)
            return;

        if (!_voiceService.IsRecording)
        {
            var micSettings = _settingsStore.Load();
            var (started, error) = _voiceService.StartRecording(
                autoStopOnSilence: micSettings.AutoStopOnSilence,
                deviceIndex: micSettings.PreferredMicDeviceIndex,
                micSensitivity: micSettings.MicSensitivity,
                silenceAutoSendSeconds: micSettings.SilenceAutoSendSeconds);
            if (!started)
            {
                _footerStatusLabel.Text = error ?? LocalizationService.T("VoiceMicFailed");
                return;
            }

            _statusBeforeVoice = TabStatus;
            _voiceMicBtn.IsRecording = true;
            _toolTip.SetToolTip(_voiceMicBtn, LocalizationService.T("VoiceStopTooltip"));
            _footerStatusLabel.Text = string.Format(LocalizationService.T("VoiceRecordingStatus"), 0, 0);
            UpdateTabMetadata(TabStatusIndicator.Recording);
            return;
        }

        await StopAndTranscribeFollowUpAsync();
    }

    private void CancelVoiceFollowUp()
    {
        _voiceService.CancelRecording();
        _voiceMicBtn.IsRecording = false;
        if (!IsDisposed && !Disposing)
        {
            _toolTip.SetToolTip(_voiceMicBtn, LocalizationService.T("VoiceMicTooltip"));
            _footerStatusLabel.Text = LocalizationService.T("VoiceCancelled");
            UpdateTabMetadata(_statusBeforeVoice);
        }
    }

    private void OnVoiceRecordingTick(int elapsedSec, int maxSec)
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing && _voiceService.IsRecording)
                    _footerStatusLabel.Text = string.Format(LocalizationService.T("VoiceRecordingStatus"), elapsedSec / 60, elapsedSec % 60);
            });
            return;
        }

        if (_voiceService.IsRecording)
            _footerStatusLabel.Text = string.Format(LocalizationService.T("VoiceRecordingStatus"), elapsedSec / 60, elapsedSec % 60);
    }

    private void OnVoiceSilenceAutoStop(bool hasSpeech)
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => OnVoiceSilenceAutoStop(hasSpeech));
            return;
        }

        if (!_voiceService.IsRecording)
            return;

        if (!hasSpeech)
        {
            _voiceService.CancelRecording();
            _voiceMicBtn.IsRecording = false;
            _toolTip.SetToolTip(_voiceMicBtn, LocalizationService.T("VoiceMicTooltip"));
            _footerStatusLabel.Text = LocalizationService.T("VoiceNoSpeechDetected");
            UpdateTabMetadata(_statusBeforeVoice);
            return;
        }

        _ = StopAndTranscribeFollowUpAsync();
    }

    private void OnVoiceMaxDurationReached()
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing && _voiceService.IsRecording)
                    _ = StopAndTranscribeFollowUpAsync();
            });
            return;
        }

        if (_voiceService.IsRecording)
            _ = StopAndTranscribeFollowUpAsync();
    }

    private async Task StopAndTranscribeFollowUpAsync()
    {
        if (IsDisposed || Disposing || _voiceBusy)
            return;

        _voiceBusy = true;
        _voiceMicBtn.IsRecording = false;
        _voiceMicBtn.Enabled = false;
        _toolTip.SetToolTip(_voiceMicBtn, LocalizationService.T("VoiceMicTooltip"));
        _footerStatusLabel.Text = LocalizationService.T("VoiceTranscribing");

        _voiceCts?.Dispose();
        var cts = new CancellationTokenSource();
        _voiceCts = cts;

        try
        {
            var outcome = await _voiceService.StopAndTranscribeAsync(_geminiService, _settingsStore, cts.Token);
            if (IsDisposed || Disposing)
                return;

            UpdateTabMetadata(_statusBeforeVoice);

            if (!outcome.Success || string.IsNullOrWhiteSpace(outcome.Transcript))
            {
                _footerStatusLabel.Text = outcome.Notice ?? LocalizationService.T("VoiceTranscribeFailed");
                return;
            }

            var existing = _followUpInput.InnerTextBox.Text.Trim();
            _followUpInput.InnerTextBox.Text = string.IsNullOrEmpty(existing)
                ? outcome.Transcript
                : $"{existing} {outcome.Transcript}";
            _followUpInput.InnerTextBox.SelectionStart = _followUpInput.InnerTextBox.TextLength;
            _followUpInput.InnerTextBox.Focus();

            var autoSend = _settingsStore.Load().AutoSendVoiceFollowUp;
            if (autoSend)
            {
                if (_showingTableTab && _aiEditTableButton.Visible && _aiEditTableButton.Enabled)
                    await EditTableWithAiAsync();
                else if (_followUpSendButton.Enabled)
                    await SendFollowUpAsync();
            }
            else
            {
                _footerStatusLabel.Text = LocalizationService.T("VoiceTranscribedReady");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ResultPreviewControl.StopAndTranscribeFollowUpAsync] {ex.Message}");
            if (!IsDisposed && !Disposing)
            {
                UpdateTabMetadata(_statusBeforeVoice);
                _footerStatusLabel.Text = $"{LocalizationService.T("VoiceTranscribeFailed")} ({ex.Message})";
            }
        }
        finally
        {
            _voiceBusy = false;
            if (ReferenceEquals(_voiceCts, cts))
            {
                _voiceCts.Dispose();
                _voiceCts = null;
            }
            if (!IsDisposed && !Disposing)
                _voiceMicBtn.Enabled = _cts is null && _conversation.Count > 0;
        }
    }

    private sealed class VoiceMicButton : Control
    {
        private bool _isRecording;
        private bool _hovered;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool IsRecording
        {
            get => _isRecording;
            set
            {
                if (_isRecording == value) return;
                _isRecording = value;
                Invalidate();
            }
        }

        public VoiceMicButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? UiTheme.CardSurface);

            var rect = new RectangleF(1f, 1f, Width - 2f, Height - 2f);
            Color fill;
            Color border;
            Color iconColor;

            if (!Enabled)
            {
                fill = UiTheme.SurfaceContainer;
                border = UiTheme.Border;
                iconColor = UiTheme.TextMuted;
            }
            else if (_isRecording)
            {
                fill = UiTheme.Error;
                border = UiTheme.Error;
                iconColor = Color.White;
            }
            else
            {
                fill = _hovered ? UiTheme.SecondaryButtonHoverBg : UiTheme.SecondaryButtonBg;
                border = _hovered ? UiTheme.Primary : UiTheme.Border;
                iconColor = _hovered ? UiTheme.Primary : UiTheme.TextPrimary;
            }

            using (var bgPath = UiTheme.CreateRoundedRectPath(rect, 9f))
            {
                using (var bgBrush = new SolidBrush(fill))
                    g.FillPath(bgBrush, bgPath);
                using (var borderPen = new Pen(border, 1.2f))
                    g.DrawPath(borderPen, bgPath);
            }

            var cx = Width / 2f;
            var cy = Height / 2f;

            if (_isRecording)
            {
                var stopRect = new RectangleF(cx - 5.5f, cy - 5.5f, 11f, 11f);
                using var stopPath = UiTheme.CreateRoundedRectPath(stopRect, 2.5f);
                using var stopBrush = new SolidBrush(iconColor);
                g.FillPath(stopBrush, stopPath);
                return;
            }

            // Crisp GDI+ vector microphone capsule + cradle + stand
            var capRect = new RectangleF(cx - 3.6f, cy - 8.5f, 7.2f, 11f);
            using (var capPath = UiTheme.CreateRoundedRectPath(capRect, 3.6f))
            using (var capBrush = new SolidBrush(iconColor))
                g.FillPath(capBrush, capPath);

            using var micPen = new Pen(iconColor, 1.7f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawArc(micPen, cx - 6.5f, cy - 4.5f, 13f, 10.5f, 10, 160);
            g.DrawLine(micPen, cx, cy + 6f, cx, cy + 9.2f);
            g.DrawLine(micPen, cx - 3.8f, cy + 9.2f, cx + 3.8f, cy + 9.2f);
        }
    }

    private static string ShortHash(string hash) =>
        string.IsNullOrWhiteSpace(hash) ? "--------" : hash.Length > 8 ? hash[..8] : hash;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _voiceService.RecordingTick -= OnVoiceRecordingTick;
            _voiceService.MaxDurationReached -= OnVoiceMaxDurationReached;
            _voiceService.SilenceAutoStopTriggered -= OnVoiceSilenceAutoStop;
            _voiceService.Dispose();
            _voiceCts?.Cancel();
            _voiceCts?.Dispose();
            _voiceCts = null;
            _toolTip.Dispose();
            _copiedToastTimer.Stop();
            _copiedToastTimer.Dispose();
            _streamFlushTimer.Stop();
            _streamFlushTimer.Dispose();
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            _thumbnailBox.Image = null;
            _previewImage?.Dispose();
            _previewImage = null;
            _extraImages.Clear();
            _input = null;
        }
        base.Dispose(disposing);
    }
}
