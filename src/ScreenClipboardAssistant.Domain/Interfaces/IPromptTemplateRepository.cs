using ScreenClipboardAssistant.Domain.Entities;

namespace ScreenClipboardAssistant.Domain.Interfaces;

/// <summary>
/// Repository contract for querying accessible (global + personal) and global prompt templates.
/// </summary>
public interface IPromptTemplateRepository : IRepository<PromptTemplate>
{
    Task<(IReadOnlyList<PromptTemplate> Items, int TotalCount)> GetAccessiblePagedAsync(
        string userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<PromptTemplate> Items, int TotalCount)> GetGlobalPagedAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
