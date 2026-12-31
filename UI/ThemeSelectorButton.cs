using System.Drawing.Drawing2D;
using System.Drawing.Text;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Models;
using ScreenClipboardAssistant.Services;

namespace ScreenClipboardAssistant.UI;

/// <summary>
/// Header theme dropdown selector visually identical to LanguageSelectorButton (TR ▾),
/// offering Dark Theme, Light Theme, and Follow System with zero system sounds.
/// </summary>
public sealed class ThemeSelectorButton : Control
{
    private readonly SettingsStore _settingsStore;
    private readonly ContextMenuStrip _menu = new() { ShowImageMargin = false };
    private bool _hovered;

    public ThemeSelectorButton(SettingsStore settingsStore)
    {
        _settingsStore = settingsStore;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor,
            true);
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Height = 36;
        Margin = new Padding(0, 0, 8, 0);

        BuildMenu();
        UpdateButtonWidth();

        LocalizationService.LanguageChanged += OnLanguageOrThemeChanged;
        UiTheme.ThemeChanged += OnLanguageOrThemeChanged;
    }

    public void RefreshVisualState()
    {
        if (IsDisposed || Disposing) return;
        BuildMenu();
        UpdateButtonWidth();
        Invalidate();
    }

    private void BuildMenu()
    {
        _menu.Items.Clear();

        AddModeItem(AppThemeMode.Dark, LocalizationService.T("ThemeModeDark"));
        AddModeItem(AppThemeMode.Light, LocalizationService.T("ThemeModeLight"));
        AddModeItem(AppThemeMode.System, LocalizationService.T("ThemeModeSystem"));

        ApplyMenuTheme();
    }

    private void AddModeItem(AppThemeMode mode, string title)
    {
        var active = UiTheme.CurrentThemeMode == mode;
        var prefix = active ? "●  " : "    ";
        var item = new ToolStripMenuItem(prefix + title)
        {
            Font = active ? UiTheme.LabelLg : UiTheme.BodyMd,
            Tag = mode
        };
        item.Click += (_, _) => UiTheme.SetThemeMode(mode, _settingsStore);
        _menu.Items.Add(item);
    }

    private void ApplyMenuTheme()
    {
        _menu.BackColor = UiTheme.CardSurface;
        _menu.ForeColor = UiTheme.TextPrimary;
        foreach (ToolStripItem item in _menu.Items)
        {
            item.BackColor = UiTheme.CardSurface;
            var isSelected = item.Tag is AppThemeMode m && m == UiTheme.CurrentThemeMode;
            item.ForeColor = isSelected ? UiTheme.Primary : UiTheme.TextPrimary;
        }
    }

    private string GetShortLabel() => UiTheme.CurrentThemeMode switch
    {
        AppThemeMode.Dark => LocalizationService.T("ThemeShortDark"),
        AppThemeMode.Light => LocalizationService.T("ThemeShortLight"),
        _ => LocalizationService.T("ThemeShortSystem")
    };

    private void UpdateButtonWidth()
    {
        var label = $"{GetShortLabel()} ▾";
        var textW = TextRenderer.MeasureText(label, UiTheme.LabelLg, Size.Empty, TextFormatFlags.NoPrefix).Width;
        var targetW = Math.Max(88, 10 + 16 + 7 + textW + 10);
        if (Width != targetW)
            Width = targetW;
    }

    private void OnLanguageOrThemeChanged()
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
            BeginInvoke(RefreshVisualState);
        else
            RefreshVisualState();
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
        BuildMenu();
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

        // Crisp GDI+ theme icon (15x15) on the left
        var iconCenter = new PointF(17.5f, Height * 0.5f);
        DrawThemeIcon(g, iconCenter, UiTheme.CurrentThemeMode, UiTheme.TextPrimary);

        var label = $"{GetShortLabel()} ▾";
        var textRect = new Rectangle(32, 0, Math.Max(20, Width - 36), Height);
        TextRenderer.DrawText(
            g,
            label,
            UiTheme.LabelLg,
            textRect,
            UiTheme.TextPrimary,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
    }

    private static void DrawThemeIcon(Graphics g, PointF c, AppThemeMode mode, Color fg)
    {
        using var pen = new Pen(fg, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var fill = new SolidBrush(fg);

        switch (mode)
        {
            case AppThemeMode.Dark:
                // Crescent moon
                using (var outer = new GraphicsPath())
                {
                    outer.AddArc(c.X - 5.5f, c.Y - 5.5f, 11f, 11f, 35, 250);
                    outer.AddArc(c.X - 2.5f, c.Y - 5.8f, 9f, 9f, 240, -170);
                    outer.CloseFigure();
                    g.FillPath(fill, outer);
                }
                break;

            case AppThemeMode.Light:
                // Sun core + 8 short rays
                g.FillEllipse(fill, c.X - 2.8f, c.Y - 2.8f, 5.6f, 5.6f);
                for (var i = 0; i < 8; i++)
                {
                    var ang = i * (MathF.PI / 4f);
                    var x1 = c.X + MathF.Cos(ang) * 4.5f;
                    var y1 = c.Y + MathF.Sin(ang) * 4.5f;
                    var x2 = c.X + MathF.Cos(ang) * 6.4f;
                    var y2 = c.Y + MathF.Sin(ang) * 6.4f;
                    g.DrawLine(pen, x1, y1, x2, y2);
                }
                break;

            default:
                // Follow System: split half-filled contrast circle
                g.DrawEllipse(pen, c.X - 5.5f, c.Y - 5.5f, 11f, 11f);
                g.FillPie(fill, c.X - 5.5f, c.Y - 5.5f, 11f, 11f, -90, 180);
                break;
        }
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
