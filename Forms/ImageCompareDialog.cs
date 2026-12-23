using System.Drawing.Drawing2D;
using System.Drawing.Text;
using ScreenClipboardAssistant.Models;
using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant.Forms;

/// <summary>
/// 50/50 split-view side-by-side image comparison dialog with synchronized pan/zoom,
/// selector dropdowns when more than 2 images are in the basket, dark/light theme, and Esc close.
/// </summary>
public sealed class ImageCompareDialog : Form
{
    private readonly List<(string Label, Bitmap Bitmap)> _loadedImages = [];
    private readonly ThemedComboBox _leftCombo = new();
    private readonly ThemedComboBox _rightCombo = new();
    private readonly CheckBox _syncCheck = new();
    private readonly RoundedButton _fitBtn = new();
    private readonly RoundedButton _closeBtn = new();
    private readonly SplitCompareCanvas _canvas = new();
    private bool _isLoadingCombos;

    public ImageCompareDialog(IReadOnlyList<AnalysisInput> inputs)
    {
        Text = LocalizationService.T("CompareDialogTitle");
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1160, 740);
        MinimumSize = new Size(760, 500);
        FormBorderStyle = FormBorderStyle.Sizable;
        KeyPreview = true;
        Icon = AppIconGenerator.GetAppIcon();
        Font = UiTheme.BodyMd;

        for (var i = 0; i < inputs.Count; i++)
        {
            var inp = inputs[i];
            if (inp.ImageBytes is not { Length: > 0 })
                continue;

            try
            {
                using var ms = new MemoryStream(inp.ImageBytes);
                using var src = Image.FromStream(ms);
                var bmp = new Bitmap(src);
                var label = $"#{i + 1} · {ShortLabel(inp.SourceLabel)} ({bmp.Width}×{bmp.Height})";
                _loadedImages.Add((label, bmp));
            }
            catch
            {
                // Skip unreadable image bytes safely
            }
        }

