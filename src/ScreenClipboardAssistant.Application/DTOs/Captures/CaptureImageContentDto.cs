namespace ScreenClipboardAssistant.Application.DTOs.Captures;

/// <summary>
/// Binary image payload and HTTP content metadata returned for image download endpoints.
/// </summary>
public sealed record CaptureImageContentDto(
    byte[] ImageData,
    string ContentType,
    string FileName);
