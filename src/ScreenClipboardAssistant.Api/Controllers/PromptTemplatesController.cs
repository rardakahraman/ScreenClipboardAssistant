using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ScreenClipboardAssistant.Api.Extensions;
using ScreenClipboardAssistant.Application.DTOs.Common;
using ScreenClipboardAssistant.Application.DTOs.PromptTemplates;
using ScreenClipboardAssistant.Application.Interfaces;

namespace ScreenClipboardAssistant.Api.Controllers;

/// <summary>
/// Endpoints for reading accessible prompt templates and managing personal templates.
/// </summary>
[ApiController]
[Route("api/v1/prompt-templates")]
[Authorize]
public sealed class PromptTemplatesController : ControllerBase
{
    private readonly IPromptTemplateService _promptTemplateService;

    public PromptTemplatesController(IPromptTemplateService promptTemplateService)
    {
        ArgumentNullException.ThrowIfNull(promptTemplateService);
        _promptTemplateService = promptTemplateService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<PromptTemplateDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResultDto<PromptTemplateDto>>> GetAccessible(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserIdOrThrow();
        var result = await _promptTemplateService.GetAccessibleAsync(userId, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [ProducesResponseType(typeof(PromptTemplateDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PromptTemplateDto>> CreatePersonal(
        [FromBody] CreatePromptTemplateRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserIdOrThrow();
        var result = await _promptTemplateService.CreatePersonalAsync(userId, request, cancellationToken);
        return Created($"/api/v1/prompt-templates/{result.Id}", result);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePersonal(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserIdOrThrow();
        await _promptTemplateService.DeletePersonalAsync(id, userId, cancellationToken);
        return NoContent();
    }
}
