using System.Globalization;
using System.Text.RegularExpressions;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Services;

public sealed record ContextRouteResult(AnalysisMode Mode, bool AutoDetected, int Score);

public sealed record VoiceRouteResult(
    AnalysisMode Mode,
    bool RunOfflineOcr,
    string? CustomPrompt,
    bool AutoAnalyze);

/// <summary>
/// Lightweight, allocation-friendly rule engine that maps the active window title and a quick OCR sample
/// to the most suitable analysis mode. Falls back to the user's default mode when the context is ambiguous.
/// </summary>
public static partial class ContextRoutingService
{
    private const int CodeThreshold = 5;
    private const int TableThreshold = 5;

    private static readonly string[] CodeTitleKeywords =
    [
        "visual studio", "visual studio code", " - code", "vscode", "terminal", "powershell", "cmd.exe", "command prompt",
        "komut istemi", "windows terminal", "bash", "rider", "intellij", "pycharm", "webstorm", "android studio",
        "sublime", "notepad++", "exception", "stack trace", "stacktrace", "devtools", "debug", "github", "stack overflow"
    ];

    private static readonly string[] CodeTextKeywords =
    [
        "exception", "stack trace", "stacktrace", "traceback", "nullreference", "null reference", "undefined", "segmentation fault",
        "error cs", "error:", "fatal:", "warning:", "unhandled", "syntax error", "cannot find", "failed to", "ps c:\\",
        "public ", "private ", "static ", "void ", "class ", "namespace ", "using system", "import ", "def ", "return ",
        "console.", "function ", "=> ", "select * from", "npm ", "dotnet ", "git "
    ];

    private static readonly string[] TableTitleKeywords =
    [
        "excel", "sheets", "e-tablo", "tablo", ".xlsx", ".xls", ".csv", "fatura", "invoice", "liste", "bütçe", "ders programı",
        "numbers", "calc"
    ];

    private static readonly string[] TableTextKeywords =
    [
        "toplam", "total", "adet", "qty", "miktar", "fiyat", "price", "tutar", "amount", "kdv", "vat", "tarih", "date",
        "saat", "time", "fatura", "invoice", "no:", "birim", "subtotal", "ara toplam"
    ];

    private static readonly string[] StrongErrorKeywords =
    [
        "exception", "stack trace", "stacktrace", "traceback", "nullreference", "null reference",
        "segmentation fault", "error cs", "error:", "fatal:", "unhandled", "syntax error", "ps c:\\"
    ];

    private static readonly HashSet<string> ForeignStopwords = new(StringComparer.Ordinal)
    {
        // English
        "the", "of", "and", "to", "in", "is", "that", "for", "with", "as", "are", "this", "by", "from", "which", "be", "an", "on", "was", "were", "it",
        "not", "but", "have", "has", "had", "can", "will", "into", "their", "they", "more", "also", "such", "how", "when", "while", "through", "between",
        "these", "those", "most", "many", "over", "its", "or", "at",
        // German
        "der", "die", "das", "und", "nicht", "ist", "ein", "eine", "mit", "von",
        // French
        "le", "la", "les", "des", "et", "est", "une", "dans", "pour", "que",
        // Spanish
        "el", "los", "las", "una", "por", "con", "del", "se"
    };

    private static readonly HashSet<string> TurkishStopwords = new(StringComparer.Ordinal)
    {
        "ve", "bir", "bu", "için", "ile", "olarak", "da", "de", "çok", "daha", "gibi", "olan", "ama", "veya", "ancak", "şu", "ne", "her", "kadar"
    };

    public static ContextRouteResult Route(string? windowTitle, string? ocrSample, AnalysisMode defaultMode)
    {
        var title = (windowTitle ?? string.Empty).ToLowerInvariant();
        var text = ocrSample ?? string.Empty;

        var codeScore = ScoreCode(title, text);
        var tableScore = ScoreTable(title, text);
        var academic = IsForeignParagraph(text);
        var strongCodeSignal = HasStrongCodeSignal(text);

        if (academic && !strongCodeSignal && tableScore < TableThreshold)
            return new ContextRouteResult(AnalysisMode.AcademicSummaryAndTranslation, true, 2);

        if (codeScore >= CodeThreshold && codeScore >= tableScore)
            return new ContextRouteResult(AnalysisMode.ErrorAndCodeDebugger, true, codeScore);

        if (tableScore >= TableThreshold)
            return new ContextRouteResult(AnalysisMode.TableAndChartExtractor, true, tableScore);

        if (academic && codeScore < CodeThreshold)
            return new ContextRouteResult(AnalysisMode.AcademicSummaryAndTranslation, true, 1);

        return new ContextRouteResult(defaultMode, false, 0);
    }

