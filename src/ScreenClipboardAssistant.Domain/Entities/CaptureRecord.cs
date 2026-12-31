using ScreenClipboardAssistant.Domain.Enums;

namespace ScreenClipboardAssistant.Domain.Entities;

/// <summary>
/// Represents a user's screen or clipboard capture record along with redacted text and AI analysis.
/// </summary>
public class CaptureRecord
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public CaptureSourceType SourceType { get; set; }
    public string? RedactedOcrText { get; set; }
    public string? PromptUsed { get; set; }
    public string? AnalysisResult { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<CaptureImage> Images { get; set; } = new List<CaptureImage>();
}
