using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Security.Cryptography;

namespace ScreenClipboardAssistant.Services;

/// <summary>
/// Thread-safe, bounded (max 20 entries) SHA-256 keyed in-memory LRU thumbnail cache.
/// Always returns an independent Bitmap clone to callers so external Dispose() calls
/// can never corrupt cached instances; evicted and shutdown entries are deterministically disposed.
/// </summary>
public static class ThumbnailCache
{
    public const int MaxCapacity = 20;

    private sealed class CacheNode(string key, Bitmap bitmap)
    {
        public string Key { get; } = key;
        public Bitmap Bitmap { get; } = bitmap;
    }

    private static readonly object SyncLock = new();
    private static readonly Dictionary<string, LinkedListNode<CacheNode>> Map = new(StringComparer.Ordinal);
    private static readonly LinkedList<CacheNode> LruList = new();
    private static bool _exitHooked;

    /// <summary>
    /// Returns a caller-owned Bitmap clone sized to fit within (maxWidth x maxHeight),
    /// using SHA-256(imageBytes) + target dimensions as the LRU cache key.
    /// </summary>
    public static Bitmap? GetOrCreateThumbnail(byte[]? imageBytes, int maxWidth, int maxHeight)
    {
        if (imageBytes is not { Length: > 0 } || maxWidth <= 0 || maxHeight <= 0)
            return null;

        var hashHex = Convert.ToHexString(SHA256.HashData(imageBytes));
        var key = $"{hashHex}:{maxWidth}x{maxHeight}";

        lock (SyncLock)
        {
            EnsureExitHookedLocked();
            if (Map.TryGetValue(key, out var existing))
            {
                LruList.Remove(existing);
                LruList.AddFirst(existing);
                return SafeClone(existing.Value.Bitmap);
            }
        }

        // Decode & resize outside the lock so UI/worker threads never stall on image decoding
        Bitmap? created = null;
        try
        {
            using var ms = new MemoryStream(imageBytes, writable: false);
            using var src = Image.FromStream(ms);
            var scale = Math.Min((float)maxWidth / src.Width, (float)maxHeight / src.Height);
            var w = Math.Max(1, (int)Math.Round(src.Width * scale));
            var h = Math.Max(1, (int)Math.Round(src.Height * scale));

            created = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(created);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(src, 0, 0, w, h);
        }
        catch (Exception ex)
        {
            created?.Dispose();
            Debug.WriteLine($"[ThumbnailCache.GetOrCreateThumbnail] {ex.Message}");
            return null;
        }

        lock (SyncLock)
        {
            if (Map.TryGetValue(key, out var raceExisting))
            {
                created.Dispose();
                LruList.Remove(raceExisting);
                LruList.AddFirst(raceExisting);
                return SafeClone(raceExisting.Value.Bitmap);
            }

            var node = new LinkedListNode<CacheNode>(new CacheNode(key, created));
            LruList.AddFirst(node);
            Map[key] = node;

            while (LruList.Count > MaxCapacity && LruList.Last is { } tail)
            {
                LruList.RemoveLast();
                Map.Remove(tail.Value.Key);
                tail.Value.Bitmap.Dispose();
            }

            return SafeClone(created);
        }
    }

    public static void Clear()
    {
        lock (SyncLock)
        {
            foreach (var node in LruList)
                node.Bitmap.Dispose();
            LruList.Clear();
            Map.Clear();
        }
    }

    private static Bitmap? SafeClone(Bitmap source)
    {
        try
        {
            return new Bitmap(source);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ThumbnailCache.SafeClone] {ex.Message}");
            return null;
        }
    }

    private static void EnsureExitHookedLocked()
    {
        if (_exitHooked) return;
        Application.ApplicationExit += OnApplicationExit;
        _exitHooked = true;
    }

    private static void OnApplicationExit(object? sender, EventArgs e)
    {
        Clear();
        lock (SyncLock)
        {
            if (_exitHooked)
            {
                Application.ApplicationExit -= OnApplicationExit;
                _exitHooked = false;
            }
        }
    }
}
