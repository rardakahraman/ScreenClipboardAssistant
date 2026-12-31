namespace ScreenClipboardAssistant.Application.DTOs.Captures;

/// <summary>
/// Metadata describing an image attachment stored with a capture record.
/// </summary>
public sealed record CaptureImageMetaDto(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes);
