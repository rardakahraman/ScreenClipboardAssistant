using ScreenClipboardAssistant.Domain.Enums;

namespace ScreenClipboardAssistant.Application.DTOs.Captures;

/// <summary>
/// Unified application command supporting both JSON base64 payloads and multipart file uploads.
/// </summary>
public sealed record CreateCaptureCommand(
    string Title,
    CaptureSourceType SourceType,
    string? OcrText,
    string? PromptUsed,
    bool RunGeminiAnalysis,
    string? ImageBase64 = null,
    byte[]? ImageBytes = null,
    string? ImageFileName = null,
    string? ImageContentType = null);
