using Microsoft.AspNetCore.Identity;

namespace ScreenClipboardAssistant.Infrastructure.Identity;

/// <summary>
/// ASP.NET Core Identity user entity extended with display name and creation timestamp.
/// </summary>
public class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
