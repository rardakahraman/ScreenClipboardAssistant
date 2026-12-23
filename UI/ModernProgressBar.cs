using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace ScreenClipboardAssistant.UI;

/// <summary>
/// Klasik yeşil WinForms ProgressBar yerine üstte 2 sütunlu (AutoEllipsis durum + sağa yaslı süre)
/// TableLayoutPanel ve altta GDI+ AntiAlias mavi-camgöbeği gradyan animasyonlu ilerleme çubuğu.
/// </summary>
public sealed class ModernProgressBar : Panel
{
    private readonly TableLayoutPanel _headerRow = new();
    private readonly Label _statusLabel = new();
    private readonly Label _elapsedLabel = new();
    private readonly ProgressTrackCanvas _trackCanvas;
    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly Stopwatch _stopwatch = new();

    private bool _isRunning;
    private bool _isCompleted;
    private bool _isError;
    private float _phase;
    private string _statusText = "Analiz Bekleniyor";
    private string _elapsedText = string.Empty;

    public ModernProgressBar()
    {
        DoubleBuffered = true;
        Height = 34;
        BackColor = Color.Transparent;
        Padding = new Padding(0);

        _headerRow.Dock = DockStyle.Top;
        _headerRow.Height = 22;
        _headerRow.ColumnCount = 2;
        _headerRow.RowCount = 1;
        _headerRow.Margin = new Padding(0);
        _headerRow.Padding = new Padding(0);
        _headerRow.BackColor = Color.Transparent;
        _headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _headerRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.AutoSize = false;
        _statusLabel.AutoEllipsis = true;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _statusLabel.Font = UiTheme.LabelSm;
        _statusLabel.UseMnemonic = false;
        _statusLabel.BackColor = Color.Transparent;
        _statusLabel.Margin = new Padding(0);
        _statusLabel.Text = _statusText;

        _elapsedLabel.AutoSize = true;
        _elapsedLabel.Anchor = AnchorStyles.Right;
        _elapsedLabel.TextAlign = ContentAlignment.MiddleRight;
        _elapsedLabel.Padding = new Padding(10, 0, 0, 0);
        _elapsedLabel.Font = UiTheme.MonoSm;
        _elapsedLabel.UseMnemonic = false;
        _elapsedLabel.BackColor = Color.Transparent;
        _elapsedLabel.Margin = new Padding(0);
        _elapsedLabel.Text = string.Empty;

        _headerRow.Controls.Add(_statusLabel, 0, 0);
        _headerRow.Controls.Add(_elapsedLabel, 1, 0);

        _trackCanvas = new ProgressTrackCanvas(this)
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };

        // Dock order: Fill first, Top second
        Controls.Add(_trackCanvas);
        Controls.Add(_headerRow);

        _animTimer = new System.Windows.Forms.Timer { Interval = 33 };
        _animTimer.Tick += (_, _) =>
        {
            if (IsDisposed || !Visible || !_isRunning)
            {
                _animTimer.Stop();
                return;
            }
            _phase += 0.044f;
            if (_phase > 2f) _phase -= 2f;
            SetElapsedText($"{_stopwatch.Elapsed.TotalSeconds:0.0} sn");
            _trackCanvas.Invalidate();
        };

        ApplyTheme();
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string StatusText
    {
        get => _statusText;
        set
        {
            _statusText = value ?? string.Empty;
            _statusLabel.Text = _statusText;
        }
    }

    public void ApplyTheme()
    {
        var hostBg = Parent is RoundedCardPanel card
            ? card.GetCurrentFillColor()
            : (Parent?.BackColor is Color c && c != Color.Transparent ? c : UiTheme.Surface);

        BackColor = hostBg;
        _headerRow.BackColor = hostBg;
        _statusLabel.BackColor = hostBg;
        _elapsedLabel.BackColor = hostBg;
        _statusLabel.ForeColor = _isError ? UiTheme.Error : UiTheme.TextSecondary;
        _elapsedLabel.ForeColor = _isError ? UiTheme.Error : (_isRunning ? UiTheme.Primary : UiTheme.Secondary);
        _trackCanvas.Invalidate();
    }

    public void Start(string statusText = "Gemini analiz ediyor...")
    {
        _statusText = statusText;
        _isRunning = true;
        _isCompleted = false;
        _isError = false;
        _phase = 0f;
        _stopwatch.Restart();
        _statusLabel.Text = _statusText;
        SetElapsedText("0,0 sn");
        ApplyTheme();
        if (Visible)
            _animTimer.Start();
        _trackCanvas.Invalidate();
    }

