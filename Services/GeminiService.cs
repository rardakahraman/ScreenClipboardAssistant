using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Services;

public sealed class GeminiService : IDisposable
{
    public const string DefaultModel = "gemini-3.5-flash-lite";
    public static readonly string[] RecommendedModels =
    [
        "gemini-3.5-flash-lite",
        "gemini-3.8-flash",
        "gemini-3.7-flash",
        "gemini-3.6-flash",
        "gemini-3.5-flash",
        "gemini-3.5-pro",
        "gemini-3.1-pro"
    ];

    public static readonly TimeSpan PerAttemptTimeout = TimeSpan.FromSeconds(35);
    private static readonly string[] FallbackModels = ["gemini-3.5-flash-lite", "gemini-3.8-flash", "gemini-3.5-flash"];
    private const string ModelsListEndpoint = "https://generativelanguage.googleapis.com/v1beta/models";
    private const string EndpointTemplate = "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent";
    private const string StreamEndpointTemplate = "https://generativelanguage.googleapis.com/v1beta/models/{0}:streamGenerateContent?alt=sse";

    private static readonly JsonSerializerOptions RelaxedJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly HttpClient SharedHttpClient = CreatePooledHttpClient();

    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;

    public GeminiService(HttpClient? httpClient = null)
    {
        if (httpClient is not null)
        {
            _httpClient = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            _httpClient = SharedHttpClient;
            _ownsHttpClient = false;
        }
    }

