namespace ScreenClipboardAssistant.Application.Interfaces;

/// <summary>
/// Categories of sensitive data detected and redacted by the privacy shield.
/// </summary>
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
/// Intentionally stores no raw matched text so secrets cannot leak into memory dumps or logs.
/// </summary>
public readonly record struct PrivacyMatchSpan(int Start, int Length, PrivacyCategory Category)
{
    public int End => Start + Length;
}

/// <summary>
/// Summary of sensitive data spans and category counts detected in a scanned string.
/// </summary>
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
/// Contract for detecting and masking sensitive credentials, financial identifiers, and contact data.
/// </summary>
public interface IPrivacyGuardService
{
    PrivacyScanResult ScanText(
        string? text,
        bool maskSecrets = true,
        bool maskFinanceId = true,
        bool maskContact = true,
        bool isOcr = false);

    string MaskText(
        string text,
        out PrivacyScanResult result,
        bool maskSecrets = true,
        bool maskFinanceId = true,
        bool maskContact = true,
        bool isOcr = false);
}
