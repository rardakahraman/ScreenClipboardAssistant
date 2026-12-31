using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Reflection;
using ScreenClipboardAssistant.Forms;

namespace ScreenClipboardAssistant.UI;

/// <summary>
/// Minimalist, titreşimsiz Catmull-Rom eğri interpolasyonlu imleç ışık şeridi yöneticisi.
/// Yerel Win32 giriş/seçim kontrollerini (ComboBox, TextBox, RichTextBox, DataGridView,
/// CheckBox, Button) ExcludeClip ile boyamadan hariç tutar ve yalnızca kart/yüzey arka planlarında
/// düşük opaklıklı (alpha <= 28) akıcı iz çizer. Boşta Timer durur (%0 CPU).
/// </summary>
public sealed class CursorTrailManager : IMessageFilter, IDisposable
{
    private const int WM_MOUSEMOVE = 0x0200;
    private const int RingCapacity = 12;
    private const int SubStepsPerSegment = 4;
    private const double FadeDurationMs = 290.0;
    private const float AmbientGlowRadius = 124f;

    private struct TrailPoint
    {
        public Point ScreenPos;
        public long TimestampMs;
        public bool Active;
    }

    private static readonly PropertyInfo? DoubleBufferedProp =
        typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly CursorTrailManager Instance = new();

    private readonly TrailPoint[] _ring = new TrailPoint[RingCapacity];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly System.Windows.Forms.Timer _timer;
    private readonly HashSet<Control> _hookedControls = [];

    private int _writeIndex;
    private int _activeCount;
    private bool _enabled = true;
    private bool _filterInstalled;
    private bool _disposed;
    private Form? _activeForm;
    private Rectangle _lastDirtyRect = Rectangle.Empty;
    private Point _lastRecordedScreenPos = new(int.MinValue, int.MinValue);

    private CursorTrailManager()
    {
        _timer = new System.Windows.Forms.Timer { Interval = 24 };
        _timer.Tick += OnTimerTick;
        Application.ApplicationExit += OnApplicationExit;
    }

    private static void OnApplicationExit(object? sender, EventArgs e)
    {
        Application.ApplicationExit -= OnApplicationExit;
        Instance.Dispose();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _enabled = false;

        if (_filterInstalled)
        {
            Application.RemoveMessageFilter(this);
            _filterInstalled = false;
        }

        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        _timer.Dispose();

        foreach (var ctrl in _hookedControls.ToArray())
        {
            if (!ctrl.IsDisposed)
                ctrl.Paint -= OnTrackedControlPaint;
        }
        _hookedControls.Clear();
        _activeForm = null;
        ClearTrail();
    }

    public static bool IsEnabled => Instance._enabled && !Instance._disposed;

    public static void SetEnabled(bool enabled) => Instance.SetEnabledCore(enabled);

    public static void AttachForm(Form form) => Instance.AttachFormCore(form);

    public static void ResetTrail() => Instance.ResetTrailCore();

    private void ResetTrailCore()
    {
        if (_disposed)
            return;

        _timer.Stop();
        ClearTrail();
        InvalidateActiveFormSurfaces();
    }

    private void SetEnabledCore(bool enabled)
    {
        if (_disposed)
            return;

        _enabled = enabled;

        if (enabled)
        {
            if (!_filterInstalled)
            {
                Application.AddMessageFilter(this);
                _filterInstalled = true;
            }
        }
        else
        {
            if (_filterInstalled)
            {
                Application.RemoveMessageFilter(this);
                _filterInstalled = false;
            }

            _timer.Stop();
            ClearTrail();
            InvalidateActiveFormSurfaces();
        }
    }

    private void AttachFormCore(Form form)
    {
        if (_disposed || form.IsDisposed || form is FloatingWidgetForm or OverlaySnipForm)
            return;

        if (_enabled && !_filterInstalled)
        {
            Application.AddMessageFilter(this);
            _filterInstalled = true;
        }

        HookControlTree(form);
    }

