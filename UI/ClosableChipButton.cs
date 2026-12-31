using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ScreenClipboardAssistant.UI;

/// <summary>
/// Pure GDI+ double-buffered rounded chip with an integrated muted-to-soft-red close ('×') button.
/// Replaces separate chip + red destructive box pairs for prompt templates and active template pills.
/// </summary>
public sealed class ClosableChipButton : Control
{
    private const int CloseHitSize = 20;
    private const int CloseRightInset = 5;

    private bool _isSelected;
    private bool _showDot;
    private int _cornerRadius = 8;
    private bool _hovered;
    private bool _closeHovered;
    private bool _pressed;
    private bool _closePressed;

    public event EventHandler? ChipClicked;
    public event EventHandler? CloseClicked;

    public ClosableChipButton()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable |
            ControlStyles.SupportsTransparentBackColor,
            true);
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        Font = UiTheme.LabelSm;
        Height = 30;
        BackColor = Color.Transparent;
        TabStop = true;
        Margin = new Padding(0, 0, 8, 4);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowDot
    {
        get => _showDot;
        set
        {
            if (_showDot == value) return;
            _showDot = value;
            RecalculateSize();
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius
    {
        get => _cornerRadius;
        set
        {
            if (_cornerRadius == value) return;
            _cornerRadius = Math.Max(2, value);
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool UseMnemonic { get; set; }

    [AllowNull]
    public override string Text
    {
        get => base.Text;
        set
        {
            base.Text = value ?? string.Empty;
            RecalculateSize();
            Invalidate();
        }
    }

    public Rectangle CloseRect
    {
        get
        {
            var x = Math.Max(0, Width - CloseRightInset - CloseHitSize);
            var y = Math.Max(0, (Height - CloseHitSize) / 2);
            return new Rectangle(x, y, CloseHitSize, CloseHitSize);
        }
    }

    public void SizeToContent(int minWidth = 76, int maxWidth = 340)
    {
        var measured = TextRenderer.MeasureText(Text ?? string.Empty, Font, Size.Empty, TextFormatFlags.NoPrefix);
        var leftPad = _showDot ? 22 : 11;
        var rightReserve = CloseRightInset + CloseHitSize + 6;
        Width = Math.Clamp(measured.Width + leftPad + rightReserve, minWidth, Math.Max(minWidth, maxWidth));
    }

    private void RecalculateSize() => SizeToContent();

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        RecalculateSize();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        UpdateCloseHover(PointToClient(Cursor.Position));
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (UpdateCloseHover(e.Location))
            Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _closeHovered = false;
        _pressed = false;
        _closePressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !Enabled)
            return;

        Focus();
        if (CloseRect.Contains(e.Location))
        {
            _closePressed = true;
            _pressed = false;
        }
        else
        {
            _pressed = true;
            _closePressed = false;
        }
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left)
            return;

        var wasPressed = _pressed;
        var wasClosePressed = _closePressed;
        _pressed = false;
        _closePressed = false;
        Invalidate();

        if (!Enabled || !ClientRectangle.Contains(e.Location))
            return;

        if (wasClosePressed && CloseRect.Contains(e.Location))
            CloseClicked?.Invoke(this, EventArgs.Empty);
        else if (wasPressed && !CloseRect.Contains(e.Location))
            ChipClicked?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Enabled) return;

        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            _pressed = true;
            Invalidate();
        }
        else if (e.KeyCode == Keys.Delete)
        {
            e.Handled = true;
            CloseClicked?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (_pressed && e.KeyCode is Keys.Space or Keys.Enter)
        {
            _pressed = false;
            Invalidate();
            if (Enabled)
                ChipClicked?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool UpdateCloseHover(Point pt)
    {
        var next = CloseRect.Contains(pt);
        if (_closeHovered == next)
            return false;
        _closeHovered = next;
        return true;
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        // Intentionally empty: OnPaint clears corners with exact opaque parent background color.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.ResolveOpaqueParentBackColor(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f));
        var chipBodyHovered = _hovered && !_closeHovered;

        Color bg;
        Color border;
        Color fg;
        if (!Enabled)
        {
            bg = UiTheme.DisabledButtonBg;
            border = UiTheme.DisabledButtonBorder;
            fg = UiTheme.DisabledButtonFg;
        }
        else if (_isSelected)
        {
            bg = UiTheme.PrimarySoft;
            border = UiTheme.Primary;
            fg = UiTheme.IsDarkMode ? UiTheme.TextPrimary : UiTheme.Primary;
        }
        else
        {
            bg = chipBodyHovered || _pressed ? UiTheme.SecondaryButtonHoverBg : UiTheme.SecondaryButtonBg;
            border = chipBodyHovered || _pressed ? UiTheme.BorderHover : UiTheme.SecondaryButtonBorder;
            fg = UiTheme.TextPrimary;
        }

        using var path = UiTheme.CreateRoundedRectPath(rect, _cornerRadius);
        using (var bgBrush = new SolidBrush(bg))
            g.FillPath(bgBrush, path);
        using (var borderPen = new Pen(border, 1f))
            g.DrawPath(borderPen, path);

        var textLeft = 11;
        if (_showDot)
        {
            var dotColor = _isSelected ? UiTheme.Primary : UiTheme.Secondary;
            using var dotBrush = new SolidBrush(dotColor);
            g.FillEllipse(dotBrush, 10f, (Height - 7f) / 2f, 7f, 7f);
            textLeft = 22;
        }

        var closeRect = CloseRect;
        var textWidth = Math.Max(12, closeRect.Left - textLeft - 4);
        var textRect = new Rectangle(textLeft, 0, textWidth, Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            fg,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        // Integrated '×' close zone: no box normally, soft red circular backdrop + red '×' on hover
        if (_closeHovered && Enabled)
        {
            var circleRect = RectangleF.Inflate(closeRect, -1f, -1f);
            var softRedBg = UiTheme.IsDarkMode
                ? Color.FromArgb(40, 239, 68, 68)
                : Color.FromArgb(26, 220, 38, 38);
            using var closeBgBrush = new SolidBrush(softRedBg);
            g.FillEllipse(closeBgBrush, circleRect);
        }

        var xColor = _closeHovered && Enabled ? UiTheme.Error : UiTheme.TextMuted;
        var cx = closeRect.Left + closeRect.Width / 2f;
        var cy = closeRect.Top + closeRect.Height / 2f;
        const float half = 3.5f;
        using var xPen = new Pen(xColor, 1.4f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawLine(xPen, cx - half, cy - half, cx + half, cy + half);
        g.DrawLine(xPen, cx + half, cy - half, cx - half, cy + half);
    }
}
