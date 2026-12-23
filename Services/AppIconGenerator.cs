using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ScreenClipboardAssistant.Services;

public static class AppIconGenerator
{
    private static readonly int[] IconSizes = [16, 32, 48, 256];
    private static Icon? _cachedAppIcon;
    private static readonly object SyncLock = new();

    public static string GetIconFilePath() =>
        Path.Combine(AppContext.BaseDirectory, "app.ico");

    public static string EnsureAppIconFile(string? targetPath = null)
    {
        var path = string.IsNullOrWhiteSpace(targetPath) ? GetIconFilePath() : targetPath;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var icoBytes = BuildMultiResolutionIcoBytes();
        try
        {
            if (File.Exists(path))
            {
                var existing = File.ReadAllBytes(path);
                if (existing.AsSpan().SequenceEqual(icoBytes))
                    return path;
            }

            var tempPath = path + ".tmp";
            File.WriteAllBytes(tempPath, icoBytes);
            File.Move(tempPath, path, overwrite: true);
        }
        catch when (File.Exists(path))
        {
            // Existing icon file is locked by Explorer; reuse it cleanly.
        }

        return path;
    }

    public static Icon GetAppIcon()
    {
        lock (SyncLock)
        {
            if (_cachedAppIcon is not null)
                return _cachedAppIcon;

            try
            {
                var path = EnsureAppIconFile();
                using var fs = File.OpenRead(path);
                using var loaded = new Icon(fs, 32, 32);
                _cachedAppIcon = (Icon)loaded.Clone();
                return _cachedAppIcon;
            }
            catch
            {
                using var bmp = RenderIconBitmap(64);
                var hIcon = bmp.GetHicon();
                try
                {
                    using var tempIcon = Icon.FromHandle(hIcon);
                    _cachedAppIcon = (Icon)tempIcon.Clone();
                    return _cachedAppIcon;
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }
    }

    public static Bitmap RenderIconBitmap(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(Color.Transparent);

        DrawBrandIcon(g, new RectangleF(0, 0, size, size));
        return bmp;
    }

    public static void DrawBrandIcon(Graphics g, RectangleF bounds)
    {
        var scale = Math.Min(bounds.Width, bounds.Height) / 44f;
        var ox = bounds.X + (bounds.Width - 44f * scale) / 2f;
        var oy = bounds.Y + (bounds.Height - 44f * scale) / 2f;

        float Sx(float v) => ox + v * scale;
        float Sy(float v) => oy + v * scale;

        var cardRect = new RectangleF(Sx(0.5f), Sy(0.5f), 43f * scale, 43f * scale);
        var radius = 10f * scale;

        // 1. Dark Navy -> Cobalt Blue -> Cyan diagonal gradient rounded square
        using (var bgPath = CreateRoundedPath(cardRect, radius))
        using (var grad = new LinearGradientBrush(
            new PointF(cardRect.Left, cardRect.Top),
            new PointF(cardRect.Right, cardRect.Bottom),
            ColorTranslator.FromHtml("#0F172A"),
            ColorTranslator.FromHtml("#06B6D4")))
        {
            grad.InterpolationColors = new ColorBlend
            {
                Colors =
                [
                    ColorTranslator.FromHtml("#0F172A"),
                    ColorTranslator.FromHtml("#1D4ED8"),
                    ColorTranslator.FromHtml("#06B6D4")
                ],
                Positions = [0f, 0.55f, 1f]
            };
            g.FillPath(grad, bgPath);
        }

        // 2. Crisp white screen-capture corner frame brackets
        var stroke = Math.Max(1.35f, 2.4f * scale);
        using (var bracketPen = new Pen(Color.White, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        })
        {
            DrawCornerBracket(g, bracketPen, Sx(10), Sy(16), Sx(10), Sy(10), Sx(16), Sy(10));
            DrawCornerBracket(g, bracketPen, Sx(28), Sy(10), Sx(34), Sy(10), Sx(34), Sy(16));
            DrawCornerBracket(g, bracketPen, Sx(34), Sy(28), Sx(34), Sy(34), Sx(28), Sy(34));
            DrawCornerBracket(g, bracketPen, Sx(16), Sy(34), Sx(10), Sy(34), Sx(10), Sy(28));
        }

        // 3. Glowing 4-point AI star in center
        var starPoints = new PointF[]
        {
            new(Sx(22f), Sy(13.5f)),
            new(Sx(24.3f), Sy(19.7f)),
            new(Sx(30.5f), Sy(22f)),
            new(Sx(24.3f), Sy(24.3f)),
            new(Sx(22f), Sy(30.5f)),
            new(Sx(19.7f), Sy(24.3f)),
            new(Sx(13.5f), Sy(22f)),
            new(Sx(19.7f), Sy(19.7f))
        };

        using (var glowBrush = new SolidBrush(Color.FromArgb(65, 103, 232, 249)))
        {
            g.FillEllipse(glowBrush, Sx(15f), Sy(15f), 14f * scale, 14f * scale);
        }

        using (var starBrush = new SolidBrush(Color.White))
        {
            g.FillPolygon(starBrush, starPoints);
        }

        // 4. Sparkling cyan star dot
        using var dotBrush = new SolidBrush(ColorTranslator.FromHtml("#67E8F9"));
        var dotR = Math.Max(0.9f, 1.65f * scale);
        g.FillEllipse(dotBrush, Sx(29.5f) - dotR, Sy(14.5f) - dotR, dotR * 2f, dotR * 2f);
    }

    public static byte[] BuildMultiResolutionIcoBytes()
    {
        var frames = new List<(int Size, byte[] Data)>(IconSizes.Length);
        foreach (var size in IconSizes)
        {
            using var bmp = RenderIconBitmap(size);
            var data = size >= 256 ? EncodePngFrame(bmp) : EncodeBmpDibFrame(bmp);
            frames.Add((size, data));
        }

        using var ms = new MemoryStream();
        using var writer = new BinaryWriter(ms);

        // ICONDIR header (6 bytes)
        writer.Write((ushort)0); // Reserved
        writer.Write((ushort)1); // Type: ICO
        writer.Write((ushort)frames.Count);

        var offset = 6 + (16 * frames.Count);
        foreach (var (size, data) in frames)
        {
            writer.Write((byte)(size >= 256 ? 0 : size)); // Width
            writer.Write((byte)(size >= 256 ? 0 : size)); // Height
            writer.Write((byte)0);                        // Palette color count
            writer.Write((byte)0);                        // Reserved
            writer.Write((ushort)1);                      // Color planes
            writer.Write((ushort)32);                     // Bits per pixel
            writer.Write((uint)data.Length);              // Image data size
            writer.Write((uint)offset);                   // Offset in file
            offset += data.Length;
        }

        foreach (var (_, data) in frames)
            writer.Write(data);

        writer.Flush();
        return ms.ToArray();
    }

    private static byte[] EncodePngFrame(Bitmap bmp)
    {
        using var pngMs = new MemoryStream();
        bmp.Save(pngMs, ImageFormat.Png);
        return pngMs.ToArray();
    }

    private static byte[] EncodeBmpDibFrame(Bitmap bmp)
    {
        var w = bmp.Width;
        var h = bmp.Height;
        var andRowBytes = ((w + 31) / 32) * 4;
        var xorSize = w * h * 4;
        var andSize = andRowBytes * h;

        using var ms = new MemoryStream(40 + xorSize + andSize);
        using var bw = new BinaryWriter(ms);

        // BITMAPINFOHEADER (40 bytes) — biHeight is doubled for XOR + AND mask in ICO format
        bw.Write((uint)40);
        bw.Write(w);
        bw.Write(h * 2);
        bw.Write((ushort)1);  // biPlanes
        bw.Write((ushort)32); // biBitCount
        bw.Write((uint)0);    // BI_RGB
        bw.Write((uint)(xorSize + andSize));
        bw.Write(0);          // biXPelsPerMeter
        bw.Write(0);          // biYPelsPerMeter
        bw.Write((uint)0);    // biClrUsed
        bw.Write((uint)0);    // biClrImportant

        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var pixels = new byte[Math.Abs(data.Stride) * h];
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            var stride = Math.Abs(data.Stride);

            // Bottom-up BGRA XOR bitmap
            for (var y = h - 1; y >= 0; y--)
            {
                bw.Write(pixels, y * stride, w * 4);
            }

            // Bottom-up 1bpp AND mask (1 = transparent, 0 = opaque)
            var maskRow = new byte[andRowBytes];
            for (var y = h - 1; y >= 0; y--)
            {
                Array.Clear(maskRow);
                var rowOffset = y * stride;
                for (var x = 0; x < w; x++)
                {
                    var alpha = pixels[rowOffset + x * 4 + 3];
                    if (alpha == 0)
                        maskRow[x >> 3] |= (byte)(0x80 >> (x & 7));
                }
                bw.Write(maskRow);
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        bw.Flush();
        return ms.ToArray();
    }

    private static void DrawCornerBracket(Graphics g, Pen pen, float x1, float y1, float cx, float cy, float x2, float y2)
    {
        using var path = new GraphicsPath();
        path.AddLine(x1, y1, cx, cy);
        path.AddLine(cx, cy, x2, y2);
        g.DrawPath(pen, path);
    }

    private static GraphicsPath CreateRoundedPath(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
