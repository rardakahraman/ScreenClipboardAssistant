namespace ScreenClipboardAssistant.Application.DTOs.Auth;

/// <summary>
/// Authentication response containing the issued JWT access token and user profile.
/// </summary>
public sealed record AuthResponseDto(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    UserProfileDto User);
