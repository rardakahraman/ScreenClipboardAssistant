using System.ComponentModel.DataAnnotations;

namespace ScreenClipboardAssistant.Application.DTOs.Auth;

/// <summary>
/// Request payload for registering a new user account.
/// </summary>
public sealed class RegisterRequestDto
{
    [Required]
    [EmailAddress]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MinLength(8)]
    [MaxLength(128)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [MinLength(2)]
    [MaxLength(100)]
    public string DisplayName { get; set; } = string.Empty;
}
