namespace ScreenClipboardAssistant.Application.Interfaces;

/// <summary>
/// Input payload sent to the external Gemini analysis service after privacy redaction.
/// </summary>
public sealed record GeminiAnalysisRequest(
    string? RedactedText,
    byte[]? ImageBytes,
    string? ImageContentType,
    string? Prompt);

/// <summary>
/// Result of an external Gemini analysis attempt, capturing warnings gracefully when unavailable.
/// </summary>
public sealed record GeminiAnalysisOutcome(
    bool Succeeded,
    string? AnalysisText,
    string? Warning,
    string? UsedModel,
    long ElapsedMs);

/// <summary>
/// Contract for optional AI analysis backed by an external Gemini adapter in Infrastructure.
/// </summary>
public interface IGeminiAnalysisService
{
    Task<GeminiAnalysisOutcome> AnalyzeAsync(
        GeminiAnalysisRequest request,
        CancellationToken cancellationToken = default);
}
