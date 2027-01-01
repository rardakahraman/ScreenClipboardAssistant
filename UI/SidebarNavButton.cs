using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ScreenClipboardAssistant.UI;

public enum SidebarNavIconKind
{
    Overview = 0,
    Templates = 1,
    Voice = 2,
    CloudWeb = 3
}

/// <summary>
/// Web-matched minimalist sidebar navigation button with pure GDI+ vector icon and active cobalt highlight.
/// </summary>
public sealed class SidebarNavButton : Control
{
    private bool _hovered;
    private bool _isActive;

    public SidebarNavIconKind IconKind { get; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive == value) return;
            _isActive = value;
            Invalidate();
        }
    }

    public SidebarNavButton(SidebarNavIconKind iconKind)
    {
        IconKind = iconKind;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.Selectable,
            true);
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        Height = 40;
        Font = UiTheme.LabelLg;
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, 0, 4);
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

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f));
        Color bg;
        Color border;
        Color fg;

        if (_isActive)
        {
            bg = UiTheme.Primary;
            border = UiTheme.Primary;
            fg = UiTheme.OnPrimary;
        }
        else if (_hovered)
        {
            bg = UiTheme.SecondaryButtonBg;
            border = UiTheme.SecondaryButtonBorder;
            fg = UiTheme.TextPrimary;
        }
        else
        {
            bg = Color.Transparent;
            border = Color.Transparent;
            fg = UiTheme.TextSecondary;
        }

        using var path = UiTheme.CreateRoundedRectPath(rect, 8f);
        if (bg != Color.Transparent)
        {
            using var bgBrush = new SolidBrush(bg);
            g.FillPath(bgBrush, path);
        }

        if (border != Color.Transparent)
        {
            using var borderPen = new Pen(border, 1f);
            g.DrawPath(borderPen, path);
        }

        DrawIcon(g, fg);

        var textRect = new Rectangle(38, 0, Math.Max(10, Width - 46), Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            fg,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    private void DrawIcon(Graphics g, Color color)
    {
        using var pen = new Pen(color, 1.6f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        var ox = 13f;
        var oy = (Height - 16f) * 0.5f;

        switch (IconKind)
        {
            case SidebarNavIconKind.Overview:
                using (var r1 = UiTheme.CreateRoundedRectPath(new RectangleF(ox + 1f, oy + 1f, 5.5f, 5.5f), 1.4f))
                using (var r2 = UiTheme.CreateRoundedRectPath(new RectangleF(ox + 9.5f, oy + 1f, 5.5f, 5.5f), 1.4f))
                using (var r3 = UiTheme.CreateRoundedRectPath(new RectangleF(ox + 1f, oy + 9.5f, 5.5f, 5.5f), 1.4f))
                using (var r4 = UiTheme.CreateRoundedRectPath(new RectangleF(ox + 9.5f, oy + 9.5f, 5.5f, 5.5f), 1.4f))
                {
                    g.DrawPath(pen, r1);
                    g.DrawPath(pen, r2);
                    g.DrawPath(pen, r3);
                    g.DrawPath(pen, r4);
                }
                break;

            case SidebarNavIconKind.Templates:
                using (var doc = UiTheme.CreateRoundedRectPath(new RectangleF(ox + 2f, oy + 1f, 12f, 14f), 2f))
                    g.DrawPath(pen, doc);
                g.DrawLine(pen, ox + 5f, oy + 5.5f, ox + 11f, oy + 5.5f);
                g.DrawLine(pen, ox + 5f, oy + 8.8f, ox + 11f, oy + 8.8f);
                g.DrawLine(pen, ox + 5f, oy + 12f, ox + 9f, oy + 12f);
                break;

            case SidebarNavIconKind.Voice:
                using (var mic = UiTheme.CreateRoundedRectPath(new RectangleF(ox + 5.5f, oy + 1.5f, 5f, 8f), 2.5f))
                    g.DrawPath(pen, mic);
                g.DrawArc(pen, ox + 3f, oy + 4.5f, 10f, 8f, 0f, 180f);
                g.DrawLine(pen, ox + 8f, oy + 12.5f, ox + 8f, oy + 15f);
                g.DrawLine(pen, ox + 5.5f, oy + 15f, ox + 10.5f, oy + 15f);
                break;

            case SidebarNavIconKind.CloudWeb:
                // Minimalist globe + latitude/meridian vector icon
                g.DrawEllipse(pen, ox + 1.5f, oy + 1.5f, 13f, 13f);
                g.DrawLine(pen, ox + 1.8f, oy + 8f, ox + 14.2f, oy + 8f);
                g.DrawEllipse(pen, ox + 5f, oy + 1.5f, 6f, 13f);
                break;
        }
    }
}
