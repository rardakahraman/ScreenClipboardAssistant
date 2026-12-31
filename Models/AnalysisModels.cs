namespace ScreenClipboardAssistant.Models;

public enum AnalysisMode
{
    ErrorAndCodeDebugger = 0,
    TableAndChartExtractor = 1,
    AcademicSummaryAndTranslation = 2,
    FreeformQA = 3
}

public enum InputSourceKind
{
    ScreenSnip,
    ClipboardText,
    ClipboardImage,
    FileText,
    FileImage,
    FilePdf
}

public sealed record AnalysisInput
{
    public required InputSourceKind SourceKind { get; init; }
    public string SourceLabel { get; init; } = string.Empty;
    public string? TextContent { get; init; }
    public byte[]? ImageBytes { get; init; }
    public string? ImageBase64 { get; init; }
    public string ImageMimeType { get; init; } = "image/jpeg";
    public string? FilePath { get; init; }

    /// <summary>Extra images (comparison basket, max 4 total) sent after the primary image in a single request.</summary>
    public IReadOnlyList<AnalysisInput>? AdditionalImages { get; init; }

    public int ImageCount => (HasImage ? 1 : 0) + (AdditionalImages?.Count(i => i.HasImage) ?? 0);

    public IEnumerable<InlineImage> EnumerateAllImages()
    {
        if (HasImage)
            yield return new InlineImage(ImageBase64!, ImageMimeType);
        if (AdditionalImages is null)
            yield break;
        foreach (var extra in AdditionalImages)
        {
            if (extra.HasImage)
                yield return new InlineImage(extra.ImageBase64!, extra.ImageMimeType);
        }
    }

    public bool IsPdf => SourceKind == InputSourceKind.FilePdf ||
        string.Equals(ImageMimeType, "application/pdf", StringComparison.OrdinalIgnoreCase);
    public bool HasInlineData => ImageBytes is { Length: > 0 } && !string.IsNullOrEmpty(ImageBase64);
    public bool HasImage => HasInlineData && !IsPdf;
    public bool HasText => !string.IsNullOrWhiteSpace(TextContent);
}

public sealed record TableData(
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> Rows)
{
    public bool IsEmpty => Headers.Count == 0 && Rows.Count == 0;
}

public sealed record InlineImage(string Base64, string MimeType);

public sealed record ConversationTurn(
    string Role,
    string Text,
    string? InlineImageBase64 = null,
    string? InlineImageMimeType = null,
    IReadOnlyList<InlineImage>? AdditionalInlineImages = null);

public sealed record AnalysisResult
{
    public required bool Success { get; init; }
    public AnalysisMode Mode { get; init; }
    public string ResponseText { get; init; } = string.Empty;
    public TableData? ParsedTable { get; init; }
    public string? RawJsonTable { get; init; }
    public string? ErrorMessage { get; init; }
    public int? HttpStatusCode { get; init; }
    public bool FromCache { get; init; }
    public long ElapsedMs { get; init; }
    public string ContentHash { get; init; } = string.Empty;
    public string? UsedModel { get; init; }
    public bool WasCancelledPartial { get; init; }
    public bool IsStreamComplete { get; init; } = true;
    public string? FinishReason { get; init; }
    public IReadOnlyList<ConversationTurn> Conversation { get; init; } = [];
}

public sealed record HistoryEntry
{
    public required string Id { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required string ContentHash { get; init; }
    public required AnalysisMode Mode { get; init; }
    public required string SourceLabel { get; init; }
    public string InputPreview { get; init; } = string.Empty;
    public string CustomPrompt { get; init; } = string.Empty;
    public required string ResponseText { get; init; }
    public string? RawJsonTable { get; init; }
    public List<ConversationTurn>? Conversation { get; init; }
}

public sealed class CustomPromptTemplate
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Title { get; set; } = string.Empty;
    public string PromptText { get; set; } = string.Empty;
}

