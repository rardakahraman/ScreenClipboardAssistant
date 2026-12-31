namespace ScreenClipboardAssistant.Application.DTOs.Auth;

/// <summary>
/// Public profile representation of an authenticated user.
/// </summary>
public sealed record UserProfileDto(
    string Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    DateTimeOffset CreatedAt);
