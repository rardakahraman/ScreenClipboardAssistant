using System.Drawing.Drawing2D;
using ScreenClipboardAssistant.Services;

namespace ScreenClipboardAssistant.UI;

public enum TabStatusIndicator
{
    None = 0,
    Idle = 1,
    Streaming = 2,
    Recording = 3,
    Completed = 4,
    Error = 5
}

public sealed class BrowserTabItem
{
    public required string Id { get; init; }
    public string Title { get; set; } = string.Empty;
    public string TooltipText { get; set; } = string.Empty;
    public bool IsPinned { get; init; }
    public TabStatusIndicator Status { get; set; } = TabStatusIndicator.None;
    public object? Tag { get; set; }
}

/// <summary>
/// Chrome/Edge tarzı çift tamponlamalı, PerMonitorV2 DPI uyumlu ve taşmasız sekme çubuğu.
/// Sabit Kontrol Paneli sekmesi + en fazla 8 dinamik sekme + hızlı yeni işlem (+) butonu içerir.
/// </summary>
public sealed class ChromeTabStrip : Control
{
    private readonly List<BrowserTabItem> _tabs = [];
    private readonly List<Rectangle> _tabRects = [];
    private readonly List<Rectangle> _closeRects = [];
    private readonly ToolTip _toolTip = new();

    private string? _activeTabId;
    private int _hoverTabIndex = -1;
    private int _hoverCloseIndex = -1;
    private bool _hoverPlus;
    private Rectangle _plusRect;
    private string _lastTooltipText = string.Empty;

    public event Action<string>? TabSelected;
    public event Action<string>? TabCloseRequested;
    public event Action<Point>? NewTabButtonClicked;

