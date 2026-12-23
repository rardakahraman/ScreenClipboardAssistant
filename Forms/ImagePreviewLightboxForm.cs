using System.Drawing.Drawing2D;
using ScreenClipboardAssistant.Models;
using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant.Forms;

/// <summary>
/// Pano ve ekran alıntısı görselleri için fare tekerleğiyle yakınlaştırma (%25–%400),
/// sürükleyerek kaydırma (Pan), Kırpma ve Panoya Kopyalama destekli modern önizleme penceresi.
/// </summary>
public sealed class ImagePreviewLightboxForm : Form
{
    private const float MinZoom = 0.25f;
    private const float MaxZoom = 4.0f;

    private AnalysisInput _currentInput;
    private Image _image;
    private readonly ZoomPanCanvas _canvas;
    private readonly Label _titleLabel = new();
    private readonly PillBadge _metaBadge = new();
    private readonly PillBadge _zoomBadge = new();
    private readonly PillBadge _copiedBadge = new();
    private readonly System.Windows.Forms.Timer _copiedTimer = new() { Interval = 2000 };

    public AnalysisInput? UpdatedInput { get; private set; }

    public ImagePreviewLightboxForm(AnalysisInput input)
    {
        if (!input.HasImage || input.ImageBytes is not { Length: > 0 })
            throw new ArgumentException("Önizleme için geçerli bir görsel verisi bulunamadı.");

        _currentInput = input;
        using (var ms = new MemoryStream(input.ImageBytes))
        {
            using var tmp = Image.FromStream(ms);
            _image = new Bitmap(tmp);
        }

        Text = LocalizationService.T("LightboxTitle");
        Size = new Size(980, 720);
        MinimumSize = new Size(660, 480);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        KeyPreview = true;
        Icon = AppIconGenerator.GetAppIcon();
        Font = UiTheme.BodyMd;

        _canvas = new ZoomPanCanvas(_image);
        _canvas.ZoomChanged += zoom =>
        {
            _zoomBadge.Text = $"{(int)Math.Round(zoom * 100f)}%";
        };

        _copiedTimer.Tick += (_, _) =>
        {
            _copiedTimer.Stop();
            if (!IsDisposed)
                _copiedBadge.Visible = false;
        };

        BuildLayout();
        RefreshImageMeta();
        UiTheme.ApplyTheme(this);

        Shown += (_, _) => _canvas.FitToViewport();
    }

    private void BuildLayout()
    {
        // 1. Top Toolbar (Resolution + Fit / 100% / - / Zoom% / +)
        var topBar = UiTheme.MarkSurface(new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            Padding = new Padding(16, 10, 16, 8)
        });

