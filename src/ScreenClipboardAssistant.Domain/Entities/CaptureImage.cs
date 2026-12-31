namespace ScreenClipboardAssistant.Domain.Entities;

/// <summary>
/// Represents a binary image attachment associated with a capture record.
/// </summary>
public class CaptureImage
{
    public Guid Id { get; set; }
    public Guid CaptureRecordId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public byte[] ImageData { get; set; } = [];

    public CaptureRecord? CaptureRecord { get; set; }
}
