using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Interop;

public static class ScreenCaptureService
{
    public const int MaxImageDimension = 1280;
    public const long JpegQuality = 85L;
    private const int MaxTextFileBytes = 256 * 1024; // 256 KB safe text limit
    private const int MaxPdfFileBytes = 20 * 1024 * 1024; // 20 MB Gemini inlineData limit

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff"
    };

    private static readonly HashSet<string> SupportedDropExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif", ".tif", ".tiff",
        ".pdf",
        ".cs", ".txt", ".json", ".xml", ".log", ".md", ".csv", ".py", ".js", ".ts", ".sql",
        ".html", ".css", ".yaml", ".yml", ".ini", ".bat", ".ps1", ".java", ".cpp", ".h"
    };

    public static bool IsSupportedDropFile(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return false;
        var ext = Path.GetExtension(filePath);
        return !string.IsNullOrEmpty(ext) && SupportedDropExtensions.Contains(ext);
    }

    private static readonly ImageCodecInfo? JpegCodec =
        ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.MimeType == "image/jpeg");

    public static Rectangle GetCombinedVirtualBounds()
    {
        var bounds = SystemInformation.VirtualScreen;
        var screens = Screen.AllScreens;
        if (screens.Length > 0)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
                bounds = screens[0].Bounds;

            foreach (var screen in screens)
                bounds = Rectangle.Union(bounds, screen.Bounds);
        }

        if (bounds.Width <= 0 || bounds.Height <= 0)
            bounds = new Rectangle(0, 0, 1920, 1080);

        return bounds;
    }

    public static (Bitmap Snapshot, Rectangle VirtualBounds) CaptureVirtualScreen()
    {
        var screens = Screen.AllScreens;
        var bounds = screens.Length == 1
            ? screens[0].Bounds
            : GetCombinedVirtualBounds();

        if (bounds.Width <= 0 || bounds.Height <= 0)
            bounds = new Rectangle(0, 0, 1920, 1080);

        var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
        return (bitmap, bounds);
    }

    public static AnalysisInput CropFromSnapshot(Bitmap snapshot, Rectangle cropRect)
    {
        var safeRect = Rectangle.Intersect(cropRect, new Rectangle(0, 0, snapshot.Width, snapshot.Height));
        if (safeRect.Width <= 0 || safeRect.Height <= 0)
            throw new ArgumentException("Geçersiz ekran seçim alanı.");

        using var cropped = snapshot.Clone(safeRect, PixelFormat.Format32bppArgb);
        return EncodeImageToInput(
            cropped,
            InputSourceKind.ScreenSnip,
            $"Ekran Bölgesi ({safeRect.Width}×{safeRect.Height} px)");
    }

    public static AnalysisInput EncodeImageToInput(
        Image sourceImage,
        InputSourceKind kind,
        string sourceLabel,
        string? filePath = null)
    {
        using var normalized = ResizeAndFlattenForJpeg(sourceImage, MaxImageDimension);
        using var ms = new MemoryStream();

        if (JpegCodec is not null)
        {
            using var encoderParams = new EncoderParameters(1);
            encoderParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, JpegQuality);
            normalized.Save(ms, JpegCodec, encoderParams);
        }
        else
        {
            normalized.Save(ms, ImageFormat.Jpeg);
        }

        var jpegBytes = ms.ToArray();

        return new AnalysisInput
        {
            SourceKind = kind,
            SourceLabel = sourceLabel,
            ImageBytes = jpegBytes,
            ImageBase64 = Convert.ToBase64String(jpegBytes),
            ImageMimeType = "image/jpeg",
            FilePath = filePath
        };
    }

    public static Task<(AnalysisInput? Input, string? ErrorMessage)> LoadFileAsInputAsync(string filePath) =>
        Task.Run(() => LoadFileAsInput(filePath));

    public static (AnalysisInput? Input, string? ErrorMessage) LoadFileAsInput(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return (null, $"Dosya bulunamadı: {filePath}");

        var fileName = Path.GetFileName(filePath);
        var ext = Path.GetExtension(filePath);

        try
        {
            if (ImageExtensions.Contains(ext))
            {
                using var fileStream = File.OpenRead(filePath);
                using var image = Image.FromStream(fileStream);
                var input = EncodeImageToInput(
                    image,
                    InputSourceKind.FileImage,
                    $"Görsel Dosyası: {fileName} ({image.Width}×{image.Height})",
                    filePath);
                return (input, null);
            }

            if (ext.Equals(".webp", StringComparison.OrdinalIgnoreCase))
            {
                var rawBytes = File.ReadAllBytes(filePath);
                if (rawBytes.Length > 10 * 1024 * 1024)
                    return (null, "Görsel dosyası 10 MB sınırını aşıyor.");

                return (new AnalysisInput
                {
                    SourceKind = InputSourceKind.FileImage,
                    SourceLabel = $"Görsel Dosyası: {fileName}",
                    ImageBytes = rawBytes,
                    ImageBase64 = Convert.ToBase64String(rawBytes),
                    ImageMimeType = "image/webp",
                    FilePath = filePath
                }, null);
            }

            if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                var pdfInfo = new FileInfo(filePath);
                if (pdfInfo.Length == 0)
                    return (null, $"Seçilen PDF dosyası boş: {fileName}");
                if (pdfInfo.Length > MaxPdfFileBytes)
                    return (null, $"PDF dosyası 20 MB sınırını aşıyor ({pdfInfo.Length / (1024.0 * 1024.0):0.1} MB).");

                var pdfBytes = File.ReadAllBytes(filePath);
                return (new AnalysisInput
                {
                    SourceKind = InputSourceKind.FilePdf,
                    SourceLabel = $"PDF: {fileName} ({pdfBytes.Length / 1024.0:0.#} KB)",
                    ImageBytes = pdfBytes,
                    ImageBase64 = Convert.ToBase64String(pdfBytes),
                    ImageMimeType = "application/pdf",
                    FilePath = filePath
                }, null);
            }

            var fileInfo = new FileInfo(filePath);
            if (fileInfo.Length == 0)
                return (null, $"Seçilen dosya boş: {fileName}");

            var bytesToRead = (int)Math.Min(fileInfo.Length, MaxTextFileBytes);
            var buffer = new byte[bytesToRead];
            using (var fs = File.OpenRead(filePath))
            {
                fs.ReadExactly(buffer, 0, bytesToRead);
            }

            if (LooksLikeBinary(buffer))
                return (null, $"Bu dosya türü doğrudan metin veya görsel olarak analiz edilemiyor: {fileName}");

            var text = Encoding.UTF8.GetString(buffer);
            if (fileInfo.Length > MaxTextFileBytes)
                text += $"\n\n[Not: Dosya {fileInfo.Length:N0} bayt olduğu için ilk {MaxTextFileBytes:N0} baytı analiz kapsamına alındı.]";

            return (new AnalysisInput
            {
                SourceKind = InputSourceKind.FileText,
                SourceLabel = $"Dosya: {fileName}",
                TextContent = text,
                FilePath = filePath
            }, null);
        }
        catch (Exception ex)
        {
            return (null, $"Dosya okunurken hata oluştu ({fileName}): {ex.Message}");
        }
    }

    public static Bitmap ResizeIfNeeded(Image source, int maxDimension) =>
        ResizeAndFlattenForJpeg(source, maxDimension);

    private static Bitmap ResizeAndFlattenForJpeg(Image source, int maxDimension)
    {
        var width = source.Width;
        var height = source.Height;

        int targetW;
        int targetH;
        if (width <= maxDimension && height <= maxDimension)
        {
            targetW = width;
            targetH = height;
        }
        else
        {
            var scale = Math.Min((double)maxDimension / width, (double)maxDimension / height);
            targetW = Math.Max(1, (int)Math.Round(width * scale));
            targetH = Math.Max(1, (int)Math.Round(height * scale));
        }

        var output = new Bitmap(targetW, targetH, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(output);
        g.Clear(Color.White);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(source, 0, 0, targetW, targetH);
        return output;
    }

    private static bool LooksLikeBinary(byte[] buffer)
    {
        var sampleLength = Math.Min(buffer.Length, 4096);
        var nullCount = 0;
        for (var i = 0; i < sampleLength; i++)
        {
            if (buffer[i] == 0)
                nullCount++;
        }

        return nullCount > 2;
    }
}
