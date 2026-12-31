using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Domain.Enums;

namespace ScreenClipboardAssistant.Domain.Interfaces;

/// <summary>
/// Repository contract for querying and retrieving capture records and their image attachments.
/// </summary>
public interface ICaptureRepository : IRepository<CaptureRecord>
{
    Task<(IReadOnlyList<CaptureRecord> Items, int TotalCount)> GetPagedByUserAsync(
        string userId,
        int page,
        int pageSize,
        string? search,
        CaptureSourceType? sourceType,
        CancellationToken cancellationToken = default);

    Task<CaptureRecord?> GetByIdWithImagesAsync(Guid id, CancellationToken cancellationToken = default);

    Task<CaptureImage?> GetImageAsync(Guid captureId, Guid? imageId, CancellationToken cancellationToken = default);
}