    private static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>
    /// Routes a spoken "Snip &amp; Speak" transcript using tr-TR normalization, word boundaries,
    /// and negation checks. Unmatched natural sentences route to FreeformQA with CustomPrompt.
    /// </summary>
    public static VoiceRouteResult RouteVoiceCommand(string transcript, AnalysisMode defaultMode)
    {
        var cleaned = (transcript ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleaned))
            return new VoiceRouteResult(defaultMode, RunOfflineOcr: false, CustomPrompt: null, AutoAnalyze: false);

        var lower = cleaned.ToLower(TrCulture);
        var wordCount = WordRegex().Matches(lower).Count;

        // Check clauses in priority order while respecting Turkish/English negations (e.g., "hatayı çözme, sadece tabloyu çıkar")
        var ocrMatch = OcrCommandRegex().IsMatch(lower) && !OcrNegatedRegex().IsMatch(lower);
        var tableMatch = TableCommandRegex().IsMatch(lower) && !TableNegatedRegex().IsMatch(lower);
        var errorMatch = ErrorCommandRegex().IsMatch(lower) && !ErrorNegatedRegex().IsMatch(lower);
        var academicMatch = AcademicCommandRegex().IsMatch(lower) && !AcademicNegatedRegex().IsMatch(lower);

        if (ocrMatch && wordCount <= 9)
            return new VoiceRouteResult(defaultMode, RunOfflineOcr: true, CustomPrompt: null, AutoAnalyze: false);

        if (tableMatch && wordCount <= 12)
            return new VoiceRouteResult(AnalysisMode.TableAndChartExtractor, RunOfflineOcr: false, CustomPrompt: null, AutoAnalyze: true);

        if (errorMatch && wordCount <= 10)
            return new VoiceRouteResult(AnalysisMode.ErrorAndCodeDebugger, RunOfflineOcr: false, CustomPrompt: null, AutoAnalyze: true);

        if (academicMatch && wordCount <= 12)
            return new VoiceRouteResult(AnalysisMode.AcademicSummaryAndTranslation, RunOfflineOcr: false, CustomPrompt: null, AutoAnalyze: true);

