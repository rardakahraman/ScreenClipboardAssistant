using System.ComponentModel.DataAnnotations;

namespace ScreenClipboardAssistant.Application.DTOs.PromptTemplates;

/// <summary>
/// Request payload for creating a personal or global prompt template.
/// </summary>
public sealed class CreatePromptTemplateRequestDto
{
    [Required]
    [MinLength(2)]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MinLength(3)]
    [MaxLength(4000)]
    public string PromptText { get; set; } = string.Empty;
}