    private void HookControlTree(Control control)
    {
        if (control.IsDisposed || IsExcludedInteractiveControl(control))
            return;

        if (control is Form or Panel or TableLayoutPanel or FlowLayoutPanel or RoundedCardPanel)
        {
            EnableDoubleBuffering(control);

            if (_hookedControls.Add(control))
            {
                control.Paint += OnTrackedControlPaint;
                control.ControlAdded += (_, e) =>
                {
                    if (e.Control is not null) HookControlTree(e.Control);
                };
                control.Disposed += (_, _) => _hookedControls.Remove(control);
            }
        }

        foreach (Control child in control.Controls)
            HookControlTree(child);
    }

    public static void EnableDoubleBuffering(Control control)
    {
        try
        {
            DoubleBufferedProp?.SetValue(control, true);
        }
        catch
        {
            // Ignore non-applicable controls
        }
    }

    private static bool IsExcludedInteractiveControl(Control control) =>
        control is ComboBox or ThemedComboBox or TextBox or RichTextBox or DataGridView or CheckBox or Button or RoundedButton or
                   ClosableChipButton or RoundedInputPanel or MarkdownOutputViewer or ChatConversationPanel or ModernProgressBar or
                   PillBadge or LanguageSelectorButton or ThemeSelectorButton or PictureBox or LinkLabel or ChromeTabStrip;

    public bool PreFilterMessage(ref Message m)
    {
        if (_disposed || !_enabled || m.Msg != WM_MOUSEMOVE)
            return false;

        var targetCtrl = Control.FromHandle(m.HWnd);
        var hostForm = targetCtrl?.FindForm();
        if (hostForm is null || hostForm.IsDisposed || !hostForm.Visible ||
            hostForm.WindowState == FormWindowState.Minimized ||
            hostForm is FloatingWidgetForm or OverlaySnipForm)
        {
            return false;
        }

        var screenPt = Cursor.Position;
        var dx = screenPt.X - _lastRecordedScreenPos.X;
        var dy = screenPt.Y - _lastRecordedScreenPos.Y;
        if (dx * dx + dy * dy < 4 && _activeForm == hostForm)
            return false;

        if (_activeForm is not null && _activeForm != hostForm && !_activeForm.IsDisposed)
        {
            InvalidateTrackedSurfacesInRect(_activeForm, _lastDirtyRect);
            _lastDirtyRect = Rectangle.Empty;
        }

        _activeForm = hostForm;
        _lastRecordedScreenPos = screenPt;
        RecordPoint(screenPt);

        if (!_timer.Enabled)
            _timer.Start();

        return false;
    }

    internal void RecordPoint(Point screenPos)
    {
        _ring[_writeIndex] = new TrailPoint
        {
            ScreenPos = screenPos,
            TimestampMs = _clock.ElapsedMilliseconds,
            Active = true
        };
        _writeIndex = (_writeIndex + 1) % RingCapacity;
        if (_activeCount < RingCapacity)
            _activeCount++;
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_disposed || !_enabled || _activeForm is null || _activeForm.IsDisposed ||
            !_activeForm.Visible || _activeForm.WindowState == FormWindowState.Minimized)
        {
            if (!_disposed)
            {
                _timer.Stop();
                ClearTrail();
            }
            return;
        }

        var now = _clock.ElapsedMilliseconds;
        var anyAlive = false;
        var minX = int.MaxValue;
        var minY = int.MaxValue;
        var maxX = int.MinValue;
        var maxY = int.MinValue;

        for (var i = 0; i < RingCapacity; i++)
        {
            if (!_ring[i].Active) continue;

            var age = now - _ring[i].TimestampMs;
            if (age >= FadeDurationMs)
            {
                _ring[i].Active = false;
                continue;
            }

            anyAlive = true;
            var local = _activeForm.PointToClient(_ring[i].ScreenPos);
            if (local.X < minX) minX = local.X;
            if (local.Y < minY) minY = local.Y;
            if (local.X > maxX) maxX = local.X;
            if (local.Y > maxY) maxY = local.Y;
        }

        if (!anyAlive)
        {
            ClearTrail();
            InvalidateTrackedSurfacesInRect(_activeForm, _lastDirtyRect);
            _lastDirtyRect = Rectangle.Empty;
            _timer.Stop();
            return;
        }

        var pad = (int)AmbientGlowRadius + 14;
        var currentDirty = Rectangle.FromLTRB(minX - pad, minY - pad, maxX + pad, maxY + pad);
        var unionDirty = _lastDirtyRect.IsEmpty ? currentDirty : Rectangle.Union(_lastDirtyRect, currentDirty);

