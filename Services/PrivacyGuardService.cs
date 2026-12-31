using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Services;

public enum PrivacyCategory
{
    ApiKey = 0,
    Secret = 1,
    Tckn = 2,
    Iban = 3,
    CreditCard = 4,
    Email = 5,
    Phone = 6
}

/// <summary>
/// Character span of a detected sensitive value.
/// Intentionally stores NO raw matched text so secrets cannot leak into memory dumps, logs, or UI.
/// </summary>
public readonly record struct PrivacyMatchSpan(int Start, int Length, PrivacyCategory Category)
{
    public int End => Start + Length;
}

public sealed record PrivacyScanResult(
    IReadOnlyList<PrivacyMatchSpan> Spans,
    IReadOnlyDictionary<PrivacyCategory, int> CategoryCounts)
{
    public int TotalCount => Spans.Count;
    public bool HasFindings => Spans.Count > 0;

    public static PrivacyScanResult Empty { get; } =
        new([], new Dictionary<PrivacyCategory, int>());
}

/// <summary>
/// Offline privacy shield that detects and masks sensitive data (API keys, secrets,
/// TCKN, IBAN, credit card numbers, emails, and phone numbers) before text or screenshots leave the device.
/// </summary>
public static class PrivacyGuardService
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(150);

    private static readonly Regex[] ApiKeyPatterns =
    [
        new(@"(?<![A-Za-z0-9_\-])AIza[0-9A-Za-z\-_]{35}(?![A-Za-z0-9\-_])", RegexOptions.Compiled, RegexTimeout),
        new(@"(?<![A-Za-z0-9_\-])sk-(?:proj-)?[A-Za-z0-9\-_]{20,}", RegexOptions.Compiled, RegexTimeout),
        new(@"(?<![A-Za-z0-9_\-])ghp_[A-Za-z0-9]{36}(?![A-Za-z0-9])", RegexOptions.Compiled, RegexTimeout),
        new(@"(?<![A-Za-z0-9_\-])github_pat_[A-Za-z0-9_]{22,}", RegexOptions.Compiled, RegexTimeout),
        new(@"(?<![A-Za-z0-9_\-])AKIA[0-9A-Z]{16}(?![A-Za-z0-9])", RegexOptions.Compiled, RegexTimeout),
        new(@"(?<![A-Za-z0-9_\-])eyJ[A-Za-z0-9\-_]+\.eyJ[A-Za-z0-9\-_]+\.[A-Za-z0-9\-_]+", RegexOptions.Compiled, RegexTimeout)
    ];

    private static readonly Regex SecretPattern = new(
        @"(?i)\b(password|passwd|pwd|secret|client_secret|access_key)\b\s*[:=]\s*[""']?([^\s""';,]{6,})[""']?",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex TcknPattern = new(
        @"(?<!\d)\d{11}(?!\d)",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex IbanPattern = new(
        @"(?<![A-Za-z0-9])(?:[A-Za-z]{2}\d{2}[A-Za-z0-9]{11,30}|[A-Z]{2}\d{2}(?:[ \t\-][A-Z0-9]{2,4}){3,7}(?:[ \t\-][A-Z0-9]{1,4})?)(?![A-Za-z0-9])",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex CreditCardPattern = new(
        @"(?<![\d.])[0-9](?:[ \-]?[0-9]){12,18}(?![\d.])",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex EmailPattern = new(
        @"(?<![A-Za-z0-9._%+\-])[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}(?!(?:[A-Za-z0-9_%+\-]|\.[A-Za-z0-9]))",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex PhonePattern = new(
        @"(?<![\d./\-])(?:\+90|0090|0)[\s\-]?\(?5\d{2}\)?[\s\-]?\d{3}[\s\-]?\d{2}[\s\-]?\d{2}(?![\d./\-])",
        RegexOptions.Compiled,
        RegexTimeout);

    // Additional OCR-tolerant patterns (only used when isOcr == true).
    private static readonly Regex[] OcrApiKeyPatterns =
    [
        new(@"\bA[Il1]za[0-9A-Za-z\-_]{30,40}\b", RegexOptions.Compiled, RegexTimeout),
        new(@"\bghp[_ \-]?[0-9A-Za-z]{30,42}\b", RegexOptions.Compiled, RegexTimeout),
        new(@"\bgithub[_ \-]?pat[_ \-]?[0-9A-Za-z_]{20,}\b", RegexOptions.Compiled, RegexTimeout)
    ];

    private static readonly Regex OcrSecretPattern = new(
        @"(?i)(?:^|[\s;,:\|]|(?<=[^A-Za-z])|(?<=[a-z]))(?:password|passwd|pwd|secret|client_secret|access_key)\s*[=:\-]\s*[""']?([^\s""';,]{5,})[""']?",
        RegexOptions.Compiled,
        RegexTimeout);

    // Matches against a 1:1 length-preserving OCR-normalized copy (O/o->0, I/l->1).
    private static readonly Regex OcrPhoneNormalizedPattern = new(
        @"(?<!\d)(?:\+?\s*90|0090|0)?[\s\-.]*\(?5\d{2}\)?[\s\-.]*\d{3}[\s\-.]*\d{2}[\s\-.]*\d{2}(?!\d)",
        RegexOptions.Compiled,
        RegexTimeout);

    public static PrivacyScanResult ScanText(string? text, AppSettings settings, bool isOcr = false)
    {
        if (string.IsNullOrEmpty(text) || settings is null || !settings.EnablePrivacyGuard)
            return PrivacyScanResult.Empty;

        var candidates = new List<PrivacyMatchSpan>();

        if (settings.PrivacyMaskSecrets)
        {
            foreach (var regex in ApiKeyPatterns)
                CollectMatches(text, regex, PrivacyCategory.ApiKey, candidates, groupIndex: 0);

            CollectMatches(text, SecretPattern, PrivacyCategory.Secret, candidates, groupIndex: 2, validator: IsNotAlreadyRedacted);

            if (isOcr)
            {
                foreach (var regex in OcrApiKeyPatterns)
                    CollectMatches(text, regex, PrivacyCategory.ApiKey, candidates, groupIndex: 0);

                CollectMatches(text, OcrSecretPattern, PrivacyCategory.Secret, candidates, groupIndex: 1, validator: IsNotAlreadyRedacted);
            }
        }

        if (settings.PrivacyMaskFinanceId)
        {
            CollectMatches(text, IbanPattern, PrivacyCategory.Iban, candidates, groupIndex: 0, validator: IsValidIban);
            CollectMatches(text, CreditCardPattern, PrivacyCategory.CreditCard, candidates, groupIndex: 0, validator: IsValidCreditCard);
            CollectMatches(text, TcknPattern, PrivacyCategory.Tckn, candidates, groupIndex: 0, validator: IsValidTckn);
        }

        if (settings.PrivacyMaskContact)
        {
            CollectMatches(text, EmailPattern, PrivacyCategory.Email, candidates, groupIndex: 0);
            CollectMatches(text, PhonePattern, PrivacyCategory.Phone, candidates, groupIndex: 0);

            if (isOcr)
                CollectOcrPhoneMatches(text, candidates);
        }

        if (candidates.Count == 0)
            return PrivacyScanResult.Empty;

        return BuildResult(ResolveOverlaps(candidates));
    }

    public static string MaskText(string text, AppSettings settings, out PrivacyScanResult result)
    {
        result = ScanText(text, settings);
        if (!result.HasFindings)
            return text;

        var sb = new StringBuilder(text.Length + result.TotalCount * 12);
        var cursor = 0;

        foreach (var span in result.Spans)
        {
            if (span.Start > cursor)
                sb.Append(text, cursor, span.Start - cursor);

            sb.Append(GetPlaceholder(span.Category));
            cursor = span.End;
        }

        if (cursor < text.Length)
            sb.Append(text, cursor, text.Length - cursor);

        return sb.ToString();
    }

    public static string FormatSummary(PrivacyScanResult result)
    {
        if (result is null || !result.HasFindings)
            return string.Empty;

        return FormatSummary(result.CategoryCounts);
    }

    public static string FormatSummary(IReadOnlyDictionary<PrivacyCategory, int> categoryCounts)
    {
        if (categoryCounts is null || categoryCounts.Count == 0)
            return string.Empty;

        var parts = new List<string>(categoryCounts.Count);
        foreach (PrivacyCategory cat in Enum.GetValues<PrivacyCategory>())
        {
            if (categoryCounts.TryGetValue(cat, out var count) && count > 0)
                parts.Add($"{count} {GetCategoryDisplayName(cat)}");
        }

        return string.Join(", ", parts);
    }

    public static string GetPlaceholder(PrivacyCategory category) => LocalizationService.IsEnglish
        ? category switch
        {
            PrivacyCategory.ApiKey => "[REDACTED: API_KEY]",
            PrivacyCategory.Secret => "[REDACTED: SECRET]",
            PrivacyCategory.Tckn => "[REDACTED: NATIONAL_ID]",
            PrivacyCategory.Iban => "[REDACTED: IBAN]",
            PrivacyCategory.CreditCard => "[REDACTED: CARD]",
            PrivacyCategory.Email => "[REDACTED: EMAIL]",
            PrivacyCategory.Phone => "[REDACTED: PHONE]",
            _ => "[REDACTED]"
        }
        : category switch
        {
            PrivacyCategory.ApiKey => "[GİZLENDİ: API_KEY]",
            PrivacyCategory.Secret => "[GİZLENDİ: SIFRE]",
            PrivacyCategory.Tckn => "[GİZLENDİ: TCKN]",
            PrivacyCategory.Iban => "[GİZLENDİ: IBAN]",
            PrivacyCategory.CreditCard => "[GİZLENDİ: KART]",
            PrivacyCategory.Email => "[GİZLENDİ: EPOSTA]",
            PrivacyCategory.Phone => "[GİZLENDİ: TELEFON]",
            _ => "[GİZLENDİ]"
        };

    public static string GetCategoryDisplayName(PrivacyCategory category) => category switch
    {
        PrivacyCategory.ApiKey => LocalizationService.T("PrivacyCat_ApiKey"),
        PrivacyCategory.Secret => LocalizationService.T("PrivacyCat_Secret"),
        PrivacyCategory.Tckn => LocalizationService.T("PrivacyCat_Tckn"),
        PrivacyCategory.Iban => LocalizationService.T("PrivacyCat_Iban"),
        PrivacyCategory.CreditCard => LocalizationService.T("PrivacyCat_CreditCard"),
        PrivacyCategory.Email => LocalizationService.T("PrivacyCat_Email"),
        PrivacyCategory.Phone => LocalizationService.T("PrivacyCat_Phone"),
        _ => category.ToString()
    };

    private static void CollectMatches(
        string text,
        Regex regex,
        PrivacyCategory category,
        List<PrivacyMatchSpan> target,
        int groupIndex,
        Func<ReadOnlySpan<char>, bool>? validator = null)
    {
        try
        {
            for (var m = regex.Match(text); m.Success; m = m.NextMatch())
            {
                var g = groupIndex == 0 ? m : m.Groups[groupIndex];
                if (!g.Success || g.Length <= 0)
                    continue;

                var slice = text.AsSpan(g.Index, g.Length);
                if (validator is not null && !validator(slice))
                    continue;

                target.Add(new PrivacyMatchSpan(g.Index, g.Length, category));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            // Never log raw text or match values; only category name.
            Debug.WriteLine($"[PrivacyGuardService] Regex timeout in category: {category}");
        }
    }

    private static bool IsNotAlreadyRedacted(ReadOnlySpan<char> value)
    {
        return !value.StartsWith("[GİZLENDİ:", StringComparison.OrdinalIgnoreCase)
            && !value.StartsWith("[REDACTED:", StringComparison.OrdinalIgnoreCase);
    }

    private static void CollectOcrPhoneMatches(string originalText, List<PrivacyMatchSpan> target)
    {
        var normalized = NormalizeOcrDigitsPreserveLength(originalText);
        try
        {
            for (var m = OcrPhoneNormalizedPattern.Match(normalized); m.Success; m = m.NextMatch())
            {
                if (m.Length <= 0 || m.Index + m.Length > originalText.Length)
                    continue;

                var originalSlice = originalText.AsSpan(m.Index, m.Length);
                var normalizedSlice = normalized.AsSpan(m.Index, m.Length);
                if (!IsValidOcrTurkishPhone(originalSlice, normalizedSlice))
                    continue;

                target.Add(new PrivacyMatchSpan(m.Index, m.Length, PrivacyCategory.Phone));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            // Never log raw text or match values; only category name.
            Debug.WriteLine($"[PrivacyGuardService] Regex timeout in category: {PrivacyCategory.Phone}");
        }
    }

    /// <summary>
    /// Creates a 1:1 same-length copy mapping common OCR digit confusions (O/o->0, I/l->1)
    /// so regex match indices and lengths map directly back to <paramref name="text"/>.
    /// </summary>
    private static string NormalizeOcrDigitsPreserveLength(string text)
    {
        return string.Create(text.Length, text, static (dest, src) =>
        {
            for (var i = 0; i < src.Length; i++)
            {
                dest[i] = src[i] switch
                {
                    'O' or 'o' => '0',
                    'I' or 'l' => '1',
                    var ch => ch
                };
            }
        });
    }

    private static bool IsValidOcrTurkishPhone(ReadOnlySpan<char> originalSlice, ReadOnlySpan<char> normalizedSlice)
    {
        var realDigitCount = 0;
        for (var i = 0; i < originalSlice.Length; i++)
        {
            if (char.IsAsciiDigit(originalSlice[i]))
                realDigitCount++;
        }

        // Prevent plain words/letters from ever matching as phone numbers.
        if (realDigitCount < 3)
            return false;

        Span<char> digits = stackalloc char[16];
        var len = 0;
        for (var i = 0; i < normalizedSlice.Length; i++)
        {
            var c = normalizedSlice[i];
            if (c is ' ' or '\t' or '-' or '.' or '+' or '(' or ')')
                continue;

            if (len >= 16 || !char.IsAsciiDigit(c))
                return false;

            digits[len++] = c;
        }

        return (len == 10 && digits[0] == '5')
            || (len == 11 && digits[0] == '0' && digits[1] == '5')
            || (len == 12 && digits[0] == '9' && digits[1] == '0' && digits[2] == '5')
            || (len == 14 && digits[0] == '0' && digits[1] == '0' && digits[2] == '9' && digits[3] == '0' && digits[4] == '5');
    }

    private static List<PrivacyMatchSpan> ResolveOverlaps(List<PrivacyMatchSpan> candidates)
    {
        // Higher-priority categories (lower enum value) and longer spans win overlaps.
        candidates.Sort(static (a, b) =>
        {
            var p = ((int)a.Category).CompareTo((int)b.Category);
            if (p != 0) return p;
            var len = b.Length.CompareTo(a.Length);
            if (len != 0) return len;
            return a.Start.CompareTo(b.Start);
        });

        var kept = new List<PrivacyMatchSpan>(candidates.Count);
        foreach (var cand in candidates)
        {
            var overlaps = false;
            foreach (var existing in kept)
            {
                if (cand.Start < existing.End && existing.Start < cand.End)
                {
                    overlaps = true;
                    break;
                }
            }

            if (!overlaps)
                kept.Add(cand);
        }

        kept.Sort(static (a, b) => a.Start.CompareTo(b.Start));
        return kept;
    }

    private static PrivacyScanResult BuildResult(List<PrivacyMatchSpan> spans)
    {
        if (spans.Count == 0)
            return PrivacyScanResult.Empty;

        var counts = new Dictionary<PrivacyCategory, int>();
        foreach (var span in spans)
        {
            counts.TryGetValue(span.Category, out var current);
            counts[span.Category] = current + 1;
        }

        return new PrivacyScanResult(spans, counts);
    }

    /// <summary>Validates 11-digit Turkish Identification Number (TCKN) using official mod-10/11 rules.</summary>
    public static bool IsValidTckn(ReadOnlySpan<char> raw)
    {
        if (raw.Length != 11)
            return false;

        Span<int> d = stackalloc int[11];
        for (var i = 0; i < 11; i++)
        {
            var c = raw[i];
            if (c is < '0' or > '9')
                return false;
            d[i] = c - '0';
        }

        if (d[0] == 0)
            return false;

        var oddSum = d[0] + d[2] + d[4] + d[6] + d[8];
        var evenSum = d[1] + d[3] + d[5] + d[7];
        var d10 = ((oddSum * 7 - evenSum) % 10 + 10) % 10;
        if (d[9] != d10)
            return false;

        var sumFirst10 = 0;
        for (var i = 0; i < 10; i++)
            sumFirst10 += d[i];

        return d[10] == sumFirst10 % 10;
    }

    /// <summary>Validates TR (26 chars) and general ISO 13616 IBAN (15–34 chars) via mod-97 == 1.</summary>
    public static bool IsValidIban(ReadOnlySpan<char> raw)
    {
        Span<char> clean = stackalloc char[34];
        var len = 0;
        var hasLower = false;
        var hasUpper = false;
        var digitCount = 0;

        for (var i = 0; i < raw.Length; i++)
        {
            var c = raw[i];
            if (c is ' ' or '\t' or '-')
                continue;

            if (len >= 34)
                return false;

            if (c is >= '0' and <= '9')
            {
                clean[len++] = c;
                digitCount++;
            }
            else if (c is >= 'A' and <= 'Z')
            {
                clean[len++] = c;
                hasUpper = true;
            }
            else if (c is >= 'a' and <= 'z')
            {
                clean[len++] = (char)(c - 'a' + 'A');
                hasLower = true;
            }
            else
            {
                return false;
            }
        }

        if (len is < 15 or > 34)
            return false;

        // Avoid matching mixed-case prose phrases; real IBANs are uppercase (or occasionally all-lowercase).
        if (hasLower && hasUpper)
            return false;

        // Country code (2 letters) + check digits (2 digits)
        if (clean[0] is < 'A' or > 'Z' || clean[1] is < 'A' or > 'Z')
            return false;
        if (clean[2] is < '0' or > '9' || clean[3] is < '0' or > '9')
            return false;

        if (clean[0] == 'T' && clean[1] == 'R')
        {
            if (len != 26)
                return false;
            for (var i = 4; i < len; i++)
            {
                if (clean[i] is < '0' or > '9')
                    return false;
            }
        }
        else if (digitCount < 8)
        {
            return false;
        }

        // Mod-97 check: move first 4 chars to end, map A-Z -> 10-35
        var remainder = 0;
        for (var i = 0; i < len; i++)
        {
            var c = clean[(i + 4) % len];
            if (c is >= '0' and <= '9')
            {
                remainder = (remainder * 10 + (c - '0')) % 97;
            }
            else
            {
                var val = c - 'A' + 10;
                remainder = (remainder * 100 + val) % 97;
            }
        }

        return remainder == 1;
    }

    /// <summary>Validates 13–19 digit credit card numbers (with optional spaces/hyphens) using the Luhn checksum.</summary>
    public static bool IsValidCreditCard(ReadOnlySpan<char> raw)
    {
        Span<int> digits = stackalloc int[19];
        var len = 0;

        for (var i = 0; i < raw.Length; i++)
        {
            var c = raw[i];
            if (c is ' ' or '-')
                continue;
            if (c is < '0' or > '9')
                return false;
            if (len >= 19)
                return false;
            digits[len++] = c - '0';
        }

        if (len is < 13 or > 19)
            return false;

        // Reject trivial repeated-digit strings like 0000-0000-0000-0000
        var allSame = true;
        for (var i = 1; i < len; i++)
        {
            if (digits[i] != digits[0])
            {
                allSame = false;
                break;
            }
        }
        if (allSame)
            return false;

        var sum = 0;
        var doubleNext = false;
        for (var i = len - 1; i >= 0; i--)
        {
            var d = digits[i];
            if (doubleNext)
            {
                d *= 2;
                if (d > 9)
                    d -= 9;
            }
            sum += d;
            doubleNext = !doubleNext;
        }

        return sum % 10 == 0;
    }
}
