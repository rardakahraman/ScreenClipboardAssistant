using System.Drawing.Drawing2D;
using System.Text;
using System.Text.RegularExpressions;
using ScreenClipboardAssistant.Interop;
using ScreenClipboardAssistant.Services;

namespace ScreenClipboardAssistant.UI;

/// <summary>
/// Akıllı Ekran Asistanı ile karşılıklı mesajlaşma sunan modern sohbet bileşeni:
/// sağa hizalı kullanıcı balonları, sola hizalı asistan kartları, ayrı koyu kod kutuları
/// (her birinde tek tıkla Kopyala butonu), mesaj altı Yanıtı Kopyala / Kaydet (.md/.txt)
/// butonları ve canlı SSE streaming desteği.
/// </summary>
public sealed partial class ChatConversationPanel : Panel
{
    private readonly List<Control> _messageBubbles = [];
    private readonly Label _emptyHintLabel = new();
    private AssistantBubbleControl? _activeStreamingBubble;
    private AssistantBubbleControl? _latestAssistantBubble;
    private bool _isLayingOut;

    private static Color CodeCardBg => UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#0B1120") : ColorTranslator.FromHtml("#F8FAFC");
    private static Color CodeHeaderBg => UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#111827") : ColorTranslator.FromHtml("#EEF2F7");
    private static Color CodeBorderCol => UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#334155") : ColorTranslator.FromHtml("#CBD5E1");
    private static Color CodeTextCol => UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#E2E8F0") : ColorTranslator.FromHtml("#0F172A");
    private static Color CodeLangCol => UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#94A3B8") : ColorTranslator.FromHtml("#475569");
    private static Color CodeKeywordCol => UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#60A5FA") : ColorTranslator.FromHtml("#2563EB");
    private static Color CodeStringCol => UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#34D399") : ColorTranslator.FromHtml("#047857");
    private static Color CodeCommentCol => UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#64748B") : ColorTranslator.FromHtml("#64748B");
    private static Color CodeNumberCol => UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#FBBF24") : ColorTranslator.FromHtml("#B45309");
    private static Color CodeKeyCol => UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#C084FC") : ColorTranslator.FromHtml("#7C3AED");
    private static readonly Color UserBubbleBg = ColorTranslator.FromHtml("#2563EB");

    private static readonly Font H1Font = new(UiTheme.HeadlineLg.FontFamily, 12.5f, FontStyle.Bold);
    private static readonly Font H2Font = new(UiTheme.HeadlineMd.FontFamily, 11.25f, FontStyle.Bold);
    private static readonly Font H3Font = new(UiTheme.TitleMd.FontFamily, 10.25f, FontStyle.Bold);
    private static readonly Font BodyRegularFont = new(UiTheme.BodyLg.FontFamily, 9.75f, FontStyle.Regular);
    private static readonly Font BodyBoldFont = new(UiTheme.BodyLg.FontFamily, 9.75f, FontStyle.Bold);
    private static readonly Font CodeFont = new(UiTheme.MonoMd.FontFamily, 9.25f, FontStyle.Regular);

    public event Action<string>? StatusNotification;

    public ChatConversationPanel()
    {
        DoubleBuffered = true;
        AutoScroll = true;
        Padding = new Padding(14, 12, 14, 14);
        UiTheme.ApplyScrollbarTheme(this);

        _emptyHintLabel.Text = LocalizationService.T("ChatEmptyHint");
        _emptyHintLabel.Font = UiTheme.BodyMd;
        _emptyHintLabel.TextAlign = ContentAlignment.MiddleCenter;
        _emptyHintLabel.Dock = DockStyle.Fill;
        _emptyHintLabel.UseMnemonic = false;
        UiTheme.MarkSecondary(_emptyHintLabel);
        Controls.Add(_emptyHintLabel);

        SizeChanged += (_, _) => LayoutAllBubbles();
        HandleCreated += (_, _) =>
        {
            if (_messageBubbles.Count > 0)
                BeginInvoke(ApplyTheme);
        };
        ApplyTheme();
    }

    public int MessageCount => _messageBubbles.Count;

    public int GetBubbleHeight(int index) =>
        index >= 0 && index < _messageBubbles.Count ? _messageBubbles[index].Height : 0;

    public IReadOnlyList<int> GetAssistantContentBlockHeights(int bubbleIndex) =>
        bubbleIndex >= 0 && bubbleIndex < _messageBubbles.Count && _messageBubbles[bubbleIndex] is AssistantBubbleControl ab
            ? ab.GetContentBlockHeights()
            : [];

    public string GetLatestAssistantRawMarkdown() =>
        _latestAssistantBubble?.RawMarkdown ?? string.Empty;

    public string GetLatestAssistantPlainText() =>
        MarkdownOutputViewer.StripMarkdownToPlainText(GetLatestAssistantRawMarkdown());

    public void ClearMessages()
    {
        SuspendLayout();
        try
        {
            _activeStreamingBubble = null;
            _latestAssistantBubble = null;
            foreach (var bubble in _messageBubbles)
            {
                Controls.Remove(bubble);
                bubble.Dispose();
            }
            _messageBubbles.Clear();
            _emptyHintLabel.Text = LocalizationService.T("ChatEmptyHint");
            _emptyHintLabel.Visible = true;
        }
        finally
        {
            ResumeLayout();
        }
    }

    public void AddUserMessage(string messageText, string? contextTag = null)
    {
        _emptyHintLabel.Visible = false;
        var bubble = new UserBubbleControl(messageText, contextTag);
        _messageBubbles.Add(bubble);
        Controls.Add(bubble);
        LayoutAllBubbles();
        ScrollToBottom();
    }

