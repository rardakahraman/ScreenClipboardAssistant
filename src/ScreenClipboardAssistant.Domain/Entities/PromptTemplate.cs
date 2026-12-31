namespace ScreenClipboardAssistant.Domain.Entities;

/// <summary>
/// Represents a reusable prompt template; a null UserId indicates a global template.
/// </summary>
public class PromptTemplate
{
    public Guid Id { get; set; }
    public string? UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string PromptText { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}
