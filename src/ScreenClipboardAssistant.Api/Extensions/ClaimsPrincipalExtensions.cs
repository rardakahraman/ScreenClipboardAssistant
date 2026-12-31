using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ScreenClipboardAssistant.Application.Exceptions;

namespace ScreenClipboardAssistant.Api.Extensions;

/// <summary>
/// ClaimsPrincipal helper extensions for extracting authenticated user identity claims.
/// </summary>
public static class ClaimsPrincipalExtensions
{
    public static string GetUserIdOrThrow(this ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? user.FindFirstValue("sub");

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new UnauthorizedException("Authenticated user identifier claim is missing.");
        }

        return userId;
    }
}