    public void BeginStreamingAssistantMessage(string streamingMeta)
    {
        _emptyHintLabel.Visible = false;
        var bubble = new AssistantBubbleControl(
            streamingMeta,
            onCopyStatus: msg => StatusNotification?.Invoke(msg),
            onSaveRequested: SaveMarkdownDialog,
            onHeightInvalidated: LayoutAllBubbles);

        _activeStreamingBubble = bubble;
        _latestAssistantBubble = bubble;
        _messageBubbles.Add(bubble);
        Controls.Add(bubble);
        bubble.BeginStreaming();
        LayoutAllBubbles();
        ScrollToBottom();
    }

    public void AppendStreamingDelta(string delta)
    {
        if (_activeStreamingBubble is null || string.IsNullOrEmpty(delta))
            return;

        _activeStreamingBubble.AppendStreamingDelta(delta);
        LayoutAllBubbles();
        ScrollToBottom();
    }

    public void FinalizeStreamingAssistantMessage(string fullMarkdown, string metaText, bool isError = false)
    {
        if (_activeStreamingBubble is null)
        {
            AddAssistantMessage(fullMarkdown, metaText, isError);
            return;
        }

        _activeStreamingBubble.FinalizeWithMarkdown(fullMarkdown, metaText, isError);
        _latestAssistantBubble = _activeStreamingBubble;
        _activeStreamingBubble = null;
        LayoutAllBubbles();
        ScrollToBottom();
    }

    public void AddAssistantMessage(string markdown, string metaText, bool isError = false)
    {
        _emptyHintLabel.Visible = false;
        var bubble = new AssistantBubbleControl(
            metaText,
            onCopyStatus: msg => StatusNotification?.Invoke(msg),
            onSaveRequested: SaveMarkdownDialog,
            onHeightInvalidated: LayoutAllBubbles);

        _latestAssistantBubble = bubble;
        _messageBubbles.Add(bubble);
        Controls.Add(bubble);
        bubble.FinalizeWithMarkdown(markdown, metaText, isError);
        LayoutAllBubbles();
        ScrollToBottom();
    }

    public void ApplyTheme()
    {
        BackColor = UiTheme.SurfaceLow;
        ForeColor = UiTheme.TextPrimary;
        _emptyHintLabel.ForeColor = UiTheme.TextSecondary;
        _emptyHintLabel.Text = LocalizationService.T("ChatEmptyHint");
        UiTheme.ApplyScrollbarTheme(this);

        foreach (var bubble in _messageBubbles)
        {
            if (bubble is AssistantBubbleControl ab) ab.ApplyTheme();
            else if (bubble is UserBubbleControl ub) ub.ApplyTheme();
        }

        LayoutAllBubbles();
        Invalidate(true);
    }

    public void ScrollToBottom()
    {
        if (!IsHandleCreated || IsDisposed) return;
        AutoScrollPosition = new Point(0, Math.Max(0, VerticalScroll.Maximum));
    }

    private void LayoutAllBubbles()
    {
        if (IsDisposed || _messageBubbles.Count == 0 || _isLayingOut)
            return;

        _isLayingOut = true;
        SuspendLayout();
        try
        {
            var scrollOffsetY = AutoScrollPosition.Y;
            var scrollbarMargin = VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth + 6 : 10;
            var contentWidth = Math.Max(320, ClientSize.Width - Padding.Horizontal - scrollbarMargin);
            var y = Padding.Top + scrollOffsetY;
            var totalHeight = Padding.Top;

            foreach (var ctrl in _messageBubbles)
            {
                if (ctrl is UserBubbleControl ub)
                {
                    var maxW = Math.Max(220, (int)(contentWidth * 0.74f));
                    var sz = ub.LayoutForWidth(maxW);
                    ub.Bounds = new Rectangle(Padding.Left + contentWidth - sz.Width, y, sz.Width, sz.Height);
                    y += sz.Height + 12;
                    totalHeight += sz.Height + 12;
                }
                else if (ctrl is AssistantBubbleControl ab)
                {
                    var maxW = Math.Max(280, (int)(contentWidth * 0.94f));
                    var sz = ab.LayoutForWidth(maxW);
                    ab.Bounds = new Rectangle(Padding.Left, y, sz.Width, sz.Height);
                    y += sz.Height + 14;
                    totalHeight += sz.Height + 14;
                }
            }

            AutoScrollMinSize = new Size(0, totalHeight + Padding.Bottom);
        }
        finally
        {
            ResumeLayout();
            _isLayingOut = false;
        }
    }

    private void SaveMarkdownDialog(string rawMarkdown)
    {
        var cleanTxt = MarkdownOutputViewer.StripMarkdownToPlainText(rawMarkdown);
        if (string.IsNullOrWhiteSpace(rawMarkdown) && string.IsNullOrWhiteSpace(cleanTxt))
            return;

        using var dialog = new SaveFileDialog
        {
            Title = LocalizationService.T("SaveTextFileBtn"),
            Filter = "Markdown (*.md)|*.md|Metin Dosyası (*.txt)|*.txt",
            DefaultExt = "md",
            FileName = $"Asistan_Yaniti_{DateTime.Now:yyyyMMdd_HHmmss}.md"
        };

        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;

        var isTxt = dialog.FilterIndex == 2 ||
                    Path.GetExtension(dialog.FileName).Equals(".txt", StringComparison.OrdinalIgnoreCase);

        try
        {
            File.WriteAllText(dialog.FileName, isTxt ? cleanTxt : rawMarkdown, new UTF8Encoding(false));
            StatusNotification?.Invoke(LocalizationService.IsEnglish
                ? $"Saved: {Path.GetFileName(dialog.FileName)}"
                : $"Kaydedildi: {Path.GetFileName(dialog.FileName)}");
        }
        catch (Exception ex)
        {
            StatusNotification?.Invoke(ex.Message);
        }
    }

