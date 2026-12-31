using System.ComponentModel.DataAnnotations;
using ScreenClipboardAssistant.Domain.Enums;

namespace ScreenClipboardAssistant.Api.Contracts;

/// <summary>
/// Multipart/form-data request contract for creating a capture record with an optional uploaded image file.
/// </summary>
public sealed class CreateCaptureUploadRequestDto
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

    public IFormFile? Image { get; set; }
}
