using System.Linq.Expressions;
using ScreenClipboardAssistant.Application.DTOs.PromptTemplates;
using ScreenClipboardAssistant.Application.Exceptions;
using ScreenClipboardAssistant.Application.Services;
using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Domain.Interfaces;

namespace ScreenClipboardAssistant.Tests;

public sealed class PromptTemplateServiceTests
{
    private const string UserA = "user-a";
    private const string UserB = "user-b";

    [Fact]
    public async Task GetAccessibleAsync_ReturnsGlobalAndCallerPersonalTemplatesOnly()
    {
        var repository = new InMemoryPromptTemplateRepository();
        repository.Templates.AddRange(
        [
            CreateTemplate(null, "Global Summarize"),
            CreateTemplate(UserA, "UserA Personal"),
            CreateTemplate(UserB, "UserB Private")
        ]);
        var service = new PromptTemplateService(repository);

        var result = await service.GetAccessibleAsync(UserA, page: 1, pageSize: 20);

        Assert.Equal(2, result.TotalCount);
        Assert.Contains(result.Items, t => t.Title == "Global Summarize" && t.IsGlobal);
        Assert.Contains(result.Items, t => t.Title == "UserA Personal" && !t.IsGlobal);
        Assert.DoesNotContain(result.Items, t => t.Title == "UserB Private");
    }

    [Fact]
    public async Task CreatePersonalAsync_TrimsAndPersistsWithUserId()
    {
        var repository = new InMemoryPromptTemplateRepository();
        var service = new PromptTemplateService(repository);

        var dto = await service.CreatePersonalAsync(UserA, new CreatePromptTemplateRequestDto
        {
            Title = "  My Template  ",
            PromptText = "  Extract key points.  "
        });

        Assert.False(dto.IsGlobal);
        Assert.Equal("My Template", dto.Title);
        Assert.Equal("Extract key points.", dto.PromptText);

        var persisted = Assert.Single(repository.Templates);
        Assert.Equal(UserA, persisted.UserId);
    }

    [Fact]
    public async Task DeletePersonalAsync_GlobalTemplate_ThrowsForbiddenAccessException()
    {
        var repository = new InMemoryPromptTemplateRepository();
        var globalTemplate = CreateTemplate(null, "Global Template");
        repository.Templates.Add(globalTemplate);
        var service = new PromptTemplateService(repository);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.DeletePersonalAsync(globalTemplate.Id, UserA));

        Assert.Single(repository.Templates);
    }

    [Fact]
    public async Task DeletePersonalAsync_AnotherUsersTemplate_ThrowsForbiddenAccessException()
    {
        var repository = new InMemoryPromptTemplateRepository();
        var otherTemplate = CreateTemplate(UserB, "UserB Template");
        repository.Templates.Add(otherTemplate);
        var service = new PromptTemplateService(repository);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.DeletePersonalAsync(otherTemplate.Id, UserA));

        Assert.Single(repository.Templates);
    }

    [Fact]
    public async Task DeletePersonalAsync_OwnTemplate_RemovesTemplate()
    {
        var repository = new InMemoryPromptTemplateRepository();
        var ownTemplate = CreateTemplate(UserA, "UserA Template");
        repository.Templates.Add(ownTemplate);
        var service = new PromptTemplateService(repository);

        await service.DeletePersonalAsync(ownTemplate.Id, UserA);

        Assert.Empty(repository.Templates);
    }

    [Fact]
    public async Task DeletePersonalAsync_NonExistentTemplate_ThrowsNotFoundException()
    {
        var repository = new InMemoryPromptTemplateRepository();
        var service = new PromptTemplateService(repository);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.DeletePersonalAsync(Guid.NewGuid(), UserA));
    }

    [Fact]
    public async Task GlobalAdminOperations_CreateAndDeleteGlobalTemplatesOnly()
    {
        var repository = new InMemoryPromptTemplateRepository();
        var personalTemplate = CreateTemplate(UserA, "Personal Template");
        repository.Templates.Add(personalTemplate);
        var service = new PromptTemplateService(repository);

        var createdGlobal = await service.CreateGlobalAsync(new CreatePromptTemplateRequestDto
        {
            Title = "Admin Global",
            PromptText = "Global prompt body"
        });

        Assert.True(createdGlobal.IsGlobal);

        var globals = await service.GetGlobalAsync(page: 1, pageSize: 20);
        var onlyGlobal = Assert.Single(globals.Items);
        Assert.Equal(createdGlobal.Id, onlyGlobal.Id);

        // DeleteGlobalAsync must not delete personal templates
        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.DeleteGlobalAsync(personalTemplate.Id));

        await service.DeleteGlobalAsync(createdGlobal.Id);
        Assert.Single(repository.Templates);
        Assert.Equal(personalTemplate.Id, repository.Templates[0].Id);
    }

    private static PromptTemplate CreateTemplate(string? userId, string title) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Title = title,
        PromptText = $"Prompt content for {title}",
        CreatedAt = DateTimeOffset.UtcNow
    };

    private sealed class InMemoryPromptTemplateRepository : IPromptTemplateRepository
    {
        public List<PromptTemplate> Templates { get; } = [];

        public Task<PromptTemplate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Templates.FirstOrDefault(t => t.Id == id));

        public Task<(IReadOnlyList<PromptTemplate> Items, int TotalCount)> GetAccessiblePagedAsync(
            string userId,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            var ordered = Templates
                .Where(t => t.UserId == null || t.UserId == userId)
                .OrderByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .ToList();

            var items = ordered
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return Task.FromResult<(IReadOnlyList<PromptTemplate>, int)>((items, ordered.Count));
        }

        public Task<(IReadOnlyList<PromptTemplate> Items, int TotalCount)> GetGlobalPagedAsync(
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            var ordered = Templates
                .Where(t => t.UserId == null)
                .OrderByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .ToList();

            var items = ordered
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return Task.FromResult<(IReadOnlyList<PromptTemplate>, int)>((items, ordered.Count));
        }

        public Task<IReadOnlyList<PromptTemplate>> ListAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<PromptTemplate>>(Templates.ToList());

        public Task<IReadOnlyList<PromptTemplate>> FindAsync(
            Expression<Func<PromptTemplate, bool>> predicate,
            CancellationToken cancellationToken = default)
        {
            var compiled = predicate.Compile();
            return Task.FromResult<IReadOnlyList<PromptTemplate>>(Templates.Where(compiled).ToList());
        }

        public Task<PromptTemplate> AddAsync(PromptTemplate entity, CancellationToken cancellationToken = default)
        {
            Templates.Add(entity);
            return Task.FromResult(entity);
        }

        public void Update(PromptTemplate entity)
        {
        }

        public void Remove(PromptTemplate entity)
            => Templates.Remove(entity);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(1);
    }
}
