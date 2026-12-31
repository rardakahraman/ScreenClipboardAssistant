using Microsoft.EntityFrameworkCore;
using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Domain.Enums;
using ScreenClipboardAssistant.Domain.Interfaces;

namespace ScreenClipboardAssistant.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="CaptureRecord"/> with blob-free paged queries and image lookups.
/// </summary>
public sealed class CaptureRepository : Repository<CaptureRecord>, ICaptureRepository
{
    public CaptureRepository(AppDbContext dbContext)
        : base(dbContext)
    {
    }

    public async Task<(IReadOnlyList<CaptureRecord> Items, int TotalCount)> GetPagedByUserAsync(
        string userId,
        int page,
        int pageSize,
        string? search,
        CaptureSourceType? sourceType,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var query = DbSet
            .AsNoTracking()
            .Where(c => c.UserId == userId);

        if (sourceType.HasValue)
        {
            query = query.Where(c => c.SourceType == sourceType.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c =>
                c.Title.ToLower().Contains(term) ||
                (c.RedactedOcrText != null && c.RedactedOcrText.ToLower().Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        // Project image metadata only so ImageData binary blobs are never loaded during paged list queries.
        var items = await query
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(c => new CaptureRecord
            {
                Id = c.Id,
                UserId = c.UserId,
                Title = c.Title,
                SourceType = c.SourceType,
                RedactedOcrText = c.RedactedOcrText,
                PromptUsed = c.PromptUsed,
                AnalysisResult = c.AnalysisResult,
                CreatedAt = c.CreatedAt,
                Images = c.Images.Select(i => new CaptureImage
                {
                    Id = i.Id,
                    CaptureRecordId = i.CaptureRecordId,
                    FileName = i.FileName,
                    ContentType = i.ContentType,
                    SizeBytes = i.SizeBytes
                }).ToList()
            })
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<CaptureRecord?> GetByIdWithImagesAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        // Project image metadata without binary blobs; binary bytes are served exclusively via GetImageAsync.
        return await DbSet
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CaptureRecord
            {
                Id = c.Id,
                UserId = c.UserId,
                Title = c.Title,
                SourceType = c.SourceType,
                RedactedOcrText = c.RedactedOcrText,
                PromptUsed = c.PromptUsed,
                AnalysisResult = c.AnalysisResult,
                CreatedAt = c.CreatedAt,
                Images = c.Images.Select(i => new CaptureImage
                {
                    Id = i.Id,
                    CaptureRecordId = i.CaptureRecordId,
                    FileName = i.FileName,
                    ContentType = i.ContentType,
                    SizeBytes = i.SizeBytes
                }).ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<CaptureImage?> GetImageAsync(
        Guid captureId,
        Guid? imageId,
        CancellationToken cancellationToken = default)
    {
        var query = DbContext.CaptureImages
            .AsNoTracking()
            .Where(i => i.CaptureRecordId == captureId);

        if (imageId.HasValue)
        {
            return await query.FirstOrDefaultAsync(i => i.Id == imageId.Value, cancellationToken);
        }

        return await query
            .OrderBy(i => i.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
