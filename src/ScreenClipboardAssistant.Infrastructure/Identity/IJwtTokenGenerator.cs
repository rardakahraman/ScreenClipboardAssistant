namespace ScreenClipboardAssistant.Infrastructure.Identity;

/// <summary>
/// Represents an issued JWT access token and its expiration timestamp.
/// </summary>
public sealed record JwtTokenResult(string AccessToken, DateTimeOffset ExpiresAt);

/// <summary>
/// Contract for generating signed JWT Bearer tokens for authenticated users.
/// </summary>
public interface IJwtTokenGenerator
{
    JwtTokenResult GenerateToken(ApplicationUser user, IReadOnlyList<string> roles);
}
