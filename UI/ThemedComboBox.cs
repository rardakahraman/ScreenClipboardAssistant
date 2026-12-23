using System.Collections;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing.Drawing2D;

namespace ScreenClipboardAssistant.UI;

/// <summary>
/// Win32 comctl32 ComboBox kalıtımı olmadan tamamen özel çift tamponlamalı (double-buffered)
/// Control olarak boyanan, sıfır beyaz hover flicker üreten Koyu/Açık tema uyumlu açılır kutu.
/// DropDownList (salt seçim) ve DropDown (düzenlenebilir) modlarını + ToolStripDropDown listesini destekler.
/// </summary>
public sealed class ThemedComboBox : Control
{
    private const int ArrowAreaWidth = 28;
    private const int DropDownItemHeight = 28;
    private const int MaxVisibleDropDownItems = 8;

    private readonly TextBox _editBox = new();
    private readonly ObjectCollection _items;

    private ComboBoxStyle _dropDownStyle = ComboBoxStyle.DropDownList;
    private FlatStyle _flatStyle = FlatStyle.Flat;
    private int _selectedIndex = -1;
    private bool _isHovered;
    private bool _isUpdating;
    private bool _syncingEditBox;
    private long _lastDropDownCloseTick;

    private ToolStripDropDown? _dropDown;
    private DropDownPopupControl? _popupPanel;

    public event EventHandler? SelectedIndexChanged;

    public ThemedComboBox()
    {
        _items = new ObjectCollection(this);

        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            true);
        DoubleBuffered = true;
        TabStop = true;
        Cursor = Cursors.Hand;
        Size = new Size(180, 32);
        MinimumSize = new Size(64, 28);
        Font = UiTheme.BodyMd;

        _editBox.BorderStyle = BorderStyle.None;
        _editBox.Visible = false;
        _editBox.Font = Font;
        _editBox.TextChanged += (_, _) =>
        {
            if (_syncingEditBox) return;
            var current = _editBox.Text;
            var matchIdx = FindExactItemIndex(current);
            if (matchIdx != _selectedIndex)
                _selectedIndex = matchIdx;
            base.Text = current;
            OnTextChanged(EventArgs.Empty);
        };
        _editBox.MouseEnter += (_, _) => SetHoverState(true);
        _editBox.MouseLeave += (_, _) => RefreshHoverFromCursor();
        _editBox.GotFocus += (_, _) => Invalidate();
        _editBox.LostFocus += (_, _) => Invalidate();
        _editBox.KeyDown += (_, e) => HandleNavigationKey(e);
        Controls.Add(_editBox);