    private static HttpClient CreatePooledHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
            MaxConnectionsPerServer = 8,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        return new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(90)
        };
    }

    public async Task<AnalysisResult> AnalyzeAsync(
        AnalysisInput input,
        AnalysisMode mode,
        string? customPrompt,
        string apiKey,
        string? modelName = null,
        CancellationToken cancellationToken = default,
        string? thinkingLevel = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return CreateFailure(mode, "Gemini API anahtarı bulunamadı. Lütfen GEMINI_API_KEY ortam değişkenini tanımlayın veya Ayarlar penceresinden anahtarınızı kaydedin.");
        }

        var userPrompt = PromptTemplates.BuildUserPrompt(mode, input, customPrompt);
        var firstTurn = BuildFirstTurn(input, userPrompt);

        var effectiveThinking = ResolveEffectiveThinkingLevel(mode, thinkingLevel);
        var conversation = new List<ConversationTurn> { firstTurn };
        return await SendWithFallbackAsync(
            conversation,
            mode,
            apiKey,
            modelName,
            useStructuredTable: mode == AnalysisMode.TableAndChartExtractor,
            maxOutputTokens: null,
            effectiveThinking,
            cancellationToken);
    }

    public async Task<AnalysisResult> AnalyzeStreamingAsync(
        AnalysisInput input,
        AnalysisMode mode,
        string? customPrompt,
        string apiKey,
        string? modelName = null,
        Action<string>? onChunk = null,
        CancellationToken cancellationToken = default,
        string? thinkingLevel = null,
        Action<string>? onRetryStatus = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return CreateFailure(mode, "Gemini API anahtarı bulunamadı. Lütfen GEMINI_API_KEY ortam değişkenini tanımlayın veya Ayarlar penceresinden anahtarınızı kaydedin.");

        var userPrompt = PromptTemplates.BuildUserPrompt(mode, input, customPrompt);
        var firstTurn = BuildFirstTurn(input, userPrompt);

        var effectiveThinking = ResolveEffectiveThinkingLevel(mode, thinkingLevel);
        var conversation = new List<ConversationTurn> { firstTurn };
        return await SendStreamingWithFallbackAsync(
            conversation,
            mode,
            apiKey,
            modelName,
            useStructuredTable: mode == AnalysisMode.TableAndChartExtractor,
            effectiveThinking,
            onChunk,
            onRetryStatus,
            cancellationToken);
    }

    /// <summary>Maximum number of images that can be sent together in one comparison request.</summary>
    public const int MaxImagesPerRequest = 4;

    internal static ConversationTurn BuildFirstTurn(AnalysisInput input, string userPrompt)
    {
        var extras = input.AdditionalImages is { Count: > 0 }
            ? input.AdditionalImages
                .Where(i => i.HasImage)
                .Select(i => new InlineImage(i.ImageBase64!, i.ImageMimeType))
                .ToList()
            : null;

        return new ConversationTurn(
            Role: "user",
            Text: userPrompt,
            InlineImageBase64: input.HasInlineData ? input.ImageBase64 : null,
            InlineImageMimeType: input.HasInlineData ? input.ImageMimeType : null,
            AdditionalInlineImages: extras is { Count: > 0 } ? extras : null);
    }

    private static AnalysisInput BuildMultiImageInput(IReadOnlyList<Bitmap> images)
    {
        if (images.Count == 0)
            throw new ArgumentException("At least one image is required.", nameof(images));

        var encoded = images
            .Take(MaxImagesPerRequest)
            .Select((bmp, idx) => Interop.ScreenCaptureService.EncodeImageToInput(
                bmp,
                InputSourceKind.ScreenSnip,
                $"Görsel {idx + 1} ({bmp.Width}×{bmp.Height} px)"))
            .ToList();

        var primary = encoded[0];
        return encoded.Count == 1
            ? primary
            : primary with
            {
                SourceLabel = $"{encoded.Count} görsel karşılaştırması",
                AdditionalImages = encoded.Skip(1).ToList()
            };
    }

    /// <summary>Multi-image (basket) variant: all bitmaps go into one request's <c>parts</c> array, in order.</summary>
    public Task<AnalysisResult> AnalyzeAsync(
        List<Bitmap> images,
        AnalysisMode mode,
        string? customPrompt,
        string apiKey,
        string? modelName = null,
        CancellationToken cancellationToken = default,
        string? thinkingLevel = null) =>
        AnalyzeAsync(BuildMultiImageInput(images), mode, customPrompt, apiKey, modelName, cancellationToken, thinkingLevel);

    /// <summary>Multi-image (basket) streaming variant: all bitmaps go into one request's <c>parts</c> array, in order.</summary>
    public Task<AnalysisResult> AnalyzeStreamingAsync(
        List<Bitmap> images,
        AnalysisMode mode,
        string? customPrompt,
        string apiKey,
        string? modelName = null,
        Action<string>? onChunk = null,
        CancellationToken cancellationToken = default,
        string? thinkingLevel = null) =>
        AnalyzeStreamingAsync(BuildMultiImageInput(images), mode, customPrompt, apiKey, modelName, onChunk, cancellationToken, thinkingLevel);

    public async Task<AnalysisResult> AskFollowUpStreamingAsync(
        IReadOnlyList<ConversationTurn> existingConversation,
        string followUpQuestion,
        AnalysisMode mode,
        string apiKey,
        string? modelName = null,
        Action<string>? onChunk = null,
        CancellationToken cancellationToken = default,
        string? thinkingLevel = null,
        Action<string>? onRetryStatus = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return CreateFailure(mode, "Gemini API anahtarı bulunamadı. Ayarlar penceresinden API anahtarınızı kaydedin.");

        if (string.IsNullOrWhiteSpace(followUpQuestion))
            return CreateFailure(mode, "Lütfen bir takip sorusu yazın.");

        var updated = new List<ConversationTurn>(existingConversation)
        {
            new("user", followUpQuestion.Trim())
        };

        return await SendStreamingWithFallbackAsync(
            updated,
            mode,
            apiKey,
            modelName,
            useStructuredTable: false,
            NormalizeThinkingLevel(thinkingLevel),
            onChunk,
            onRetryStatus,
            cancellationToken);
    }

    public async Task<AnalysisResult> AskFollowUpAsync(
        IReadOnlyList<ConversationTurn> existingConversation,
        string followUpQuestion,
        AnalysisMode mode,
        string apiKey,
        string? modelName = null,
        CancellationToken cancellationToken = default,
        string? thinkingLevel = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return CreateFailure(mode, "Gemini API anahtarı bulunamadı. Ayarlar penceresinden API anahtarınızı kaydedin.");
        }

        if (string.IsNullOrWhiteSpace(followUpQuestion))
        {
            return CreateFailure(mode, "Lütfen bir takip sorusu yazın.");
        }

        var updated = new List<ConversationTurn>(existingConversation)
        {
            new("user", followUpQuestion.Trim())
        };

        return await SendWithFallbackAsync(
            updated,
            mode,
            apiKey,
            modelName,
            useStructuredTable: false,
            maxOutputTokens: null,
            thinkingLevel,
            cancellationToken);
    }

    public async Task<AnalysisResult> EditTableAsync(
        TableData currentTable,
        string editInstruction,
        string apiKey,
        string? modelName = null,
        CancellationToken cancellationToken = default,
        string? thinkingLevel = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return CreateFailure(AnalysisMode.TableAndChartExtractor, "Gemini API anahtarı bulunamadı. Ayarlar penceresinden API anahtarınızı kaydedin.");
        }

        if (string.IsNullOrWhiteSpace(editInstruction))
        {
            return CreateFailure(AnalysisMode.TableAndChartExtractor, "Lütfen tablo için bir düzenleme komutu yazın.");
        }

        var currentTableJson = JsonSerializer.Serialize(
            new { headers = currentTable.Headers, rows = currentTable.Rows },
            RelaxedJsonOptions);

        var prompt =
            $"Aşağıdaki mevcut tabloya şu düzenleme komutunu uygula:\n" +
            $"KOMUT: {editInstruction.Trim()}\n\n" +
            $"MEVCUT TABLO (JSON):\n{currentTableJson}";

        var conversation = new List<ConversationTurn>
        {
            new("user", prompt)
        };

        return await SendWithFallbackAsync(
            conversation,
            AnalysisMode.TableAndChartExtractor,
            apiKey,
            modelName,
            useStructuredTable: true,
            maxOutputTokens: null,
            ResolveEffectiveThinkingLevel(AnalysisMode.TableAndChartExtractor, thinkingLevel),
            cancellationToken,
            systemInstructionOverride: PromptTemplates.TableEditSystemInstruction);
    }

    public async Task<(bool Success, string Message, long ElapsedMs)> TestConnectionAsync(
        string apiKey,
        string? modelName = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return (false, "API anahtarı boş.", 0);

        var conversation = new List<ConversationTurn>
        {
            new("user", "Yalnızca 'OK' yaz.")
        };

        var result = await SendWithFallbackAsync(
            conversation,
            AnalysisMode.FreeformQA,
            apiKey,
            modelName,
            useStructuredTable: false,
            maxOutputTokens: 16,
            thinkingLevel: null,
            cancellationToken);

        return result.Success
            ? (true, $"Bağlantı başarılı ({result.UsedModel ?? modelName ?? DefaultModel} · {result.ElapsedMs} ms).", result.ElapsedMs)
            : (false, result.ErrorMessage ?? "Bilinmeyen bağlantı hatası.", result.ElapsedMs);
    }

    public async Task<(bool Success, string Transcript, string? ErrorMessage)> TranscribeAudioAsync(
        byte[] wavBytes,
        string apiKey,
        string? modelName = null,
        CancellationToken cancellationToken = default)
    {
        if (wavBytes is not { Length: > 44 })
            return (false, string.Empty, LocalizationService.T("VoiceTooShortOrSilent"));

        if (string.IsNullOrWhiteSpace(apiKey))
            return (false, string.Empty, LocalizationService.T("VoiceMissingApiKey"));

        var audioBase64 = Convert.ToBase64String(wavBytes);
        var modelChain = BuildModelChain(modelName);
        string? lastError = null;

        for (var i = 0; i < modelChain.Count; i++)
        {
            var currentModel = modelChain[i];
            var hasNextFallback = i < modelChain.Count - 1;
            var url = string.Format(EndpointTemplate, Uri.EscapeDataString(currentModel));

            using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            attemptCts.CancelAfter(PerAttemptTimeout);
            var attemptToken = attemptCts.Token;

            try
            {
                var payload = new JsonObject
                {
                    ["contents"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["role"] = "user",
                            ["parts"] = new JsonArray
                            {
                                new JsonObject
                                {
                                    ["text"] = "Transcribe the spoken audio faithfully in its original language (Turkish or English). Return ONLY the spoken text with clean punctuation, no quotes or extra explanation."
                                },
                                new JsonObject
                                {
                                    ["inlineData"] = new JsonObject
                                    {
                                        ["mimeType"] = "audio/wav",
                                        ["data"] = audioBase64
                                    }
                                }
                            }
                        }
                    },
                    ["generationConfig"] = new JsonObject
                    {
                        ["temperature"] = 0.0,
                        ["maxOutputTokens"] = 512
                    }
                };

                using var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json")
                };
                request.Headers.Add("x-goog-api-key", apiKey.Trim());

                using var response = await _httpClient.SendAsync(request, attemptToken);
                var body = await response.Content.ReadAsStringAsync(attemptToken);

                if (response.IsSuccessStatusCode)
                {
                    var text = ExtractCandidateText(body);
                    if (string.IsNullOrWhiteSpace(text))
                        return (false, string.Empty, LocalizationService.T("VoiceTooShortOrSilent"));

                    return (true, text.Trim(), null);
                }

                if (response.StatusCode == HttpStatusCode.BadRequest && IsAudioModalityUnsupportedError(body))
                {
                    return (false, string.Empty, string.Format(LocalizationService.T("VoiceModelUnsupported"), currentModel));
                }

                lastError = MapHttpError(response.StatusCode, body, currentModel);

                var shouldTryFallback = response.StatusCode is HttpStatusCode.ServiceUnavailable
                    or HttpStatusCode.TooManyRequests
                    or HttpStatusCode.NotFound;
                if (!hasNextFallback || !shouldTryFallback)
                    return (false, string.Empty, lastError);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return (false, string.Empty, LocalizationService.T("VoiceCancelled"));
            }
            catch (OperationCanceledException)
            {
                lastError = LocalizationService.T("VoiceTranscribeTimeout");
                if (!hasNextFallback)
                    return (false, string.Empty, lastError);
            }
            catch (HttpRequestException ex)
            {
                return (false, string.Empty, $"{LocalizationService.T("VoiceTranscribeFailed")} ({ex.Message})");
            }
            catch (Exception ex)
            {
                return (false, string.Empty, $"{LocalizationService.T("VoiceTranscribeFailed")} ({ex.Message})");
            }
        }

        return (false, string.Empty, lastError ?? LocalizationService.T("VoiceTranscribeFailed"));
    }

    private static bool IsAudioModalityUnsupportedError(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
            return false;

        var lower = responseBody.ToLowerInvariant();
        return lower.Contains("audio", StringComparison.Ordinal) ||
               lower.Contains("mime", StringComparison.Ordinal) ||
               lower.Contains("modality", StringComparison.Ordinal) ||
               lower.Contains("unsupported", StringComparison.Ordinal) ||
               lower.Contains("not supported", StringComparison.Ordinal);
    }

    public async Task<(bool Success, List<string> Models, string Message)> ListAvailableModelsAsync(
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return (false, [], LocalizationService.IsEnglish
                ? "Enter a valid Gemini API key before refreshing models."
                : "Modelleri yenilemeden önce geçerli bir Gemini API anahtarı girin.");
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, ModelsListEndpoint);
            request.Headers.Add("x-goog-api-key", apiKey.Trim());

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return (false, [], MapHttpError(response.StatusCode, body, "models"));

            var discovered = new List<string>();
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("models", out var modelsElem) && modelsElem.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in modelsElem.EnumerateArray())
                {
                    if (!item.TryGetProperty("name", out var nameElem) || nameElem.ValueKind != JsonValueKind.String)
                        continue;

                    var rawName = nameElem.GetString() ?? string.Empty;
                    var cleanName = rawName.StartsWith("models/", StringComparison.OrdinalIgnoreCase)
                        ? rawName[7..]
                        : rawName;

                    if (!cleanName.StartsWith("gemini-", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (cleanName.Contains("embedding", StringComparison.OrdinalIgnoreCase) ||
                        cleanName.Contains("tts", StringComparison.OrdinalIgnoreCase) ||
                        cleanName.Contains("imagen", StringComparison.OrdinalIgnoreCase) ||
                        cleanName.Contains("aqa", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var supportsGenerate = false;
                    if (item.TryGetProperty("supportedGenerationMethods", out var methodsElem) &&
                        methodsElem.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var m in methodsElem.EnumerateArray())
                        {
                            if (m.ValueKind == JsonValueKind.String &&
                                string.Equals(m.GetString(), "generateContent", StringComparison.OrdinalIgnoreCase))
                            {
                                supportsGenerate = true;
                                break;
                            }
                        }
                    }

                    if (supportsGenerate && !discovered.Contains(cleanName, StringComparer.OrdinalIgnoreCase))
                        discovered.Add(cleanName);
                }
            }

            if (discovered.Count == 0)
            {
                return (false, [], LocalizationService.IsEnglish
                    ? "No generateContent-compatible Gemini models were returned."
                    : "generateContent destekleyen güncel Gemini modeli bulunamadı.");
            }

            // Order recommended active models first, then remaining models descending by name
            var ordered = discovered
                .OrderBy(m =>
                {
                    var idx = Array.FindIndex(RecommendedModels, r => r.Equals(m, StringComparison.OrdinalIgnoreCase));
                    return idx >= 0 ? idx : 1000;
                })
                .ThenByDescending(m => m, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var msg = LocalizationService.IsEnglish
                ? $"{ordered.Count} active Gemini models loaded from API."
                : $"API üzerinden {ordered.Count} güncel Gemini modeli yüklendi.";
            return (true, ordered, msg);
        }
        catch (OperationCanceledException)
        {
            return (false, [], LocalizationService.IsEnglish ? "Model refresh cancelled." : "Model yenileme iptal edildi.");
        }
        catch (Exception ex)
        {
            return (false, [], LocalizationService.IsEnglish
                ? $"Could not fetch models: {ex.Message}"
                : $"Modeller alınamadı: {ex.Message}");
        }
    }

    private async Task<AnalysisResult> SendWithFallbackAsync(
        List<ConversationTurn> conversation,
        AnalysisMode mode,
        string apiKey,
        string? requestedModel,
        bool useStructuredTable,
        int? maxOutputTokens,
        string? thinkingLevel,
        CancellationToken cancellationToken,
        string? systemInstructionOverride = null)
    {
        var modelChain = BuildModelChain(requestedModel);
        AnalysisResult? lastFailure = null;
        var totalSw = Stopwatch.StartNew();

        for (var i = 0; i < modelChain.Count; i++)
        {
            var currentModel = modelChain[i];
            var hasNextFallback = i < modelChain.Count - 1;

            var attempt = await SendSingleAttemptAsync(
                conversation,
                mode,
                apiKey,
                currentModel,
                useStructuredTable,
                maxOutputTokens,
                thinkingLevel,
                cancellationToken,
                systemInstructionOverride);

            // Auto-retry same model without thinkingConfig if model rejects thinkingLevel with HTTP 400
            if (!attempt.Success &&
                attempt.HttpStatusCode == (int)HttpStatusCode.BadRequest &&
                NormalizeThinkingLevel(thinkingLevel) is not null &&
                !cancellationToken.IsCancellationRequested)
            {
                attempt = await SendSingleAttemptAsync(
                    conversation,
                    mode,
                    apiKey,
                    currentModel,
                    useStructuredTable,
                    maxOutputTokens,
                    thinkingLevel: "NONE",
                    cancellationToken,
                    systemInstructionOverride);
            }

            if (attempt.Success)
            {
                totalSw.Stop();
                return attempt with
                {
                    UsedModel = currentModel,
                    ElapsedMs = totalSw.ElapsedMilliseconds
                };
            }

            lastFailure = attempt;

            // User explicitly cancelled: stop immediately without fallback
            if (cancellationToken.IsCancellationRequested)
                return attempt;

            if (!hasNextFallback || !ShouldFallback(attempt))
                return attempt;
        }

        return lastFailure ?? CreateFailure(mode, "Gemini API isteği tamamlanamadı.");
    }

    private static bool IsTransientRetryable(AnalysisResult result)
    {
        if (result.Success)
            return false;
        if (result.HttpStatusCode is 429 or 503 or 408)
            return true;
        // Transient network / socket failure (no HTTP status code)
        return result.HttpStatusCode is null;
    }

    private static TimeSpan? ExtractRetryAfterHint(HttpResponseMessage response)
    {
        var ra = response.Headers.RetryAfter;
        if (ra is null)
            return null;

        TimeSpan? raw = ra.Delta;
        if (!raw.HasValue && ra.Date.HasValue)
            raw = ra.Date.Value - DateTimeOffset.UtcNow;

        if (!raw.HasValue || raw.Value <= TimeSpan.Zero)
            return null;

        var clampedMs = Math.Clamp(raw.Value.TotalMilliseconds, 500.0, 7000.0);
        return TimeSpan.FromMilliseconds(clampedMs);
    }

    private async Task<AnalysisResult> SendStreamingWithFallbackAsync(
        List<ConversationTurn> conversation,
        AnalysisMode mode,
        string apiKey,
        string? requestedModel,
        bool useStructuredTable,
        string? thinkingLevel,
        Action<string>? onChunk,
        Action<string>? onRetryStatus,
        CancellationToken cancellationToken)
    {
        const int maxTransientRetries = 2;
        var modelChain = BuildModelChain(requestedModel);
        AnalysisResult? lastFailure = null;
        var totalSw = Stopwatch.StartNew();

        for (var i = 0; i < modelChain.Count; i++)
        {
            var currentModel = modelChain[i];
            var hasNextFallback = i < modelChain.Count - 1;

            AnalysisResult attempt = null!;
            var emittedAnyChunk = false;

            for (var retryIdx = 0; retryIdx <= maxTransientRetries; retryIdx++)
            {
                TimeSpan? retryAfterHint;
                (attempt, emittedAnyChunk, retryAfterHint) = await SendSingleStreamingAttemptAsync(
                    conversation,
                    mode,
                    apiKey,
                    currentModel,
                    useStructuredTable,
                    thinkingLevel,
                    onChunk,
                    cancellationToken);

                // Auto-retry same model without thinkingConfig if model rejects thinkingLevel with HTTP 400 before streaming
                if (!attempt.Success &&
                    !emittedAnyChunk &&
                    attempt.HttpStatusCode == (int)HttpStatusCode.BadRequest &&
                    NormalizeThinkingLevel(thinkingLevel) is not null &&
                    !cancellationToken.IsCancellationRequested)
                {
                    (attempt, emittedAnyChunk, retryAfterHint) = await SendSingleStreamingAttemptAsync(
                        conversation,
                        mode,
                        apiKey,
                        currentModel,
                        useStructuredTable,
                        thinkingLevel: "NONE",
                        onChunk,
                        cancellationToken);
                }

                if (attempt.Success || emittedAnyChunk || cancellationToken.IsCancellationRequested)
                    break;

                if (retryIdx < maxTransientRetries && IsTransientRetryable(attempt))
                {
                    var delay = retryAfterHint ?? TimeSpan.FromMilliseconds(retryIdx == 0 ? 800 : 2000);
                    var delaySec = Math.Max(1, (int)Math.Ceiling(delay.TotalSeconds));
                    onRetryStatus?.Invoke(string.Format(
                        LocalizationService.T("RetryWaitingStatus"),
                        retryIdx + 1,
                        maxTransientRetries,
                        delaySec));

                    try
                    {
                        await Task.Delay(delay, cancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        return CreateFailure(mode, "Analiz işlemi kullanıcı tarafından iptal edildi.", elapsedMs: totalSw.ElapsedMilliseconds, usedModel: currentModel);
                    }
                    continue;
                }

                break;
            }

            if (attempt.Success)
            {
                totalSw.Stop();
                return attempt with
                {
                    UsedModel = currentModel,
                    ElapsedMs = totalSw.ElapsedMilliseconds
                };
            }

            lastFailure = attempt;

            if (cancellationToken.IsCancellationRequested || emittedAnyChunk)
                return attempt;

            if (!hasNextFallback || !ShouldFallback(attempt))
                return attempt;
        }

        return lastFailure ?? CreateFailure(mode, "Gemini API akış isteği tamamlanamadı.");
    }

    private async Task<(AnalysisResult Result, bool EmittedAnyChunk, TimeSpan? RetryAfterHint)> SendSingleStreamingAttemptAsync(
        List<ConversationTurn> conversation,
        AnalysisMode mode,
        string apiKey,
        string model,
        bool useStructuredTable,
        string? thinkingLevel,
        Action<string>? onChunk,
        CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        var url = string.Format(StreamEndpointTemplate, Uri.EscapeDataString(model));
        var fullText = new StringBuilder();
        var emittedAny = false;
        string? lastFinishReason = null;
        var streamEndedNormally = false;

        using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attemptCts.CancelAfter(PerAttemptTimeout);
        var attemptToken = attemptCts.Token;

        try
        {
            var payload = BuildRequestPayload(conversation, mode, useStructuredTable: useStructuredTable, maxOutputTokens: null, systemInstructionOverride: null, thinkingLevel: thinkingLevel);
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json")
            };
            request.Headers.Add("x-goog-api-key", apiKey.Trim());
            request.Headers.Accept.ParseAdd("text/event-stream");
            request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, attemptToken);
            if (!response.IsSuccessStatusCode)
            {
                var retryHint = (int)response.StatusCode is 429 or 503 ? ExtractRetryAfterHint(response) : null;
                var errorBody = await response.Content.ReadAsStringAsync(attemptToken);
                sw.Stop();
                return (CreateFailure(mode, MapHttpError(response.StatusCode, errorBody, model), (int)response.StatusCode, sw.ElapsedMilliseconds, model), false, retryHint);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(attemptToken);
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096);

            var eventDataBuilder = new StringBuilder();

            void ProcessEventBuffer()
            {
                if (eventDataBuilder.Length == 0)
                    return;

                var dataJson = eventDataBuilder.ToString().Trim();
                eventDataBuilder.Clear();

                if (string.IsNullOrEmpty(dataJson) || dataJson.Equals("[DONE]", StringComparison.OrdinalIgnoreCase))
                    return;

                try
                {
                    var (delta, finishReason) = ExtractCandidateChunk(dataJson);
                    if (!string.IsNullOrEmpty(finishReason))
                        lastFinishReason = finishReason;

                    if (!string.IsNullOrEmpty(delta))
                    {
                        fullText.Append(delta);
                        emittedAny = true;
                        onChunk?.Invoke(delta);
                    }
                }
                catch (JsonException)
                {
                    // Skip malformed/keep-alive non-JSON SSE frames without aborting the stream
                }
            }

            while (true)
            {
                var line = await reader.ReadLineAsync(attemptToken);
                if (line is null)
                {
                    // Flush any final buffered SSE event at stream EOF
                    ProcessEventBuffer();
                    streamEndedNormally = true;
                    break;
                }

                if (line.Length == 0)
                {
                    // Blank line terminates an SSE event per spec
                    ProcessEventBuffer();
                    continue;
                }

                if (line.StartsWith(':'))
                    continue; // SSE comment / keep-alive

                if (line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    var piece = line[5..];
                    if (piece.StartsWith(' '))
                        piece = piece[1..];

                    if (piece.Trim().Equals("[DONE]", StringComparison.OrdinalIgnoreCase))
                    {
                        ProcessEventBuffer();
                        streamEndedNormally = true;
                        break;
                    }

                    if (eventDataBuilder.Length > 0)
                        eventDataBuilder.Append('\n');
                    eventDataBuilder.Append(piece);
                }
            }

            sw.Stop();
            var finalOutput = fullText.ToString().Trim();
            if (string.IsNullOrWhiteSpace(finalOutput))
            {
                return (CreateFailure(
                    mode,
                    "Gemini API geçerli bir metin yanıtı döndürmedi (içerik güvenlik filtresine takılmış veya boş olabilir).",
                    (int)response.StatusCode,
                    sw.ElapsedMilliseconds,
                    model), emittedAny, null);
            }

            var isComplete = streamEndedNormally &&
                             !cancellationToken.IsCancellationRequested &&
                             !string.Equals(lastFinishReason, "MAX_TOKENS", StringComparison.OrdinalIgnoreCase);

            var updatedConversation = new List<ConversationTurn>(conversation)
            {
                new("model", finalOutput)
            };

            return (new AnalysisResult
            {
                Success = true,
                Mode = mode,
                ResponseText = finalOutput,
                RawJsonTable = useStructuredTable ? finalOutput : null,
                HttpStatusCode = (int)response.StatusCode,
                ElapsedMs = sw.ElapsedMilliseconds,
                UsedModel = model,
                IsStreamComplete = isComplete,
                FinishReason = lastFinishReason,
                Conversation = updatedConversation
            }, emittedAny, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            var partial = fullText.ToString().Trim();
            if (partial.Length > 0 && !useStructuredTable)
            {
                var partialConversation = new List<ConversationTurn>(conversation)
                {
                    new("model", partial)
                };
                return (new AnalysisResult
                {
                    Success = true,
                    Mode = mode,
                    ResponseText = partial,
                    ElapsedMs = sw.ElapsedMilliseconds,
                    UsedModel = model,
                    WasCancelledPartial = true,
                    IsStreamComplete = false,
                    FinishReason = "CANCELLED",
                    Conversation = partialConversation
                }, true, null);
            }

            return (CreateFailure(mode, "Analiz işlemi kullanıcı tarafından iptal edildi.", elapsedMs: sw.ElapsedMilliseconds, usedModel: model), false, null);
        }
        catch (IOException ex) when (emittedAny && fullText.Length > 0 && !useStructuredTable)
        {
            sw.Stop();
            var partial = fullText.ToString().Trim();
            var partialConversation = new List<ConversationTurn>(conversation)
            {
                new("model", partial)
            };
            return (new AnalysisResult
            {
                Success = true,
                Mode = mode,
                ResponseText = partial,
                ElapsedMs = sw.ElapsedMilliseconds,
                UsedModel = model,
                WasCancelledPartial = true,
                IsStreamComplete = false,
                FinishReason = "STREAM_INTERRUPTED",
                ErrorMessage = ex.Message,
                Conversation = partialConversation
            }, true, null);
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            return (CreateFailure(
                mode,
                $"İstek zaman aşımına uğradı ({(int)PerAttemptTimeout.TotalSeconds} sn · {model}). İnternet bağlantınızı kontrol edip tekrar deneyin.",
                (int)HttpStatusCode.RequestTimeout,
                sw.ElapsedMilliseconds,
                model), emittedAny, null);
        }
        catch (HttpRequestException ex)
        {
            sw.Stop();
            return (CreateFailure(mode, $"Ağ bağlantısı kurulamadı. İnternet erişiminizi kontrol edin. ({ex.Message})", elapsedMs: sw.ElapsedMilliseconds, usedModel: model), emittedAny, null);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return (CreateFailure(mode, $"Beklenmeyen API iletişim hatası: {ex.Message}", elapsedMs: sw.ElapsedMilliseconds, usedModel: model), emittedAny, null);
        }
    }

    private static List<string> BuildModelChain(string? requestedModel)
    {
        var primary = string.IsNullOrWhiteSpace(requestedModel) ? DefaultModel : requestedModel.Trim();
        var chain = new List<string> { primary };
        foreach (var fallback in FallbackModels)
        {
            if (!chain.Any(m => m.Equals(fallback, StringComparison.OrdinalIgnoreCase)))
                chain.Add(fallback);
        }
        return chain;
    }

    private static bool ShouldFallback(AnalysisResult attempt)
    {
        if (attempt.HttpStatusCode is (int)HttpStatusCode.ServiceUnavailable
            or (int)HttpStatusCode.TooManyRequests
            or (int)HttpStatusCode.NotFound)
            return true;

        // Timeout (represented internally with HttpStatusCode == 408)
        if (attempt.HttpStatusCode == (int)HttpStatusCode.RequestTimeout)
            return true;

        return false;
    }

    internal static string? NormalizeThinkingLevel(string? thinkingLevel)
    {
        if (string.IsNullOrWhiteSpace(thinkingLevel))
            return null;

        var trimmed = thinkingLevel.Trim();
        if (trimmed.Equals("Auto", StringComparison.OrdinalIgnoreCase))
            return null;

        return trimmed.ToUpperInvariant() switch
        {
            "MINIMAL" => "MINIMAL",
            "LOW" => "LOW",
            "MEDIUM" => "MEDIUM",
            "HIGH" => "HIGH",
            _ => null
        };
    }

    internal static string? ResolveEffectiveThinkingLevel(AnalysisMode mode, string? requestedThinkingLevel)
    {
        var normalized = NormalizeThinkingLevel(requestedThinkingLevel);
        if (mode == AnalysisMode.TableAndChartExtractor)
            return string.Equals(normalized, "HIGH", StringComparison.OrdinalIgnoreCase) ? "HIGH" : "MINIMAL";
        return normalized;
    }

    private async Task<AnalysisResult> SendSingleAttemptAsync(
        List<ConversationTurn> conversation,
        AnalysisMode mode,
        string apiKey,
        string model,
        bool useStructuredTable,
        int? maxOutputTokens,
        string? thinkingLevel,
        CancellationToken cancellationToken,
        string? systemInstructionOverride = null)
    {
        var sw = Stopwatch.StartNew();
        var url = string.Format(EndpointTemplate, Uri.EscapeDataString(model));

        using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attemptCts.CancelAfter(PerAttemptTimeout);
        var attemptToken = attemptCts.Token;

        try
        {
            var payload = BuildRequestPayload(conversation, mode, useStructuredTable, maxOutputTokens, systemInstructionOverride, thinkingLevel);
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json")
            };
            request.Headers.Add("x-goog-api-key", apiKey.Trim());

            using var response = await _httpClient.SendAsync(request, attemptToken);
            var responseBody = await response.Content.ReadAsStringAsync(attemptToken);
            sw.Stop();

            if (!response.IsSuccessStatusCode)
            {
                return CreateFailure(
                    mode,
                    MapHttpError(response.StatusCode, responseBody, model),
                    (int)response.StatusCode,
                    sw.ElapsedMilliseconds,
                    model);
            }

            var extractedText = ExtractCandidateText(responseBody);
            if (string.IsNullOrWhiteSpace(extractedText))
            {
                return CreateFailure(
                    mode,
                    "Gemini API geçerli bir metin yanıtı döndürmedi (içerik güvenlik filtresine takılmış veya boş olabilir).",
                    (int)response.StatusCode,
                    sw.ElapsedMilliseconds,
                    model);
            }

            var updatedConversation = new List<ConversationTurn>(conversation)
            {
                new("model", extractedText)
            };

            return new AnalysisResult
            {
                Success = true,
                Mode = mode,
                ResponseText = extractedText,
                RawJsonTable = useStructuredTable ? extractedText : null,
                HttpStatusCode = (int)response.StatusCode,
                ElapsedMs = sw.ElapsedMilliseconds,
                UsedModel = model,
                Conversation = updatedConversation
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            return CreateFailure(mode, "Analiz işlemi kullanıcı tarafından iptal edildi.", elapsedMs: sw.ElapsedMilliseconds, usedModel: model);
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            return CreateFailure(
                mode,
                $"İstek zaman aşımına uğradı ({(int)PerAttemptTimeout.TotalSeconds} sn · {model}). İnternet bağlantınızı kontrol edip tekrar deneyin.",
                (int)HttpStatusCode.RequestTimeout,
                sw.ElapsedMilliseconds,
                model);
        }
        catch (HttpRequestException ex)
        {
            sw.Stop();
            return CreateFailure(mode, $"Ağ bağlantısı kurulamadı. İnternet erişiminizi kontrol edin. ({ex.Message})", elapsedMs: sw.ElapsedMilliseconds, usedModel: model);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return CreateFailure(mode, $"Beklenmeyen API iletişim hatası: {ex.Message}", elapsedMs: sw.ElapsedMilliseconds, usedModel: model);
        }
    }

    private const int DefaultMaxOutputTokens = 8192;

    internal static JsonObject BuildRequestPayload(
        IReadOnlyList<ConversationTurn> conversation,
        AnalysisMode mode,
        bool useStructuredTable,
        int? maxOutputTokens = null,
        string? systemInstructionOverride = null,
        string? thinkingLevel = null)
    {
        var systemInstructionText = !string.IsNullOrWhiteSpace(systemInstructionOverride)
            ? systemInstructionOverride
            : (useStructuredTable || conversation.Count == 1
                ? PromptTemplates.GetSystemInstruction(mode)
                : PromptTemplates.GetSystemInstruction(AnalysisMode.FreeformQA));

        var contents = new JsonArray();
        foreach (var turn in conversation)
        {
            var parts = new JsonArray();
            if (!string.IsNullOrEmpty(turn.Text))
            {
                parts.Add(new JsonObject { ["text"] = turn.Text });
            }

            var hasExtras = turn.AdditionalInlineImages is { Count: > 0 };

            if (!string.IsNullOrEmpty(turn.InlineImageBase64))
            {
                if (hasExtras)
                    parts.Add(new JsonObject { ["text"] = "[Görsel 1]" });

                parts.Add(new JsonObject
                {
                    ["inlineData"] = new JsonObject
                    {
                        ["mimeType"] = turn.InlineImageMimeType ?? "image/jpeg",
                        ["data"] = turn.InlineImageBase64
                    }
                });
            }

            if (hasExtras)
            {
                var imageNo = 2;
                foreach (var extra in turn.AdditionalInlineImages!)
                {
                    if (string.IsNullOrEmpty(extra.Base64))
                        continue;

                    parts.Add(new JsonObject { ["text"] = $"[Görsel {imageNo++}]" });
                    parts.Add(new JsonObject
                    {
                        ["inlineData"] = new JsonObject
                        {
                            ["mimeType"] = extra.MimeType,
                            ["data"] = extra.Base64
                        }
                    });
                }
            }

            contents.Add(new JsonObject
            {
                ["role"] = turn.Role,
                ["parts"] = parts
            });
        }

        var generationConfig = new JsonObject
        {
            ["temperature"] = 0.2
        };

        generationConfig["maxOutputTokens"] = maxOutputTokens is > 0 ? maxOutputTokens.Value : DefaultMaxOutputTokens;

        if (useStructuredTable)
        {
            generationConfig["responseMimeType"] = "application/json";
            generationConfig["responseSchema"] = PromptTemplates.BuildTableResponseSchema();
        }

        var normalizedThinking = mode == AnalysisMode.TableAndChartExtractor && !string.Equals(thinkingLevel, "NONE", StringComparison.Ordinal)
            ? "MINIMAL"
            : NormalizeThinkingLevel(thinkingLevel);
        if (normalizedThinking is not null)
        {
            generationConfig["thinkingConfig"] = new JsonObject
            {
                ["thinkingLevel"] = normalizedThinking
            };
        }

        return new JsonObject
        {
            ["systemInstruction"] = new JsonObject
            {
                ["parts"] = new JsonArray
                {
                    new JsonObject { ["text"] = systemInstructionText }
                }
            },
            ["contents"] = contents,
            ["generationConfig"] = generationConfig
        };
    }

    internal static string? ExtractCandidateText(string responseJson)
    {
        var (raw, _) = ExtractCandidateChunk(responseJson);
        return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
    }

    internal static (string? Text, string? FinishReason) ExtractCandidateChunk(string responseJson)
    {
        using var doc = JsonDocument.Parse(responseJson);
        if (!doc.RootElement.TryGetProperty("candidates", out var candidates) ||
            candidates.ValueKind != JsonValueKind.Array ||
            candidates.GetArrayLength() == 0)
        {
            return (null, null);
        }

        var firstCandidate = candidates[0];
        string? finishReason = null;
        if (firstCandidate.TryGetProperty("finishReason", out var frElem) && frElem.ValueKind == JsonValueKind.String)
            finishReason = frElem.GetString();

        if (!firstCandidate.TryGetProperty("content", out var content) ||
            !content.TryGetProperty("parts", out var parts) ||
            parts.ValueKind != JsonValueKind.Array)
        {
            return (null, finishReason);
        }

        var sb = new StringBuilder();
        foreach (var part in parts.EnumerateArray())
        {
            if (part.TryGetProperty("thought", out var thoughtElem) && thoughtElem.ValueKind == JsonValueKind.True)
                continue;

            if (part.TryGetProperty("text", out var textElem) && textElem.ValueKind == JsonValueKind.String)
            {
                sb.Append(textElem.GetString());
            }
        }

        return (sb.Length > 0 ? sb.ToString() : null, finishReason);
    }

    private static string MapHttpError(HttpStatusCode statusCode, string responseBody, string model)
    {
        var apiDetail = TryExtractApiErrorMessage(responseBody);
        var suffix = string.IsNullOrWhiteSpace(apiDetail) ? string.Empty : $"\nDetay: {apiDetail}";

        return statusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                $"API anahtarı geçersiz veya yetkisiz (HTTP {(int)statusCode}). Lütfen API anahtarınızı kontrol edin.{suffix}",
            HttpStatusCode.TooManyRequests =>
                $"Gemini API hız veya kota sınırına ulaşıldı (HTTP 429 · {model}). Kısa bir süre bekleyip tekrar deneyin.{suffix}",
            HttpStatusCode.ServiceUnavailable =>
                $"Gemini sunucusu geçici olarak yoğun (HTTP 503 · {model}).{suffix}",
            HttpStatusCode.NotFound =>
                $"Belirtilen Gemini modeli ('{model}') bulunamadı (HTTP 404). Ayarlardan model adını kontrol edin.{suffix}",
            HttpStatusCode.BadRequest =>
                $"Geçersiz istek biçimi (HTTP 400). Görsel/metin boyutu veya şema sınırları aşılmış olabilir.{suffix}",
            >= HttpStatusCode.InternalServerError =>
                $"Google Gemini sunucularında geçici bir sorun oluştu (HTTP {(int)statusCode}). Lütfen biraz sonra tekrar deneyin.{suffix}",
            _ => $"Gemini API hatası (HTTP {(int)statusCode}).{suffix}"
        };
    }

    private static string? TryExtractApiErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var err) &&
                err.TryGetProperty("message", out var msg))
            {
                return msg.GetString();
            }
        }
        catch
        {
            // Ignore non-JSON error bodies
        }

        return body.Length > 200 ? body[..200] + "..." : body;
    }

    private static AnalysisResult CreateFailure(AnalysisMode mode, string message, int? statusCode = null, long elapsedMs = 0, string? usedModel = null) =>
        new()
        {
            Success = false,
            Mode = mode,
            ErrorMessage = message,
            HttpStatusCode = statusCode,
            ElapsedMs = elapsedMs,
            UsedModel = usedModel
        };

    public void Dispose()
    {
        if (_ownsHttpClient)
            _httpClient.Dispose();
    }
}
