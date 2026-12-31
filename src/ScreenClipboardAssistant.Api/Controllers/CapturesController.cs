using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ScreenClipboardAssistant.Api.Contracts;
using ScreenClipboardAssistant.Api.Extensions;
using ScreenClipboardAssistant.Application.DTOs.Captures;
using ScreenClipboardAssistant.Application.DTOs.Common;
using ScreenClipboardAssistant.Application.Exceptions;
using ScreenClipboardAssistant.Application.Interfaces;
using ScreenClipboardAssistant.Domain.Enums;

namespace ScreenClipboardAssistant.Api.Controllers;

/// <summary>
/// Endpoints for managing authenticated user capture records, image attachments, and AI analysis.
/// </summary>
[ApiController]
[Route("api/v1/captures")]
[Authorize]
public sealed class CapturesController : ControllerBase
{
    private const long MaxUploadImageSizeBytes = 10 * 1024 * 1024;

    private readonly ICaptureService _captureService;

    public CapturesController(ICaptureService captureService)
    {
        ArgumentNullException.ThrowIfNull(captureService);
        _captureService = captureService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<CaptureSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResultDto<CaptureSummaryDto>>> GetPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] CaptureSourceType? sourceType = null,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserIdOrThrow();
        var result = await _captureService.GetPagedAsync(
            userId,
            page,
            pageSize,
            search,
            sourceType,
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(CaptureDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CaptureDetailDto>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserIdOrThrow();
        var result = await _captureService.GetByIdAsync(id, userId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}/image")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetImage(
        Guid id,
        [FromQuery] Guid? imageId = null,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserIdOrThrow();
        var image = await _captureService.GetImageAsync(id, imageId, userId, cancellationToken);
        return File(image.ImageData, image.ContentType, image.FileName);
    }

    [HttpPost]
    [ProducesResponseType(typeof(CaptureDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CaptureDetailDto>> Create(
        [FromBody] CreateCaptureRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserIdOrThrow();
        var command = new CreateCaptureCommand(
            request.Title,
            request.SourceType,
            request.OcrText,
            request.PromptUsed,
            request.RunGeminiAnalysis,
            ImageBase64: request.ImageBase64,
            ImageBytes: null,
            ImageFileName: request.ImageFileName,
            ImageContentType: request.ImageContentType);

        var result = await _captureService.CreateAsync(userId, command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(CaptureDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CaptureDetailDto>> Upload(
        [FromForm] CreateCaptureUploadRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserIdOrThrow();

        byte[]? imageBytes = null;
        string? imageFileName = null;
        string? imageContentType = null;

        if (request.Image is not null)
        {
            if (request.Image.Length == 0)
            {
                throw new ValidationException("Uploaded image cannot be empty.");
            }

            if (request.Image.Length > MaxUploadImageSizeBytes)
            {
                throw new ValidationException(
                    $"Image size exceeds the maximum allowed limit of {MaxUploadImageSizeBytes / (1024 * 1024)} MB.");
            }

            await using var stream = request.Image.OpenReadStream();
            using var memoryStream = new MemoryStream((int)request.Image.Length);
            await stream.CopyToAsync(memoryStream, cancellationToken);

            imageBytes = memoryStream.ToArray();
            imageFileName = request.Image.FileName;
            imageContentType = request.Image.ContentType;
        }

        var command = new CreateCaptureCommand(
            request.Title,
            request.SourceType,
            request.OcrText,
            request.PromptUsed,
            request.RunGeminiAnalysis,
            ImageBase64: null,
            ImageBytes: imageBytes,
            ImageFileName: imageFileName,
            ImageContentType: imageContentType);

        var result = await _captureService.CreateAsync(userId, command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserIdOrThrow();
        await _captureService.DeleteAsync(id, userId, cancellationToken);
        return NoContent();
    }
}
