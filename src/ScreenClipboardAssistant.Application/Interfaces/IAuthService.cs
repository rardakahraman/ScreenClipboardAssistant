using ScreenClipboardAssistant.Application.DTOs.Auth;

namespace ScreenClipboardAssistant.Application.Interfaces;

/// <summary>
/// Contract for user registration, authentication, and profile retrieval.
/// </summary>
public interface IAuthService
{
    Task<AuthResponseDto> RegisterAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken = default);

    Task<AuthResponseDto> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default);

    Task<UserProfileDto> GetProfileAsync(
        string userId,
        CancellationToken cancellationToken = default);
}
