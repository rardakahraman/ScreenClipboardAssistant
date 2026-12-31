using System.ComponentModel.DataAnnotations;
using ScreenClipboardAssistant.Domain.Enums;

namespace ScreenClipboardAssistant.Application.DTOs.Captures;

/// <summary>
/// JSON request payload for creating a new capture record with optional base64 image and AI analysis.
/// </summary>
public sealed class CreateCaptureRequestDto
{
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    public CaptureSourceType SourceType { get; set; }

    [MaxLength(32000)]
    public string? OcrText { get; set; }

    [MaxLength(4000)]
    public string? PromptUsed { get; set; }

    public bool RunGeminiAnalysis { get; set; }

    public string? ImageBase64 { get; set; }

    [MaxLength(255)]
    public string? ImageFileName { get; set; }

    [MaxLength(100)]
    public string? ImageContentType { get; set; }
}
