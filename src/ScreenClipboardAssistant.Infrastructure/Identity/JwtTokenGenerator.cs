using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace ScreenClipboardAssistant.Infrastructure.Identity;

/// <summary>
/// Generates HMAC-SHA256 signed JWT Bearer tokens using configuration settings.
/// </summary>
public sealed class JwtTokenGenerator : IJwtTokenGenerator
{
    private const int MinimumKeySizeBytes = 32;
    private const int DefaultExpiryMinutes = 60;

    private readonly IConfiguration _configuration;

    public JwtTokenGenerator(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _configuration = configuration;
    }

    public JwtTokenResult GenerateToken(ApplicationUser user, IReadOnlyList<string> roles)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(roles);

        var issuer = _configuration["Jwt:Issuer"];
        if (string.IsNullOrWhiteSpace(issuer))
            throw new InvalidOperationException("JWT setting 'Jwt:Issuer' is not configured.");

        var audience = _configuration["Jwt:Audience"];
        if (string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException("JWT setting 'Jwt:Audience' is not configured.");

        var signingKeyRaw = _configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(signingKeyRaw) || Encoding.UTF8.GetByteCount(signingKeyRaw) < MinimumKeySizeBytes)
        {
            throw new InvalidOperationException(
                $"JWT setting 'Jwt:Key' must be configured and at least {MinimumKeySizeBytes} bytes (256 bits) long.");
        }

        var configuredExpiry = _configuration.GetValue<int?>("Jwt:ExpiryMinutes");
        var expiryMinutes = configuredExpiry is > 0 ? configuredExpiry.Value : DefaultExpiryMinutes;

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.Name, user.DisplayName)
        };

        foreach (var role in roles)
        {
            if (!string.IsNullOrWhiteSpace(role))
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }
        }

        var keyBytes = Encoding.UTF8.GetBytes(signingKeyRaw);
        var securityKey = new SymmetricSecurityKey(keyBytes);
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var now = DateTime.UtcNow;
        var expiresAtUtc = now.AddMinutes(expiryMinutes);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: now,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        var encodedToken = new JwtSecurityTokenHandler().WriteToken(token);
        return new JwtTokenResult(encodedToken, new DateTimeOffset(expiresAtUtc, TimeSpan.Zero));
    }
}
