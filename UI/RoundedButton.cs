using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ScreenClipboardAssistant.UI;

/// <summary>
/// Standart WinForms Button'ın yerel Win32 kenarlık/odak dikdörtgeninden kaynaklanan
/// siyah köşe artefaktlarını tamamen önlemek için doğrudan Control sınıfından türetilen,
/// base.OnPaint çağırmayan saf GDI+ AntiAlias yuvarlatılmış buton kontrolü.
/// </summary>
public sealed class RoundedButton : Control, IButtonControl
{
    private StitchButtonVariant _variant = StitchButtonVariant.Primary;
    private bool _hovered;
    private bool _pressed;
    private bool _isSelectedTab;
    private bool _isDefault;
    private DialogResult _dialogResult = DialogResult.None;

    public RoundedButton()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable |
            ControlStyles.StandardClick |
            ControlStyles.SupportsTransparentBackColor,
            true);
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        Font = UiTheme.LabelLg;
        Height = 36;
        Padding = new Padding(14, 0, 14, 0);
        BackColor = Color.Transparent;
        TabStop = true;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public StitchButtonVariant Variant
    {
        get => _variant;
        set { _variant = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 8;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsSelectedTab
    {
        get => _isSelectedTab;
        set { _isSelectedTab = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool UseMnemonic { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DialogResult DialogResult
    {
        get => _dialogResult;
        set => _dialogResult = value;
    }

    [AllowNull]
    public override string Text
    {
        get => base.Text;
        set
        {
            base.Text = value ?? string.Empty;
            Invalidate();
        }
    }

    public void NotifyDefault(bool value)
    {
        if (_isDefault == value) return;
        _isDefault = value;
        Invalidate();
    }

    public void PerformClick()
    {
        if (CanSelect && Enabled && Visible)
            OnClick(EventArgs.Empty);
    }

    public void SizeToContent(int minWidth = 84, int extraPadding = 28)
    {
        var size = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix);
        Width = Math.Max(minWidth, size.Width + extraPadding);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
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
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && Enabled)
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_pressed)
        {
            _pressed = false;
            Invalidate();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (_pressed && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
        {
            _pressed = false;
            Invalidate();
            PerformClick();
        }
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        // Intentionally empty: OnPaint clears the entire surface with the exact parent background color.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.ResolveOpaqueParentBackColor(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var (bg, fg, border) = ResolveColors();
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f));

        using var path = UiTheme.CreateRoundedRectPath(rect, CornerRadius);
        if (bg != Color.Transparent)
        {
            using var bgBrush = new SolidBrush(bg);
            g.FillPath(bgBrush, path);
        }

        if (border != Color.Transparent)
        {
            using var pen = new Pen(border, _isDefault && _variant == StitchButtonVariant.Primary ? 1.4f : 1f);
            g.DrawPath(pen, path);
        }

        TextRenderer.DrawText(
            g,
            Text,
            Font,
            ClientRectangle,
            fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    private (Color Bg, Color Fg, Color Border) ResolveColors()
    {
        if (!Enabled)
            return (UiTheme.DisabledButtonBg, UiTheme.DisabledButtonFg, UiTheme.DisabledButtonBorder);

        var secondaryBorder = _hovered || _pressed
            ? UiTheme.SecondaryButtonHoverBorder
            : UiTheme.SecondaryButtonBorder;

        return _variant switch
        {
            StitchButtonVariant.Primary =>
                (_pressed
                    ? UiTheme.PrimaryHover
                    : (_hovered ? UiTheme.PrimaryHover : UiTheme.Primary),
                 UiTheme.OnPrimary,
                 Color.Transparent),

            StitchButtonVariant.Secondary =>
                (_pressed || _hovered ? UiTheme.SecondaryButtonHoverBg : UiTheme.SecondaryButtonBg,
                 UiTheme.TextPrimary,
                 secondaryBorder),

            StitchButtonVariant.Destructive =>
                (_pressed || _hovered ? UiTheme.Error : UiTheme.ErrorContainer,
                 _pressed || _hovered ? UiTheme.OnPrimary : UiTheme.OnErrorContainer,
                 _pressed || _hovered ? Color.Transparent : UiTheme.Border),

            StitchButtonVariant.IconButton =>
                (_pressed || _hovered ? UiTheme.SecondaryButtonHoverBg : UiTheme.SecondaryButtonBg,
                 UiTheme.TextPrimary,
                 secondaryBorder),

            StitchButtonVariant.SegmentedTab => _isSelectedTab
                ? (UiTheme.Primary, UiTheme.OnPrimary, Color.Transparent)
                : (_hovered ? UiTheme.SecondaryButtonBg : Color.Transparent,
                   _hovered ? UiTheme.TextPrimary : UiTheme.TextSecondary,
                   Color.Transparent),

            _ => (UiTheme.Primary, UiTheme.OnPrimary, Color.Transparent)
        };
    }
}
