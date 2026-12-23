using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace ScreenClipboardAssistant.UI;

/// <summary>
/// RichTextBox tabanlı, Koyu/Açık tema uyumlu Markdown görüntüleyici.
/// #, ##, ### başlıkları, **kalın** metinleri, madde işaretlerini ve kod bloklarını
/// ham işaretçileri gizleyerek okunaklı biçimde render eder.
/// </summary>
public sealed partial class MarkdownOutputViewer : Panel
{
    private readonly RichTextBox _rtb = new();
    private string _rawMarkdown = string.Empty;

    private static readonly Font H1Font = new(UiTheme.HeadlineLg.FontFamily, 13.5f, FontStyle.Bold);
    private static readonly Font H2Font = new(UiTheme.HeadlineMd.FontFamily, 12f, FontStyle.Bold);
    private static readonly Font H3Font = new(UiTheme.TitleMd.FontFamily, 10.75f, FontStyle.Bold);
    private static readonly Font BodyRegularFont = new(UiTheme.BodyLg.FontFamily, 10f, FontStyle.Regular);
    private static readonly Font BodyBoldFont = new(UiTheme.BodyLg.FontFamily, 10f, FontStyle.Bold);
    private static readonly Font CodeFont = new(UiTheme.MonoMd.FontFamily, 9.25f, FontStyle.Regular);

    public MarkdownOutputViewer()
    {
        DoubleBuffered = true;
        Padding = new Padding(14, 12, 14, 12);

        _rtb.Dock = DockStyle.Fill;
        _rtb.ReadOnly = true;
        _rtb.BorderStyle = BorderStyle.None;
        _rtb.DetectUrls = true;
        _rtb.ScrollBars = RichTextBoxScrollBars.Vertical;
        _rtb.WordWrap = true;
        _rtb.Font = BodyRegularFont;

        Controls.Add(_rtb);
        ApplyTheme();
    }

    public string RawMarkdown => _rawMarkdown;

    public void SetMarkdown(string? markdown)
    {
        _rawMarkdown = markdown ?? string.Empty;
        RenderMarkdown(_rawMarkdown);
    }

    public void BeginStreaming()
    {
        _rawMarkdown = string.Empty;
        _rtb.Clear();
        _rtb.SelectionStart = 0;
        _rtb.SelectionLength = 0;
        _rtb.SelectionFont = BodyRegularFont;
        _rtb.SelectionColor = UiTheme.TextPrimary;
        _rtb.SelectionBackColor = UiTheme.SurfaceLow;
    }

    public void BeginStreamingFollowUp(string question)
    {
        var header = $"\n\n---\n\n### Soru: {question.Trim()}\n\n";
        _rawMarkdown = string.IsNullOrWhiteSpace(_rawMarkdown)
            ? header.TrimStart()
            : _rawMarkdown + header;

        RenderMarkdown(_rawMarkdown);
        _rtb.SelectionStart = _rtb.TextLength;
        _rtb.SelectionLength = 0;
        _rtb.ScrollToCaret();
    }

    public void AppendStreamingDelta(string delta)
    {
        if (string.IsNullOrEmpty(delta)) return;
        _rawMarkdown += delta;

        _rtb.SelectionStart = _rtb.TextLength;
        _rtb.SelectionLength = 0;
        _rtb.SelectionFont = BodyRegularFont;
        _rtb.SelectionColor = UiTheme.TextPrimary;
        _rtb.SelectionBackColor = UiTheme.SurfaceLow;
        _rtb.AppendText(delta);
        _rtb.ScrollToCaret();
    }

    public void AppendFollowUpTurn(string question, string answerMarkdown)
    {
        var addition = $"\n\n---\n\n### Soru: {question.Trim()}\n\n{answerMarkdown.Trim()}";
        _rawMarkdown = string.IsNullOrWhiteSpace(_rawMarkdown)
            ? addition.TrimStart()
            : _rawMarkdown + addition;

        RenderMarkdown(_rawMarkdown);
        _rtb.SelectionStart = _rtb.TextLength;
        _rtb.ScrollToCaret();
    }

    public string GetCleanPlainText() => StripMarkdownToPlainText(_rawMarkdown);

    public void ApplyTheme()
    {
        BackColor = UiTheme.SurfaceLow;
        _rtb.BackColor = UiTheme.SurfaceLow;
        _rtb.ForeColor = UiTheme.TextPrimary;
        UiTheme.ApplyScrollbarTheme(_rtb);
        RenderMarkdown(_rawMarkdown);
    }