        BuildLayout();
        PopulateSelectors();
        UiTheme.ApplyTheme(this);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            Close();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void BuildLayout()
    {
        var topBar = UiTheme.MarkCardBg(new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(14, 10, 14, 10),
            ColumnCount = 2,
            RowCount = 1
        });
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var leftFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Margin = new Padding(0),
            Padding = new Padding(0)
        });

        var showSelectors = _loadedImages.Count > 2;
        if (showSelectors)
        {
            leftFlow.Controls.Add(new Label
            {
                Text = LocalizationService.T("CompareLeftLabel"),
                Font = UiTheme.LabelSm,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(0, 7, 6, 0)
            });

            _leftCombo.Width = 210;
            _leftCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _leftCombo.Margin = new Padding(0, 1, 14, 0);
            _leftCombo.SelectedIndexChanged += (_, _) => ApplySelectedImages();
            leftFlow.Controls.Add(_leftCombo);

            leftFlow.Controls.Add(new Label
            {
                Text = LocalizationService.T("CompareRightLabel"),
                Font = UiTheme.LabelSm,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(0, 7, 6, 0)
            });

            _rightCombo.Width = 210;
            _rightCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _rightCombo.Margin = new Padding(0, 1, 14, 0);
            _rightCombo.SelectedIndexChanged += (_, _) => ApplySelectedImages();
            leftFlow.Controls.Add(_rightCombo);
        }

        _syncCheck.Text = LocalizationService.T("CompareSyncCheck");
        _syncCheck.Checked = true;
        _syncCheck.AutoSize = true;
        _syncCheck.Font = UiTheme.BodyMd;
        _syncCheck.UseMnemonic = false;
        _syncCheck.Margin = new Padding(0, 5, 12, 0);
        _syncCheck.CheckedChanged += (_, _) => _canvas.SyncPanZoom = _syncCheck.Checked;
        leftFlow.Controls.Add(_syncCheck);

        var rightFlow = UiTheme.MarkCardBg(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8, 0, 0, 0),
            Padding = new Padding(0)
        });

        _fitBtn.Text = LocalizationService.T("CompareFitBtn");
        _fitBtn.Variant = StitchButtonVariant.Secondary;
        _fitBtn.Height = 30;
        _fitBtn.SizeToContent(76, 20);
        _fitBtn.Margin = new Padding(0, 0, 8, 0);
        _fitBtn.Click += (_, _) => _canvas.ResetFit();

        _closeBtn.Text = LocalizationService.T("LightboxCloseEscBtn");
        _closeBtn.Variant = StitchButtonVariant.Secondary;
        _closeBtn.Height = 30;
        _closeBtn.SizeToContent(98, 20);
        _closeBtn.Margin = new Padding(0);
        _closeBtn.Click += (_, _) => Close();

        rightFlow.Controls.Add(_fitBtn);
        rightFlow.Controls.Add(_closeBtn);

        topBar.Controls.Add(leftFlow, 0, 0);
        topBar.Controls.Add(rightFlow, 1, 0);

        var footerBar = UiTheme.MarkCardBg(new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 30,
            Padding = new Padding(14, 6, 14, 4)
        });
        footerBar.Controls.Add(UiTheme.MarkSecondary(new Label
        {
            Text = LocalizationService.T("CompareHint"),
            Font = UiTheme.MonoSm,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false
        }));

        _canvas.Dock = DockStyle.Fill;
        _canvas.SyncPanZoom = true;

        Controls.Add(_canvas);
        Controls.Add(footerBar);
        Controls.Add(topBar);
    }

    private void PopulateSelectors()
    {
        _isLoadingCombos = true;
        try
        {
            if (_loadedImages.Count > 2)
            {
                _leftCombo.Items.Clear();
                _rightCombo.Items.Clear();
                foreach (var (label, _) in _loadedImages)
                {
                    _leftCombo.Items.Add(label);
                    _rightCombo.Items.Add(label);
                }
                _leftCombo.SelectedIndex = 0;
                _rightCombo.SelectedIndex = 1;
            }
        }
        finally
        {
            _isLoadingCombos = false;
        }

        ApplySelectedImages();
    }

    private void ApplySelectedImages()
    {
        if (_isLoadingCombos || _loadedImages.Count == 0)
            return;

        var leftIdx = _loadedImages.Count > 2 ? Math.Clamp(_leftCombo.SelectedIndex, 0, _loadedImages.Count - 1) : 0;
        var rightIdx = _loadedImages.Count > 2
            ? Math.Clamp(_rightCombo.SelectedIndex, 0, _loadedImages.Count - 1)
            : Math.Min(1, _loadedImages.Count - 1);

        _canvas.SetImages(
            _loadedImages[leftIdx].Bitmap,
            _loadedImages[leftIdx].Label,
            _loadedImages[rightIdx].Bitmap,
            _loadedImages[rightIdx].Label);
    }

    private static string ShortLabel(string? s)
    {
        var raw = (s ?? string.Empty).Trim();
        return raw.Length > 24 ? raw[..21] + "..." : raw;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _canvas.ClearReferences();
            foreach (var (_, bmp) in _loadedImages)
                bmp.Dispose();
            _loadedImages.Clear();
        }
        base.Dispose(disposing);
    }

    private sealed class SplitCompareCanvas : Control
    {
        private Bitmap? _leftBmp;
        private Bitmap? _rightBmp;
        private string _leftLabel = string.Empty;
        private string _rightLabel = string.Empty;

        private float _leftZoom = 1f;
        private float _rightZoom = 1f;
        private PointF _leftPan;
        private PointF _rightPan;
        private bool _fitPending = true;

        private bool _dragging;
        private bool _dragStartedOnRight;
        private Point _lastMouse;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool SyncPanZoom { get; set; } = true;

        public SplitCompareCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
        }

        public void SetImages(Bitmap left, string leftLabel, Bitmap right, string rightLabel)
        {
            _leftBmp = left;
            _leftLabel = leftLabel;
            _rightBmp = right;
            _rightLabel = rightLabel;
            ResetFit();
        }

        public void ClearReferences()
        {
            _leftBmp = null;
            _rightBmp = null;
        }

        public void ResetFit()
        {
            _fitPending = true;
            _leftPan = PointF.Empty;
            _rightPan = PointF.Empty;
            ComputeFitZoom();
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (_fitPending)
                ComputeFitZoom();
        }

        private void ComputeFitZoom()
        {
            var halfW = Math.Max(40, (Width - 4) / 2 - 24);
            var availH = Math.Max(40, Height - 48);
            if (_leftBmp is not null)
                _leftZoom = Math.Clamp(Math.Min((float)halfW / _leftBmp.Width, (float)availH / _leftBmp.Height), 0.1f, 8f);
            if (_rightBmp is not null)
                _rightZoom = Math.Clamp(Math.Min((float)halfW / _rightBmp.Width, (float)availH / _rightBmp.Height), 0.1f, 8f);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragStartedOnRight = e.X >= Width / 2;
                _lastMouse = e.Location;
                _fitPending = false;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;

            var dx = e.X - _lastMouse.X;
            var dy = e.Y - _lastMouse.Y;
            _lastMouse = e.Location;

            if (SyncPanZoom)
            {
                _leftPan = new PointF(_leftPan.X + dx, _leftPan.Y + dy);
                _rightPan = new PointF(_rightPan.X + dx, _rightPan.Y + dy);
            }
            else if (_dragStartedOnRight)
            {
                _rightPan = new PointF(_rightPan.X + dx, _rightPan.Y + dy);
            }
            else
            {
                _leftPan = new PointF(_leftPan.X + dx, _leftPan.Y + dy);
            }

            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging)
            {
                _dragging = false;
                Capture = false;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            _fitPending = false;
            var factor = e.Delta > 0 ? 1.15f : 1f / 1.15f;
            var onRight = e.X >= Width / 2;

            if (SyncPanZoom)
            {
                _leftZoom = Math.Clamp(_leftZoom * factor, 0.1f, 12f);
                _rightZoom = Math.Clamp(_rightZoom * factor, 0.1f, 12f);
            }
            else if (onRight)
            {
                _rightZoom = Math.Clamp(_rightZoom * factor, 0.1f, 12f);
            }
            else
            {
                _leftZoom = Math.Clamp(_leftZoom * factor, 0.1f, 12f);
            }

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(UiTheme.SurfaceLow);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var midX = Width / 2;
            var leftPane = new Rectangle(0, 0, Math.Max(1, midX - 1), Height);
            var rightPane = new Rectangle(midX + 1, 0, Math.Max(1, Width - midX - 1), Height);

            DrawPane(g, leftPane, _leftBmp, _leftLabel, _leftZoom, _leftPan);
            DrawPane(g, rightPane, _rightBmp, _rightLabel, _rightZoom, _rightPan);

            // Crisp 2 px center divider
            using var divBrush = new SolidBrush(UiTheme.Border);
            g.FillRectangle(divBrush, midX - 1, 0, 2, Height);
        }

        private static void DrawPane(Graphics g, Rectangle pane, Bitmap? bmp, string label, float zoom, PointF pan)
        {
            var state = g.Save();
            g.SetClip(pane);

            if (bmp is not null)
            {
                var drawW = bmp.Width * zoom;
                var drawH = bmp.Height * zoom;
                var x = pane.Left + (pane.Width - drawW) * 0.5f + pan.X;
                var y = pane.Top + (pane.Height - drawH) * 0.5f + pan.Y;
                g.DrawImage(bmp, x, y, drawW, drawH);
            }

            // Floating label pill at top-left of each half
            if (!string.IsNullOrEmpty(label))
            {
                var caption = $"{label}  ·  {(int)Math.Round(zoom * 100f)}%";
                var sz = TextRenderer.MeasureText(caption, UiTheme.LabelSm, Size.Empty, TextFormatFlags.NoPrefix);
                var pillW = Math.Min(pane.Width - 20, sz.Width + 16);
                var pillRect = new RectangleF(pane.Left + 10, pane.Top + 10, pillW, 24);
                using var pillPath = UiTheme.CreateRoundedRectPath(pillRect, 8f);
                using (var bg = new SolidBrush(Color.FromArgb(205, 15, 23, 42)))
                    g.FillPath(bg, pillPath);
                TextRenderer.DrawText(
                    g,
                    caption,
                    UiTheme.LabelSm,
                    Rectangle.Round(pillRect),
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            g.Restore(state);
        }
    }
}
