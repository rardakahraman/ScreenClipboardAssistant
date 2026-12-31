using ScreenClipboardAssistant.Application.DTOs.Common;
using ScreenClipboardAssistant.Application.DTOs.PromptTemplates;

namespace ScreenClipboardAssistant.Application.Interfaces;

/// <summary>
/// Application use cases for managing personal and global prompt templates.
/// </summary>
public interface IPromptTemplateService
{
    Task<PagedResultDto<PromptTemplateDto>> GetAccessibleAsync(
        string userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<PromptTemplateDto> CreatePersonalAsync(
        string userId,
        CreatePromptTemplateRequestDto request,
        CancellationToken cancellationToken = default);

    Task DeletePersonalAsync(
        Guid id,
        string userId,
        CancellationToken cancellationToken = default);

    Task<PagedResultDto<PromptTemplateDto>> GetGlobalAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<PromptTemplateDto> CreateGlobalAsync(
        CreatePromptTemplateRequestDto request,
        CancellationToken cancellationToken = default);

    Task DeleteGlobalAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
