using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Services;

namespace ScreenClipboardAssistant.UI;

/// <summary>
/// Windows Forms'ta bayrak emojilerinin harf ("TR"/"GB") olarak görünmesini önlemek için
/// GDI+ AntiAlias ile keskin vektörel Türk ve Birleşik Krallık bayrakları çizer.
/// </summary>
public static class FlagIconRenderer
{
    private static Bitmap? _trFlagCache;
    private static Bitmap? _enFlagCache;

    public static Bitmap GetFlagBitmap(string languageCode, int width = 22, int height = 15)
    {
        if (width == 22 && height == 15)
        {
            if (languageCode.Equals("en", StringComparison.OrdinalIgnoreCase))
                return _enFlagCache ??= RenderFlagBitmap("en", 22, 15);
            return _trFlagCache ??= RenderFlagBitmap("tr", 22, 15);
        }

        return RenderFlagBitmap(languageCode, width, height);
    }

    public static Bitmap RenderFlagBitmap(string languageCode, int width = 22, int height = 15)
    {
        var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);
        DrawFlag(g, languageCode, new RectangleF(0.5f, 0.5f, width - 1f, height - 1f));
        return bmp;
    }

    public static void DrawFlag(Graphics g, string languageCode, RectangleF rect)
    {
        using var clip = UiTheme.CreateRoundedRectPath(rect, 2.5f);
        var state = g.Save();
        g.SetClip(clip);

        if (languageCode.Equals("en", StringComparison.OrdinalIgnoreCase))
            DrawUkFlag(g, rect);
        else
            DrawTurkishFlag(g, rect);

        g.Restore(state);

        using var border = new Pen(Color.FromArgb(90, 15, 23, 42), 0.8f);
        g.DrawPath(border, clip);
    }

    private static void DrawTurkishFlag(Graphics g, RectangleF r)
    {
        using (var redBrush = new SolidBrush(ColorTranslator.FromHtml("#E30A17")))
            g.FillRectangle(redBrush, r);

        var h = r.Height;
        // White crescent: outer circle - inner red circle
        var outerR = h * 0.27f;
        var outerCx = r.X + r.Width * 0.37f;
        var cy = r.Y + h * 0.5f;

        using (var whiteBrush = new SolidBrush(Color.White))
            g.FillEllipse(whiteBrush, outerCx - outerR, cy - outerR, outerR * 2f, outerR * 2f);

        var innerR = h * 0.215f;
        var innerCx = outerCx + h * 0.068f;
        using (var redCut = new SolidBrush(ColorTranslator.FromHtml("#E30A17")))
            g.FillEllipse(redCut, innerCx - innerR, cy - innerR, innerR * 2f, innerR * 2f);

        // 5-point white star
        var starCx = r.X + r.Width * 0.61f;
        var starOuter = h * 0.145f;
        var starInner = starOuter * 0.40f;
        var pts = new PointF[10];
        for (var i = 0; i < 10; i++)
        {
            var angle = (-Math.PI / 2.0) + (i * Math.PI / 5.0) - 0.32;
            var rad = (i % 2 == 0) ? starOuter : starInner;
            pts[i] = new PointF(starCx + (float)(Math.Cos(angle) * rad), cy + (float)(Math.Sin(angle) * rad));
        }

        using var starBrush = new SolidBrush(Color.White);
        g.FillPolygon(starBrush, pts);
    }

    private static void DrawUkFlag(Graphics g, RectangleF r)
    {
        using (var blueBrush = new SolidBrush(ColorTranslator.FromHtml("#012169")))
            g.FillRectangle(blueBrush, r);

        var cx = r.X + r.Width / 2f;
        var cy = r.Y + r.Height / 2f;

        // White diagonals
        using (var whiteDiag = new Pen(Color.White, r.Height * 0.22f))
        {
            g.DrawLine(whiteDiag, r.Left, r.Top, r.Right, r.Bottom);
            g.DrawLine(whiteDiag, r.Right, r.Top, r.Left, r.Bottom);
        }

        // Red diagonals
        using (var redDiag = new Pen(ColorTranslator.FromHtml("#C8102E"), r.Height * 0.095f))
        {
            g.DrawLine(redDiag, r.Left, r.Top, r.Right, r.Bottom);
            g.DrawLine(redDiag, r.Right, r.Top, r.Left, r.Bottom);
        }

        // White central cross
        using (var whiteCross = new SolidBrush(Color.White))
        {
            var cw = r.Height * 0.34f;
            g.FillRectangle(whiteCross, cx - cw / 2f, r.Top, cw, r.Height);
            g.FillRectangle(whiteCross, r.Left, cy - cw / 2f, r.Width, cw);
        }

        // Red St George's cross
        using (var redCross = new SolidBrush(ColorTranslator.FromHtml("#C8102E")))
        {
            var rw = r.Height * 0.20f;
            g.FillRectangle(redCross, cx - rw / 2f, r.Top, rw, r.Height);
            g.FillRectangle(redCross, r.Left, cy - rw / 2f, r.Width, rw);
        }
    }
}