    public ChromeTabStrip()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            true);
        DoubleBuffered = true;
        Height = ScalePx(38);
        Font = UiTheme.LabelSm;
        TabStop = false;
    }

    public IReadOnlyList<BrowserTabItem> Tabs => _tabs;
    public string? ActiveTabId => _activeTabId;

    private int ScalePx(int px) => Math.Max(1, (int)Math.Round(px * (DeviceDpi / 96f)));

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        Height = ScalePx(38);
        RecalculateLayout();
        Invalidate();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        RecalculateLayout();
    }

    public void AddTab(BrowserTabItem item, bool activate = false)
    {
        _tabs.Add(item);
        if (activate || _activeTabId is null)
            _activeTabId = item.Id;
        RecalculateLayout();
        Invalidate();
    }

    public bool RemoveTab(string tabId)
    {
        var idx = _tabs.FindIndex(t => t.Id == tabId);
        if (idx < 0 || _tabs[idx].IsPinned)
            return false;

        _tabs.RemoveAt(idx);
        if (_activeTabId == tabId)
        {
            if (idx < _tabs.Count)
                _activeTabId = _tabs[idx].Id;
            else if (idx - 1 >= 0)
                _activeTabId = _tabs[idx - 1].Id;
            else
                _activeTabId = _tabs.FirstOrDefault()?.Id;
        }

        _hoverTabIndex = -1;
        _hoverCloseIndex = -1;
        RecalculateLayout();
        Invalidate();
        return true;
    }

    public void SetActiveTab(string tabId)
    {
        if (_activeTabId == tabId)
            return;

        if (!_tabs.Any(t => t.Id == tabId))
            return;

        _activeTabId = tabId;
        Invalidate();
    }

    public void UpdateTab(string tabId, string? title = null, string? tooltipText = null, TabStatusIndicator? status = null)
    {
        var tab = _tabs.FirstOrDefault(t => t.Id == tabId);
        if (tab is null)
            return;

        var changed = false;
        if (title is not null && tab.Title != title)
        {
            tab.Title = title;
            changed = true;
        }
        if (tooltipText is not null && tab.TooltipText != tooltipText)
        {
            tab.TooltipText = tooltipText;
            changed = true;
        }
        if (status.HasValue && tab.Status != status.Value)
        {
            tab.Status = status.Value;
            changed = true;
        }

        if (changed)
            Invalidate();
    }

    public void ApplyTheme()
    {
        BackColor = UiTheme.TabStripSurface;
        Invalidate();
    }

    private void RecalculateLayout()
    {
        _tabRects.Clear();
        _closeRects.Clear();

        var padX = ScalePx(8);
        var topPad = ScalePx(5);
        var tabH = Math.Max(ScalePx(28), Height - topPad);
        var gap = ScalePx(4);
        var plusSize = ScalePx(28);
        var closeSize = ScalePx(16);

        var pinnedCount = _tabs.Count(t => t.IsPinned);
        var dynamicCount = _tabs.Count - pinnedCount;

        // Adaptive pinned width so pinned + 8 dynamic tabs + '+' fit cleanly even at 760px MinimumSize
        var totalReservedForPlus = plusSize + gap;
        var usableWidth = Math.Max(ScalePx(180), Width - padX * 2 - totalReservedForPlus);
        var pinnedW = dynamicCount >= 6 && usableWidth < ScalePx(860)
            ? ScalePx(112)
            : ScalePx(138);

        var totalGaps = Math.Max(0, _tabs.Count - 1) * gap;
        var remainingForDynamic = Math.Max(0, usableWidth - pinnedCount * pinnedW - totalGaps);
        var perDynamicAvail = dynamicCount > 0 ? Math.Max(ScalePx(36), remainingForDynamic / dynamicCount) : 0;
        var minDynamicW = Math.Min(ScalePx(56), perDynamicAvail);
        var dynamicW = dynamicCount > 0
            ? Math.Clamp(perDynamicAvail, minDynamicW, ScalePx(210))
            : 0;

        var x = padX;
        for (var i = 0; i < _tabs.Count; i++)
        {
            var tab = _tabs[i];
            var w = tab.IsPinned ? pinnedW : dynamicW;
            var rect = new Rectangle(x, topPad, w, tabH);
            _tabRects.Add(rect);

            if (!tab.IsPinned)
            {
                var closeRect = new Rectangle(
                    rect.Right - closeSize - ScalePx(6),
                    rect.Top + (rect.Height - closeSize) / 2,
                    closeSize,
                    closeSize);
                _closeRects.Add(closeRect);
            }
            else
            {
                _closeRects.Add(Rectangle.Empty);
            }

            x += w + gap;
        }

        var plusX = Math.Min(x, Math.Max(padX, Width - padX - plusSize));
        _plusRect = new Rectangle(plusX, topPad + (tabH - plusSize) / 2, plusSize, plusSize);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        var prevTab = _hoverTabIndex;
        var prevClose = _hoverCloseIndex;
        var prevPlus = _hoverPlus;

        _hoverTabIndex = -1;
        _hoverCloseIndex = -1;
        _hoverPlus = _plusRect.Contains(e.Location);

        if (!_hoverPlus)
        {
            for (var i = 0; i < _tabRects.Count; i++)
            {
                if (_tabRects[i].Contains(e.Location))
                {
                    _hoverTabIndex = i;
                    if (!_closeRects[i].IsEmpty && _closeRects[i].Contains(e.Location))
                        _hoverCloseIndex = i;
                    break;
                }
            }
        }

        Cursor = (_hoverTabIndex >= 0 || _hoverPlus) ? Cursors.Hand : Cursors.Default;

        string tip = string.Empty;
        if (_hoverPlus)
        {
            tip = LocalizationService.T("NewTabMenuTooltip");
        }
        else if (_hoverCloseIndex >= 0)
        {
            tip = LocalizationService.T("TabCloseTooltip");
        }
        else if (_hoverTabIndex >= 0 && _hoverTabIndex < _tabs.Count)
        {
            var t = _tabs[_hoverTabIndex];
            tip = string.IsNullOrWhiteSpace(t.TooltipText) ? t.Title : t.TooltipText;
        }

        if (tip != _lastTooltipText)
        {
            _lastTooltipText = tip;
            _toolTip.SetToolTip(this, tip);
        }

        if (prevTab != _hoverTabIndex || prevClose != _hoverCloseIndex || prevPlus != _hoverPlus)
            Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverTabIndex != -1 || _hoverCloseIndex != -1 || _hoverPlus)
        {
            _hoverTabIndex = -1;
            _hoverCloseIndex = -1;
            _hoverPlus = false;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.Button == MouseButtons.Left && _plusRect.Contains(e.Location))
        {
            var anchor = PointToScreen(new Point(_plusRect.Left, _plusRect.Bottom + 2));
            NewTabButtonClicked?.Invoke(anchor);
            return;
        }

        for (var i = 0; i < _tabRects.Count; i++)
        {
            if (!_tabRects[i].Contains(e.Location))
                continue;

            var tab = _tabs[i];
            if (e.Button == MouseButtons.Middle && !tab.IsPinned)
            {
                TabCloseRequested?.Invoke(tab.Id);
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                if (!tab.IsPinned && !_closeRects[i].IsEmpty && _closeRects[i].Contains(e.Location))
                {
                    TabCloseRequested?.Invoke(tab.Id);
                    return;
                }

                if (_activeTabId != tab.Id)
                {
                    _activeTabId = tab.Id;
                    Invalidate();
                }
                TabSelected?.Invoke(tab.Id);
                return;
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var stripBg = UiTheme.TabStripSurface;
        var activeBg = UiTheme.Background;
        var inactiveBg = UiTheme.IsDarkMode ? UiTheme.CardSurface : ColorTranslator.FromHtml("#E4E7F0");
        var hoverBg = UiTheme.IsDarkMode ? UiTheme.SurfaceContainer : ColorTranslator.FromHtml("#ECEEF4");
        var borderCol = UiTheme.Border;

        g.Clear(stripBg);

        // Bottom hairline divider across strip
        using (var bottomPen = new Pen(borderCol, 1f))
            g.DrawLine(bottomPen, 0, Height - 1, Width, Height - 1);

        var radius = ScalePx(8);
        for (var i = 0; i < _tabs.Count && i < _tabRects.Count; i++)
        {
            var tab = _tabs[i];
            var rect = _tabRects[i];
            var isActive = tab.Id == _activeTabId;
            var isHover = i == _hoverTabIndex;

            var fill = isActive ? activeBg : (isHover ? hoverBg : inactiveBg);
            var tabRectF = new RectangleF(rect.X, rect.Y, rect.Width, rect.Height + (isActive ? 2 : 0));

            using (var path = CreateTopRoundedRectPath(tabRectF, radius))
            {
                using (var brush = new SolidBrush(fill))
                    g.FillPath(brush, path);

                using (var pen = new Pen(isActive ? UiTheme.BorderHover : borderCol, isActive ? 1.2f : 1f))
                    g.DrawPath(pen, path);
            }

            // Subtle primary top accent line on active tab so it merges cleanly with #07080B surface
            if (isActive)
            {
                using var topAccentPen = new Pen(UiTheme.Primary, 2f);
                var inset = Math.Max(4, radius / 2);
                if (rect.Width > inset * 2)
                    g.DrawLine(topAccentPen, rect.Left + inset, rect.Top + 1, rect.Right - inset, rect.Top + 1);
            }

            // Cover bottom border under active tab so it merges smoothly with window surface
            if (isActive)
            {
                using var mergeBrush = new SolidBrush(activeBg);
                g.FillRectangle(mergeBrush, rect.X + 1, Height - 2, Math.Max(1, rect.Width - 2), 2);
            }

            // Left status/pinned indicator dot
            var dotSize = ScalePx(7);
            var contentLeft = rect.Left + ScalePx(9);
            var dotColor = GetStatusDotColor(tab);
            if (dotColor != Color.Transparent)
            {
                var dotRect = new Rectangle(contentLeft, rect.Top + (rect.Height - dotSize) / 2, dotSize, dotSize);
                using var dotBrush = new SolidBrush(dotColor);
                g.FillEllipse(dotBrush, dotRect);
                contentLeft += dotSize + ScalePx(6);
            }

            var contentRight = tab.IsPinned
                ? rect.Right - ScalePx(8)
                : _closeRects[i].Left - ScalePx(3);

            var textRect = new Rectangle(
                contentLeft,
                rect.Top,
                Math.Max(ScalePx(12), contentRight - contentLeft),
                rect.Height);

            var textColor = isActive ? UiTheme.TextPrimary : UiTheme.TextSecondary;
            var textFont = isActive ? UiTheme.LabelSm : UiTheme.BodyMd;
            TextRenderer.DrawText(
                g,
                tab.Title,
                textFont,
                textRect,
                textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            // Close ('×') button for dynamic tabs
            if (!tab.IsPinned && !_closeRects[i].IsEmpty)
            {
                var cr = _closeRects[i];
                var closeHover = i == _hoverCloseIndex;
                if (closeHover)
                {
                    using var closeBg = new SolidBrush(UiTheme.IsDarkMode
                        ? Color.FromArgb(65, 239, 68, 68)
                        : Color.FromArgb(40, 220, 38, 38));
                    g.FillEllipse(closeBg, cr);
                }

                var pad = ScalePx(4);
                using var xPen = new Pen(closeHover ? UiTheme.Error : UiTheme.TextMuted, 1.5f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round
                };
                g.DrawLine(xPen, cr.Left + pad, cr.Top + pad, cr.Right - pad, cr.Bottom - pad);
                g.DrawLine(xPen, cr.Right - pad, cr.Top + pad, cr.Left + pad, cr.Bottom - pad);
            }
        }

        // Trailing '+' quick new-action button
        if (!_plusRect.IsEmpty)
        {
            var plusBg = _hoverPlus
                ? (UiTheme.IsDarkMode ? UiTheme.SurfaceHigh : Color.FromArgb(219, 234, 254))
                : Color.Transparent;
            if (plusBg != Color.Transparent)
            {
                using var pBrush = new SolidBrush(plusBg);
                g.FillEllipse(pBrush, _plusRect);
            }

            var cx = _plusRect.Left + _plusRect.Width / 2f;
            var cy = _plusRect.Top + _plusRect.Height / 2f;
            var arm = ScalePx(5);
            using var plusPen = new Pen(_hoverPlus ? UiTheme.Primary : UiTheme.TextSecondary, 1.8f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLine(plusPen, cx - arm, cy, cx + arm, cy);
            g.DrawLine(plusPen, cx, cy - arm, cx, cy + arm);
        }
    }

    private static Color GetStatusDotColor(BrowserTabItem tab)
    {
        if (tab.IsPinned)
            return UiTheme.Primary;

        return tab.Status switch
        {
            TabStatusIndicator.Streaming => UiTheme.Primary,
            TabStatusIndicator.Recording => UiTheme.Error,
            TabStatusIndicator.Completed => UiTheme.Secondary,
            TabStatusIndicator.Error => UiTheme.OnWarningContainer,
            TabStatusIndicator.Idle => UiTheme.TextMuted,
            _ => Color.Transparent
        };
    }

    private static GraphicsPath CreateTopRoundedRectPath(RectangleF rect, float radius)
    {
        var d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        var path = new GraphicsPath();
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddLine(rect.Right, rect.Bottom, rect.Left, rect.Bottom);
        path.CloseFigure();
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _toolTip.Dispose();
        base.Dispose(disposing);
    }
}