        InvalidateTrackedSurfacesInRect(_activeForm, unionDirty);
        _lastDirtyRect = currentDirty;
    }

    private void OnTrackedControlPaint(object? sender, PaintEventArgs e)
    {
        if (_disposed || !_enabled || _activeCount == 0 || sender is not Control ctrl || ctrl.IsDisposed)
            return;

        if (_activeForm is null || ctrl.FindForm() != _activeForm)
            return;

        var now = _clock.ElapsedMilliseconds;
        Span<PointF> controlPts = stackalloc PointF[RingCapacity];
        Span<float> controlLife = stackalloc float[RingCapacity];
        var count = 0;

        for (var offset = 0; offset < RingCapacity; offset++)
        {
            var idx = (_writeIndex + offset) % RingCapacity;
            var tp = _ring[idx];
            if (!tp.Active) continue;

            var age = now - tp.TimestampMs;
            if (age < 0 || age >= FadeDurationMs) continue;

            var localPt = ctrl.PointToClient(tp.ScreenPos);
            controlPts[count] = new PointF(localPt.X, localPt.Y);
            controlLife[count] = 1f - (float)(age / FadeDurationMs);
            count++;
        }

        if (count == 0) return;

        var g = e.Graphics;
        var gState = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var accent = UiTheme.IsDarkMode
            ? ColorTranslator.FromHtml("#3B82F6")
            : ColorTranslator.FromHtml("#2563EB");

        try
        {
            // Strictly exclude native Win32 input/selection controls from GDI+ drawing region
            ExcludeInteractiveChildren(g, ctrl);

            var latest = controlPts[count - 1];
            var latestLife = controlLife[count - 1];
            var expanded = RectangleF.Inflate(ctrl.ClientRectangle, AmbientGlowRadius, AmbientGlowRadius);
            if (expanded.Contains(latest))
            {
                DrawAmbientGlassGlow(g, ctrl, latest, accent, latestLife);
            }

            if (count >= 2)
            {
                DrawCatmullRomRibbon(g, controlPts[..count], controlLife[..count], accent);
            }
        }
        finally
        {
            g.Restore(gState);
        }
    }

    private static void ExcludeInteractiveChildren(Graphics g, Control container)
    {
        foreach (Control child in container.Controls)
        {
            if (!child.Visible || child.Width <= 0 || child.Height <= 0)
                continue;

            if (IsExcludedInteractiveControl(child))
            {
                var padded = Rectangle.Inflate(child.Bounds, 2, 2);
                g.ExcludeClip(padded);
            }
        }
    }

    private static void DrawCatmullRomRibbon(Graphics g, ReadOnlySpan<PointF> pts, ReadOnlySpan<float> life, Color accent)
    {
        var maxSamples = (pts.Length - 1) * SubStepsPerSegment + 1;
        Span<PointF> samples = stackalloc PointF[maxSamples];
        Span<float> sampleLife = stackalloc float[maxSamples];
        var sampleCount = 0;

        for (var seg = 0; seg < pts.Length - 1; seg++)
        {
            var p0 = pts[Math.Max(0, seg - 1)];
            var p1 = pts[seg];
            var p2 = pts[seg + 1];
            var p3 = pts[Math.Min(pts.Length - 1, seg + 2)];
            var l1 = life[seg];
            var l2 = life[seg + 1];

            for (var s = 0; s < SubStepsPerSegment; s++)
            {
                var t = (float)s / SubStepsPerSegment;
                samples[sampleCount] = EvalCatmullRom(p0, p1, p2, p3, t);
                sampleLife[sampleCount] = l1 + (l2 - l1) * t;
                sampleCount++;
            }
        }

        samples[sampleCount] = pts[^1];
        sampleLife[sampleCount] = life[^1];
        sampleCount++;

        // Ultra-soft low opacity tuned for deep obsidian (#07080B) & clean light (#F4F5F8)
        var maxAlpha = UiTheme.IsDarkMode ? 25f : 20f;
        var totalSegs = Math.Max(1, sampleCount - 1);

        for (var i = 1; i < sampleCount; i++)
        {
            var progress = (float)i / totalSegs;
            var smoothFade = progress * progress;
            var alpha = (int)(smoothFade * sampleLife[i] * maxAlpha);
            if (alpha <= 1) continue;

            var width = 0.5f + progress * 2.5f; // 0.5 px -> 3.0 px

            using var path = new GraphicsPath();
            path.AddLine(samples[i - 1], samples[i]);
            using var pen = new Pen(Color.FromArgb(alpha, accent), width)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawPath(pen, path);
        }
    }

    private static PointF EvalCatmullRom(PointF p0, PointF p1, PointF p2, PointF p3, float t)
    {
        var t2 = t * t;
        var t3 = t2 * t;

        var x = 0.5f * (
            (2f * p1.X) +
            (-p0.X + p2.X) * t +
            (2f * p0.X - 5f * p1.X + 4f * p2.X - p3.X) * t2 +
            (-p0.X + 3f * p1.X - 3f * p2.X + p3.X) * t3);

        var y = 0.5f * (
            (2f * p1.Y) +
            (-p0.Y + p2.Y) * t +
            (2f * p0.Y - 5f * p1.Y + 4f * p2.Y - p3.Y) * t2 +
            (-p0.Y + 3f * p1.Y - 3f * p2.Y + p3.Y) * t3);

        return new PointF(x, y);
    }

    private static void DrawAmbientGlassGlow(Graphics g, Control ctrl, PointF center, Color accent, float life)
    {
        var maxAlpha = UiTheme.IsDarkMode ? 15f : 10f;
        var alpha = (int)(life * maxAlpha);
        if (alpha <= 1) return;

        var glowRect = new RectangleF(
            center.X - AmbientGlowRadius,
            center.Y - AmbientGlowRadius,
            AmbientGlowRadius * 2f,
            AmbientGlowRadius * 2f);

        using var glowPath = new GraphicsPath();
        glowPath.AddEllipse(glowRect);

        using var brush = new PathGradientBrush(glowPath)
        {
            CenterPoint = center,
            CenterColor = Color.FromArgb(alpha, accent),
            SurroundColors = [Color.FromArgb(0, accent)]
        };

        if (ctrl is RoundedCardPanel card)
        {
            var clipRect = new RectangleF(1f, 1f, Math.Max(1f, ctrl.Width - 2f), Math.Max(1f, ctrl.Height - 2f));
            using var clipPath = UiTheme.CreateRoundedRectPath(clipRect, card.CornerRadius);
            var state = g.Save();
            try
            {
                g.SetClip(clipPath, CombineMode.Intersect);
                g.FillPath(brush, glowPath);
            }
            finally
            {
                g.Restore(state);
            }
        }
        else
        {
            g.FillPath(brush, glowPath);
        }
    }

    /// <summary>
    /// Sadece takip edilen arka plan konteynerlerini invalidateChildren: false ile yeniler;
    /// böylece ComboBox, TextBox ve diğer yerel Win32 kontrolleri asla gereksiz yeniden boyanmaz.
    /// </summary>
    private void InvalidateTrackedSurfacesInRect(Form form, Rectangle formClientRect)
    {
        if (form.IsDisposed || !form.IsHandleCreated || formClientRect.IsEmpty)
            return;

        var screenRect = form.RectangleToScreen(formClientRect);
        foreach (var ctrl in _hookedControls)
        {
            if (ctrl.IsDisposed || !ctrl.Visible || !ctrl.IsHandleCreated || ctrl.FindForm() != form)
                continue;

            var localRect = ctrl.RectangleToClient(screenRect);
            var clipped = Rectangle.Intersect(ctrl.ClientRectangle, localRect);
            if (!clipped.IsEmpty)
            {
                ctrl.Invalidate(clipped, invalidateChildren: false);
            }
        }
    }

    private void InvalidateActiveFormSurfaces()
    {
        if (_activeForm is not null && !_activeForm.IsDisposed && _activeForm.IsHandleCreated)
        {
            InvalidateTrackedSurfacesInRect(_activeForm, _activeForm.ClientRectangle);
        }
        _lastDirtyRect = Rectangle.Empty;
    }

    private void ClearTrail()
    {
        for (var i = 0; i < RingCapacity; i++)
            _ring[i].Active = false;
        _activeCount = 0;
        _lastRecordedScreenPos = new Point(int.MinValue, int.MinValue);
    }
}
