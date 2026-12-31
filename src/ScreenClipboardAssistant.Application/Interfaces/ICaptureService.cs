using ScreenClipboardAssistant.Application.DTOs.Captures;
using ScreenClipboardAssistant.Application.DTOs.Common;
using ScreenClipboardAssistant.Domain.Enums;

namespace ScreenClipboardAssistant.Application.Interfaces;

/// <summary>
/// Application use cases for managing user-owned capture records and attachments.
/// </summary>
public interface ICaptureService
{
    Task<PagedResultDto<CaptureSummaryDto>> GetPagedAsync(
        string userId,
        int page,
        int pageSize,
        string? search,
        CaptureSourceType? sourceType,
        CancellationToken cancellationToken = default);

    Task<CaptureDetailDto> GetByIdAsync(
        Guid id,
        string userId,
        CancellationToken cancellationToken = default);

    Task<CaptureImageContentDto> GetImageAsync(
        Guid captureId,
        Guid? imageId,
        string userId,
        CancellationToken cancellationToken = default);

    Task<CaptureDetailDto> CreateAsync(
        string userId,
        CreateCaptureCommand command,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid id,
        string userId,
        CancellationToken cancellationToken = default);
}
