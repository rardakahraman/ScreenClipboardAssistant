using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ScreenClipboardAssistant.Application.Interfaces;

namespace ScreenClipboardAssistant.Infrastructure.Services;

/// <summary>
/// Adapter calling the Gemini REST generateContent endpoint via <see cref="HttpClient"/>.
/// Fails gracefully with a controlled warning when unconfigured or when external calls fail.
/// </summary>
public sealed class GeminiAnalysisService : IGeminiAnalysisService
{
    private const string DefaultGeminiModel = "gemini-3.5-flash-lite";
    private const int DefaultTimeoutSeconds = 35;
    private const string EndpointTemplate = "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent";

    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<GeminiAnalysisService> _logger;

    public GeminiAnalysisService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<GeminiAnalysisService> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<GeminiAnalysisOutcome> AnalyzeAsync(
        GeminiAnalysisRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var apiKey = ResolveApiKey();
        if (!IsConfiguredApiKey(apiKey))
        {
            return new GeminiAnalysisOutcome(
                Succeeded: false,
                AnalysisText: null,
                Warning: "Gemini API key is not configured; capture saved without AI analysis.",
                UsedModel: null,
                ElapsedMs: 0);
        }

        var hasText = !string.IsNullOrWhiteSpace(request.RedactedText);
        var hasPrompt = !string.IsNullOrWhiteSpace(request.Prompt);
        var hasImage = request.ImageBytes is { Length: > 0 };

        if (!hasText && !hasPrompt && !hasImage)
        {
            return new GeminiAnalysisOutcome(
                Succeeded: false,
                AnalysisText: null,
                Warning: "No text, prompt, or image content was provided for AI analysis.",
                UsedModel: null,
                ElapsedMs: 0);
        }

        var configuredModel = _configuration["Gemini:DefaultModel"]?.Trim();
        var model = string.IsNullOrWhiteSpace(configuredModel) ? DefaultGeminiModel : configuredModel;

        var configuredTimeout = _configuration.GetValue<int?>("Gemini:TimeoutSeconds");
        var timeoutSeconds = configuredTimeout is > 0 ? Math.Clamp(configuredTimeout.Value, 5, 300) : DefaultTimeoutSeconds;

        var parts = BuildParts(request);
        var payload = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts
                }
            },
            generationConfig = new
            {
                temperature = 0.2
            }
        };

        var endpoint = string.Format(EndpointTemplate, Uri.EscapeDataString(model));
        var stopwatch = Stopwatch.StartNew();

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpRequest.Headers.Add("x-goog-api-key", apiKey);
        httpRequest.Content = JsonContent.Create(payload);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        try
        {
            using var response = await _httpClient.SendAsync(
                httpRequest,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                stopwatch.Stop();
                _logger.LogWarning(
                    "Gemini analysis failed with HTTP status {StatusCode} for model {Model}.",
                    (int)response.StatusCode,
                    model);

                return new GeminiAnalysisOutcome(
                    Succeeded: false,
                    AnalysisText: null,
                    Warning: $"Gemini API returned status {(int)response.StatusCode}; capture saved without AI analysis.",
                    UsedModel: model,
                    ElapsedMs: stopwatch.ElapsedMilliseconds);
            }

            await using var responseStream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            using var document = await JsonDocument.ParseAsync(responseStream, cancellationToken: timeoutCts.Token);
            stopwatch.Stop();

            var analysisText = ExtractCandidateText(document.RootElement);
            if (string.IsNullOrWhiteSpace(analysisText))
            {
                return new GeminiAnalysisOutcome(
                    Succeeded: false,
                    AnalysisText: null,
                    Warning: "Gemini API returned an empty response; capture saved without AI analysis.",
                    UsedModel: model,
                    ElapsedMs: stopwatch.ElapsedMilliseconds);
            }

            return new GeminiAnalysisOutcome(
                Succeeded: true,
                AnalysisText: analysisText,
                Warning: null,
                UsedModel: model,
                ElapsedMs: stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            stopwatch.Stop();
            _logger.LogWarning("Gemini analysis timed out after {TimeoutSeconds}s for model {Model}.", timeoutSeconds, model);

            return new GeminiAnalysisOutcome(
                Succeeded: false,
                AnalysisText: null,
                Warning: "Gemini API request timed out; capture saved without AI analysis.",
                UsedModel: model,
                ElapsedMs: stopwatch.ElapsedMilliseconds);
        }
        catch (HttpRequestException ex)
        {
            stopwatch.Stop();
            _logger.LogWarning(ex, "Network error while calling Gemini API for model {Model}.", model);

            return new GeminiAnalysisOutcome(
                Succeeded: false,
                AnalysisText: null,
                Warning: "Unable to reach Gemini API; capture saved without AI analysis.",
                UsedModel: model,
                ElapsedMs: stopwatch.ElapsedMilliseconds);
        }
        catch (JsonException ex)
        {
            stopwatch.Stop();
            _logger.LogWarning(ex, "Invalid JSON payload received from Gemini API for model {Model}.", model);

            return new GeminiAnalysisOutcome(
                Succeeded: false,
                AnalysisText: null,
                Warning: "Gemini API returned an unreadable response; capture saved without AI analysis.",
                UsedModel: model,
                ElapsedMs: stopwatch.ElapsedMilliseconds);
        }
        catch (IOException ex)
        {
            stopwatch.Stop();
            _logger.LogWarning(ex, "Stream I/O error while reading Gemini API response for model {Model}.", model);

            return new GeminiAnalysisOutcome(
                Succeeded: false,
                AnalysisText: null,
                Warning: "Gemini API response stream was interrupted; capture saved without AI analysis.",
                UsedModel: model,
                ElapsedMs: stopwatch.ElapsedMilliseconds);
        }
    }

    private string? ResolveApiKey()
    {
        var configured = _configuration["Gemini:ApiKey"];
        if (!string.IsNullOrWhiteSpace(configured))
            return configured.Trim();

        var envFallback = _configuration["GEMINI_API_KEY"];
        return string.IsNullOrWhiteSpace(envFallback) ? null : envFallback.Trim();
    }

    private static bool IsConfiguredApiKey(string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return false;

        return !apiKey.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase) &&
               !apiKey.StartsWith("CHANGE_ME", StringComparison.OrdinalIgnoreCase) &&
               !apiKey.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase);
    }

    private static List<object> BuildParts(GeminiAnalysisRequest request)
    {
        var parts = new List<object>();

        var combinedText = BuildCombinedPromptText(request.Prompt, request.RedactedText);
        if (!string.IsNullOrWhiteSpace(combinedText))
        {
            parts.Add(new { text = combinedText });
        }

        if (request.ImageBytes is { Length: > 0 })
        {
            var mimeType = string.IsNullOrWhiteSpace(request.ImageContentType)
                ? "image/png"
                : request.ImageContentType.Trim();

            parts.Add(new
            {
                inlineData = new
                {
                    mimeType,
                    data = Convert.ToBase64String(request.ImageBytes)
                }
            });
        }

        return parts;
    }

    private static string? BuildCombinedPromptText(string? prompt, string? redactedText)
    {
        var trimmedPrompt = prompt?.Trim();
        var trimmedText = redactedText?.Trim();

        if (trimmedPrompt is { Length: > 0 } validPrompt && trimmedText is { Length: > 0 } validText)
            return $"{validPrompt}\n\nCaptured content:\n{validText}";

        if (trimmedPrompt is { Length: > 0 } onlyPrompt)
            return onlyPrompt;

        if (trimmedText is { Length: > 0 } onlyText)
            return $"Analyze the following captured content:\n{onlyText}";

        return null;
    }

    private static string? ExtractCandidateText(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("candidates", out var candidates) ||
            candidates.ValueKind != JsonValueKind.Array ||
            candidates.GetArrayLength() == 0)
        {
            return null;
        }

        var firstCandidate = candidates[0];
        if (firstCandidate.ValueKind != JsonValueKind.Object ||
            !firstCandidate.TryGetProperty("content", out var content) ||
            content.ValueKind != JsonValueKind.Object ||
            !content.TryGetProperty("parts", out var parts) ||
            parts.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var builder = new StringBuilder();
        foreach (var part in parts.EnumerateArray())
        {
            if (part.ValueKind == JsonValueKind.Object &&
                part.TryGetProperty("text", out var textElement) &&
                textElement.ValueKind == JsonValueKind.String)
            {
                var segment = textElement.GetString();
                if (!string.IsNullOrEmpty(segment))
                {
                    builder.Append(segment);
                }
            }
        }

        return builder.Length == 0 ? null : builder.ToString().Trim();
    }
}
