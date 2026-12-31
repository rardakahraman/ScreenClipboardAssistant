using Microsoft.EntityFrameworkCore;
using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Domain.Interfaces;

namespace ScreenClipboardAssistant.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="PromptTemplate"/> supporting accessible and global paged queries.
/// </summary>
public sealed class PromptTemplateRepository : Repository<PromptTemplate>, IPromptTemplateRepository
{
    public PromptTemplateRepository(AppDbContext dbContext)
        : base(dbContext)
    {
    }

    public async Task<(IReadOnlyList<PromptTemplate> Items, int TotalCount)> GetAccessiblePagedAsync(
        string userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var query = DbSet
            .AsNoTracking()
            .Where(p => p.UserId == null || p.UserId == userId);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<PromptTemplate> Items, int TotalCount)> GetGlobalPagedAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var query = DbSet
            .AsNoTracking()
            .Where(p => p.UserId == null);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
