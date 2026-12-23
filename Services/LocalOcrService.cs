using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace ScreenClipboardAssistant.Services;

/// <summary>Outcome of a local OCR attempt. Never throws: failures are reported via <see cref="Warning"/>.</summary>
public sealed record LocalOcrResult(string Text, bool EngineAvailable, string? Warning)
{
    public bool HasText => !string.IsNullOrWhiteSpace(Text);
    public static LocalOcrResult Empty(bool engineAvailable, string? warning) => new(string.Empty, engineAvailable, warning);
}

/// <summary>Single OCR word with pixel bounds mapped back to the original input bitmap.</summary>
public sealed record OcrWordBox(string Text, RectangleF Bounds);

/// <summary>Single OCR line with its ordered word bounding boxes.</summary>
public sealed record OcrLineBox(string Text, IReadOnlyList<OcrWordBox> Words);

/// <summary>Outcome of a word-level local OCR scan. Never throws.</summary>
public sealed record LocalOcrWordResult(IReadOnlyList<OcrLineBox> Lines, bool EngineAvailable, string? Warning)
{
    public bool HasLines => Lines.Count > 0;
    public static LocalOcrWordResult Empty(bool engineAvailable, string? warning) => new([], engineAvailable, warning);
}

/// <summary>
/// Offline OCR based on the built-in Windows engine (Windows.Media.Ocr.OcrEngine).
/// No NuGet package and no network traffic; Turkish and English are attempted when their language packs exist.
/// </summary>
public static class LocalOcrService
{
    private const int MinUsefulSide = 500;
    private const int SampleMaxSide = 1280;
    private const int WordOcrMaxSide = 2600;

    private static readonly object EngineLock = new();
    private static List<(string Tag, OcrEngine Engine)>? _engines;

    public static bool IsAvailable => GetEngines().Count > 0;

