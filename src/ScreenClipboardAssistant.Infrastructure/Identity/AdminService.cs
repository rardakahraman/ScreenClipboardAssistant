using Microsoft.EntityFrameworkCore;
using ScreenClipboardAssistant.Application.DTOs.Admin;
using ScreenClipboardAssistant.Application.Interfaces;
using ScreenClipboardAssistant.Infrastructure.Persistence;

namespace ScreenClipboardAssistant.Infrastructure.Identity;

/// <summary>
/// Implements administrative statistics queries against persisted system records.
/// </summary>
public sealed class AdminService : IAdminService
{
    private readonly AppDbContext _dbContext;

    public AdminService(AppDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<AdminStatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var totalUsers = await _dbContext.Users.CountAsync(cancellationToken);
        var totalCaptures = await _dbContext.CaptureRecords.CountAsync(cancellationToken);
        var totalGlobalTemplates = await _dbContext.PromptTemplates.CountAsync(p => p.UserId == null, cancellationToken);
        var totalPersonalTemplates = await _dbContext.PromptTemplates.CountAsync(p => p.UserId != null, cancellationToken);

        return new AdminStatsDto(
            totalUsers,
            totalCaptures,
            totalGlobalTemplates,
            totalPersonalTemplates);
    }
}
