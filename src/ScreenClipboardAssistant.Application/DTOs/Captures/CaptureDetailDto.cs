using ScreenClipboardAssistant.Domain.Enums;

namespace ScreenClipboardAssistant.Application.DTOs.Captures;

/// <summary>
/// Detailed capture record representation including redacted text, AI analysis, privacy counts, and image metadata.
/// </summary>
public sealed record CaptureDetailDto(
    Guid Id,
    string Title,
    CaptureSourceType SourceType,
    string? RedactedOcrText,
    string? PromptUsed,
    string? AnalysisResult,
    string? AnalysisWarning,
    int PrivacyFindingsCount,
    string? RedactionSummary,
    IReadOnlyList<CaptureImageMetaDto> Images,
    DateTimeOffset CreatedAt);