        ApplyTheme();
    }

    public ObjectCollection Items => _items;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ComboBoxStyle DropDownStyle
    {
        get => _dropDownStyle;
        set
        {
            if (_dropDownStyle == value) return;
            _dropDownStyle = value;
            var editable = value == ComboBoxStyle.DropDown;
            _editBox.Visible = editable;
            Cursor = editable ? Cursors.Default : Cursors.Hand;
            LayoutEditBox();
            SyncEditBoxText();
            ApplyTheme();
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public FlatStyle FlatStyle
    {
        get => _flatStyle;
        set => _flatStyle = value;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (value < -1 || value >= _items.Count)
                throw new ArgumentOutOfRangeException(nameof(value));

            if (_selectedIndex == value)
            {
                SyncEditBoxText();
                Invalidate();
                return;
            }

            _selectedIndex = value;
            var newText = _selectedIndex >= 0 ? FormatItem(_items[_selectedIndex]) : string.Empty;
            _syncingEditBox = true;
            try
            {
                base.Text = newText;
                if (_dropDownStyle == ComboBoxStyle.DropDown)
                    _editBox.Text = newText;
            }
            finally
            {
                _syncingEditBox = false;
            }

            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? SelectedItem
    {
        get => _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : null;
        set
        {
            if (value is null)
            {
                SelectedIndex = -1;
                return;
            }

            var idx = _items.IndexOf(value);
            if (idx >= 0)
                SelectedIndex = idx;
        }
    }

    [AllowNull]
    public override string Text
    {
        get => _dropDownStyle == ComboBoxStyle.DropDown
            ? _editBox.Text
            : (_selectedIndex >= 0 && _selectedIndex < _items.Count ? FormatItem(_items[_selectedIndex]) : base.Text);
        set
        {
            var next = value ?? string.Empty;
            var matchIdx = FindExactItemIndex(next);

            if (_dropDownStyle == ComboBoxStyle.DropDown)
            {
                _selectedIndex = matchIdx;
                _syncingEditBox = true;
                try
                {
                    base.Text = next;
                    if (_editBox.Text != next)
                        _editBox.Text = next;
                }
                finally
                {
                    _syncingEditBox = false;
                }
                Invalidate();
                OnTextChanged(EventArgs.Empty);
            }
            else if (matchIdx >= 0)
            {
                SelectedIndex = matchIdx;
            }
            else
            {
                base.Text = next;
                Invalidate();
            }
        }
    }

    public bool DroppedDown => _dropDown is { Visible: true };

    public void BeginUpdate() => _isUpdating = true;

    public void EndUpdate()
    {
        _isUpdating = false;
        if (_selectedIndex >= _items.Count)
            _selectedIndex = _items.Count - 1;
        SyncEditBoxText();
        Invalidate();
    }

    public void ApplyTheme()
    {
        var surface = GetCurrentSurfaceColor();
        BackColor = surface;
        ForeColor = UiTheme.TextPrimary;
        _editBox.BackColor = surface;
        _editBox.ForeColor = UiTheme.TextPrimary;
        _popupPanel?.ApplyTheme();
        Invalidate();
    }

    public void OpenDropDown()
    {
        if (!Enabled || _items.Count == 0 || !IsHandleCreated)
            return;

        if (DroppedDown)
        {
            CloseDropDown();
            return;
        }

        EnsurePopupCreated();
        var visibleRows = Math.Min(_items.Count, MaxVisibleDropDownItems);
        var contentH = visibleRows * DropDownItemHeight + 8;
        var dropWidth = Math.Max(Width, MeasureWidestItem() + 34);
        dropWidth = Math.Min(dropWidth, 460);

        _popupPanel!.Configure(_items.Snapshot(), _selectedIndex, Font, dropWidth, contentH);

        var workArea = Screen.FromControl(this).WorkingArea;
        var belowScreen = PointToScreen(new Point(0, Height + 2));
        var showAbove = (belowScreen.Y + contentH + 2) > (workArea.Bottom - 8) &&
                        (PointToScreen(Point.Empty).Y - contentH - 2) >= workArea.Top + 8;

        var openPoint = showAbove
            ? PointToScreen(new Point(0, -contentH - 4))
            : belowScreen;

        // Keep dropdown horizontally inside active monitor
        if (openPoint.X + dropWidth > workArea.Right - 6)
            openPoint.X = Math.Max(workArea.Left + 6, workArea.Right - dropWidth - 6);

        _dropDown!.Show(openPoint);
        _popupPanel.FocusList();
        Invalidate();
    }

    public void CloseDropDown()
    {
        if (_dropDown is { Visible: true })
            _dropDown.Close();
    }

    private void EnsurePopupCreated()
    {
        if (_dropDown is not null && _popupPanel is not null)
            return;

        _popupPanel = new DropDownPopupControl(
            onItemCommitted: idx =>
            {
                CloseDropDown();
                if (idx >= 0 && idx < _items.Count)
                {
                    SelectedIndex = idx;
                    if (_dropDownStyle == ComboBoxStyle.DropDown)
                    {
                        _editBox.Focus();
                        _editBox.SelectionStart = _editBox.TextLength;
                    }
                    else
                    {
                        Focus();
                    }
                }
            },
            onCancel: () =>
            {
                CloseDropDown();
                Focus();
            });

        var host = new ToolStripControlHost(_popupPanel)
        {
            AutoSize = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        _dropDown = new ToolStripDropDown
        {
            AutoClose = true,
            DropShadowEnabled = true,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        _dropDown.Items.Add(host);
        _dropDown.Closed += (_, _) =>
        {
            _lastDropDownCloseTick = Environment.TickCount64;
            RefreshHoverFromCursor();
            Invalidate();
        };
    }

    private int MeasureWidestItem()
    {
        var max = 0;
        for (var i = 0; i < _items.Count; i++)
        {
            var w = TextRenderer.MeasureText(FormatItem(_items[i]), Font, Size.Empty, TextFormatFlags.NoPrefix).Width;
            if (w > max) max = w;
        }
        return max;
    }

    private Color GetCurrentSurfaceColor()
    {
        var hoverActive = _isHovered || DroppedDown;
        if (UiTheme.IsDarkMode)
            return hoverActive ? ColorTranslator.FromHtml("#263349") : ColorTranslator.FromHtml("#1E293B");

        return hoverActive ? ColorTranslator.FromHtml("#F8FAFC") : ColorTranslator.FromHtml("#FFFFFF");
    }

    private Color GetBorderColor()
    {
        if (DroppedDown || Focused || _editBox.Focused)
            return UiTheme.Primary;

        if (_isHovered)
            return UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#475569") : ColorTranslator.FromHtml("#94A3B8");

        return UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#334155") : ColorTranslator.FromHtml("#CBD5E1");
    }

    private void SetHoverState(bool hovered)
    {
        if (_isHovered == hovered) return;
        _isHovered = hovered;
        var surface = GetCurrentSurfaceColor();
        BackColor = surface;
        _editBox.BackColor = surface;
        Invalidate();
    }

    private void RefreshHoverFromCursor()
    {
        if (!IsHandleCreated || IsDisposed) return;
        var pt = PointToClient(Cursor.Position);
        SetHoverState(ClientRectangle.Contains(pt));
    }

    private void LayoutEditBox()
    {
        if (_dropDownStyle != ComboBoxStyle.DropDown)
            return;

        var editH = _editBox.PreferredHeight;
        var y = Math.Max(4, (Height - editH) / 2);
        var w = Math.Max(20, Width - ArrowAreaWidth - 14);
        _editBox.Bounds = new Rectangle(10, y, w, editH);
    }

    private void SyncEditBoxText()
    {
        if (_dropDownStyle != ComboBoxStyle.DropDown)
            return;

        if (_selectedIndex >= 0 && _selectedIndex < _items.Count)
        {
            var txt = FormatItem(_items[_selectedIndex]);
            _syncingEditBox = true;
            try { _editBox.Text = txt; }
            finally { _syncingEditBox = false; }
        }
    }

    private int FindExactItemIndex(string text)
    {
        for (var i = 0; i < _items.Count; i++)
        {
            if (string.Equals(FormatItem(_items[i]), text, StringComparison.Ordinal))
                return i;
        }
        return -1;
    }

    private static string FormatItem(object? item) => item?.ToString() ?? string.Empty;

    private void OnItemsMutated(bool cleared)
    {
        if (cleared)
            _selectedIndex = -1;
        else if (_selectedIndex >= _items.Count)
            _selectedIndex = _items.Count - 1;

        if (!_isUpdating)
        {
            SyncEditBoxText();
            Invalidate();
        }
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        _editBox.Font = Font;
        LayoutEditBox();
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutEditBox();
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        SetHoverState(true);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        RefreshHoverFromCursor();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dropDownStyle == ComboBoxStyle.DropDown)
            Cursor = e.X >= Width - ArrowAreaWidth ? Cursors.Hand : Cursors.IBeam;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !Enabled)
            return;

        // Avoid instant re-open if user clicked the control to dismiss the dropdown
        if (Environment.TickCount64 - _lastDropDownCloseTick < 160)
            return;

        if (_dropDownStyle == ComboBoxStyle.DropDown && e.X < Width - ArrowAreaWidth)
        {
            _editBox.Focus();
            return;
        }

        Focus();
        OpenDropDown();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.Return or Keys.Space or Keys.Escape || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        HandleNavigationKey(e);
    }

    private void HandleNavigationKey(KeyEventArgs e)
    {
        if (!Enabled) return;

        if (e.KeyCode == Keys.F4 || (e.Alt && e.KeyCode == Keys.Down))
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            OpenDropDown();
            return;
        }

        if (_dropDownStyle == ComboBoxStyle.DropDownList)
        {
            if (e.KeyCode is Keys.Space or Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                OpenDropDown();
            }
            else if (e.KeyCode == Keys.Down && _items.Count > 0)
            {
                e.Handled = true;
                SelectedIndex = Math.Min(_items.Count - 1, _selectedIndex + 1);
            }
            else if (e.KeyCode == Keys.Up && _items.Count > 0)
            {
                e.Handled = true;
                SelectedIndex = Math.Max(0, _selectedIndex - 1);
            }
        }
        else if (e.KeyCode == Keys.Down && _items.Count > 0)
        {
            e.Handled = true;
            OpenDropDown();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? UiTheme.CardSurface);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        var surfaceBg = GetCurrentSurfaceColor();
        var borderCol = GetBorderColor();

        using var path = UiTheme.CreateRoundedRectPath(rect, 7f);
        using (var bgBrush = new SolidBrush(surfaceBg))
            g.FillPath(bgBrush, path);

        // Selected text in DropDownList mode
        if (_dropDownStyle == ComboBoxStyle.DropDownList)
        {
            var displayText = Text;
            if (!string.IsNullOrEmpty(displayText))
            {
                var textRect = new Rectangle(10, 1, Math.Max(10, Width - ArrowAreaWidth - 12), Height - 2);
                TextRenderer.DrawText(
                    g,
                    displayText,
                    Font,
                    textRect,
                    Enabled ? UiTheme.TextPrimary : UiTheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        // Subtle divider before chevron when hovered/open
        var arrowLeft = Width - ArrowAreaWidth;
        if (_isHovered || DroppedDown)
        {
            using var sepPen = new Pen(UiTheme.Border, 1f);
            g.DrawLine(sepPen, arrowLeft, 6, arrowLeft, Height - 7);
        }

        // Crisp vector chevron icon
        var cx = arrowLeft + ArrowAreaWidth * 0.5f;
        var cy = Height * 0.5f;
        var arrowCol = DroppedDown || Focused || _editBox.Focused
            ? UiTheme.Primary
            : (Enabled ? UiTheme.TextSecondary : UiTheme.TextMuted);
        using (var chevronPen = new Pen(arrowCol, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            if (DroppedDown)
            {
                g.DrawLines(chevronPen,
                [
                    new PointF(cx - 4.2f, cy + 1.8f),
                    new PointF(cx, cy - 2.2f),
                    new PointF(cx + 4.2f, cy + 1.8f)
                ]);
            }
            else
            {
                g.DrawLines(chevronPen,
                [
                    new PointF(cx - 4.2f, cy - 1.8f),
                    new PointF(cx, cy + 2.2f),
                    new PointF(cx + 4.2f, cy - 1.8f)
                ]);
            }
        }

        // Crisp 1px rounded themed outer border
        using var borderPen = new Pen(borderCol, 1f);
        g.DrawPath(borderPen, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _dropDown?.Dispose();
            _popupPanel?.Dispose();
            _editBox.Dispose();
        }
        base.Dispose(disposing);
    }

    // ------------------------------------------------------------------
    // Compatible Items Collection (Add, AddRange, Clear, Count, Indexer)
    // ------------------------------------------------------------------
    public sealed class ObjectCollection(ThemedComboBox owner) : IEnumerable<object>
    {
        private readonly List<object> _list = [];

        public int Count => _list.Count;

        public object this[int index]
        {
            get => _list[index];
            set
            {
                _list[index] = value;
                owner.OnItemsMutated(cleared: false);
            }
        }

        public int Add(object item)
        {
            _list.Add(item);
            owner.OnItemsMutated(cleared: false);
            return _list.Count - 1;
        }

        public void AddRange(object[] items)
        {
            _list.AddRange(items);
            owner.OnItemsMutated(cleared: false);
        }

        public void Clear()
        {
            _list.Clear();
            owner.OnItemsMutated(cleared: true);
        }

        public int IndexOf(object item) => _list.IndexOf(item);

        internal List<string> Snapshot() => [.. _list.Select(FormatItem)];

        public IEnumerator<object> GetEnumerator() => _list.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _list.GetEnumerator();
    }

    // ------------------------------------------------------------------
    // Custom-Painted Scrollable Popup List for ToolStripDropDown
    // ------------------------------------------------------------------
    private sealed class DropDownPopupControl : Panel
    {
        private readonly Panel _scrollHost = new();
        private readonly DropDownItemsCanvas _canvas;

        public DropDownPopupControl(Action<int> onItemCommitted, Action onCancel)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            Padding = new Padding(1);

            _scrollHost.Dock = DockStyle.Fill;
            _scrollHost.AutoScroll = true;
            _scrollHost.Padding = new Padding(0, 3, 0, 3);
            UiTheme.ApplyScrollbarTheme(_scrollHost);

            _canvas = new DropDownItemsCanvas(onItemCommitted, onCancel);
            _scrollHost.Controls.Add(_canvas);
            Controls.Add(_scrollHost);

            ApplyTheme();
        }

        public void Configure(List<string> items, int selectedIndex, Font font, int width, int height)
        {
            Size = new Size(width, height);
            ApplyTheme();

            var needsScroll = items.Count > MaxVisibleDropDownItems;
            var innerW = Math.Max(40, width - 2 - (needsScroll ? SystemInformation.VerticalScrollBarWidth : 0));
            _canvas.Configure(items, selectedIndex, font, innerW);
            _scrollHost.AutoScrollPosition = Point.Empty;

            if (selectedIndex > 0 && needsScroll)
            {
                var targetY = Math.Max(0, selectedIndex * DropDownItemHeight - DropDownItemHeight * 2);
                _scrollHost.AutoScrollPosition = new Point(0, targetY);
            }
        }

        public void FocusList() => _canvas.Focus();

        public void ApplyTheme()
        {
            var bg = UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#1E293B") : ColorTranslator.FromHtml("#FFFFFF");
            BackColor = bg;
            _scrollHost.BackColor = bg;
            UiTheme.ApplyScrollbarTheme(_scrollHost);
            _canvas.ApplyTheme();
            Invalidate(true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var borderCol = UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#334155") : ColorTranslator.FromHtml("#CBD5E1");
            using var pen = new Pen(borderCol, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        private sealed class DropDownItemsCanvas : Control
        {
            private readonly Action<int> _onItemCommitted;
            private readonly Action _onCancel;
            private List<string> _items = [];
            private int _selectedIndex = -1;
            private int _hoveredIndex = -1;

            public DropDownItemsCanvas(Action<int> onItemCommitted, Action onCancel)
            {
                _onItemCommitted = onItemCommitted;
                _onCancel = onCancel;

                SetStyle(
                    ControlStyles.UserPaint |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.Selectable,
                    true);
                DoubleBuffered = true;
                Cursor = Cursors.Hand;
                ApplyTheme();
            }

            public void Configure(List<string> items, int selectedIndex, Font font, int width)
            {
                _items = items;
                _selectedIndex = selectedIndex;
                _hoveredIndex = selectedIndex;
                Font = font;
                Location = new Point(0, 3);
                Size = new Size(width, Math.Max(DropDownItemHeight, items.Count * DropDownItemHeight));
                Invalidate();
            }

            public void ApplyTheme()
            {
                BackColor = UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#1E293B") : ColorTranslator.FromHtml("#FFFFFF");
                ForeColor = UiTheme.TextPrimary;
                Invalidate();
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                var idx = e.Y / DropDownItemHeight;
                if (idx < 0 || idx >= _items.Count) idx = -1;
                if (_hoveredIndex != idx)
                {
                    _hoveredIndex = idx;
                    Invalidate();
                }
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                if (_hoveredIndex != -1)
                {
                    _hoveredIndex = -1;
                    Invalidate();
                }
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (e.Button != MouseButtons.Left) return;
                var idx = e.Y / DropDownItemHeight;
                if (idx >= 0 && idx < _items.Count)
                    _onItemCommitted(idx);
            }

            protected override bool IsInputKey(Keys keyData) =>
                keyData is Keys.Up or Keys.Down or Keys.Enter or Keys.Escape or Keys.Home or Keys.End || base.IsInputKey(keyData);

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (_items.Count == 0) return;

                switch (e.KeyCode)
                {
                    case Keys.Down:
                        _hoveredIndex = _hoveredIndex < 0 ? 0 : Math.Min(_items.Count - 1, _hoveredIndex + 1);
                        EnsureItemVisible(_hoveredIndex);
                        Invalidate();
                        e.Handled = true;
                        break;

                    case Keys.Up:
                        _hoveredIndex = _hoveredIndex < 0 ? _items.Count - 1 : Math.Max(0, _hoveredIndex - 1);
                        EnsureItemVisible(_hoveredIndex);
                        Invalidate();
                        e.Handled = true;
                        break;

                    case Keys.Home:
                        _hoveredIndex = 0;
                        EnsureItemVisible(0);
                        Invalidate();
                        e.Handled = true;
                        break;

                    case Keys.End:
                        _hoveredIndex = _items.Count - 1;
                        EnsureItemVisible(_hoveredIndex);
                        Invalidate();
                        e.Handled = true;
                        break;

                    case Keys.Enter:
                        if (_hoveredIndex >= 0 && _hoveredIndex < _items.Count)
                            _onItemCommitted(_hoveredIndex);
                        e.Handled = true;
                        break;

                    case Keys.Escape:
                        _onCancel();
                        e.Handled = true;
                        break;
                }
            }

            private void EnsureItemVisible(int index)
            {
                if (Parent is not Panel scrollHost || index < 0) return;
                var itemTop = index * DropDownItemHeight;
                var itemBottom = itemTop + DropDownItemHeight;
                var viewTop = -scrollHost.AutoScrollPosition.Y;
                var viewBottom = viewTop + scrollHost.ClientSize.Height;

                if (itemTop < viewTop)
                    scrollHost.AutoScrollPosition = new Point(0, itemTop);
                else if (itemBottom > viewBottom)
                    scrollHost.AutoScrollPosition = new Point(0, Math.Max(0, itemBottom - scrollHost.ClientSize.Height + 6));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                var bg = UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#1E293B") : ColorTranslator.FromHtml("#FFFFFF");
                g.Clear(bg);
                g.SmoothingMode = SmoothingMode.AntiAlias;

                var accent = ColorTranslator.FromHtml("#2563EB");
                var selectedSubtle = UiTheme.IsDarkMode ? ColorTranslator.FromHtml("#263349") : ColorTranslator.FromHtml("#EFF6FF");

                for (var i = 0; i < _items.Count; i++)
                {
                    var y = i * DropDownItemHeight;
                    var isHighlighted = i == _hoveredIndex;
                    var isCurrentSelected = i == _selectedIndex;

                    if (isHighlighted || isCurrentSelected)
                    {
                        var pillRect = new RectangleF(4f, y + 2f, Math.Max(10f, Width - 8f), DropDownItemHeight - 4f);
                        using var pillPath = UiTheme.CreateRoundedRectPath(pillRect, 5f);
                        using var fill = new SolidBrush(isHighlighted ? accent : selectedSubtle);
                        g.FillPath(fill, pillPath);
                    }

                    var fg = isHighlighted
                        ? Color.White
                        : (isCurrentSelected && !UiTheme.IsDarkMode ? accent : UiTheme.TextPrimary);

                    var textRect = new Rectangle(12, y, Math.Max(10, Width - 22), DropDownItemHeight);
                    TextRenderer.DrawText(
                        g,
                        _items[i],
                        Font,
                        textRect,
                        fg,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
        }
    }
}