    /// <summary>Full-quality OCR (Turkish + English, best result wins).</summary>
    public static async Task<LocalOcrResult> RecognizeAsync(Bitmap bitmap, CancellationToken cancellationToken = default)
    {
        try
        {
            var engines = GetEngines();
            if (engines.Count == 0)
                return LocalOcrResult.Empty(false, MissingLanguageMessage());

            var bytes = EncodeForOcr(bitmap, upscaleSmall: true, maxSide: (int)OcrEngine.MaxImageDimension);
            return await RunEnginesAsync(bytes, engines, allEngines: true, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return LocalOcrResult.Empty(true, null);
        }
        catch (Exception ex)
        {
            return LocalOcrResult.Empty(true, LocalizationService.IsEnglish
                ? $"Offline OCR failed: {ex.Message}"
                : $"Çevrimdışı OCR başarısız oldu: {ex.Message}");
        }
    }

    /// <summary>Decodes a JPEG/PNG byte array and runs full OCR on it.</summary>
    public static async Task<LocalOcrResult> RecognizeAsync(byte[] imageBytes, CancellationToken cancellationToken = default)
    {
        try
        {
            using var ms = new MemoryStream(imageBytes);
            using var image = Image.FromStream(ms);
            using var bmp = new Bitmap(image);
            return await RecognizeAsync(bmp, cancellationToken);
        }
        catch (Exception ex)
        {
            return LocalOcrResult.Empty(true, LocalizationService.IsEnglish
                ? $"Image could not be read: {ex.Message}"
                : $"Görsel okunamadı: {ex.Message}");
        }
    }

    /// <summary>Fast single-engine sample for context routing; returns empty text if it does not finish within the timeout.</summary>
    public static async Task<string> RecognizeSampleAsync(
        Bitmap bitmap,
        int timeoutMs = 600,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var engines = GetEngines();
            if (engines.Count == 0)
                return string.Empty;

            var bytes = EncodeForOcr(bitmap, upscaleSmall: false, maxSide: SampleMaxSide);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);

            var ocrTask = Task.Run(
                () => RunEnginesAsync(bytes, engines, allEngines: false, timeoutCts.Token),
                timeoutCts.Token);
            var delayTask = Task.Delay(timeoutMs, cancellationToken);

            var completed = await Task.WhenAny(ocrTask, delayTask).ConfigureAwait(false);
            if (completed != ocrTask)
                return string.Empty;

            var result = await ocrTask.ConfigureAwait(false);
            return result.Text;
        }
        catch (OperationCanceledException)
        {
            return string.Empty;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[LocalOcrService.RecognizeSampleAsync] {ex.Message}");
            return string.Empty;
        }
    }

    /// <summary>
    /// Runs offline OCR and returns word-level bounding boxes mapped back to the original bitmap's pixel coordinates.
    /// Never throws; returns an empty result if no OCR engine is available or recognition fails.
    /// </summary>
    public static async Task<LocalOcrWordResult> RecognizeWordsAsync(
        Bitmap bitmap,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var engines = GetEngines();
            if (engines.Count == 0)
                return LocalOcrWordResult.Empty(false, MissingLanguageMessage());

            var bytes = EncodeForWordOcr(
                bitmap,
                maxSide: (int)OcrEngine.MaxImageDimension,
                out var totalScaleX,
                out var totalScaleY);

            return await RunWordEnginesAsync(bytes, totalScaleX, totalScaleY, engines, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return LocalOcrWordResult.Empty(true, null);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[LocalOcrService.RecognizeWordsAsync] {ex.Message}");
            return LocalOcrWordResult.Empty(true, LocalizationService.IsEnglish
                ? $"Offline OCR failed: {ex.Message}"
                : $"Çevrimdışı OCR başarısız oldu: {ex.Message}");
        }
    }

    private static async Task<LocalOcrWordResult> RunWordEnginesAsync(
        byte[] bmpBytes,
        double scaleX,
        double scaleY,
        List<(string Tag, OcrEngine Engine)> engines,
        CancellationToken cancellationToken)
    {
        using var ms = new MemoryStream(bmpBytes);
        using var winRtStream = ms.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(winRtStream).AsTask(cancellationToken);
        using var softwareBitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied)
            .AsTask(cancellationToken);

        OcrResult? bestResult = null;
        var bestScore = -1;

        foreach (var (_, engine) in engines)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await engine.RecognizeAsync(softwareBitmap).AsTask(cancellationToken);
            var score = 0;
            foreach (var line in result.Lines)
            {
                foreach (var ch in line.Text)
                {
                    if (char.IsLetterOrDigit(ch))
                        score++;
                }
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestResult = result;
            }
        }

        if (bestResult is null || bestResult.Lines.Count == 0)
        {
            return LocalOcrWordResult.Empty(true, LocalizationService.IsEnglish
                ? "No text could be recognized in the image."
                : "Görselde okunabilir metin bulunamadı.");
        }

        var invScaleX = scaleX > 0.0 ? 1.0 / scaleX : 1.0;
        var invScaleY = scaleY > 0.0 ? 1.0 / scaleY : 1.0;

        var lines = new List<OcrLineBox>(bestResult.Lines.Count);
        foreach (var line in bestResult.Lines)
        {
            var words = new List<OcrWordBox>(line.Words.Count);
            foreach (var word in line.Words)
            {
                var r = word.BoundingRect;
                var mapped = new RectangleF(
                    (float)(r.X * invScaleX),
                    (float)(r.Y * invScaleY),
                    (float)(r.Width * invScaleX),
                    (float)(r.Height * invScaleY));
                words.Add(new OcrWordBox(word.Text, mapped));
            }

            if (words.Count > 0)
                lines.Add(new OcrLineBox(line.Text, words));
        }

        return new LocalOcrWordResult(lines, true, null);
    }

    private static async Task<LocalOcrResult> RunEnginesAsync(
        byte[] bmpBytes,
        List<(string Tag, OcrEngine Engine)> engines,
        bool allEngines,
        CancellationToken cancellationToken)
    {
        using var ms = new MemoryStream(bmpBytes);
        using var winRtStream = ms.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(winRtStream).AsTask(cancellationToken);
        using var softwareBitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied)
            .AsTask(cancellationToken);

        var candidates = allEngines ? engines : engines.Take(1).ToList();
        var bestText = string.Empty;
        var bestScore = -1;

        foreach (var (_, engine) in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await engine.RecognizeAsync(softwareBitmap).AsTask(cancellationToken);
            var text = string.Join("\n", result.Lines.Select(l => l.Text)).Trim();
            var score = text.Count(char.IsLetterOrDigit);
            if (score > bestScore)
            {
                bestScore = score;
                bestText = text;
            }
        }

        if (string.IsNullOrWhiteSpace(bestText))
        {
            return LocalOcrResult.Empty(true, LocalizationService.IsEnglish
                ? "No text could be recognized in the image."
                : "Görselde okunabilir metin bulunamadı.");
        }

        return new LocalOcrResult(bestText, true, null);
    }

    private static List<(string Tag, OcrEngine Engine)> GetEngines()
    {
        lock (EngineLock)
        {
            if (_engines is not null)
                return _engines;

            var list = new List<(string, OcrEngine)>();
            var order = LocalizationService.IsEnglish ? new[] { "en-US", "tr-TR" } : ["tr-TR", "en-US"];
            foreach (var tag in order)
            {
                try
                {
                    var lang = new Language(tag);
                    if (!OcrEngine.IsLanguageSupported(lang))
                        continue;
                    var engine = OcrEngine.TryCreateFromLanguage(lang);
                    if (engine is not null)
                        list.Add((tag, engine));
                }
                catch
                {
                    // language pack missing / WinRT unavailable: skip silently
                }
            }

            if (list.Count == 0)
            {
                try
                {
                    var fallback = OcrEngine.TryCreateFromUserProfileLanguages();
                    if (fallback is not null)
                        list.Add(("user", fallback));
                }
                catch
                {
                    // ignored: caller reports a missing language pack warning
                }
            }

            _engines = list;
            return _engines;
        }
    }

    private static string MissingLanguageMessage() => LocalizationService.IsEnglish
        ? "No Windows OCR language pack found. Install Turkish/English via Settings > Time & Language > Language."
        : "Windows OCR dil paketi bulunamadı. Ayarlar > Zaman ve Dil > Dil bölümünden Türkçe/İngilizce paketini yükleyin.";

    private static byte[] EncodeForOcr(Bitmap source, bool upscaleSmall, int maxSide)
    {
        var width = source.Width;
        var height = source.Height;
        var longest = Math.Max(width, height);
        var scale = 1.0;

        if (longest > maxSide)
            scale = (double)maxSide / longest;
        else if (upscaleSmall && longest < MinUsefulSide)
            scale = Math.Min(2.0, (double)MinUsefulSide / longest);

        var targetW = Math.Max(1, (int)Math.Round(width * scale));
        var targetH = Math.Max(1, (int)Math.Round(height * scale));

        using var ms = new MemoryStream();
        if (targetW == width && targetH == height)
        {
            source.Save(ms, ImageFormat.Bmp);
        }
        else
        {
            using var resized = new Bitmap(targetW, targetH, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(resized))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(source, 0, 0, targetW, targetH);
            }

            resized.Save(ms, ImageFormat.Bmp);
        }

        return ms.ToArray();
    }

    /// <summary>
    /// Prepares a cropped bitmap for word-level OCR by applying a controlled 2x upscale (capped at
    /// <see cref="WordOcrMaxSide"/>) plus mild grayscale/contrast enhancement, returning the exact
    /// total scale factors so word bounding boxes map back accurately to the original crop.
    /// </summary>
    private static byte[] EncodeForWordOcr(
        Bitmap source,
        int maxSide,
        out double totalScaleX,
        out double totalScaleY)
    {
        var width = source.Width;
        var height = source.Height;
        var longest = Math.Max(width, height);
        var cap = Math.Min(WordOcrMaxSide, maxSide);
        var scale = 1.0;

        if (longest > cap)
            scale = (double)cap / longest;
        else if (longest * 2 <= cap)
            scale = 2.0;
        else if (longest < cap)
            scale = (double)cap / longest;

        var targetW = Math.Max(1, (int)Math.Round(width * scale));
        var targetH = Math.Max(1, (int)Math.Round(height * scale));
        totalScaleX = width > 0 ? (double)targetW / width : 1.0;
        totalScaleY = height > 0 ? (double)targetH / height : 1.0;

        const float contrast = 1.18f;
        const float translate = 0.5f * (1f - contrast);
        const float r = 0.299f * contrast;
        const float gWeight = 0.587f * contrast;
        const float b = 0.114f * contrast;

        var colorMatrix = new ColorMatrix(
        [
            [r, r, r, 0f, 0f],
            [gWeight, gWeight, gWeight, 0f, 0f],
            [b, b, b, 0f, 0f],
            [0f, 0f, 0f, 1f, 0f],
            [translate, translate, translate, 0f, 1f]
        ]);

        using var prepared = new Bitmap(targetW, targetH, PixelFormat.Format32bppArgb);
        using (var attrs = new ImageAttributes())
        {
            attrs.SetColorMatrix(colorMatrix);
            using var g = Graphics.FromImage(prepared);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.DrawImage(
                source,
                new Rectangle(0, 0, targetW, targetH),
                0,
                0,
                width,
                height,
                GraphicsUnit.Pixel,
                attrs);
        }

        using var ms = new MemoryStream();
        prepared.Save(ms, ImageFormat.Bmp);
        return ms.ToArray();
    }
}
