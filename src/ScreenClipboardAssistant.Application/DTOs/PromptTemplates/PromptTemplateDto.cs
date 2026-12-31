namespace ScreenClipboardAssistant.Application.DTOs.PromptTemplates;

/// <summary>
/// Prompt template representation indicating whether it is globally shared or user-owned.
/// </summary>
public sealed record PromptTemplateDto(
    Guid Id,
    bool IsGlobal,
    string Title,
    string PromptText,
    DateTimeOffset CreatedAt);
