using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ScreenClipboardAssistant.Services;

/// <summary>
/// Büyük ekran yakalama / kırpma tamponları serbest bırakıldıktan veya uygulama sistem tepsisi
/// moduna alındığında çalışma kümesini (working set) hafifleten düşük maliyetli bellek yardımcısı.
/// </summary>
public static class MemoryTrimHelper
{
    public static void TrimBackgroundWorkingSet()
    {
        try
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false);
            using var current = Process.GetCurrentProcess();
            _ = EmptyWorkingSet(current.Handle);
        }
        catch
        {
            // Safe no-op on restricted environments
        }
    }

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);
}
