namespace ScreenClipboardAssistant.Application.DTOs.Common;

/// <summary>
/// Represents a paginated result set returned by list endpoints.
/// </summary>
public sealed record PagedResultDto<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
