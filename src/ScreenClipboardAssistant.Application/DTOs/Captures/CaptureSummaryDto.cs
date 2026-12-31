using ScreenClipboardAssistant.Domain.Enums;

namespace ScreenClipboardAssistant.Application.DTOs.Captures;

/// <summary>
/// Summary projection of a capture record for paginated list views.
/// </summary>
public sealed record CaptureSummaryDto(
    Guid Id,
    string Title,
    CaptureSourceType SourceType,
    string? RedactedOcrTextPreview,
    bool HasAnalysis,
    int ImageCount,
    DateTimeOffset CreatedAt);
