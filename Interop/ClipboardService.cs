using System.Runtime.InteropServices;
using ScreenClipboardAssistant.Models;
using ScreenClipboardAssistant.Services;

namespace ScreenClipboardAssistant.Interop;

public static class ClipboardService
{
    public static (AnalysisInput? Input, string? ErrorMessage) ReadClipboardAsInput()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                if (Clipboard.ContainsImage())
                {
                    using var image = Clipboard.GetImage();
                    if (image is not null)
                    {
                        var input = ScreenCaptureService.EncodeImageToInput(
                            image,
                            InputSourceKind.ClipboardImage,
                            $"Pano Görseli ({image.Width}×{image.Height} px)");
                        return (input, null);
                    }
                }

                if (Clipboard.ContainsFileDropList())
                {
                    var files = Clipboard.GetFileDropList();
                    if (files.Count > 0 && !string.IsNullOrWhiteSpace(files[0]))
                    {
                        return ScreenCaptureService.LoadFileAsInput(files[0]!);
                    }
                }

                if (Clipboard.ContainsText())
                {
                    var text = Clipboard.GetText(TextDataFormat.UnicodeText);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        return (new AnalysisInput
                        {
                            SourceKind = InputSourceKind.ClipboardText,
                            SourceLabel = $"Pano Metni ({text.Length:N0} karakter)",
                            TextContent = text
                        }, null);
                    }
                }

                return (null, "Panoda analiz edilecek metin, görsel veya dosya bulunamadı.");
            }
            catch (ExternalException) when (attempt < 2)
            {
                Thread.Sleep(45);
            }
            catch (Exception ex)
            {
                return (null, $"Pano içeriği okunamadı: {ex.Message}");
            }
        }

        return (null, "Pano şu anda başka bir uygulama tarafından kilitli. Lütfen tekrar deneyin.");
    }

    public static bool TrySetText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                ClipboardWatcherService.MarkInternalClipboardWrite();
                Clipboard.SetText(text, TextDataFormat.UnicodeText);
                ClipboardWatcherService.MarkInternalClipboardWrite();
                return true;
            }
            catch (ExternalException) when (attempt < 2)
            {
                Thread.Sleep(45);
            }
            catch
            {
                return false;
            }
        }

        return false;
    }
}