        return new VoiceRouteResult(AnalysisMode.FreeformQA, RunOfflineOcr: false, CustomPrompt: cleaned, AutoAnalyze: true);
    }

    private static bool HasStrongCodeSignal(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        if (StackFrameRegex().IsMatch(text))
            return true;

        var lower = text.ToLowerInvariant();
        foreach (var key in StrongErrorKeywords)
        {
            if (lower.Contains(key, StringComparison.Ordinal))
                return true;
        }

        var symbolCount = 0;
        foreach (var ch in text)
        {
            if (ch is '{' or '}' or ';')
                symbolCount++;
        }

        return symbolCount >= 3 && (symbolCount * 100.0 / text.Length) >= 0.8;
    }

    private static int ScoreCode(string title, string text)
    {
        var score = 0;

        foreach (var key in CodeTitleKeywords)
        {
            if (title.Contains(key, StringComparison.Ordinal))
            {
                score += 3;
                break;
            }
        }

        if (title.Contains("exception", StringComparison.Ordinal))
            score += 2;

        if (string.IsNullOrWhiteSpace(text))
            return score;

        var lower = text.ToLowerInvariant();
        var keywordHits = 0;
        foreach (var key in CodeTextKeywords)
        {
            if (lower.Contains(key, StringComparison.Ordinal))
                keywordHits++;
        }

        score += Math.Min(keywordHits, 6);

        if (StackFrameRegex().IsMatch(text))
            score += 4;

        var symbolCount = 0;
        foreach (var ch in text)
        {
            if (ch is '{' or '}' or ';')
                symbolCount++;
        }

        if (symbolCount >= 2 && text.Length > 0)
        {
            var density = symbolCount * 100.0 / text.Length;
            score += density >= 1.5 ? 4 : density >= 0.6 ? 2 : 1;
        }

        return score;
    }

    private static int ScoreTable(string title, string text)
    {
        var score = 0;

        foreach (var key in TableTitleKeywords)
        {
            if (title.Contains(key, StringComparison.Ordinal))
            {
                score += 3;
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(text))
            return score;

        var lower = text.ToLowerInvariant();
        var headerHits = 0;
        foreach (var key in TableTextKeywords)
        {
            if (lower.Contains(key, StringComparison.Ordinal))
                headerHits++;
        }

        score += Math.Min(headerHits, 4);

        var numericLines = 0;
        var totalLines = 0;
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
                continue;

            totalLines++;
            if (NumberTokenRegex().Count(line) >= 3 || TimeOrDateRegex().Count(line) >= 2)
                numericLines++;
        }

        if (totalLines >= 3 && numericLines * 100 / totalLines >= 40)
            score += 4;
        else if (numericLines >= 3)
            score += 2;

        return score;
    }

    private static bool IsForeignParagraph(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length < 120)
            return false;

        var words = WordRegex().Matches(text.ToLowerInvariant());
        if (words.Count < 25)
            return false;

        var foreign = 0;
        var turkish = 0;
        foreach (Match m in words)
        {
            var w = m.Value;
            if (ForeignStopwords.Contains(w)) foreign++;
            if (TurkishStopwords.Contains(w)) turkish++;
        }

        var turkishChars = 0;
        foreach (var ch in text)
        {
            if (ch is 'ı' or 'İ' or 'ş' or 'Ş' or 'ğ' or 'Ğ')
                turkishChars++;
        }

        var foreignRatio = foreign / (double)words.Count;
        var turkishRatio = turkish / (double)words.Count;
        var turkishCharRatio = turkishChars / (double)text.Length;

        return foreignRatio >= 0.10 && turkishRatio < 0.04 && turkishCharRatio < 0.015;
    }

    [GeneratedRegex(@"\bat\s+[\w\.<>\+]+\(.*\)|File ""[^""]+"", line \d+|\bin\s+\S+:line\s+\d+|\.(cs|py|js|ts|java|cpp):\d+", RegexOptions.IgnoreCase)]
    private static partial Regex StackFrameRegex();

    [GeneratedRegex(@"(?<![\w])\d+(?:[.,]\d+)*(?![\w])")]
    private static partial Regex NumberTokenRegex();

    [GeneratedRegex(@"\b\d{1,2}[:.]\d{2}\b|\b\d{1,2}[./-]\d{1,2}[./-]\d{2,4}\b")]
    private static partial Regex TimeOrDateRegex();

    [GeneratedRegex(@"[\p{L}']+")]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"(?<!\p{L})(metni\s+çıkar|yazıyı\s+çıkar|metin\s+çıkar|ocr|extract\s+text|read\s+text)(?!\p{L})")]
    private static partial Regex OcrCommandRegex();

    [GeneratedRegex(@"(?<!\p{L})(metni\s+çıkarma|yazıyı\s+çıkarma|don'?t\s+extract\s+text|do\s+not\s+extract\s+text)(?!\p{L})")]
    private static partial Regex OcrNegatedRegex();

    [GeneratedRegex(@"(?<!\p{L})(tabloyu\s+çıkar|tablo\s+çıkar|tabloya\s+çevir|excel'?e\s+çevir|excel\s+çıkar|extract\s+table|to\s+table|to\s+excel)(?!\p{L})")]
    private static partial Regex TableCommandRegex();

    [GeneratedRegex(@"(?<!\p{L})(tabloyu\s+çıkarma|tablo\s+çıkarma|don'?t\s+extract\s+table|do\s+not\s+extract\s+table)(?!\p{L})")]
    private static partial Regex TableNegatedRegex();

    [GeneratedRegex(@"(?<!\p{L})(hatayı\s+çöz|hata\s+çöz|hatayı\s+düzelt|kodu\s+düzelt|kodu\s+çözümle|debug|fix\s+error|fix\s+bug|fix\s+code)(?!\p{L})")]
    private static partial Regex ErrorCommandRegex();

    [GeneratedRegex(@"(?<!\p{L})(hatayı\s+çözme|hata\s+çözme|hatayı\s+düzeltme|kodu\s+düzeltme|don'?t\s+fix|do\s+not\s+fix|don'?t\s+debug)(?!\p{L})")]
    private static partial Regex ErrorNegatedRegex();

    [GeneratedRegex(@"(?<!\p{L})(çevir|türkçeye\s+çevir|ingilizceye\s+çevir|özetle|özet\s+çıkar|translate|summarize)(?!\p{L})")]
    private static partial Regex AcademicCommandRegex();

    [GeneratedRegex(@"(?<!\p{L})(çevirme|özetleme|don'?t\s+translate|do\s+not\s+translate|don'?t\s+summarize|do\s+not\s+summarize)(?!\p{L})")]
    private static partial Regex AcademicNegatedRegex();
}