/// <summary>
/// Vektörel bayrak ikonu + "TR ▾" / "EN ▾" gösteren tema uyumlu dil seçici butonu.
/// </summary>
public sealed class LanguageSelectorButton : Control
{
    private readonly SettingsStore _settingsStore;
    private readonly ContextMenuStrip _menu = new();
    private bool _hovered;

    public LanguageSelectorButton(SettingsStore settingsStore)
    {
        _settingsStore = settingsStore;

        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Size = new Size(80, 36);
        Margin = new Padding(0, 0, 8, 0);

        BuildMenu();
        LocalizationService.LanguageChanged += OnLanguageOrThemeChanged;
        UiTheme.ThemeChanged += OnLanguageOrThemeChanged;
    }

    private void BuildMenu()
    {
        _menu.Items.Clear();

        var trItem = new ToolStripMenuItem("Türkçe", FlagIconRenderer.GetFlagBitmap("tr"))
        {
            Font = UiTheme.BodyMd
        };
        trItem.Click += (_, _) => LocalizationService.SetLanguage("tr", _settingsStore);

        var enItem = new ToolStripMenuItem("English", FlagIconRenderer.GetFlagBitmap("en"))
        {
            Font = UiTheme.BodyMd
        };
        enItem.Click += (_, _) => LocalizationService.SetLanguage("en", _settingsStore);

        _menu.Items.Add(trItem);
        _menu.Items.Add(enItem);
        ApplyMenuTheme();
    }

    private void ApplyMenuTheme()
    {
        _menu.BackColor = UiTheme.CardSurface;
        _menu.ForeColor = UiTheme.TextPrimary;
        foreach (ToolStripItem item in _menu.Items)
        {
            item.BackColor = UiTheme.CardSurface;
            item.ForeColor = UiTheme.TextPrimary;
        }
    }

    private void OnLanguageOrThemeChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(() => { ApplyMenuTheme(); Invalidate(); });
        else { ApplyMenuTheme(); Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        ApplyMenuTheme();
        _menu.Show(this, new Point(0, Height + 2));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        if (Parent is not null)
        {
            var parentBg = Parent is RoundedCardPanel card ? card.GetCurrentFillColor() : Parent.BackColor;
            using var clear = new SolidBrush(parentBg == Color.Transparent ? UiTheme.Surface : parentBg);
            g.FillRectangle(clear, ClientRectangle);
        }

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        var bg = _hovered ? UiTheme.SecondaryButtonHoverBg : UiTheme.SecondaryButtonBg;
        var border = _hovered ? UiTheme.SecondaryButtonHoverBorder : UiTheme.SecondaryButtonBorder;
        using var path = UiTheme.CreateRoundedRectPath(rect, 8f);
        using (var bgBrush = new SolidBrush(bg))
            g.FillPath(bgBrush, path);
        using (var pen = new Pen(border, 1f))
            g.DrawPath(pen, path);

        var lang = LocalizationService.CurrentLanguage;
        var flagRect = new RectangleF(10f, (Height - 15f) / 2f, 22f, 15f);
        FlagIconRenderer.DrawFlag(g, lang, flagRect);

        var label = lang.Equals("en", StringComparison.OrdinalIgnoreCase) ? "EN ▾" : "TR ▾";
        var textRect = new Rectangle(36, 0, Width - 40, Height);
        TextRenderer.DrawText(g, label, UiTheme.LabelLg, textRect, UiTheme.TextPrimary,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            LocalizationService.LanguageChanged -= OnLanguageOrThemeChanged;
            UiTheme.ThemeChanged -= OnLanguageOrThemeChanged;
            _menu.Dispose();
        }
        base.Dispose(disposing);
    }
}
