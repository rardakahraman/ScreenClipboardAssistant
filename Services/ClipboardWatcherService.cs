using System.Runtime.InteropServices;

namespace ScreenClipboardAssistant.Services;

/// <summary>
/// Win32 AddClipboardFormatListener (WM_CLIPBOARDUPDATE) tabanlı sıfır CPU yüküyle çalışan
/// isteğe bağlı akıllı pano izleyici. Uygulamanın kendi kopyalama işlemlerini yoksayar;
/// harici bir uygulamada görsel veya 40+ karakterlik anlamlı metin kopyalandığında olay tetikler.
/// </summary>
public sealed class ClipboardWatcherService : NativeWindow, IDisposable
{
    private const int WmClipboardUpdate = 0x031D;
    private const int MinMeaningfulTextLength = 41;
    private const int SelfCopyIgnoreWindowMs = 1500;
    private const int DebounceMs = 700;

    private static long _suppressUntilTick;

    private bool _isListening;
    private bool _disposed;
    private long _lastNotifyTick;
    private string? _lastSeenTextHash;

    public event Action? MeaningfulClipboardChanged;

    public bool IsEnabled => _isListening;

    public static bool IsCurrentlySuppressed() =>
        Environment.TickCount64 <= Interlocked.Read(ref _suppressUntilTick);

    /// <summary>
    /// Belirtilen süre boyunca tüm WM_CLIPBOARDUPDATE bildirimlerini bastırır
    /// (Windows'un CF_BITMAP/CF_DIB gibi çoklu formatlar için art arda fırlattığı çift tetiklemeleri önler).
    /// </summary>
    public static void SuppressNotificationsFor(TimeSpan duration)
    {
        var ms = (long)Math.Max(0, duration.TotalMilliseconds);
        var target = Environment.TickCount64 + ms;
        while (true)
        {
            var current = Interlocked.Read(ref _suppressUntilTick);
            if (target <= current)
                return;
            if (Interlocked.CompareExchange(ref _suppressUntilTick, target, current) == current)
                return;
        }
    }

    public static void MarkInternalClipboardWrite() =>
        SuppressNotificationsFor(TimeSpan.FromMilliseconds(SelfCopyIgnoreWindowMs));

    public static void SuppressNextNotification() =>
        SuppressNotificationsFor(TimeSpan.FromMilliseconds(SelfCopyIgnoreWindowMs));

    public void SetEnabled(bool enabled)
    {
        if (_disposed) return;
        if (enabled) Start();
        else Stop();
    }

    public void Start()
    {
        if (_disposed || _isListening) return;

        if (Handle == IntPtr.Zero)
        {
            CreateHandle(new CreateParams
            {
                Caption = "ScreenClipboardAssistant_ClipboardListener",
                Style = 0,
                ExStyle = 0
            });
        }

        if (Handle != IntPtr.Zero && AddClipboardFormatListener(Handle))
        {
            _isListening = true;
        }
    }

    public void Stop()
    {
        if (!_isListening) return;
        if (Handle != IntPtr.Zero)
            _ = RemoveClipboardFormatListener(Handle);
        _isListening = false;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmClipboardUpdate && _isListening)
        {
            OnClipboardUpdated();
        }
        base.WndProc(ref m);
    }

    private void OnClipboardUpdated()
    {
        if (IsCurrentlySuppressed())
            return;

        var now = Environment.TickCount64;
        if (now - _lastNotifyTick < DebounceMs)
            return;

        if (!HasMeaningfulExternalClipboardContent())
            return;

        _lastNotifyTick = now;
        MeaningfulClipboardChanged?.Invoke();
    }

    private bool HasMeaningfulExternalClipboardContent()
    {
        try
        {
            if (Clipboard.ContainsImage())
            {
                _lastSeenTextHash = null;
                return true;
            }

            if (Clipboard.ContainsText())
            {
                var text = Clipboard.GetText(TextDataFormat.UnicodeText);
                if (string.IsNullOrWhiteSpace(text))
                    return false;

                var trimmed = text.Trim();
                if (trimmed.Length < MinMeaningfulTextLength)
                    return false;

                var signature = $"{trimmed.Length}:{trimmed[..Math.Min(32, trimmed.Length)]}:{trimmed[^Math.Min(16, trimmed.Length)..]}";
                if (signature == _lastSeenTextHash)
                    return false;

                _lastSeenTextHash = signature;
                return true;
            }
        }
        catch
        {
            // Clipboard temporarily locked by another process; ignore gracefully
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        if (Handle != IntPtr.Zero)
            DestroyHandle();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
}