public sealed class FolderAliasEntry
{
    public string Alias { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
}

public sealed class RecentExportEntry
{
    public string FilePath { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public DateTimeOffset ExportedAt { get; set; } = DateTimeOffset.Now;
}

public enum AppThemeMode
{
    Light = 0,
    Dark = 1,
    System = 2
}

public sealed class AppSettings
{
    public string? EncryptedApiKey { get; set; }
    public string ModelName { get; set; } = "gemini-3.5-flash-lite";
    public string ThinkingLevel { get; set; } = "Auto";
    public AnalysisMode DefaultMode { get; set; } = AnalysisMode.ErrorAndCodeDebugger;
    public bool RequirePreviewConfirmation { get; set; } = true;
    public string CsvDelimiter { get; set; } = ";";
    public bool IsDarkMode { get; set; }
    public AppThemeMode? ThemeMode { get; set; }
    public bool ShowFloatingWidget { get; set; } = true;
    public int? FloatingWidgetX { get; set; }
    public int? FloatingWidgetY { get; set; }
    public bool EnableCursorTrail { get; set; } = true;
    public bool EnableWidgetSheen { get; set; } = true;
    public string Language { get; set; } = "tr";
    public bool StartWithWindows { get; set; }
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool EnableSmartClipboardMonitor { get; set; }
    public bool EnablePrivacyGuard { get; set; } = true;
    public bool AutoMaskBeforeSend { get; set; }
    public bool PrivacyAutoScanScreenshots { get; set; } = true;
    public bool PrivacyMaskSecrets { get; set; } = true;
    public bool PrivacyMaskFinanceId { get; set; } = true;
    public bool PrivacyMaskContact { get; set; } = true;
    public bool AutoSendVoiceFollowUp { get; set; }
    public bool AutoStopOnSilence { get; set; } = true;
    public int PreferredMicDeviceIndex { get; set; } = -1;
    public int MicSensitivity { get; set; } = 50;
    public double SilenceAutoSendSeconds { get; set; } = 1.7;
    public int MaxHistoryEntries { get; set; }
    public List<FolderAliasEntry>? FolderAliases { get; set; }
    public List<RecentExportEntry>? RecentExportedFiles { get; set; }
    public List<CustomPromptTemplate>? CustomTemplates { get; set; }

    // Optional v3 Cloud API Sync (JWT token is strictly DPAPI-encrypted)
    public string? CloudApiBaseUrl { get; set; }
    public string? EncryptedCloudAccessToken { get; set; }
    public string? CloudUserEmail { get; set; }
    public string? CloudUserDisplayName { get; set; }
    public List<string>? CloudUserRoles { get; set; }
    public DateTimeOffset? CloudTokenExpiresAt { get; set; }

    public List<CustomPromptTemplate> GetOrInitTemplates()
    {
        CustomTemplates ??= CreateDefaultTemplates();
        return CustomTemplates;
    }

    public static List<CustomPromptTemplate> CreateDefaultTemplates() =>
    [
        new CustomPromptTemplate
        {
            Id = "tpl-csharp-test",
            Title = "C# Birim Testi Yaz",
            PromptText = "Bu kod için xUnit/MSTest uyumlu kapsamlı C# birim testleri (normal durumlar ve uç durumlar dahil) yaz ve kısa Türkçe açıklamalar ekle."
        },
        new CustomPromptTemplate
        {
            Id = "tpl-lecture-notes",
            Title = "Ders Notu & Özet Çıkar",
            PromptText = "Bu içeriği sınava yönelik temiz ders notu formatında başlıklar, anahtar kavramlar ve maddeli özet halinde düzenle."
        },
        new CustomPromptTemplate
        {
            Id = "tpl-academic-en",
            Title = "Akademik İngilizceye Çevir",
            PromptText = "Bu metni teknik terimleri ve anlam bütünlüğünü koruyarak akıcı, yayın kalitesinde akademik İngilizceye çevir."
        }
    ];
}
