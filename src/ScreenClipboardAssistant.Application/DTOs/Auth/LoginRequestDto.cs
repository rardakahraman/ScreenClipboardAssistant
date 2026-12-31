using System.ComponentModel.DataAnnotations;

namespace ScreenClipboardAssistant.Application.DTOs.Auth;

/// <summary>
/// Request payload for authenticating an existing user.
/// </summary>
public sealed class LoginRequestDto
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}