    public static List<(bool IsCode, string Language, string Content)> SplitMarkdownBlocks(string markdown)
    {
        var result = new List<(bool IsCode, string Language, string Content)>();
        if (string.IsNullOrEmpty(markdown))
            return result;

        var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var proseBuf = new StringBuilder();
        var codeBuf = new StringBuilder();
        var inCode = false;
        var codeLang = string.Empty;

        void FlushProse()
        {
            var txt = proseBuf.ToString().Trim();
            proseBuf.Clear();
            if (!string.IsNullOrEmpty(txt))
                result.Add((false, string.Empty, txt));
        }

        void FlushCode()
        {
            var code = codeBuf.ToString().TrimEnd('\r', '\n');
            codeBuf.Clear();
            if (!string.IsNullOrEmpty(code))
                result.Add((true, string.IsNullOrWhiteSpace(codeLang) ? "CODE" : codeLang.ToUpperInvariant(), code));
            codeLang = string.Empty;
        }

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                if (!inCode)
                {
                    FlushProse();
                    inCode = true;
                    codeLang = trimmed[3..].Trim();
                }
                else
                {
                    inCode = false;
                    FlushCode();
                }
                continue;
            }

            if (inCode)
                codeBuf.AppendLine(line);
            else
                proseBuf.AppendLine(line);
        }

        if (inCode) FlushCode();
        FlushProse();
        return result;
    }

    // ------------------------------------------------------------------
    // Right-Aligned User Message Bubble (#2563EB Accent)
    // ------------------------------------------------------------------
    private sealed class UserBubbleControl : Control
    {
        private readonly string _messageText;
        private readonly string? _contextTag;

        public UserBubbleControl(string messageText, string? contextTag)
        {
            _messageText = messageText.Trim();
            _contextTag = string.IsNullOrWhiteSpace(contextTag) ? null : contextTag.Trim();
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UiTheme.SurfaceLow;
        }

        public void ApplyTheme()
        {
            BackColor = UiTheme.SurfaceLow;
            Invalidate();
        }

        public Size LayoutForWidth(int maxWidth)
        {
            const int padX = 15;
            const int padY = 10;
            var innerMaxW = Math.Max(140, maxWidth - padX * 2);

            var tagSize = _contextTag is not null
                ? TextRenderer.MeasureText(_contextTag, UiTheme.LabelSm, new Size(innerMaxW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix)
                : Size.Empty;
            var bodySize = TextRenderer.MeasureText(_messageText, BodyRegularFont, new Size(innerMaxW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

            var contentW = Math.Min(innerMaxW, Math.Max(tagSize.Width, bodySize.Width));
            var totalW = Math.Clamp(contentW + padX * 2 + 6, 120, maxWidth);
            var totalH = padY * 2 + bodySize.Height + (_contextTag is not null ? tagSize.Height + 6 : 0);
            return new Size(totalW, Math.Max(38, totalH));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(UiTheme.SurfaceLow);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = UiTheme.CreateRoundedRectPath(rect, 14f);
            using var bg = new SolidBrush(UserBubbleBg);
            g.FillPath(bg, path);

            const int padX = 15;
            var y = 10;
            var innerW = Math.Max(40, Width - padX * 2);

            if (_contextTag is not null)
            {
                var tagSize = TextRenderer.MeasureText(_contextTag, UiTheme.LabelSm, new Size(innerW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(
                    g,
                    _contextTag,
                    UiTheme.LabelSm,
                    new Rectangle(padX, y, innerW, tagSize.Height + 2),
                    ColorTranslator.FromHtml("#DBEAFE"),
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                y += tagSize.Height + 6;
            }

            TextRenderer.DrawText(
                g,
                _messageText,
                BodyRegularFont,
                new Rectangle(padX, y, innerW, Math.Max(18, Height - y - 8)),
                Color.White,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    // ------------------------------------------------------------------
    // Left-Aligned Assistant Response Card (Header + Prose + Code Cards + Footer)
    // ------------------------------------------------------------------
    private sealed class AssistantBubbleControl : Panel
    {
        private readonly Action<string> _onCopyStatus;
        private readonly Action<string> _onSaveRequested;
        private readonly Action _onHeightInvalidated;
        private readonly Label _assistantNameLabel = new();
        private readonly PillBadge _metaBadge = new();
        private readonly Panel _headerRow = new();
        private readonly Panel _contentStack = new();
        private readonly FlowLayoutPanel _footerBar = new();
        private readonly RoundedButton _copyReplyBtn = new();
        private readonly RoundedButton _saveReplyBtn = new();
        private readonly System.Windows.Forms.Timer _copyFlashTimer = new() { Interval = 1500 };

        private sealed class ProseBlockState(string sourceMarkdown)
        {
            public string SourceMarkdown { get; set; } = sourceMarkdown;
            public int RichEditRequestedHeight { get; set; }
        }

        private RichTextBox? _streamingRtb;
        private string _rawMarkdown = string.Empty;
        private bool _isError;
        private readonly List<Control> _contentControls = [];

        public string RawMarkdown => _rawMarkdown;

        public IReadOnlyList<int> GetContentBlockHeights() =>
            [.. _contentControls.Select(c => c.Height)];

        public AssistantBubbleControl(
            string initialMeta,
            Action<string> onCopyStatus,
            Action<string> onSaveRequested,
            Action onHeightInvalidated)
        {
            _onCopyStatus = onCopyStatus;
            _onSaveRequested = onSaveRequested;
            _onHeightInvalidated = onHeightInvalidated;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            Padding = new Padding(16, 12, 16, 12);

            _copyFlashTimer.Tick += (_, _) =>
            {
                _copyFlashTimer.Stop();
                if (!IsDisposed)
                {
                    _copyReplyBtn.Text = LocalizationService.T("ChatCopyReplyBtn");
                    _copyReplyBtn.SizeToContent(116, 20);
                }
            };

            // Header Row: Mini Brand Logo + "Akıllı Ekran Asistanı" + Model/Duration Pill
            _headerRow.Height = 28;
            _headerRow.BackColor = UiTheme.CardSurface;

            var logoTile = UiTheme.CreateAppLogoTile(22);
            logoTile.Location = new Point(0, 3);
            logoTile.Margin = new Padding(0);

            _assistantNameLabel.Text = LocalizationService.T("ChatAssistantName");
            _assistantNameLabel.Font = UiTheme.TitleMd;
            _assistantNameLabel.AutoSize = true;
            _assistantNameLabel.Location = new Point(28, 5);
            _assistantNameLabel.UseMnemonic = false;

            _metaBadge.Text = initialMeta;
            _metaBadge.Variant = StitchBadgeVariant.Neutral;
            _metaBadge.UseMonospace = true;

            _headerRow.Controls.AddRange([logoTile, _assistantNameLabel, _metaBadge]);

            // Content Stack (Prose RichTextBoxes + Separate Dark Code Block Cards)
            _contentStack.BackColor = UiTheme.CardSurface;

            // Footer Action Bar (Copy Reply + Save .md/.txt)
            _footerBar.AutoSize = true;
            _footerBar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _footerBar.WrapContents = false;
            _footerBar.Visible = false;

            _copyReplyBtn.Text = LocalizationService.T("ChatCopyReplyBtn");
            _copyReplyBtn.Variant = StitchButtonVariant.Secondary;
            _copyReplyBtn.Font = UiTheme.LabelSm;
            _copyReplyBtn.Height = 28;
            _copyReplyBtn.CornerRadius = 6;
            _copyReplyBtn.SizeToContent(116, 20);
            _copyReplyBtn.Margin = new Padding(0, 0, 8, 0);
            _copyReplyBtn.Click += (_, _) =>
            {
                var clean = MarkdownOutputViewer.StripMarkdownToPlainText(_rawMarkdown);
                if (ClipboardService.TrySetText(clean))
                {
                    _copyReplyBtn.Text = LocalizationService.T("ChatCodeCopiedBtn");
                    _copyReplyBtn.SizeToContent(116, 20);
                    _copyFlashTimer.Stop();
                    _copyFlashTimer.Start();
                    _onCopyStatus(LocalizationService.T("CopiedToastBadge"));
                }
            };

            _saveReplyBtn.Text = LocalizationService.T("ChatSaveReplyBtn");
            _saveReplyBtn.Variant = StitchButtonVariant.Secondary;
            _saveReplyBtn.Font = UiTheme.LabelSm;
            _saveReplyBtn.Height = 28;
            _saveReplyBtn.CornerRadius = 6;
            _saveReplyBtn.SizeToContent(134, 20);
            _saveReplyBtn.Margin = new Padding(0);
            _saveReplyBtn.Click += (_, _) => _onSaveRequested(_rawMarkdown);

            _footerBar.Controls.AddRange([_copyReplyBtn, _saveReplyBtn]);

            Controls.Add(_headerRow);
            Controls.Add(_contentStack);
            Controls.Add(_footerBar);
            ApplyTheme();
        }

        public void BeginStreaming()
        {
            ClearContentBlocks();
            _rawMarkdown = string.Empty;
            _footerBar.Visible = false;

            _streamingRtb = CreateReadOnlyProseBox(string.Empty);
            _contentControls.Add(_streamingRtb);
            _contentStack.Controls.Add(_streamingRtb);
            if (IsHandleCreated) _ = _streamingRtb.Handle;
        }

        public void AppendStreamingDelta(string delta)
        {
            if (_streamingRtb is null || string.IsNullOrEmpty(delta)) return;
            _rawMarkdown += delta;
            if (_streamingRtb.Tag is ProseBlockState st)
                st.SourceMarkdown = _rawMarkdown;
            _streamingRtb.SelectionStart = _streamingRtb.TextLength;
            _streamingRtb.SelectionLength = 0;
            _streamingRtb.SelectionFont = BodyRegularFont;
            _streamingRtb.SelectionColor = UiTheme.TextPrimary;
            _streamingRtb.SelectionBackColor = UiTheme.CardSurface;
            _streamingRtb.AppendText(delta);
        }

        public void FinalizeWithMarkdown(string fullMarkdown, string metaText, bool isError)
        {
            _rawMarkdown = fullMarkdown ?? string.Empty;
            _isError = isError;
            _streamingRtb = null;

            _metaBadge.Text = metaText;
            _metaBadge.Variant = isError ? StitchBadgeVariant.Error : StitchBadgeVariant.Neutral;
            _assistantNameLabel.Text = LocalizationService.T("ChatAssistantName");
            _footerBar.Visible = !string.IsNullOrWhiteSpace(_rawMarkdown);

            ApplyTheme();
        }

        private void RebuildFormattedBlocks()
        {
            ClearContentBlocks();
            var blocks = SplitMarkdownBlocks(_rawMarkdown);
            if (blocks.Count == 0 && !string.IsNullOrWhiteSpace(_rawMarkdown))
                blocks.Add((false, string.Empty, _rawMarkdown));

            foreach (var (isCode, lang, content) in blocks)
            {
                if (isCode)
                {
                    var codeCard = new CodeBlockCard(lang, content, msg => _onCopyStatus(msg));
                    _contentControls.Add(codeCard);
                    _contentStack.Controls.Add(codeCard);
                }
                else
                {
                    var rtb = CreateReadOnlyProseBox(content);
                    _contentControls.Add(rtb);
                    _contentStack.Controls.Add(rtb);
                    // Ensure HWND exists before applying SelectionFont/SelectionColor so RTF formatting is never dropped
                    if (IsHandleCreated || _contentStack.IsHandleCreated)
                        _ = rtb.Handle;
                    RenderProseMarkdown(rtb, content);
                }
            }
        }

        private void ClearContentBlocks()
        {
            foreach (var c in _contentControls)
            {
                _contentStack.Controls.Remove(c);
                c.Dispose();
            }
            _contentControls.Clear();
        }

        public void ApplyTheme()
        {
            BackColor = UiTheme.CardSurface;
            _headerRow.BackColor = UiTheme.CardSurface;
            _contentStack.BackColor = UiTheme.CardSurface;
            _footerBar.BackColor = UiTheme.CardSurface;
            _assistantNameLabel.ForeColor = _isError ? UiTheme.Error : UiTheme.TextPrimary;
            _assistantNameLabel.BackColor = UiTheme.CardSurface;
            _assistantNameLabel.Text = LocalizationService.T("ChatAssistantName");

            _copyReplyBtn.Text = LocalizationService.T("ChatCopyReplyBtn");
            _copyReplyBtn.SizeToContent(116, 20);
            _saveReplyBtn.Text = LocalizationService.T("ChatSaveReplyBtn");
            _saveReplyBtn.SizeToContent(134, 20);

            if (_streamingRtb is not null)
            {
                _streamingRtb.BackColor = UiTheme.CardSurface;
                _streamingRtb.ForeColor = UiTheme.TextPrimary;
            }
            else if (!string.IsNullOrEmpty(_rawMarkdown))
            {
                RebuildFormattedBlocks();
            }

            Invalidate(true);
        }

        public Size LayoutForWidth(int maxWidth)
        {
            var innerW = Math.Max(220, maxWidth - Padding.Horizontal);

            _headerRow.Bounds = new Rectangle(Padding.Left, Padding.Top, innerW, 28);
            var badgeX = Math.Max(_assistantNameLabel.Right + 10, innerW - _metaBadge.Width);
            _metaBadge.Location = new Point(badgeX, 2);

            var contentY = 0;
            foreach (var c in _contentControls)
            {
                if (c is CodeBlockCard codeCard)
                {
                    var h = Math.Max(78, codeCard.ComputeHeightForWidth(innerW));
                    codeCard.Bounds = new Rectangle(0, contentY, innerW, h);
                    contentY += h + 10;
                }
                else if (c is RichTextBox rtb)
                {
                    var h = MeasureRichTextBoxHeight(rtb, innerW, extraBottomPadding: _isError ? 8 : 4);
                    rtb.Bounds = new Rectangle(0, contentY, innerW, h);
                    contentY += h + 6;
                }
            }

            if (contentY > 0) contentY -= 6;
            _contentStack.Bounds = new Rectangle(Padding.Left, Padding.Top + 34, innerW, Math.Max(20, contentY));

            var totalH = Padding.Top + 34 + _contentStack.Height + 12;
            if (_footerBar.Visible)
            {
                _footerBar.Location = new Point(Padding.Left, _contentStack.Bottom + 10);
                totalH = _footerBar.Bottom + 12;
            }

            return new Size(maxWidth, totalH);
        }

        private RichTextBox CreateReadOnlyProseBox(string sourceMarkdown)
        {
            var state = new ProseBlockState(sourceMarkdown);
            var rtb = new RichTextBox
            {
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.None,
                WordWrap = true,
                DetectUrls = true,
                BackColor = UiTheme.CardSurface,
                ForeColor = UiTheme.TextPrimary,
                Font = BodyRegularFont,
                Tag = state
            };
            rtb.ContentsResized += (_, e) =>
            {
                if (IsDisposed || rtb.IsDisposed) return;
                var newH = Math.Max(0, e.NewRectangle.Height);
                if (Math.Abs(newH - state.RichEditRequestedHeight) > 2)
                {
                    state.RichEditRequestedHeight = newH;
                    if (Math.Abs(newH + 6 - rtb.Height) > 4)
                        _onHeightInvalidated();
                }
            };
            return rtb;
        }

        private static int MeasureRichTextBoxHeight(RichTextBox rtb, int width, int extraBottomPadding = 4)
        {
            var targetW = Math.Max(140, width);
            if (rtb.Width != targetW)
                rtb.Width = targetW;

            var state = rtb.Tag as ProseBlockState;
            var sourceForMeasure = !string.IsNullOrEmpty(state?.SourceMarkdown)
                ? state.SourceMarkdown
                : rtb.Text;

            if (string.IsNullOrWhiteSpace(sourceForMeasure) && string.IsNullOrWhiteSpace(rtb.Text))
                return 22;

            // Win32 RichEdit EN_REQUESTRESIZE reports the exact rendered height at the current width.
            if (state is { RichEditRequestedHeight: > 0 })
                return Math.Max(22, state.RichEditRequestedHeight + extraBottomPadding);

            // Fallback before RichEdit raises ContentsResized: tight word-wrapped TextRenderer measurement.
            var renderedText = rtb.Text;
            var measured = string.IsNullOrEmpty(renderedText)
                ? EstimateProseHeight(sourceForMeasure, targetW)
                : TextRenderer.MeasureText(
                    renderedText,
                    BodyRegularFont,
                    new Size(Math.Max(100, targetW - 8), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height + 6;

            return Math.Max(22, measured + extraBottomPadding);
        }

        public static int EstimateProseHeight(string prose, int width)
        {
            if (string.IsNullOrWhiteSpace(prose))
                return 26;

            var wrapW = Math.Max(100, width - 14);
            var lines = prose.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var totalH = 12; // Safe top/bottom buffer
            var singleLineH = TextRenderer.MeasureText("Ag", BodyRegularFont, Size.Empty, TextFormatFlags.NoPrefix).Height;

            foreach (var rawLine in lines)
            {
                var trimmed = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(trimmed))
                {
                    totalH += Math.Max(10, singleLineH / 2 + 2);
                    continue;
                }

                Font lineFont;
                string displayLine;
                var hMatch = HeadingRegex().Match(trimmed);
                if (hMatch.Success)
                {
                    var lvl = hMatch.Groups[1].Value.Length;
                    lineFont = lvl switch { 1 => H1Font, 2 => H2Font, _ => H3Font };
                    displayLine = StripInline(hMatch.Groups[2].Value.Trim());
                }
                else
                {
                    var bMatch = BulletRegex().Match(rawLine);
                    if (bMatch.Success)
                    {
                        lineFont = BodyBoldFont; // slightly wider metrics for safe wrapping margin
                        var indent = bMatch.Groups[1].Value.Length >= 2 ? "    " : "  ";
                        displayLine = indent + "• " + StripInline(bMatch.Groups[2].Value.Trim());
                    }
                    else
                    {
                        var nMatch = NumberedRegex().Match(rawLine);
                        if (nMatch.Success)
                        {
                            lineFont = BodyBoldFont;
                            displayLine = nMatch.Groups[1].Value + " " + StripInline(nMatch.Groups[2].Value.Trim());
                        }
                        else
                        {
                            lineFont = BodyBoldFont;
                            displayLine = StripInline(trimmed);
                        }
                    }
                }

                var sz = TextRenderer.MeasureText(
                    displayLine,
                    lineFont,
                    new Size(wrapW, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);

                totalH += Math.Max(singleLineH, sz.Height) + 5;
            }

            return Math.Max(28, totalH + 6);
        }

        private static void RenderProseMarkdown(RichTextBox rtb, string prose)
        {
            rtb.Clear();
            var headingColor = UiTheme.IsDarkMode
                ? ColorTranslator.FromHtml("#60A5FA")
                : ColorTranslator.FromHtml("#1E3A8A");
            var inlineCodeBg = UiTheme.IsDarkMode
                ? ColorTranslator.FromHtml("#0F172A")
                : ColorTranslator.FromHtml("#E2E8F0");

            var lines = prose.Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var trimmed = line.Trim();
                var isLast = i == lines.Length - 1;
                var nl = isLast ? string.Empty : "\n";

                if (string.IsNullOrWhiteSpace(trimmed))
                {
                    if (!isLast && rtb.TextLength > 0)
                        AppendSeg(rtb, "\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.CardSurface);
                    continue;
                }

                var hMatch = HeadingRegex().Match(trimmed);
                if (hMatch.Success)
                {
                    var lvl = hMatch.Groups[1].Value.Length;
                    var font = lvl switch { 1 => H1Font, 2 => H2Font, _ => H3Font };
                    AppendSeg(rtb, StripInline(hMatch.Groups[2].Value.Trim()) + nl, font, headingColor, UiTheme.CardSurface);
                    continue;
                }

                var bMatch = BulletRegex().Match(line);
                if (bMatch.Success)
                {
                    var indent = bMatch.Groups[1].Value.Length >= 2 ? "    " : "  ";
                    AppendSeg(rtb, indent + "• ", BodyBoldFont, headingColor, UiTheme.CardSurface);
                    AppendInline(rtb, bMatch.Groups[2].Value.Trim(), inlineCodeBg);
                    if (!isLast) AppendSeg(rtb, "\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.CardSurface);
                    continue;
                }

                var nMatch = NumberedRegex().Match(line);
                if (nMatch.Success)
                {
                    AppendSeg(rtb, nMatch.Groups[1].Value + " ", BodyBoldFont, headingColor, UiTheme.CardSurface);
                    AppendInline(rtb, nMatch.Groups[2].Value.Trim(), inlineCodeBg);
                    if (!isLast) AppendSeg(rtb, "\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.CardSurface);
                    continue;
                }

                AppendInline(rtb, trimmed, inlineCodeBg);
                if (!isLast) AppendSeg(rtb, "\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.CardSurface);
            }

            rtb.SelectionStart = 0;
            rtb.SelectionLength = 0;
        }

        private static void AppendInline(RichTextBox rtb, string text, Color inlineCodeBg)
        {
            var lastIdx = 0;
            foreach (Match m in InlineTokenRegex().Matches(text))
            {
                if (m.Index > lastIdx)
                    AppendSeg(rtb, text[lastIdx..m.Index], BodyRegularFont, UiTheme.TextPrimary, UiTheme.CardSurface);

                if (m.Groups["bold"].Success)
                    AppendSeg(rtb, m.Groups["bold"].Value, BodyBoldFont, UiTheme.TextPrimary, UiTheme.CardSurface);
                else if (m.Groups["code"].Success)
                    AppendSeg(rtb, " " + m.Groups["code"].Value + " ", CodeFont, UiTheme.TextPrimary, inlineCodeBg);

                lastIdx = m.Index + m.Length;
            }

            if (lastIdx < text.Length)
                AppendSeg(rtb, text[lastIdx..], BodyRegularFont, UiTheme.TextPrimary, UiTheme.CardSurface);
        }

        private static void AppendSeg(RichTextBox rtb, string text, Font font, Color fg, Color bg)
        {
            rtb.SelectionStart = rtb.TextLength;
            rtb.SelectionLength = 0;
            rtb.SelectionFont = font;
            rtb.SelectionColor = fg;
            rtb.SelectionBackColor = bg;
            rtb.AppendText(text);
        }

        private static string StripInline(string text) =>
            InlineTokenRegex().Replace(text, m => m.Groups["bold"].Success ? m.Groups["bold"].Value : m.Groups["code"].Value);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(UiTheme.SurfaceLow);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = UiTheme.CreateRoundedRectPath(rect, 14f);
            using var fill = new SolidBrush(UiTheme.CardSurface);
            using var border = new Pen(_isError ? UiTheme.Error : UiTheme.Border, 1f);
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _copyFlashTimer.Stop();
                _copyFlashTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // ------------------------------------------------------------------
    // Dedicated Theme-Aware Code Block Card with Lightweight Syntax Highlighting & One-Click Copy
    // ------------------------------------------------------------------
    private sealed class CodeBlockCard : Panel
    {
        private readonly string _language;
        private readonly string _code;
        private readonly Label _langLabel = new();
        private readonly MiniCodeCopyButton _copyBtn = new();
        private readonly RichTextBox _codeBox = new();
        private readonly System.Windows.Forms.Timer _flashTimer = new() { Interval = 1500 };

        public CodeBlockCard(string language, string code, Action<string> onCopyStatus)
        {
            _language = language;
            _code = code;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = CodeCardBg;

            _flashTimer.Tick += (_, _) =>
            {
                _flashTimer.Stop();
                if (!IsDisposed)
                    _copyBtn.SetCopied(false);
            };

            _langLabel.Text = _language;
            _langLabel.Font = UiTheme.MonoSm;
            _langLabel.ForeColor = CodeLangCol;
            _langLabel.BackColor = CodeHeaderBg;
            _langLabel.AutoSize = true;
            _langLabel.Location = new Point(12, 8);

            _copyBtn.Click += (_, _) =>
            {
                if (ClipboardService.TrySetText(_code))
                {
                    _copyBtn.SetCopied(true);
                    _flashTimer.Stop();
                    _flashTimer.Start();
                    onCopyStatus(LocalizationService.T("CopiedToastBadge"));
                }
            };

            _codeBox.ReadOnly = true;
            _codeBox.Multiline = true;
            _codeBox.WordWrap = false;
            _codeBox.DetectUrls = false;
            _codeBox.BorderStyle = BorderStyle.None;
            _codeBox.BackColor = CodeCardBg;
            _codeBox.ForeColor = CodeTextCol;
            _codeBox.Font = CodeFont;
            _codeBox.ScrollBars = RichTextBoxScrollBars.Horizontal;
            UiTheme.ApplyScrollbarTheme(_codeBox);

            ApplySyntaxHighlightedCode();

            Controls.Add(_langLabel);
            Controls.Add(_copyBtn);
            Controls.Add(_codeBox);
        }

        private void ApplySyntaxHighlightedCode()
        {
            var normalized = _code.Replace("\r\n", "\n").Replace('\r', '\n');
            _codeBox.SuspendLayout();
            try
            {
                _codeBox.Text = normalized;
                _codeBox.SelectAll();
                _codeBox.SelectionFont = CodeFont;
                _codeBox.SelectionColor = CodeTextCol;
                _codeBox.SelectionBackColor = CodeCardBg;

                // Lightweight single-pass token coloring (safe for large blocks up to ~24 KB)
                if (normalized.Length <= 24_000)
                {
                    var lang = _language.ToLowerInvariant();
                    var isJson = lang is "json" or "jsonc";
                    var isSql = lang is "sql" or "tsql" or "postgresql" or "mysql";
                    var isPyOrShell = lang is "python" or "py" or "bash" or "sh" or "shell" or "powershell" or "ps1" or "yaml" or "yml";

                    foreach (Match m in CodeTokenRegex().Matches(normalized))
                    {
                        Color? color = null;
                        if (m.Groups["comment"].Success)
                        {
                            color = CodeCommentCol;
                        }
                        else if (m.Groups["hashcomment"].Success && isPyOrShell)
                        {
                            color = CodeCommentCol;
                        }
                        else if (m.Groups["sqlcomment"].Success && isSql)
                        {
                            color = CodeCommentCol;
                        }
                        else if (m.Groups["jsonkey"].Success && isJson)
                        {
                            color = CodeKeyCol;
                        }
                        else if (m.Groups["str"].Success)
                        {
                            color = CodeStringCol;
                        }
                        else if (m.Groups["num"].Success)
                        {
                            color = CodeNumberCol;
                        }
                        else if (m.Groups["word"].Success)
                        {
                            var w = m.Groups["word"].Value;
                            if (IsKeyword(w, isSql))
                                color = CodeKeywordCol;
                        }

                        if (color.HasValue)
                        {
                            _codeBox.Select(m.Index, m.Length);
                            _codeBox.SelectionColor = color.Value;
                        }
                    }
                }

                _codeBox.Select(0, 0);
            }
            finally
            {
                _codeBox.ResumeLayout();
            }
        }

        private static bool IsKeyword(string word, bool isSql)
        {
            if (isSql)
                return SqlKeywords.Contains(word);
            return CommonKeywords.Contains(word);
        }

        private static readonly HashSet<string> CommonKeywords = new(StringComparer.Ordinal)
        {
            "abstract", "as", "async", "await", "bool", "break", "byte", "case", "catch", "char", "class",
            "const", "continue", "decimal", "def", "default", "delegate", "do", "double", "elif", "else",
            "enum", "event", "except", "export", "extends", "false", "finally", "float", "fn", "for",
            "foreach", "from", "func", "function", "get", "goto", "if", "implements", "import", "in",
            "init", "int", "interface", "internal", "is", "lambda", "let", "lock", "long", "match",
            "namespace", "new", "None", "null", "object", "override", "package", "params", "pass",
            "private", "protected", "pub", "public", "raise", "readonly", "record", "ref", "required",
            "return", "sealed", "self", "set", "short", "static", "string", "struct", "super", "switch",
            "this", "throw", "true", "True", "False", "try", "type", "typeof", "uint", "ulong", "undefined",
            "using", "var", "virtual", "void", "while", "with", "yield"
        };

        private static readonly HashSet<string> SqlKeywords = new(StringComparer.OrdinalIgnoreCase)
        {
            "SELECT", "FROM", "WHERE", "INSERT", "INTO", "VALUES", "UPDATE", "SET", "DELETE", "CREATE",
            "TABLE", "ALTER", "DROP", "INDEX", "JOIN", "INNER", "LEFT", "RIGHT", "OUTER", "ON", "AS",
            "GROUP", "BY", "ORDER", "ASC", "DESC", "HAVING", "LIMIT", "TOP", "DISTINCT", "AND", "OR",
            "NOT", "NULL", "IS", "IN", "LIKE", "BETWEEN", "CASE", "WHEN", "THEN", "ELSE", "END",
            "PRIMARY", "KEY", "FOREIGN", "REFERENCES", "UNION", "ALL", "COUNT", "SUM", "AVG", "MIN", "MAX"
        };

        public int ComputeHeightForWidth(int width)
        {
            var lines = _code.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var maxLineW = 0;
            foreach (var l in lines)
            {
                var w = TextRenderer.MeasureText(l, CodeFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                if (w > maxLineW) maxLineW = w;
            }

            var needsHScroll = maxLineW > Math.Max(120, width - 28);
            var lineH = Math.Max(
                TextRenderer.MeasureText("Ag", CodeFont, Size.Empty, TextFormatFlags.NoPrefix).Height + 4,
                (int)Math.Ceiling(CodeFont.GetHeight()) + 4);
            var rawCodeH = Math.Max(1, lines.Length) * lineH + (needsHScroll ? 28 : 14);
            var needsVScroll = rawCodeH > 560;
            var codeH = Math.Clamp(rawCodeH, 44, 560);

            _codeBox.ScrollBars = (needsHScroll, needsVScroll) switch
            {
                (true, true) => RichTextBoxScrollBars.Both,
                (true, false) => RichTextBoxScrollBars.Horizontal,
                (false, true) => RichTextBoxScrollBars.Vertical,
                _ => RichTextBoxScrollBars.None
            };

            _copyBtn.Location = new Point(Math.Max(80, width - _copyBtn.Width - 8), 4);
            _codeBox.Bounds = new Rectangle(12, 36, Math.Max(100, width - 24), codeH);
            return 36 + codeH + 12;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(UiTheme.CardSurface);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = UiTheme.CreateRoundedRectPath(rect, 10f);
            using (var fill = new SolidBrush(CodeCardBg))
                g.FillPath(fill, path);

            // Top themed header strip clipped inside rounded top
            var clipState = g.Save();
            g.SetClip(path);
            using (var headBrush = new SolidBrush(CodeHeaderBg))
                g.FillRectangle(headBrush, 0, 0, Width, 31);
            using (var divPen = new Pen(CodeBorderCol, 1f))
                g.DrawLine(divPen, 0, 31, Width, 31);
            g.Restore(clipState);

            using var borderPen = new Pen(CodeBorderCol, 1f);
            g.DrawPath(borderPen, path);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _flashTimer.Stop();
                _flashTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    private sealed class MiniCodeCopyButton : Control
    {
        private bool _hovered;
        private bool _copied;

        public MiniCodeCopyButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            SetCopied(false);
        }

        public void SetCopied(bool copied)
        {
            _copied = copied;
            Text = copied ? LocalizationService.T("ChatCodeCopiedBtn") : LocalizationService.T("ChatCodeCopyBtn");
            var sz = TextRenderer.MeasureText(Text, UiTheme.LabelSm, Size.Empty, TextFormatFlags.NoPrefix);
            Size = new Size(Math.Max(68, sz.Width + 18), 23);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(CodeHeaderBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = UiTheme.CreateRoundedRectPath(rect, 6f);
            var bg = _copied
                ? ColorTranslator.FromHtml("#0F766E")
                : (_hovered
                    ? (UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#334155") : ColorTranslator.FromHtml("#CBD5E1"))
                    : (UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#1E293B") : ColorTranslator.FromHtml("#E2E8F0")));
            var fg = _copied ? Color.White : CodeTextCol;
            using (var fill = new SolidBrush(bg))
                g.FillPath(fill, path);
            using (var border = new Pen(CodeBorderCol, 1f))
                g.DrawPath(border, path);

            TextRenderer.DrawText(
                g,
                Text,
                UiTheme.LabelSm,
                ClientRectangle,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    [GeneratedRegex(@"(?<comment>//[^\n]*|/\*[\s\S]*?\*/)|(?<sqlcomment>--[^\n]*)|(?<hashcomment>#[^\n]*)|(?<jsonkey>""(?:\\.|[^""\\])*""(?=\s*:))|(?<str>""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*')|(?<num>\b\d+(?:\.\d+)?\b)|(?<word>\b[A-Za-z_][A-Za-z0-9_]*\b)", RegexOptions.Compiled)]
    private static partial Regex CodeTokenRegex();

    [GeneratedRegex(@"^(#{1,3})\s+(.+)$", RegexOptions.Compiled)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^(\s*)[-*+•]\s+(.+)$", RegexOptions.Compiled)]
    private static partial Regex BulletRegex();

    [GeneratedRegex(@"^\s*(\d+\.)\s+(.+)$", RegexOptions.Compiled)]
    private static partial Regex NumberedRegex();

    [GeneratedRegex(@"\*\*(?<bold>.+?)\*\*|`(?<code>[^`]+)`", RegexOptions.Compiled)]
    private static partial Regex InlineTokenRegex();
}
