using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ScreenClipboardAssistant.Application.DTOs.Admin;
using ScreenClipboardAssistant.Application.DTOs.Common;
using ScreenClipboardAssistant.Application.DTOs.PromptTemplates;
using ScreenClipboardAssistant.Application.Interfaces;

namespace ScreenClipboardAssistant.Api.Controllers;

/// <summary>
/// Administrative endpoints restricted to users in the Admin role.
/// </summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
public sealed class AdminController : ControllerBase
{
    private readonly IAdminService _adminService;
    private readonly IPromptTemplateService _promptTemplateService;

    public AdminController(
        IAdminService adminService,
        IPromptTemplateService promptTemplateService)
    {
        ArgumentNullException.ThrowIfNull(adminService);
        ArgumentNullException.ThrowIfNull(promptTemplateService);

        _adminService = adminService;
        _promptTemplateService = promptTemplateService;
    }

    [HttpGet("stats")]
    [ProducesResponseType(typeof(AdminStatsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AdminStatsDto>> GetStats(
        CancellationToken cancellationToken = default)
    {
        var stats = await _adminService.GetStatsAsync(cancellationToken);
        return Ok(stats);
    }

    [HttpGet("prompt-templates")]
    [ProducesResponseType(typeof(PagedResultDto<PromptTemplateDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResultDto<PromptTemplateDto>>> GetGlobalPromptTemplates(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _promptTemplateService.GetGlobalAsync(page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpPost("prompt-templates")]
    [ProducesResponseType(typeof(PromptTemplateDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PromptTemplateDto>> CreateGlobalPromptTemplate(
        [FromBody] CreatePromptTemplateRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var result = await _promptTemplateService.CreateGlobalAsync(request, cancellationToken);
        return Created($"/api/v1/admin/prompt-templates/{result.Id}", result);
    }

    [HttpDelete("prompt-templates/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteGlobalPromptTemplate(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await _promptTemplateService.DeleteGlobalAsync(id, cancellationToken);
        return NoContent();
    }
}
