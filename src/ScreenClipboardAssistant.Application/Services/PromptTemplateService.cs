using ScreenClipboardAssistant.Application.DTOs.Common;
using ScreenClipboardAssistant.Application.DTOs.PromptTemplates;
using ScreenClipboardAssistant.Application.Exceptions;
using ScreenClipboardAssistant.Application.Interfaces;
using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Domain.Interfaces;

namespace ScreenClipboardAssistant.Application.Services;

/// <summary>
/// Implements personal and global prompt template management with strict ownership rules.
/// </summary>
public sealed class PromptTemplateService : IPromptTemplateService
{
    private const int MinTitleLength = 2;
    private const int MaxTitleLength = 200;
    private const int MinPromptTextLength = 3;
    private const int MaxPromptTextLength = 4000;

    private readonly IPromptTemplateRepository _promptTemplateRepository;

    public PromptTemplateService(IPromptTemplateRepository promptTemplateRepository)
    {
        ArgumentNullException.ThrowIfNull(promptTemplateRepository);
        _promptTemplateRepository = promptTemplateRepository;
    }

    public async Task<PagedResultDto<PromptTemplateDto>> GetAccessibleAsync(
        string userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var clampedPage = Math.Max(1, page);
        var clampedPageSize = Math.Clamp(pageSize, 1, 100);

        var (items, totalCount) = await _promptTemplateRepository.GetAccessiblePagedAsync(
            userId,
            clampedPage,
            clampedPageSize,
            cancellationToken);

        return MapPagedResult(items, clampedPage, clampedPageSize, totalCount);
    }

    public async Task<PromptTemplateDto> CreatePersonalAsync(
        string userId,
        CreatePromptTemplateRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentNullException.ThrowIfNull(request);

        var (title, promptText) = ValidateAndNormalizeRequest(request);

        var entity = new PromptTemplate
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = title,
            PromptText = promptText,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _promptTemplateRepository.AddAsync(entity, cancellationToken);
        await _promptTemplateRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(entity);
    }

    public async Task DeletePersonalAsync(
        Guid id,
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var template = await _promptTemplateRepository.GetByIdAsync(id, cancellationToken);
        if (template is null)
            throw new NotFoundException($"Prompt template '{id}' was not found.");

        if (template.UserId is null || !string.Equals(template.UserId, userId, StringComparison.Ordinal))
            throw new ForbiddenAccessException("You do not have permission to delete this prompt template.");

        _promptTemplateRepository.Remove(template);
        await _promptTemplateRepository.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResultDto<PromptTemplateDto>> GetGlobalAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var clampedPage = Math.Max(1, page);
        var clampedPageSize = Math.Clamp(pageSize, 1, 100);

        var (items, totalCount) = await _promptTemplateRepository.GetGlobalPagedAsync(
            clampedPage,
            clampedPageSize,
            cancellationToken);

        return MapPagedResult(items, clampedPage, clampedPageSize, totalCount);
    }

    public async Task<PromptTemplateDto> CreateGlobalAsync(
        CreatePromptTemplateRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var (title, promptText) = ValidateAndNormalizeRequest(request);

        var entity = new PromptTemplate
        {
            Id = Guid.NewGuid(),
            UserId = null,
            Title = title,
            PromptText = promptText,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _promptTemplateRepository.AddAsync(entity, cancellationToken);
        await _promptTemplateRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(entity);
    }

    public async Task DeleteGlobalAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var template = await _promptTemplateRepository.GetByIdAsync(id, cancellationToken);
        if (template is null || template.UserId is not null)
            throw new NotFoundException($"Global prompt template '{id}' was not found.");

        _promptTemplateRepository.Remove(template);
        await _promptTemplateRepository.SaveChangesAsync(cancellationToken);
    }

    private static (string Title, string PromptText) ValidateAndNormalizeRequest(CreatePromptTemplateRequestDto request)
    {
        var title = request.Title?.Trim() ?? string.Empty;
        if (title.Length is < MinTitleLength or > MaxTitleLength)
            throw new ValidationException($"Title must be between {MinTitleLength} and {MaxTitleLength} characters.");

        var promptText = request.PromptText?.Trim() ?? string.Empty;
        if (promptText.Length is < MinPromptTextLength or > MaxPromptTextLength)
            throw new ValidationException($"PromptText must be between {MinPromptTextLength} and {MaxPromptTextLength} characters.");

        return (title, promptText);
    }

    private static PagedResultDto<PromptTemplateDto> MapPagedResult(
        IReadOnlyList<PromptTemplate> items,
        int page,
        int pageSize,
        int totalCount)
    {
        var dtos = items.Select(MapToDto).ToList();
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);

        return new PagedResultDto<PromptTemplateDto>(
            dtos,
            page,
            pageSize,
            totalCount,
            totalPages);
    }

    private static PromptTemplateDto MapToDto(PromptTemplate entity) => new(
        entity.Id,
        entity.UserId is null,
        entity.Title,
        entity.PromptText,
        entity.CreatedAt);
}
