using System.Linq.Expressions;
using ScreenClipboardAssistant.Application.DTOs.Captures;
using ScreenClipboardAssistant.Application.Exceptions;
using ScreenClipboardAssistant.Application.Interfaces;
using ScreenClipboardAssistant.Application.Services;
using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Domain.Enums;
using ScreenClipboardAssistant.Domain.Interfaces;

namespace ScreenClipboardAssistant.Tests;

public sealed class CaptureServiceTests
{
    private const string OwnerUserId = "user-owner-1";
    private const string OtherUserId = "user-other-2";

    [Fact]
    public async Task CreateAsync_MasksBothOcrTextAndPromptBeforePersistenceAndGeminiAnalysis()
    {
        var repository = new InMemoryCaptureRepository();
        var gemini = new StubGeminiAnalysisService(_ =>
            new GeminiAnalysisOutcome(true, "Clean AI summary", null, "gemini-3.5-flash-lite", 42));
        var service = new CaptureService(repository, new PrivacyGuardService(), gemini);

        var command = new CreateCaptureCommand(
            Title: "Sensitive snippet",
            SourceType: CaptureSourceType.ScreenSnip,
            OcrText: "TCKN 10000000146, Email alice@example.com",
            PromptUsed: "Analyze for bob@example.com using token ghp_" + new string('1', 36),
            RunGeminiAnalysis: true);

        var result = await service.CreateAsync(OwnerUserId, command);

        Assert.Equal("TCKN [REDACTED: NATIONAL_ID], Email [REDACTED: EMAIL]", result.RedactedOcrText);
        Assert.Equal("Analyze for [REDACTED: EMAIL] using token [REDACTED: API_KEY]", result.PromptUsed);
        Assert.Equal("Clean AI summary", result.AnalysisResult);
        Assert.Null(result.AnalysisWarning);
        Assert.Equal(4, result.PrivacyFindingsCount);
        Assert.False(string.IsNullOrWhiteSpace(result.RedactionSummary));

        Assert.NotNull(gemini.LastRequest);
        Assert.Equal(result.RedactedOcrText, gemini.LastRequest.RedactedText);
        Assert.Equal(result.PromptUsed, gemini.LastRequest.Prompt);
        Assert.DoesNotContain("10000000146", gemini.LastRequest.RedactedText);
        Assert.DoesNotContain("alice@example.com", gemini.LastRequest.RedactedText);
        Assert.DoesNotContain("bob@example.com", gemini.LastRequest.Prompt);
        Assert.DoesNotContain("ghp_", gemini.LastRequest.Prompt);

        var persisted = await repository.GetByIdAsync(result.Id);
        Assert.NotNull(persisted);
        Assert.Equal(OwnerUserId, persisted.UserId);
        Assert.Equal(result.RedactedOcrText, persisted.RedactedOcrText);
        Assert.Equal(result.PromptUsed, persisted.PromptUsed);
        Assert.Equal(1, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task CreateAsync_MissingGeminiKeyWarning_SavesCaptureWithNullAnalysisAndWarning()
    {
        var repository = new InMemoryCaptureRepository();
        const string expectedWarning = "Gemini API key is not configured; capture saved without AI analysis.";
        var gemini = new StubGeminiAnalysisService(_ =>
            new GeminiAnalysisOutcome(false, null, expectedWarning, null, 0));
        var service = new CaptureService(repository, new PrivacyGuardService(), gemini);

        var command = new CreateCaptureCommand(
            Title: "Capture without key",
            SourceType: CaptureSourceType.ClipboardText,
            OcrText: "Contact: test@example.com",
            PromptUsed: "Summarize",
            RunGeminiAnalysis: true);

        var result = await service.CreateAsync(OwnerUserId, command);

        Assert.Null(result.AnalysisResult);
        Assert.Equal(expectedWarning, result.AnalysisWarning);
        Assert.Equal("Contact: [REDACTED: EMAIL]", result.RedactedOcrText);

        var persisted = await repository.GetByIdAsync(result.Id);
        Assert.NotNull(persisted);
        Assert.Null(persisted.AnalysisResult);
    }

    [Fact]
    public async Task CreateAsync_InvalidBase64Image_ThrowsValidationExceptionWithoutPersisting()
    {
        var repository = new InMemoryCaptureRepository();
        var gemini = new StubGeminiAnalysisService(_ =>
            new GeminiAnalysisOutcome(true, "Should not be called", null, null, 0));
        var service = new CaptureService(repository, new PrivacyGuardService(), gemini);

        var command = new CreateCaptureCommand(
            Title: "Bad image payload",
            SourceType: CaptureSourceType.ApiUpload,
            OcrText: "Some text",
            PromptUsed: null,
            RunGeminiAnalysis: true,
            ImageBase64: "%%%not-valid-base64%%%");

        await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(OwnerUserId, command));

        Assert.Null(gemini.LastRequest);
        Assert.Empty(repository.Records);
    }

    [Fact]
    public async Task CreateAsync_ValidBase64WithOmittedMetadata_DefaultsFileNameAndContentType()
    {
        var repository = new InMemoryCaptureRepository();
        var gemini = new StubGeminiAnalysisService(_ =>
            new GeminiAnalysisOutcome(false, null, null, null, 0));
        var service = new CaptureService(repository, new PrivacyGuardService(), gemini);

        var rawBytes = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
        var command = new CreateCaptureCommand(
            Title: "PNG capture",
            SourceType: CaptureSourceType.ClipboardImage,
            OcrText: null,
            PromptUsed: null,
            RunGeminiAnalysis: false,
            ImageBase64: Convert.ToBase64String(rawBytes));

        var result = await service.CreateAsync(OwnerUserId, command);

        var imageMeta = Assert.Single(result.Images);
        Assert.Equal("capture.png", imageMeta.FileName);
        Assert.Equal("image/png", imageMeta.ContentType);
        Assert.Equal(rawBytes.Length, imageMeta.SizeBytes);
    }

    [Fact]
    public async Task GetByIdAsync_OwnershipAndExistence_EnforcesNotFoundAndForbidden()
    {
        var repository = new InMemoryCaptureRepository();
        var record = SeedRecord(repository, OwnerUserId);
        var service = CreateService(repository);

        var ownResult = await service.GetByIdAsync(record.Id, OwnerUserId);
        Assert.Equal(record.Id, ownResult.Id);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetByIdAsync(record.Id, OtherUserId));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetByIdAsync(Guid.NewGuid(), OwnerUserId));
    }

    [Fact]
    public async Task GetImageAsync_ChecksOwnershipBeforeImageExistence()
    {
        var repository = new InMemoryCaptureRepository();
        // Capture owned by OwnerUserId with NO attached images
        var recordWithoutImages = SeedRecord(repository, OwnerUserId, withImage: false);
        var service = CreateService(repository);

        // Even though no image exists on this capture, another user MUST get ForbiddenAccessException (not NotFoundException)
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetImageAsync(recordWithoutImages.Id, null, OtherUserId));

        // The actual owner gets NotFoundException because no image exists
        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetImageAsync(recordWithoutImages.Id, null, OwnerUserId));

        // Non-existent capture throws NotFoundException
        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetImageAsync(Guid.NewGuid(), null, OwnerUserId));
    }

    [Fact]
    public async Task GetImageAsync_OwnerWithImage_ReturnsImageContent()
    {
        var repository = new InMemoryCaptureRepository();
        var recordWithImage = SeedRecord(repository, OwnerUserId, withImage: true);
        var service = CreateService(repository);

        var content = await service.GetImageAsync(recordWithImage.Id, null, OwnerUserId);

        Assert.Equal("image/png", content.ContentType);
        Assert.Equal("snip.png", content.FileName);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, content.ImageData);
    }

    [Fact]
    public async Task DeleteAsync_OwnershipAndExistence_EnforcesNotFoundAndForbidden()
    {
        var repository = new InMemoryCaptureRepository();
        var record = SeedRecord(repository, OwnerUserId);
        var service = CreateService(repository);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.DeleteAsync(record.Id, OtherUserId));
        Assert.Single(repository.Records);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.DeleteAsync(Guid.NewGuid(), OwnerUserId));

        await service.DeleteAsync(record.Id, OwnerUserId);
        Assert.Empty(repository.Records);
        Assert.Equal(1, repository.SaveChangesCallCount);
    }

    private static CaptureService CreateService(InMemoryCaptureRepository repository)
    {
        var gemini = new StubGeminiAnalysisService(_ =>
            new GeminiAnalysisOutcome(false, null, "Unused", null, 0));
        return new CaptureService(repository, new PrivacyGuardService(), gemini);
    }

    private static CaptureRecord SeedRecord(
        InMemoryCaptureRepository repository,
        string userId,
        bool withImage = false)
    {
        var recordId = Guid.NewGuid();
        var record = new CaptureRecord
        {
            Id = recordId,
            UserId = userId,
            Title = "Existing Capture",
            SourceType = CaptureSourceType.ScreenSnip,
            RedactedOcrText = "Redacted text",
            CreatedAt = DateTimeOffset.UtcNow
        };

        if (withImage)
        {
            record.Images.Add(new CaptureImage
            {
                Id = Guid.NewGuid(),
                CaptureRecordId = recordId,
                FileName = "snip.png",
                ContentType = "image/png",
                SizeBytes = 4,
                ImageData = [1, 2, 3, 4]
            });
        }

        repository.Records.Add(record);
        return record;
    }

    private sealed class StubGeminiAnalysisService(Func<GeminiAnalysisRequest, GeminiAnalysisOutcome> handler)
        : IGeminiAnalysisService
    {
        public GeminiAnalysisRequest? LastRequest { get; private set; }

        public Task<GeminiAnalysisOutcome> AnalyzeAsync(
            GeminiAnalysisRequest request,
            CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            return Task.FromResult(handler(request));
        }
    }

    private sealed class InMemoryCaptureRepository : ICaptureRepository
    {
        public List<CaptureRecord> Records { get; } = [];
        public int SaveChangesCallCount { get; private set; }

        public Task<CaptureRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Records.FirstOrDefault(r => r.Id == id));

        public Task<CaptureRecord?> GetByIdWithImagesAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Records.FirstOrDefault(r => r.Id == id));

        public Task<CaptureImage?> GetImageAsync(Guid captureId, Guid? imageId, CancellationToken cancellationToken = default)
        {
            var record = Records.FirstOrDefault(r => r.Id == captureId);
            if (record is null)
                return Task.FromResult<CaptureImage?>(null);

            var image = imageId.HasValue
                ? record.Images.FirstOrDefault(i => i.Id == imageId.Value)
                : record.Images.FirstOrDefault();

            return Task.FromResult(image);
        }

        public Task<(IReadOnlyList<CaptureRecord> Items, int TotalCount)> GetPagedByUserAsync(
            string userId,
            int page,
            int pageSize,
            string? search,
            CaptureSourceType? sourceType,
            CancellationToken cancellationToken = default)
        {
            var query = Records.Where(r => r.UserId == userId);

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(r =>
                    r.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    (r.RedactedOcrText is not null && r.RedactedOcrText.Contains(search, StringComparison.OrdinalIgnoreCase)));
            }

            if (sourceType.HasValue)
                query = query.Where(r => r.SourceType == sourceType.Value);

            var ordered = query
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Id)
                .ToList();

            var items = ordered
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return Task.FromResult<(IReadOnlyList<CaptureRecord>, int)>((items, ordered.Count));
        }

        public Task<IReadOnlyList<CaptureRecord>> ListAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<CaptureRecord>>(Records.ToList());

        public Task<IReadOnlyList<CaptureRecord>> FindAsync(
            Expression<Func<CaptureRecord, bool>> predicate,
            CancellationToken cancellationToken = default)
        {
            var compiled = predicate.Compile();
            return Task.FromResult<IReadOnlyList<CaptureRecord>>(Records.Where(compiled).ToList());
        }

        public Task<CaptureRecord> AddAsync(CaptureRecord entity, CancellationToken cancellationToken = default)
        {
            Records.Add(entity);
            return Task.FromResult(entity);
        }

        public void Update(CaptureRecord entity)
        {
        }

        public void Remove(CaptureRecord entity)
            => Records.Remove(entity);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }
    }
}
