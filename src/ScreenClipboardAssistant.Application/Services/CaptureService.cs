using ScreenClipboardAssistant.Application.DTOs.Captures;
using ScreenClipboardAssistant.Application.DTOs.Common;
using ScreenClipboardAssistant.Application.Exceptions;
using ScreenClipboardAssistant.Application.Interfaces;
using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Domain.Enums;
using ScreenClipboardAssistant.Domain.Interfaces;

namespace ScreenClipboardAssistant.Application.Services;

/// <summary>
/// Implements capture lifecycle operations with strict ownership isolation, privacy masking, and optional AI analysis.
/// </summary>
public sealed class CaptureService : ICaptureService
{
    private const int MaxTitleLength = 200;
    private const int MaxOcrTextLength = 32000;
    private const int MaxPromptLength = 4000;
    private const int MaxFileNameLength = 255;
    private const int MaxImageSizeBytes = 10 * 1024 * 1024;
    private const int OcrPreviewMaxLength = 200;

    private static readonly HashSet<string> AllowedImageContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png",
        "image/jpeg",
        "image/webp"
    };

    private readonly ICaptureRepository _captureRepository;
    private readonly IPrivacyGuardService _privacyGuardService;
    private readonly IGeminiAnalysisService _geminiAnalysisService;

    public CaptureService(
        ICaptureRepository captureRepository,
        IPrivacyGuardService privacyGuardService,
        IGeminiAnalysisService geminiAnalysisService)
    {
        ArgumentNullException.ThrowIfNull(captureRepository);
        ArgumentNullException.ThrowIfNull(privacyGuardService);
        ArgumentNullException.ThrowIfNull(geminiAnalysisService);

        _captureRepository = captureRepository;
        _privacyGuardService = privacyGuardService;
        _geminiAnalysisService = geminiAnalysisService;
    }

    public async Task<PagedResultDto<CaptureSummaryDto>> GetPagedAsync(
        string userId,
        int page,
        int pageSize,
        string? search,
        CaptureSourceType? sourceType,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var clampedPage = Math.Max(1, page);
        var clampedPageSize = Math.Clamp(pageSize, 1, 100);
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        var (items, totalCount) = await _captureRepository.GetPagedByUserAsync(
            userId,
            clampedPage,
            clampedPageSize,
            normalizedSearch,
            sourceType,
            cancellationToken);

        var summaries = items
            .Select(static record => new CaptureSummaryDto(
                record.Id,
                record.Title,
                record.SourceType,
                BuildOcrPreview(record.RedactedOcrText),
                !string.IsNullOrWhiteSpace(record.AnalysisResult),
                record.Images.Count,
                record.CreatedAt))
            .ToList();

        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)clampedPageSize);

        return new PagedResultDto<CaptureSummaryDto>(
            summaries,
            clampedPage,
            clampedPageSize,
            totalCount,
            totalPages);
    }

    public async Task<CaptureDetailDto> GetByIdAsync(
        Guid id,
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var record = await _captureRepository.GetByIdWithImagesAsync(id, cancellationToken);
        if (record is null)
            throw new NotFoundException($"Capture '{id}' was not found.");

        if (!string.Equals(record.UserId, userId, StringComparison.Ordinal))
            throw new ForbiddenAccessException("You do not have permission to access this capture.");

        return MapToDetailDto(record, analysisWarning: null, privacyFindingsCount: 0, redactionSummary: null);
    }

    public async Task<CaptureImageContentDto> GetImageAsync(
        Guid captureId,
        Guid? imageId,
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        // Verify capture existence and ownership before checking whether the image exists (IDOR protection).
        var record = await _captureRepository.GetByIdAsync(captureId, cancellationToken);
        if (record is null)
            throw new NotFoundException($"Capture '{captureId}' was not found.");

        if (!string.Equals(record.UserId, userId, StringComparison.Ordinal))
            throw new ForbiddenAccessException("You do not have permission to access this capture image.");

        var image = await _captureRepository.GetImageAsync(captureId, imageId, cancellationToken);
        if (image is null)
            throw new NotFoundException($"Image for capture '{captureId}' was not found.");

        return new CaptureImageContentDto(image.ImageData, image.ContentType, image.FileName);
    }

    public async Task<CaptureDetailDto> CreateAsync(
        string userId,
        CreateCaptureCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentNullException.ThrowIfNull(command);

        var title = command.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title) || title.Length > MaxTitleLength)
            throw new ValidationException($"Title is required and must not exceed {MaxTitleLength} characters.");

        if (!Enum.IsDefined(command.SourceType))
            throw new ValidationException("Invalid capture source type.");

        if (command.OcrText is { Length: > MaxOcrTextLength })
            throw new ValidationException($"OcrText must not exceed {MaxOcrTextLength} characters.");

        if (command.PromptUsed is { Length: > MaxPromptLength })
            throw new ValidationException($"PromptUsed must not exceed {MaxPromptLength} characters.");

        var (imageBytes, imageFileName, imageContentType) = ExtractAndValidateImage(command);

        var ocrScanResult = PrivacyScanResult.Empty;
        var redactedOcrText = command.OcrText is null
            ? null
            : _privacyGuardService.MaskText(command.OcrText, out ocrScanResult);

        var promptScanResult = PrivacyScanResult.Empty;
        var redactedPrompt = command.PromptUsed is null
            ? null
            : _privacyGuardService.MaskText(command.PromptUsed, out promptScanResult);

        var combinedCounts = MergeCategoryCounts(ocrScanResult.CategoryCounts, promptScanResult.CategoryCounts);
        var privacyFindingsCount = ocrScanResult.TotalCount + promptScanResult.TotalCount;
        var redactionSummary = privacyFindingsCount > 0
            ? PrivacyGuardService.FormatSummary(combinedCounts)
            : null;

        string? analysisResult = null;
        string? analysisWarning = null;

        if (command.RunGeminiAnalysis)
        {
            var outcome = await _geminiAnalysisService.AnalyzeAsync(
                new GeminiAnalysisRequest(redactedOcrText, imageBytes, imageContentType, redactedPrompt),
                cancellationToken);

            if (outcome.Succeeded && !string.IsNullOrWhiteSpace(outcome.AnalysisText))
            {
                analysisResult = outcome.AnalysisText;
                analysisWarning = outcome.Warning;
            }
            else
            {
                analysisResult = null;
                analysisWarning = string.IsNullOrWhiteSpace(outcome.Warning)
                    ? "Gemini analysis did not return a result; capture saved without AI analysis."
                    : outcome.Warning;
            }
        }

        var recordId = Guid.NewGuid();
        var record = new CaptureRecord
        {
            Id = recordId,
            UserId = userId,
            Title = title,
            SourceType = command.SourceType,
            RedactedOcrText = redactedOcrText,
            PromptUsed = redactedPrompt,
            AnalysisResult = analysisResult,
            CreatedAt = DateTimeOffset.UtcNow
        };

        if (imageBytes is not null && imageFileName is not null && imageContentType is not null)
        {
            record.Images.Add(new CaptureImage
            {
                Id = Guid.NewGuid(),
                CaptureRecordId = recordId,
                FileName = imageFileName,
                ContentType = imageContentType,
                SizeBytes = imageBytes.Length,
                ImageData = imageBytes
            });
        }

        await _captureRepository.AddAsync(record, cancellationToken);
        await _captureRepository.SaveChangesAsync(cancellationToken);

        return MapToDetailDto(record, analysisWarning, privacyFindingsCount, redactionSummary);
    }

    public async Task DeleteAsync(
        Guid id,
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var record = await _captureRepository.GetByIdAsync(id, cancellationToken);
        if (record is null)
            throw new NotFoundException($"Capture '{id}' was not found.");

        if (!string.Equals(record.UserId, userId, StringComparison.Ordinal))
            throw new ForbiddenAccessException("You do not have permission to delete this capture.");

        _captureRepository.Remove(record);
        await _captureRepository.SaveChangesAsync(cancellationToken);
    }

    private static (byte[]? ImageBytes, string? FileName, string? ContentType) ExtractAndValidateImage(CreateCaptureCommand command)
    {
        byte[]? imageBytes = null;

        if (command.ImageBytes is not null)
        {
            if (command.ImageBytes.Length == 0)
                throw new ValidationException("Uploaded image cannot be empty.");

            imageBytes = command.ImageBytes;
        }
        else if (!string.IsNullOrWhiteSpace(command.ImageBase64))
        {
            try
            {
                imageBytes = Convert.FromBase64String(command.ImageBase64.Trim());
            }
            catch (FormatException ex)
            {
                throw new ValidationException("ImageBase64 is not a valid base64-encoded image.", ex);
            }

            if (imageBytes.Length == 0)
                throw new ValidationException("Decoded image cannot be empty.");
        }

        if (imageBytes is null)
            return (null, null, null);

        if (imageBytes.Length > MaxImageSizeBytes)
            throw new ValidationException($"Image size exceeds the maximum allowed limit of {MaxImageSizeBytes / (1024 * 1024)} MB.");

        var contentType = string.IsNullOrWhiteSpace(command.ImageContentType)
            ? "image/png"
            : command.ImageContentType.Trim().ToLowerInvariant();

        if (!AllowedImageContentTypes.Contains(contentType))
            throw new ValidationException($"Unsupported image content type '{contentType}'. Allowed types: image/png, image/jpeg, image/webp.");

        var rawFileName = string.IsNullOrWhiteSpace(command.ImageFileName)
            ? "capture.png"
            : Path.GetFileName(command.ImageFileName.Trim());

        var fileName = string.IsNullOrWhiteSpace(rawFileName) ? "capture.png" : rawFileName;
        if (fileName.Length > MaxFileNameLength)
            throw new ValidationException($"Image file name must not exceed {MaxFileNameLength} characters.");

        return (imageBytes, fileName, contentType);
    }

    private static Dictionary<PrivacyCategory, int> MergeCategoryCounts(
        IReadOnlyDictionary<PrivacyCategory, int> first,
        IReadOnlyDictionary<PrivacyCategory, int> second)
    {
        var merged = new Dictionary<PrivacyCategory, int>();
        foreach (var pair in first)
        {
            merged.TryGetValue(pair.Key, out var current);
            merged[pair.Key] = current + pair.Value;
        }

        foreach (var pair in second)
        {
            merged.TryGetValue(pair.Key, out var current);
            merged[pair.Key] = current + pair.Value;
        }

        return merged;
    }

    private static string? BuildOcrPreview(string? redactedOcrText)
    {
        if (string.IsNullOrWhiteSpace(redactedOcrText))
            return redactedOcrText;

        return redactedOcrText.Length <= OcrPreviewMaxLength
            ? redactedOcrText
            : string.Concat(redactedOcrText.AsSpan(0, OcrPreviewMaxLength), "...");
    }

    private static CaptureDetailDto MapToDetailDto(
        CaptureRecord record,
        string? analysisWarning,
        int privacyFindingsCount,
        string? redactionSummary)
    {
        var images = record.Images
            .Select(static img => new CaptureImageMetaDto(
                img.Id,
                img.FileName,
                img.ContentType,
                img.SizeBytes))
            .ToList();

        return new CaptureDetailDto(
            record.Id,
            record.Title,
            record.SourceType,
            record.RedactedOcrText,
            record.PromptUsed,
            record.AnalysisResult,
            analysisWarning,
            privacyFindingsCount,
            redactionSummary,
            images,
            record.CreatedAt);
    }
}
