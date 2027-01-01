using System.Drawing.Drawing2D;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.UI;

/// <summary>
/// Pure GDI+ 32x32 rounded vector icon badge for the 4 analysis mode cards.
/// </summary>
public sealed class ModeIconBadge : Control
{
    public AnalysisMode Mode { get; }

    public ModeIconBadge(AnalysisMode mode)
    {
        Mode = mode;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor,
            true);
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        Size = new Size(32, 32);
        MinimumSize = new Size(32, 32);
        MaximumSize = new Size(32, 32);
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var (bg, border, stroke) = GetPalette(Mode, UiTheme.IsDarkMode);
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

        using var path = UiTheme.CreateRoundedRectPath(rect, 8f);
        using (var bgBrush = new SolidBrush(bg))
            g.FillPath(bgBrush, path);
        using (var borderPen = new Pen(border, 1f))
            g.DrawPath(borderPen, path);

        using var iconPen = new Pen(stroke, 1.55f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        // 20x20 centered drawing area inside 32x32 badge (offset 6, 6)
        const float ox = 6f;
        const float oy = 6f;

        switch (Mode)
        {
            case AnalysisMode.ErrorAndCodeDebugger:
                // Minimalist </> code vector icon
                g.DrawLines(iconPen, [new PointF(ox + 6.5f, oy + 5.5f), new PointF(ox + 2.5f, oy + 10f), new PointF(ox + 6.5f, oy + 14.5f)]);
                g.DrawLines(iconPen, [new PointF(ox + 13.5f, oy + 5.5f), new PointF(ox + 17.5f, oy + 10f), new PointF(ox + 13.5f, oy + 14.5f)]);
                g.DrawLine(iconPen, ox + 11.4f, oy + 4.5f, ox + 8.6f, oy + 15.5f);
                break;

            case AnalysisMode.TableAndChartExtractor:
                // Minimalist 3x2 table grid icon
                using (var tblPath = UiTheme.CreateRoundedRectPath(new RectangleF(ox + 2.5f, oy + 3.5f, 15f, 13f), 2.5f))
                    g.DrawPath(iconPen, tblPath);
                g.DrawLine(iconPen, ox + 2.5f, oy + 8f, ox + 17.5f, oy + 8f);
                g.DrawLine(iconPen, ox + 2.5f, oy + 12.2f, ox + 17.5f, oy + 12.2f);
                g.DrawLine(iconPen, ox + 8.2f, oy + 8f, ox + 8.2f, oy + 16.5f);
                break;

            case AnalysisMode.AcademicSummaryAndTranslation:
                // Minimalist document + summary lines icon
                using (var docPath = UiTheme.CreateRoundedRectPath(new RectangleF(ox + 3.5f, oy + 2.5f, 13f, 15f), 2.5f))
                    g.DrawPath(iconPen, docPath);
                g.DrawLine(iconPen, ox + 6.5f, oy + 6.8f, ox + 13.5f, oy + 6.8f);
                g.DrawLine(iconPen, ox + 6.5f, oy + 10.2f, ox + 13.5f, oy + 10.2f);
                g.DrawLine(iconPen, ox + 6.5f, oy + 13.6f, ox + 11f, oy + 13.6f);
                break;

            case AnalysisMode.FreeformQA:
                // Minimalist chat bubble + sparkle center
                using (var bubblePath = UiTheme.CreateRoundedRectPath(new RectangleF(ox + 2.5f, oy + 3.2f, 15f, 11.2f), 3.5f))
                    g.DrawPath(iconPen, bubblePath);
                g.DrawLines(iconPen, [new PointF(ox + 6.2f, oy + 14.4f), new PointF(ox + 5.2f, oy + 17.4f), new PointF(ox + 9.4f, oy + 14.4f)]);
                g.DrawLine(iconPen, ox + 10f, oy + 6.6f, ox + 10f, oy + 11f);
                g.DrawLine(iconPen, ox + 7.8f, oy + 8.8f, ox + 12.2f, oy + 8.8f);
                break;
        }
    }

    private static (Color Bg, Color Border, Color Stroke) GetPalette(AnalysisMode mode, bool dark) => mode switch
    {
        AnalysisMode.ErrorAndCodeDebugger => dark
            ? (Color.FromArgb(30, 59, 130, 246), Color.FromArgb(72, 59, 130, 246), ColorTranslator.FromHtml("#60A5FA"))
            : (Color.FromArgb(24, 37, 99, 235), Color.FromArgb(60, 37, 99, 235), ColorTranslator.FromHtml("#1D4ED8")),
        AnalysisMode.TableAndChartExtractor => dark
            ? (Color.FromArgb(28, 16, 185, 129), Color.FromArgb(68, 16, 185, 129), ColorTranslator.FromHtml("#34D399"))
            : (Color.FromArgb(22, 16, 185, 129), Color.FromArgb(56, 5, 150, 105), ColorTranslator.FromHtml("#047857")),
        AnalysisMode.AcademicSummaryAndTranslation => dark
            ? (Color.FromArgb(28, 139, 92, 246), Color.FromArgb(68, 139, 92, 246), ColorTranslator.FromHtml("#A78BFA"))
            : (Color.FromArgb(22, 124, 58, 237), Color.FromArgb(56, 124, 58, 237), ColorTranslator.FromHtml("#6D28D9")),
        _ => dark
            ? (Color.FromArgb(28, 245, 158, 11), Color.FromArgb(68, 245, 158, 11), ColorTranslator.FromHtml("#FBBF24"))
            : (Color.FromArgb(24, 217, 119, 6), Color.FromArgb(58, 180, 83, 9), ColorTranslator.FromHtml("#B45309"))
    };
}
