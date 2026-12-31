namespace ScreenClipboardAssistant.Application.DTOs.Admin;

/// <summary>
/// Administrative overview statistics for users, captures, and prompt templates.
/// </summary>
public sealed record AdminStatsDto(
    int TotalUsers,
    int TotalCaptures,
    int TotalGlobalTemplates,
    int TotalPersonalTemplates);
