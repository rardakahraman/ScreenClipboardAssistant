using Microsoft.AspNetCore.Identity;
using ScreenClipboardAssistant.Application.DTOs.Auth;
using ScreenClipboardAssistant.Application.Exceptions;
using ScreenClipboardAssistant.Application.Interfaces;

namespace ScreenClipboardAssistant.Infrastructure.Identity;

/// <summary>
/// Implements user registration, authentication, and profile retrieval using ASP.NET Core Identity and JWT.
/// </summary>
public sealed class AuthService : IAuthService
{
    private const string StandardUserRole = "User";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IJwtTokenGenerator jwtTokenGenerator)
    {
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(roleManager);
        ArgumentNullException.ThrowIfNull(jwtTokenGenerator);

        _userManager = userManager;
        _roleManager = roleManager;
        _jwtTokenGenerator = jwtTokenGenerator;
    }

    public async Task<AuthResponseDto> RegisterAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedEmail = request.Email.Trim();
        var displayName = request.DisplayName.Trim();

        if (string.IsNullOrWhiteSpace(normalizedEmail))
            throw new ValidationException("Email is required.");

        if (displayName.Length is < 2 or > 100)
            throw new ValidationException("Display name must be between 2 and 100 characters.");

        var existingUser = await _userManager.FindByEmailAsync(normalizedEmail);
        if (existingUser is not null)
            throw new ConflictException("An account with this email address already exists.");

        var user = new ApplicationUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            DisplayName = displayName,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            if (createResult.Errors.Any(e =>
                    string.Equals(e.Code, nameof(IdentityErrorDescriber.DuplicateEmail), StringComparison.Ordinal) ||
                    string.Equals(e.Code, nameof(IdentityErrorDescriber.DuplicateUserName), StringComparison.Ordinal)))
            {
                throw new ConflictException("An account with this email address already exists.");
            }

            var message = string.Join(" ", createResult.Errors.Select(e => e.Description));
            throw new ValidationException(string.IsNullOrWhiteSpace(message)
                ? "User registration failed validation."
                : message);
        }

        if (!await _roleManager.RoleExistsAsync(StandardUserRole))
        {
            var roleResult = await _roleManager.CreateAsync(new IdentityRole(StandardUserRole));
            if (!roleResult.Succeeded)
            {
                var roleErrors = string.Join(" ", roleResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to ensure standard '{StandardUserRole}' role: {roleErrors}");
            }
        }

        var addRoleResult = await _userManager.AddToRoleAsync(user, StandardUserRole);
        if (!addRoleResult.Succeeded)
        {
            var roleErrors = string.Join(" ", addRoleResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to assign '{StandardUserRole}' role to registered user: {roleErrors}");
        }

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var tokenResult = _jwtTokenGenerator.GenerateToken(user, roles);

        return new AuthResponseDto(
            tokenResult.AccessToken,
            tokenResult.ExpiresAt,
            MapToProfile(user, roles));
    }

    public async Task<AuthResponseDto> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedEmail = request.Email.Trim();
        var user = await _userManager.FindByEmailAsync(normalizedEmail);
        if (user is null || !await _userManager.CheckPasswordAsync(user, request.Password))
            throw new UnauthorizedException("Invalid email or password.");

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var tokenResult = _jwtTokenGenerator.GenerateToken(user, roles);

        return new AuthResponseDto(
            tokenResult.AccessToken,
            tokenResult.ExpiresAt,
            MapToProfile(user, roles));
    }

    public async Task<UserProfileDto> GetProfileAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedException("User identity is missing.");

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
            throw new NotFoundException($"User '{userId}' was not found.");

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        return MapToProfile(user, roles);
    }

    private static UserProfileDto MapToProfile(ApplicationUser user, IReadOnlyList<string> roles) => new(
        user.Id,
        user.Email ?? string.Empty,
        user.DisplayName,
        roles,
        user.CreatedAt);
}
