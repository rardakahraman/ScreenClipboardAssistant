using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using ScreenClipboardAssistant.Interop;
using ScreenClipboardAssistant.Models;
using ScreenClipboardAssistant.Services;
using ScreenClipboardAssistant.UI;

namespace ScreenClipboardAssistant.Forms;

public sealed class ImageCropDialog : Form
{
    private readonly Bitmap _sourceBitmap;
    private readonly InputSourceKind _sourceKind;
    private readonly string? _filePath;
    private readonly CropCanvasControl _canvas;
    private readonly Label _sizeInfoLabel = new();

    public AnalysisInput? CroppedInput { get; private set; }

    public ImageCropDialog(AnalysisInput sourceInput)
    {
        if (!sourceInput.HasImage || sourceInput.ImageBytes is null)
            throw new ArgumentException("Kırpma için geçerli görsel girdisi gereklidir.");

        using var ms = new MemoryStream(sourceInput.ImageBytes);
        using var temp = Image.FromStream(ms);
        _sourceBitmap = new Bitmap(temp);
        _sourceKind = sourceInput.SourceKind;
        _filePath = sourceInput.FilePath;

        Text = "Görseli Kırp — Gönderim Öncesi İnce Ayar";
        Size = new Size(860, 640);
        MinimumSize = new Size(700, 520);
        StartPosition = FormStartPosition.CenterParent;
        Icon = AppIconGenerator.GetAppIcon();
        Font = UiTheme.BodyMd;

        var root = UiTheme.MarkSurface(new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18, 14, 18, 14),
            ColumnCount = 1,
            RowCount = 3
        });
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Header
        var header = UiTheme.MarkSurface(new Panel { Dock = DockStyle.Top, Height = 46, Margin = new Padding(0, 0, 0, 10) });
        var title = new Label
        {
            Text = "✂️ Görsel Kırpma Aracı",
            Font = UiTheme.HeadlineMd,
            AutoSize = true,
            UseMnemonic = false,
            Dock = DockStyle.Top
        };
        var subtitle = UiTheme.MarkSecondary(new Label
        {
            Text = "Görsel üzerinde yeni dikdörtgen çizin veya 8 tutamaçla kırpma sınırlarını hassasça ayarlayın.",
            Font = UiTheme.BodyMd,
            AutoSize = true,
            Dock = DockStyle.Bottom
        });
        header.Controls.Add(subtitle);
        header.Controls.Add(title);

        // Interactive Crop Canvas inside card
        var canvasCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            Role = CardSurfaceRole.Inset,
            CornerRadius = 10,
            Padding = new Padding(10),
            Margin = new Padding(0, 0, 0, 12)
        };
        _canvas = new CropCanvasControl(_sourceBitmap) { Dock = DockStyle.Fill };
        _canvas.SelectionChanged += UpdateSizeInfo;
        canvasCard.Controls.Add(_canvas);

        // Footer
        var footer = UiTheme.MarkSurface(new TableLayoutPanel { Dock = DockStyle.Top, Height = 42, ColumnCount = 2 });
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _sizeInfoLabel.Font = UiTheme.MonoSm;
        _sizeInfoLabel.AutoSize = true;
        _sizeInfoLabel.UseMnemonic = false;
        _sizeInfoLabel.Anchor = AnchorStyles.Left;
        UiTheme.MarkSecondary(_sizeInfoLabel);

        var btns = UiTheme.MarkSurface(new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) });

        var resetBtn = new RoundedButton { Text = "Sıfırla", Variant = StitchButtonVariant.Secondary, Height = 36, Margin = new Padding(0, 0, 8, 0) };
        resetBtn.SizeToContent(84, 22);
        resetBtn.Click += (_, _) => _canvas.ResetSelection();

        var cancelBtn = new RoundedButton { Text = "İptal", Variant = StitchButtonVariant.Secondary, Height = 36, Margin = new Padding(0, 0, 8, 0) };
        cancelBtn.SizeToContent(80, 22);
        cancelBtn.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        var applyBtn = new RoundedButton { Text = "✂️ Kırpmayı Uygula", Variant = StitchButtonVariant.Primary, Height = 36, Margin = new Padding(0) };
        applyBtn.SizeToContent(154, 24);
        applyBtn.Click += (_, _) => ApplyCrop();

        btns.Controls.AddRange([resetBtn, cancelBtn, applyBtn]);
        footer.Controls.Add(_sizeInfoLabel, 0, 0);
        footer.Controls.Add(btns, 1, 0);

        root.Controls.Add(header, 0, 0);
        root.Controls.Add(canvasCard, 0, 1);
        root.Controls.Add(footer, 0, 2);
        Controls.Add(root);

        UpdateSizeInfo();
        UiTheme.ApplyTheme(this);
    }

    private void UpdateSizeInfo()
    {
        var rect = _canvas.GetImageCropRectangle();
        _sizeInfoLabel.Text = $"Orijinal: {_sourceBitmap.Width}×{_sourceBitmap.Height} px  →  Kırpılan: {rect.Width}×{rect.Height} px";
    }

    private void ApplyCrop()
    {
        var cropRect = _canvas.GetImageCropRectangle();
        if (cropRect.Width < 10 || cropRect.Height < 10)
        {
            AppNoticeDialog.ShowNotice(
                this,
                Services.LocalizationService.T("CropMinSelectionTitle"),
                Services.LocalizationService.T("CropMinSelectionBody"),
                AppNoticeKind.Warning);
            return;
        }

        using var cropped = _sourceBitmap.Clone(cropRect, PixelFormat.Format32bppArgb);
        CroppedInput = ScreenCaptureService.EncodeImageToInput(
            cropped,
            _sourceKind,
            $"Kırpılmış Görsel ({cropRect.Width}×{cropRect.Height} px)",
            _filePath);

        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _sourceBitmap.Dispose();
        base.Dispose(disposing);
    }

    private sealed class CropCanvasControl : Control
    {
        private const int HandleSize = 9;
        private enum Mode { None, DrawNew, Move, NW, N, NE, E, SE, S, SW, W }

        private readonly Bitmap _image;
        private RectangleF _selectionNormalized = new(0f, 0f, 1f, 1f);
        private Mode _mode = Mode.None;
        private Point _dragStart;
        private Rectangle _dragOriginPx;

        public event Action? SelectionChanged;

        public CropCanvasControl(Bitmap image)
        {
            _image = image;
            DoubleBuffered = true;
            ResizeRedraw = true;
            Cursor = Cursors.Cross;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        public void ResetSelection()
        {
            _selectionNormalized = new RectangleF(0f, 0f, 1f, 1f);
            SelectionChanged?.Invoke();
            Invalidate();
        }

        public Rectangle GetImageCropRectangle()
        {
            var x = Math.Clamp((int)Math.Round(_selectionNormalized.X * _image.Width), 0, _image.Width - 1);
            var y = Math.Clamp((int)Math.Round(_selectionNormalized.Y * _image.Height), 0, _image.Height - 1);
            var w = Math.Clamp((int)Math.Round(_selectionNormalized.Width * _image.Width), 1, _image.Width - x);
            var h = Math.Clamp((int)Math.Round(_selectionNormalized.Height * _image.Height), 1, _image.Height - y);
            return new Rectangle(x, y, w, h);
        }

        private Rectangle GetImageDisplayRect()
        {
            if (ClientSize.Width <= 20 || ClientSize.Height <= 20)
                return ClientRectangle;

            var availW = ClientSize.Width - 16;
            var availH = ClientSize.Height - 16;
            var scale = Math.Min((float)availW / _image.Width, (float)availH / _image.Height);
            var drawW = Math.Max(1, (int)Math.Round(_image.Width * scale));
            var drawH = Math.Max(1, (int)Math.Round(_image.Height * scale));
            var x = (ClientSize.Width - drawW) / 2;
            var y = (ClientSize.Height - drawH) / 2;
            return new Rectangle(x, y, drawW, drawH);
        }

        private Rectangle GetSelectionClientRect(Rectangle imgRect) =>
            new(
                imgRect.Left + (int)Math.Round(_selectionNormalized.X * imgRect.Width),
                imgRect.Top + (int)Math.Round(_selectionNormalized.Y * imgRect.Height),
                Math.Max(10, (int)Math.Round(_selectionNormalized.Width * imgRect.Width)),
                Math.Max(10, (int)Math.Round(_selectionNormalized.Height * imgRect.Height)));

        private void SetSelectionFromClientRect(Rectangle clientSel, Rectangle imgRect)
        {
            var clamped = Rectangle.Intersect(clientSel, imgRect);
            if (clamped.Width < 10 || clamped.Height < 10) return;
            _selectionNormalized = new RectangleF(
                (float)(clamped.X - imgRect.X) / imgRect.Width,
                (float)(clamped.Y - imgRect.Y) / imgRect.Height,
                (float)clamped.Width / imgRect.Width,
                (float)clamped.Height / imgRect.Height);
            SelectionChanged?.Invoke();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            var imgRect = GetImageDisplayRect();
            var selRect = GetSelectionClientRect(imgRect);
            var hit = HitTest(e.Location, selRect);

            if (hit != Mode.None)
            {
                _mode = hit;
                _dragStart = e.Location;
                _dragOriginPx = selRect;
            }
            else if (imgRect.Contains(e.Location))
            {
                _mode = Mode.DrawNew;
                _dragStart = e.Location;
                _dragOriginPx = new Rectangle(e.Location, Size.Empty);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var imgRect = GetImageDisplayRect();

            if (_mode == Mode.None)
            {
                var hit = HitTest(e.Location, GetSelectionClientRect(imgRect));
                Cursor = hit switch
                {
                    Mode.NW or Mode.SE => Cursors.SizeNWSE,
                    Mode.NE or Mode.SW => Cursors.SizeNESW,
                    Mode.N or Mode.S => Cursors.SizeNS,
                    Mode.W or Mode.E => Cursors.SizeWE,
                    Mode.Move => Cursors.SizeAll,
                    _ => Cursors.Cross
                };
                return;
            }

            var pt = new Point(
                Math.Clamp(e.X, imgRect.Left, imgRect.Right),
                Math.Clamp(e.Y, imgRect.Top, imgRect.Bottom));

            Rectangle updated;
            if (_mode == Mode.DrawNew)
            {
                updated = new Rectangle(
                    Math.Min(_dragStart.X, pt.X),
                    Math.Min(_dragStart.Y, pt.Y),
                    Math.Abs(pt.X - _dragStart.X),
                    Math.Abs(pt.Y - _dragStart.Y));
            }
            else if (_mode == Mode.Move)
            {
                var dx = pt.X - _dragStart.X;
                var dy = pt.Y - _dragStart.Y;
                var nx = Math.Clamp(_dragOriginPx.X + dx, imgRect.Left, imgRect.Right - _dragOriginPx.Width);
                var ny = Math.Clamp(_dragOriginPx.Y + dy, imgRect.Top, imgRect.Bottom - _dragOriginPx.Height);
                updated = new Rectangle(nx, ny, _dragOriginPx.Width, _dragOriginPx.Height);
            }
            else
            {
                var l = _dragOriginPx.Left;
                var t = _dragOriginPx.Top;
                var r = _dragOriginPx.Right;
                var b = _dragOriginPx.Bottom;
                var dx = pt.X - _dragStart.X;
                var dy = pt.Y - _dragStart.Y;

                if (_mode is Mode.NW or Mode.W or Mode.SW) l = Math.Clamp(_dragOriginPx.Left + dx, imgRect.Left, r - 12);
                if (_mode is Mode.NE or Mode.E or Mode.SE) r = Math.Clamp(_dragOriginPx.Right + dx, l + 12, imgRect.Right);
                if (_mode is Mode.NW or Mode.N or Mode.NE) t = Math.Clamp(_dragOriginPx.Top + dy, imgRect.Top, b - 12);
                if (_mode is Mode.SW or Mode.S or Mode.SE) b = Math.Clamp(_dragOriginPx.Bottom + dy, t + 12, imgRect.Bottom);

                updated = Rectangle.FromLTRB(l, t, r, b);
            }

            SetSelectionFromClientRect(updated, imgRect);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _mode = Mode.None;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(UiTheme.SurfaceLow);

            var imgRect = GetImageDisplayRect();
            var selRect = GetSelectionClientRect(imgRect);

            g.DrawImage(_image, imgRect);

            // Dim outside selection using region exclude
            using (var region = new Region(imgRect))
            {
                region.Exclude(selRect);
                using var dim = new SolidBrush(Color.FromArgb(145, 10, 15, 28));
                g.FillRegion(dim, region);
            }

            using var pen = new Pen(UiTheme.Primary, 2f);
            g.DrawRectangle(pen, selRect);

            using var fill = new SolidBrush(UiTheme.Primary);
            using var whitePen = new Pen(Color.White, 1.4f);
            foreach (var (_, hRect) in GetHandles(selRect))
            {
                g.FillRectangle(fill, hRect);
                g.DrawRectangle(whitePen, hRect);
            }
        }

        private static Mode HitTest(Point pt, Rectangle r)
        {
            foreach (var (mode, rect) in GetHandles(r))
            {
                if (Rectangle.Inflate(rect, 5, 5).Contains(pt))
                    return mode;
            }
            return r.Contains(pt) ? Mode.Move : Mode.None;
        }

        private static (Mode Mode, Rectangle Rect)[] GetHandles(Rectangle r)
        {
            var h = HandleSize / 2;
            var mx = r.Left + r.Width / 2;
            var my = r.Top + r.Height / 2;
            return
            [
                (Mode.NW, new Rectangle(r.Left - h, r.Top - h, HandleSize, HandleSize)),
                (Mode.N,  new Rectangle(mx - h, r.Top - h, HandleSize, HandleSize)),
                (Mode.NE, new Rectangle(r.Right - h, r.Top - h, HandleSize, HandleSize)),
                (Mode.E,  new Rectangle(r.Right - h, my - h, HandleSize, HandleSize)),
                (Mode.SE, new Rectangle(r.Right - h, r.Bottom - h, HandleSize, HandleSize)),
                (Mode.S,  new Rectangle(mx - h, r.Bottom - h, HandleSize, HandleSize)),
                (Mode.SW, new Rectangle(r.Left - h, r.Bottom - h, HandleSize, HandleSize)),
                (Mode.W,  new Rectangle(r.Left - h, my - h, HandleSize, HandleSize))
            ];
        }
    }
}
