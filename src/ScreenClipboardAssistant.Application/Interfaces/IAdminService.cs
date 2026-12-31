using ScreenClipboardAssistant.Application.DTOs.Admin;

namespace ScreenClipboardAssistant.Application.Interfaces;

/// <summary>
/// Contract for administrative system statistics.
/// </summary>
public interface IAdminService
{
    Task<AdminStatsDto> GetStatsAsync(CancellationToken cancellationToken = default);
}
