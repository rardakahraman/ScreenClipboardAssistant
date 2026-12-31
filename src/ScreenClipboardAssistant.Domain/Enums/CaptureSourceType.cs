namespace ScreenClipboardAssistant.Domain.Enums;

/// <summary>
/// Identifies the origin of a captured item or uploaded analysis payload.
/// </summary>
public enum CaptureSourceType
{
    ScreenSnip = 0,
    ClipboardText = 1,
    ClipboardImage = 2,
    FileText = 3,
    FileImage = 4,
    FilePdf = 5,
    ApiUpload = 6
}