        var topGrid = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        });
        topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var leftInfo = UiTheme.MarkSurface(new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = new Padding(0),
            Padding = new Padding(0, 4, 0, 0)
        });

        _titleLabel.Font = UiTheme.HeadlineMd;
        _titleLabel.AutoSize = true;
        _titleLabel.UseMnemonic = false;
        _titleLabel.Margin = new Padding(0, 2, 10, 0);

        _metaBadge.Variant = StitchBadgeVariant.Neutral;
        _metaBadge.UseMonospace = true;
        _metaBadge.Margin = new Padding(0, 2, 0, 0);

        leftInfo.Controls.AddRange([_titleLabel, _metaBadge]);

        var zoomTools = UiTheme.MarkSurface(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8, 0, 0, 0)
        });

        var fitBtn = new RoundedButton
        {
            Text = LocalizationService.T("LightboxFitBtn"),
            Variant = StitchButtonVariant.Secondary,
            Font = UiTheme.LabelSm,
            Height = 32,
            Margin = new Padding(0, 0, 6, 0)
        };
        fitBtn.SizeToContent(104, 20);
        fitBtn.Click += (_, _) => _canvas.FitToViewport();

        var actualBtn = new RoundedButton
        {
            Text = "%100",
            Variant = StitchButtonVariant.Secondary,
            Font = UiTheme.LabelSm,
            Height = 32,
            Margin = new Padding(0, 0, 8, 0)
        };
        actualBtn.SizeToContent(56, 16);
        actualBtn.Click += (_, _) => _canvas.SetZoom(1.0f);

        var minusBtn = new RoundedButton
        {
            Text = "−",
            Variant = StitchButtonVariant.Secondary,
            Font = UiTheme.HeadlineMd,
            Height = 32,
            Width = 34,
            Margin = new Padding(0, 0, 6, 0)
        };
        minusBtn.Click += (_, _) => _canvas.AdjustZoomByFactor(1f / 1.25f);

        _zoomBadge.Text = "100%";
        _zoomBadge.Variant = StitchBadgeVariant.Primary;
        _zoomBadge.UseMonospace = true;
        _zoomBadge.Margin = new Padding(0, 4, 6, 0);

        var plusBtn = new RoundedButton
        {
            Text = "+",
            Variant = StitchButtonVariant.Secondary,
            Font = UiTheme.HeadlineMd,
            Height = 32,
            Width = 34,
            Margin = new Padding(0)
        };
        plusBtn.Click += (_, _) => _canvas.AdjustZoomByFactor(1.25f);

        zoomTools.Controls.AddRange([fitBtn, actualBtn, minusBtn, _zoomBadge, plusBtn]);

        topGrid.Controls.Add(leftInfo, 0, 0);
        topGrid.Controls.Add(zoomTools, 1, 0);
        topBar.Controls.Add(topGrid);
        topBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, Tag = "THEME_DIVIDER", BackColor = UiTheme.Border });

        // 2. Bottom Action Bar (Hint + Crop + Copy Image + Copied Toast + Close ESC)
        var bottomBar = UiTheme.MarkSurface(new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            Padding = new Padding(16, 10, 16, 12)
        });

        var bottomGrid = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        });
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var hintLabel = UiTheme.MarkSecondary(new Label
        {
            Text = LocalizationService.T("LightboxPanHint"),
            Font = UiTheme.MonoSm,
            AutoSize = true,
            UseMnemonic = false,
            Anchor = AnchorStyles.Left
        });

        var actionFlow = UiTheme.MarkSurface(new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0)
        });

        var cropBtn = new RoundedButton
        {
            Text = LocalizationService.T("CropBtn"),
            Variant = StitchButtonVariant.Secondary,
            Height = 34,
            Margin = new Padding(0, 0, 8, 0)
        };
        cropBtn.SizeToContent(92, 22);
        cropBtn.Click += (_, _) => OpenCropDialog();

        var copyImgBtn = new RoundedButton
        {
            Text = LocalizationService.T("LightboxCopyImageBtn"),
            Variant = StitchButtonVariant.Secondary,
            Height = 34,
            Margin = new Padding(0, 0, 8, 0)
        };
        copyImgBtn.SizeToContent(174, 24);
        copyImgBtn.Click += (_, _) => CopyImageToClipboard();

        _copiedBadge.Text = LocalizationService.T("LightboxImageCopied");
        _copiedBadge.Variant = StitchBadgeVariant.Success;
        _copiedBadge.Visible = false;
        _copiedBadge.Margin = new Padding(0, 5, 8, 0);

        var closeBtn = new RoundedButton
        {
            Text = LocalizationService.T("LightboxCloseEscBtn"),
            Variant = StitchButtonVariant.Primary,
            Height = 34,
            Margin = new Padding(0)
        };
        closeBtn.SizeToContent(112, 22);
        closeBtn.Click += (_, _) => Close();

        actionFlow.Controls.AddRange([cropBtn, copyImgBtn, _copiedBadge, closeBtn]);
        bottomGrid.Controls.Add(hintLabel, 0, 0);
        bottomGrid.Controls.Add(actionFlow, 1, 0);
        bottomBar.Controls.Add(bottomGrid);
        bottomBar.Controls.Add(UiTheme.CreateHorizontalDivider());

        // 3. Center Zoom/Pan Viewport
        _canvas.Dock = DockStyle.Fill;

        // WinForms Dock order: Fill first, then Bottom, then Top
        Controls.Add(_canvas);
        Controls.Add(bottomBar);
        Controls.Add(topBar);
    }

    private void RefreshImageMeta()
    {
        _titleLabel.Text = _currentInput.SourceLabel;
        var kb = (_currentInput.ImageBytes?.Length ?? 0) / 1024.0;
        _metaBadge.Text = $"{_image.Width} × {_image.Height} px · {kb:0.#} KB";
    }

    private void OpenCropDialog()
    {
        using var cropDlg = new ImageCropDialog(_currentInput);
        if (cropDlg.ShowDialog(this) != DialogResult.OK || cropDlg.CroppedInput is not { HasImage: true, ImageBytes: { Length: > 0 } } cropped)
            return;

        _currentInput = cropped;
        UpdatedInput = cropped;

        Image newImg;
        using (var ms = new MemoryStream(cropped.ImageBytes))
        {
            using var tmp = Image.FromStream(ms);
            newImg = new Bitmap(tmp);
        }

        var oldImg = _image;
        _image = newImg;
        _canvas.SetImage(_image);
        oldImg.Dispose();

        RefreshImageMeta();
        _canvas.FitToViewport();
    }

    private void CopyImageToClipboard()
    {
        try
        {
            ClipboardWatcherService.SuppressNotificationsFor(TimeSpan.FromMilliseconds(1500));
            Clipboard.SetImage(_image);
            ClipboardWatcherService.SuppressNotificationsFor(TimeSpan.FromMilliseconds(1500));

            _copiedBadge.Text = LocalizationService.T("LightboxImageCopied");
            _copiedBadge.Visible = true;
            _copiedTimer.Stop();
            _copiedTimer.Start();
        }
        catch
        {
            // Clipboard temporarily busy
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
            Close();
        else if (e.KeyCode is Keys.Add or Keys.Oemplus)
            _canvas.AdjustZoomByFactor(1.25f);
        else if (e.KeyCode is Keys.Subtract or Keys.OemMinus)
            _canvas.AdjustZoomByFactor(1f / 1.25f);
        else if (e.KeyCode is Keys.D0 or Keys.NumPad0)
            _canvas.FitToViewport();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _copiedTimer.Stop();
            _copiedTimer.Dispose();
            _image.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class ZoomPanCanvas : Control
    {
        private Image _image;
        private float _zoom = 1f;
        private PointF _panOffset = PointF.Empty;
        private bool _dragging;
        private Point _dragStartMouse;
        private PointF _dragStartPan;

        public event Action<float>? ZoomChanged;

        public ZoomPanCanvas(Image image)
        {
            _image = image;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
        }

        public void SetImage(Image image)
        {
            _image = image;
            Invalidate();
        }

        public void FitToViewport()
        {
            if (ClientSize.Width <= 20 || ClientSize.Height <= 20 || _image.Width <= 0 || _image.Height <= 0)
                return;

            var padW = Math.Max(32, ClientSize.Width - 48);
            var padH = Math.Max(32, ClientSize.Height - 48);
            var fit = Math.Min((float)padW / _image.Width, (float)padH / _image.Height);
            _zoom = Math.Clamp(fit, MinZoom, MaxZoom);
            _panOffset = PointF.Empty;
            ZoomChanged?.Invoke(_zoom);
            Invalidate();
        }

        public void SetZoom(float newZoom, PointF? focalClientPoint = null)
        {
            var clamped = Math.Clamp(newZoom, MinZoom, MaxZoom);
            if (Math.Abs(clamped - _zoom) < 0.001f)
            {
                ZoomChanged?.Invoke(_zoom);
                return;
            }

            if (focalClientPoint.HasValue)
            {
                var cx = ClientSize.Width / 2f;
                var cy = ClientSize.Height / 2f;
                var fx = focalClientPoint.Value.X - cx - _panOffset.X;
                var fy = focalClientPoint.Value.Y - cy - _panOffset.Y;
                var ratio = clamped / _zoom;
                _panOffset = new PointF(
                    _panOffset.X - fx * (ratio - 1f),
                    _panOffset.Y - fy * (ratio - 1f));
            }

            _zoom = clamped;
            ZoomChanged?.Invoke(_zoom);
            Invalidate();
        }

        public void AdjustZoomByFactor(float factor) =>
            SetZoom(_zoom * factor, new PointF(ClientSize.Width / 2f, ClientSize.Height / 2f));

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            var factor = e.Delta > 0 ? 1.15f : 1f / 1.15f;
            SetZoom(_zoom * factor, e.Location);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragStartMouse = e.Location;
                _dragStartPan = _panOffset;
                Cursor = Cursors.SizeAll;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;
            _panOffset = new PointF(
                _dragStartPan.X + (e.X - _dragStartMouse.X),
                _dragStartPan.Y + (e.Y - _dragStartMouse.Y));
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging && e.Button == MouseButtons.Left)
            {
                _dragging = false;
                Capture = false;
                Cursor = Cursors.Hand;
            }
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            if (Math.Abs(_zoom - 1f) < 0.05f)
                FitToViewport();
            else
                SetZoom(1f);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(UiTheme.SurfaceLow);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = _zoom > 2.2f ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var drawW = _image.Width * _zoom;
            var drawH = _image.Height * _zoom;
            var x = (ClientSize.Width - drawW) / 2f + _panOffset.X;
            var y = (ClientSize.Height - drawH) / 2f + _panOffset.Y;
            var dest = new RectangleF(x, y, drawW, drawH);

            // Soft drop shadow behind image
            var shadow = RectangleF.Inflate(dest, 2f, 2f);
            shadow.Offset(0f, 3f);
            using (var shadowBrush = new SolidBrush(Color.FromArgb(UiTheme.IsDarkMode ? 110 : 45, 2, 6, 23)))
                g.FillRectangle(shadowBrush, shadow);

            g.DrawImage(_image, dest);

            using var borderPen = new Pen(UiTheme.Border, 1f);
            g.DrawRectangle(borderPen, dest.X, dest.Y, dest.Width, dest.Height);
        }
    }
}