    private void RenderMarkdown(string markdown)
    {
        _rtb.SuspendLayout();
        try
        {
            _rtb.Clear();
            if (string.IsNullOrEmpty(markdown))
                return;

            var headingColor = UiTheme.IsDarkMode
                ? ColorTranslator.FromHtml("#3B82F6")
                : ColorTranslator.FromHtml("#1E3A8A");
            var codeBg = UiTheme.IsDarkMode
                ? ColorTranslator.FromHtml("#1E293B")
                : ColorTranslator.FromHtml("#E2E8F0");
            var inlineCodeBg = UiTheme.IsDarkMode
                ? ColorTranslator.FromHtml("#1E293B")
                : ColorTranslator.FromHtml("#E2E8F0");
            var codeFg = UiTheme.IsDarkMode
                ? ColorTranslator.FromHtml("#E2E8F0")
                : ColorTranslator.FromHtml("#0F172A");

            var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var inCodeBlock = false;
            var codeBuffer = new List<string>();

            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var trimmed = line.Trim();

                if (trimmed.StartsWith("```", StringComparison.Ordinal))
                {
                    if (!inCodeBlock)
                    {
                        inCodeBlock = true;
                        codeBuffer.Clear();
                    }
                    else
                    {
                        inCodeBlock = false;
                        AppendCodeBlock(codeBuffer, codeBg, codeFg);
                        codeBuffer.Clear();
                    }
                    continue;
                }

                if (inCodeBlock)
                {
                    codeBuffer.Add(line);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(trimmed))
                {
                    if (_rtb.TextLength > 0)
                        AppendSegment("\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.SurfaceLow);
                    continue;
                }

                if (trimmed is "---" or "***" or "___" || trimmed.All(c => c == '─'))
                {
                    AppendParagraphBreak();
                    AppendSegment("────────────────────────────────────────────────────", UiTheme.MonoSm, UiTheme.Border, UiTheme.SurfaceLow);
                    AppendParagraphBreak();
                    continue;
                }

                // Headings (#, ##, ###)
                var headingMatch = HeadingRegex().Match(trimmed);
                if (headingMatch.Success)
                {
                    var level = headingMatch.Groups[1].Value.Length;
                    var headingText = CleanInlineMarkers(headingMatch.Groups[2].Value.Trim());
                    var font = level switch
                    {
                        1 => H1Font,
                        2 => H2Font,
                        _ => H3Font
                    };

                    if (_rtb.TextLength > 0)
                        AppendSegment("\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.SurfaceLow);

                    SetParagraphIndent(0, 0);
                    AppendSegment(headingText + "\n", font, headingColor, UiTheme.SurfaceLow);
                    continue;
                }

                // Bullet items (- item, * item, • item)
                var bulletMatch = BulletRegex().Match(line);
                if (bulletMatch.Success)
                {
                    var indentSpaces = bulletMatch.Groups[1].Value.Length;
                    var leftIndent = 14 + Math.Min(indentSpaces, 6) * 4;
                    SetParagraphIndent(leftIndent, 14);
                    AppendSegment("• ", BodyBoldFont, headingColor, UiTheme.SurfaceLow);
                    AppendInlineFormatted(bulletMatch.Groups[2].Value.Trim(), UiTheme.TextPrimary, inlineCodeBg);
                    AppendSegment("\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.SurfaceLow);
                    continue;
                }

                // Numbered list items (1. item)
                var numberedMatch = NumberedRegex().Match(line);
                if (numberedMatch.Success)
                {
                    SetParagraphIndent(14, 18);
                    AppendSegment(numberedMatch.Groups[1].Value + " ", BodyBoldFont, headingColor, UiTheme.SurfaceLow);
                    AppendInlineFormatted(numberedMatch.Groups[2].Value.Trim(), UiTheme.TextPrimary, inlineCodeBg);
                    AppendSegment("\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.SurfaceLow);
                    continue;
                }

                // Normal paragraph
                SetParagraphIndent(0, 0);
                AppendInlineFormatted(trimmed, UiTheme.TextPrimary, inlineCodeBg);
                AppendSegment("\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.SurfaceLow);
            }

            // Flush unclosed fenced block if any
            if (inCodeBlock && codeBuffer.Count > 0)
                AppendCodeBlock(codeBuffer, codeBg, codeFg);

            ApplyComfortableLineSpacing();
            _rtb.SelectionStart = 0;
            _rtb.SelectionLength = 0;
        }
        finally
        {
            _rtb.ResumeLayout();
        }
    }

    private void AppendCodeBlock(List<string> codeLines, Color codeBg, Color codeFg)
    {
        if (codeLines.Count == 0) return;

        if (_rtb.TextLength > 0)
            AppendSegment("\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.SurfaceLow);

        SetParagraphIndent(12, 0);
        foreach (var codeLine in codeLines)
        {
            AppendSegment(" " + codeLine + " \n", CodeFont, codeFg, codeBg);
        }

        SetParagraphIndent(0, 0);
        AppendSegment("\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.SurfaceLow);
    }

    private void AppendInlineFormatted(string text, Color defaultColor, Color inlineCodeBg)
    {
        var lastIndex = 0;
        foreach (Match m in InlineTokenRegex().Matches(text))
        {
            if (m.Index > lastIndex)
            {
                AppendSegment(text[lastIndex..m.Index], BodyRegularFont, defaultColor, UiTheme.SurfaceLow);
            }

            if (m.Groups["bold"].Success)
            {
                AppendSegment(m.Groups["bold"].Value, BodyBoldFont, UiTheme.TextPrimary, UiTheme.SurfaceLow);
            }
            else if (m.Groups["code"].Success)
            {
                AppendSegment(" " + m.Groups["code"].Value + " ", CodeFont, UiTheme.TextPrimary, inlineCodeBg);
            }

            lastIndex = m.Index + m.Length;
        }

        if (lastIndex < text.Length)
        {
            AppendSegment(text[lastIndex..], BodyRegularFont, defaultColor, UiTheme.SurfaceLow);
        }
    }

    private void AppendSegment(string text, Font font, Color foreColor, Color backColor)
    {
        _rtb.SelectionStart = _rtb.TextLength;
        _rtb.SelectionLength = 0;
        _rtb.SelectionFont = font;
        _rtb.SelectionColor = foreColor;
        _rtb.SelectionBackColor = backColor;
        _rtb.AppendText(text);
    }

    private void AppendParagraphBreak()
    {
        if (_rtb.TextLength > 0)
            AppendSegment("\n", BodyRegularFont, UiTheme.TextPrimary, UiTheme.SurfaceLow);
    }

    private void SetParagraphIndent(int leftIndent, int hangingIndent)
    {
        _rtb.SelectionStart = _rtb.TextLength;
        _rtb.SelectionLength = 0;
        _rtb.SelectionIndent = leftIndent;
        _rtb.SelectionHangingIndent = hangingIndent;
    }

    private void ApplyComfortableLineSpacing()
    {
        if (!_rtb.IsHandleCreated) return;
        _rtb.SelectAll();
        var fmt = new ParaFormat2
        {
            cbSize = Marshal.SizeOf<ParaFormat2>(),
            dwMask = 0x00000100, // PFM_LINESPACING
            bLineSpacingRule = 5, // Multiple (in 20ths of a line)
            dyLineSpacing = 25    // ~1.25x comfortable line spacing
        };
        SendMessage(_rtb.Handle, 0x0447, IntPtr.Zero, ref fmt); // EM_SETPARAFORMAT
    }

    public static string StripMarkdownToPlainText(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return string.Empty;

        var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var sb = new StringBuilder();
        var inCode = false;

        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                inCode = !inCode;
                continue;
            }

            if (inCode)
            {
                sb.AppendLine(rawLine);
                continue;
            }

            var headingMatch = HeadingRegex().Match(trimmed);
            if (headingMatch.Success)
            {
                sb.AppendLine(CleanInlineMarkers(headingMatch.Groups[2].Value.Trim()));
                continue;
            }

            var bulletMatch = BulletRegex().Match(rawLine);
            if (bulletMatch.Success)
            {
                sb.AppendLine("• " + CleanInlineMarkers(bulletMatch.Groups[2].Value.Trim()));
                continue;
            }

            sb.AppendLine(CleanInlineMarkers(rawLine));
        }

        return sb.ToString().Trim();
    }

    private static string CleanInlineMarkers(string input)
    {
        var result = InlineTokenRegex().Replace(input, m =>
            m.Groups["bold"].Success ? m.Groups["bold"].Value : m.Groups["code"].Value);
        return result;
    }

    [GeneratedRegex(@"^(#{1,3})\s+(.+)$", RegexOptions.Compiled)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^(\s*)[-*•]\s+(.+)$", RegexOptions.Compiled)]
    private static partial Regex BulletRegex();

    [GeneratedRegex(@"^\s*(\d+\.)\s+(.+)$", RegexOptions.Compiled)]
    private static partial Regex NumberedRegex();

    [GeneratedRegex(@"\*\*(?<bold>.+?)\*\*|`(?<code>[^`]+)`", RegexOptions.Compiled)]
    private static partial Regex InlineTokenRegex();

    [StructLayout(LayoutKind.Sequential)]
    private struct ParaFormat2
    {
        public int cbSize;
        public uint dwMask;
        public short wNumbering;
        public short wReserved;
        public int dxStartIndent;
        public int dxRightIndent;
        public int dxOffset;
        public short wAlignment;
        public short cTabCount;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public int[] rgxTabs;
        public int dySpaceBefore;
        public int dySpaceAfter;
        public int dyLineSpacing;
        public short sStyle;
        public byte bLineSpacingRule;
        public byte bOutlineLevel;
        public short wShadingWeight;
        public short wShadingStyle;
        public short wNumberingStart;
        public short wNumberingStyle;
        public short wNumberingTab;
        public short wBorderSpace;
        public short wBorderWidth;
        public short wBorders;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref ParaFormat2 lParam);
}