    public void Complete(string statusText, long elapsedMs, bool fromCache = false)
    {
        _animTimer.Stop();
        _stopwatch.Stop();
        _isRunning = false;
        _isCompleted = true;
        _isError = false;
        _statusText = statusText;
        _statusLabel.Text = _statusText;
        SetElapsedText(fromCache ? "Önbellek · 0 ms" : $"{elapsedMs / 1000.0:0.0} sn");
        ApplyTheme();
        _trackCanvas.Invalidate();
    }

    public void Fail(string statusText = "Analiz Başarısız")
    {
        _animTimer.Stop();
        _stopwatch.Stop();
        _isRunning = false;
        _isCompleted = false;
        _isError = true;
        _statusText = statusText;
        _statusLabel.Text = _statusText;
        SetElapsedText(_stopwatch.ElapsedMilliseconds > 0 ? $"{_stopwatch.Elapsed.TotalSeconds:0.0} sn" : "Hata");
        ApplyTheme();
        _trackCanvas.Invalidate();
    }

    public void ResetIdle(string statusText = "Analiz Bekleniyor")
    {
        _animTimer.Stop();
        _stopwatch.Reset();
        _isRunning = false;
        _isCompleted = false;
        _isError = false;
        _statusText = statusText;
        _statusLabel.Text = _statusText;
        SetElapsedText(string.Empty);
        ApplyTheme();
        _trackCanvas.Invalidate();
    }

    private void SetElapsedText(string text)
    {
        if (_elapsedText == text) return;
        _elapsedText = text;
        _elapsedLabel.Text = text;
    }

    protected override void OnParentChanged(EventArgs e)
    {
        base.OnParentChanged(e);
        ApplyTheme();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible && _animTimer.Enabled)
            _animTimer.Stop();
        else if (Visible && _isRunning && !_animTimer.Enabled)
            _animTimer.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animTimer.Stop();
            _animTimer.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class ProgressTrackCanvas : Control
    {
        private readonly ModernProgressBar _owner;

        public ProgressTrackCanvas(ModernProgressBar owner)
        {
            _owner = owner;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(_owner.BackColor == Color.Transparent ? UiTheme.Surface : _owner.BackColor);

            const float barHeight = 7f;
            var y = Math.Max(1f, (Height - barHeight) * 0.5f);
            var trackRect = new RectangleF(0f, y, Math.Max(12f, Width - 1f), barHeight);
            using var trackPath = UiTheme.CreateRoundedRectPath(trackRect, barHeight / 2f);
            using (var trackBrush = new SolidBrush(UiTheme.SurfaceHigh))
                g.FillPath(trackBrush, trackPath);

            if (_owner._isError)
            {
                using var errBrush = new SolidBrush(UiTheme.Error);
                g.FillPath(errBrush, trackPath);
                return;
            }

            if (_owner._isCompleted)
            {
                using var doneBrush = new LinearGradientBrush(trackRect, UiTheme.Primary, UiTheme.CyanAccent, LinearGradientMode.Horizontal);
                g.FillPath(doneBrush, trackPath);
                return;
            }

            if (_owner._isRunning)
            {
                g.SetClip(trackPath);
                var segWidth = Math.Max(48f, trackRect.Width * 0.42f);
                var t = _owner._phase <= 1f ? _owner._phase : 2f - _owner._phase;
                var eased = t * t * (3f - 2f * t);
                var segX = trackRect.Left - segWidth * 0.2f + eased * (trackRect.Width - segWidth * 0.6f);
                var segRect = new RectangleF(segX, trackRect.Top, segWidth, barHeight);

                using var segPath = UiTheme.CreateRoundedRectPath(segRect, barHeight / 2f);
                using var gradBrush = new LinearGradientBrush(
                    segRect,
                    ColorTranslator.FromHtml("#1D4ED8"),
                    ColorTranslator.FromHtml("#06B6D4"),
                    LinearGradientMode.Horizontal);
                gradBrush.InterpolationColors = new ColorBlend
                {
                    Colors =
                    [
                        ColorTranslator.FromHtml("#1D4ED8"),
                        ColorTranslator.FromHtml("#3B82F6"),
                        ColorTranslator.FromHtml("#06B6D4"),
                        ColorTranslator.FromHtml("#22D3EE")
                    ],
                    Positions = [0f, 0.35f, 0.72f, 1f]
                };
                g.FillPath(gradBrush, segPath);
                g.ResetClip();
            }
        }
    }
}
