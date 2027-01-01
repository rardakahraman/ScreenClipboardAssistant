using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Models;

namespace ScreenClipboardAssistant.Services;

public sealed record CloudUserProfileDto(
    string Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    DateTimeOffset CreatedAt);

public sealed record CloudAuthResponseDto(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    CloudUserProfileDto User);

public sealed record CloudCaptureSummaryDto(
    Guid Id,
    string Title,
    string SourceType,
    string? RedactedOcrTextPreview,
    bool HasAnalysis,
    int ImageCount,
    DateTimeOffset CreatedAt);

public sealed record CloudCaptureDetailDto(
    Guid Id,
    string Title,
    string SourceType,
    string? RedactedOcrText,
    string? PromptUsed,
    string? AnalysisResult,
    string? AnalysisWarning,
    int PrivacyFindingsCount,
    string? RedactionSummary,
    DateTimeOffset CreatedAt);

public sealed record CloudPromptTemplateDto(
    Guid Id,
    bool IsGlobal,
    string Title,
    string PromptText,
    DateTimeOffset CreatedAt);

public sealed record CloudPagedResultDto<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record CloudHealthStatusDto(
    string Status,
    string? Service,
    DateTimeOffset? Timestamp);

public sealed record CloudApiResult<T>(
    bool Success,
    T? Data,
    string? ErrorMessage,
    bool SessionExpired = false,
    int? StatusCode = null);

/// <summary>
/// Zero-NuGet built-in HttpClient service for optional v3 Cloud API synchronization.
/// Stores JWT access tokens encrypted via Windows DPAPI in SettingsStore.
/// </summary>
public sealed class CloudSyncService
{
    public const string DefaultBaseUrl = "https://screenclipboardassistant.onrender.com";

    private static readonly HttpClient SharedHttpClient = new()
    {
        // Allow enough headroom for cloud free-tier cold starts (~45-55s on Render).
        Timeout = TimeSpan.FromSeconds(65)
    };

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SettingsStore _settingsStore;

    public CloudSyncService(SettingsStore settingsStore)
    {
        ArgumentNullException.ThrowIfNull(settingsStore);
        _settingsStore = settingsStore;
    }

    public static string NormalizeBaseUrl(string? rawBaseUrl)
    {
        var candidate = string.IsNullOrWhiteSpace(rawBaseUrl) ? DefaultBaseUrl : rawBaseUrl.Trim();
        if (!candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            candidate = "https://" + candidate;
        }

        return candidate.TrimEnd('/');
    }

    public bool HasActiveSession(out string? email, out IReadOnlyList<string> roles)
    {
        var settings = _settingsStore.Load();
        var token = _settingsStore.GetCloudAccessToken();
        if (string.IsNullOrWhiteSpace(token))
        {
            email = null;
            roles = [];
            return false;
        }

        if (settings.CloudTokenExpiresAt.HasValue &&
            settings.CloudTokenExpiresAt.Value <= DateTimeOffset.UtcNow.AddSeconds(15))
        {
            _settingsStore.ClearCloudSession();
            email = null;
            roles = [];
            return false;
        }

        email = settings.CloudUserEmail;
        roles = settings.CloudUserRoles is { Count: > 0 } r ? r : ["User"];
        return true;
    }

    public async Task<CloudApiResult<CloudHealthStatusDto>> TestHealthAsync(
        string? baseUrl,
        CancellationToken cancellationToken = default)
    {
        if (!TryBuildUri(baseUrl, "/health", out var uri, out var uriError))
            return Fail<CloudHealthStatusDto>(uriError!);

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        return await SendAsync<CloudHealthStatusDto>(request, requiresAuth: false, cancellationToken);
    }

    public async Task<CloudApiResult<CloudAuthResponseDto>> LoginAsync(
        string? baseUrl,
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return Fail<CloudAuthResponseDto>(LocalizationService.T("CloudEmailPasswordRequired"));

        var normalizedBase = NormalizeBaseUrl(baseUrl);
        if (!TryBuildUri(normalizedBase, "/api/v1/auth/login", out var uri, out var uriError))
            return Fail<CloudAuthResponseDto>(uriError!);

        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = JsonContent.Create(new { email = email.Trim(), password }, options: JsonOptions)
        };

        var result = await SendAsync<CloudAuthResponseDto>(request, requiresAuth: false, cancellationToken);
        if (result.Success && result.Data is not null)
        {
            _settingsStore.SaveCloudSession(
                normalizedBase,
                result.Data.AccessToken,
                result.Data.ExpiresAt,
                result.Data.User.Email,
                result.Data.User.DisplayName,
                result.Data.User.Roles);
        }

        return result;
    }

    public async Task<CloudApiResult<CloudAuthResponseDto>> RegisterAsync(
        string? baseUrl,
        string email,
        string password,
        string displayName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return Fail<CloudAuthResponseDto>(LocalizationService.T("CloudEmailPasswordRequired"));

        var effectiveName = string.IsNullOrWhiteSpace(displayName)
            ? email.Trim().Split('@')[0]
            : displayName.Trim();

        if (effectiveName.Length < 2)
            effectiveName = "User";

        var normalizedBase = NormalizeBaseUrl(baseUrl);
        if (!TryBuildUri(normalizedBase, "/api/v1/auth/register", out var uri, out var uriError))
            return Fail<CloudAuthResponseDto>(uriError!);

        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = JsonContent.Create(
                new { email = email.Trim(), password, displayName = effectiveName },
                options: JsonOptions)
        };

        var result = await SendAsync<CloudAuthResponseDto>(request, requiresAuth: false, cancellationToken);
        if (result.Success && result.Data is not null)
        {
            _settingsStore.SaveCloudSession(
                normalizedBase,
                result.Data.AccessToken,
                result.Data.ExpiresAt,
                result.Data.User.Email,
                result.Data.User.DisplayName,
                result.Data.User.Roles);
        }

        return result;
    }

    public async Task<CloudApiResult<bool>> LogoutAsync(
        string? baseUrl,
        CancellationToken cancellationToken = default)
    {
        var token = _settingsStore.GetCloudAccessToken();
        if (!string.IsNullOrWhiteSpace(token) && TryBuildUri(baseUrl, "/api/v1/auth/logout", out var uri, out _))
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, uri);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                using var response = await SharedHttpClient.SendAsync(request, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                _settingsStore.ClearCloudSession();
                throw;
            }
            catch (HttpRequestException)
            {
                // Always clear local session even if remote server is unreachable.
            }
        }

        _settingsStore.ClearCloudSession();
        return new CloudApiResult<bool>(true, true, null);
    }

    public async Task<CloudApiResult<CloudUserProfileDto>> GetCurrentUserAsync(
        string? baseUrl,
        CancellationToken cancellationToken = default)
    {
        if (!TryBuildUri(baseUrl, "/api/v1/auth/me", out var uri, out var uriError))
            return Fail<CloudUserProfileDto>(uriError!);

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        var result = await SendAsync<CloudUserProfileDto>(request, requiresAuth: true, cancellationToken);
        if (result.Success && result.Data is not null)
        {
            var settings = _settingsStore.Load();
            settings.CloudUserEmail = result.Data.Email;
            settings.CloudUserDisplayName = result.Data.DisplayName;
            settings.CloudUserRoles = result.Data.Roles.ToList();
            _settingsStore.Save(settings);
        }

        return result;
    }

    public async Task<CloudApiResult<CloudCaptureDetailDto>> PushHistoryEntryAsync(
        string? baseUrl,
        HistoryEntry entry,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (!TryBuildUri(baseUrl, "/api/v1/captures", out var uri, out var uriError))
            return Fail<CloudCaptureDetailDto>(uriError!);

        var title = BuildSafeTitle(entry);
        var ocrText = BuildSafeOcrPayload(entry);
        var promptUsed = string.IsNullOrWhiteSpace(entry.CustomPrompt)
            ? entry.Mode.ToString()
            : Truncate(entry.CustomPrompt.Trim(), 3900);

        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = JsonContent.Create(new
            {
                title,
                sourceType = MapSourceType(entry.SourceLabel),
                ocrText,
                promptUsed,
                runGeminiAnalysis = false
            }, options: JsonOptions)
        };

        return await SendAsync<CloudCaptureDetailDto>(request, requiresAuth: true, cancellationToken);
    }

    public async Task<CloudApiResult<CloudPagedResultDto<CloudCaptureSummaryDto>>> GetCapturesAsync(
        string? baseUrl,
        int page = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (!TryBuildUri(baseUrl, $"/api/v1/captures?page={Math.Max(1, page)}&pageSize={Math.Clamp(pageSize, 1, 50)}", out var uri, out var uriError))
            return Fail<CloudPagedResultDto<CloudCaptureSummaryDto>>(uriError!);

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        return await SendAsync<CloudPagedResultDto<CloudCaptureSummaryDto>>(request, requiresAuth: true, cancellationToken);
    }

    public async Task<CloudApiResult<CloudPagedResultDto<CloudPromptTemplateDto>>> GetPromptTemplatesAsync(
        string? baseUrl,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!TryBuildUri(baseUrl, $"/api/v1/prompt-templates?page={Math.Max(1, page)}&pageSize={Math.Clamp(pageSize, 1, 50)}", out var uri, out var uriError))
            return Fail<CloudPagedResultDto<CloudPromptTemplateDto>>(uriError!);

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        return await SendAsync<CloudPagedResultDto<CloudPromptTemplateDto>>(request, requiresAuth: true, cancellationToken);
    }

    private async Task<CloudApiResult<T>> SendAsync<T>(
        HttpRequestMessage request,
        bool requiresAuth,
        CancellationToken cancellationToken)
    {
        if (requiresAuth)
        {
            var token = _settingsStore.GetCloudAccessToken();
            if (string.IsNullOrWhiteSpace(token))
            {
                return new CloudApiResult<T>(
                    false,
                    default,
                    LocalizationService.T("CloudSignInRequired"),
                    SessionExpired: true,
                    StatusCode: (int)HttpStatusCode.Unauthorized);
            }

            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await SharedHttpClient.SendAsync(request, cancellationToken);
            var statusCode = (int)response.StatusCode;

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                if (requiresAuth)
                {
                    _settingsStore.ClearCloudSession();
                    return new CloudApiResult<T>(
                        false,
                        default,
                        LocalizationService.T("CloudSessionExpired"),
                        SessionExpired: true,
                        StatusCode: statusCode);
                }

                var authErr = await ExtractErrorMessageAsync(response, cancellationToken);
                return new CloudApiResult<T>(false, default, authErr, StatusCode: statusCode);
            }

            if (!response.IsSuccessStatusCode)
            {
                var errorMessage = await ExtractErrorMessageAsync(response, cancellationToken);
                return new CloudApiResult<T>(false, default, errorMessage, StatusCode: statusCode);
            }

            if (response.StatusCode == HttpStatusCode.NoContent)
                return new CloudApiResult<T>(true, default, null, StatusCode: statusCode);

            var data = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
            return new CloudApiResult<T>(true, data, null, StatusCode: statusCode);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Fail<T>(LocalizationService.T("CloudTimeoutError"));
        }
        catch (HttpRequestException)
        {
            return Fail<T>(LocalizationService.T("CloudUnreachableError"));
        }
        catch (JsonException)
        {
            return Fail<T>(LocalizationService.T("CloudInvalidResponseError"));
        }
    }

    private static async Task<string> ExtractErrorMessageAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(body))
            {
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;

                if (root.TryGetProperty("errors", out var errorsElement) && errorsElement.ValueKind == JsonValueKind.Object)
                {
                    var messages = new List<string>();
                    foreach (var prop in errorsElement.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in prop.Value.EnumerateArray())
                            {
                                var msg = item.GetString();
                                if (!string.IsNullOrWhiteSpace(msg))
                                    messages.Add(msg);
                            }
                        }
                    }

                    if (messages.Count > 0)
                        return string.Join(" ", messages);
                }

                if (root.TryGetProperty("detail", out var detail) && !string.IsNullOrWhiteSpace(detail.GetString()))
                    return detail.GetString()!;

                if (root.TryGetProperty("title", out var title) && !string.IsNullOrWhiteSpace(title.GetString()))
                    return title.GetString()!;
            }
        }
        catch (JsonException)
        {
            // Fall back to HTTP status description.
        }

        return $"HTTP {(int)response.StatusCode} ({response.ReasonPhrase})";
    }

    private static bool TryBuildUri(string? baseUrl, string relativePath, out Uri? uri, out string? error)
    {
        var normalized = NormalizeBaseUrl(baseUrl);
        if (!Uri.TryCreate(normalized + relativePath, UriKind.Absolute, out uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            uri = null;
            error = LocalizationService.T("CloudInvalidUrlError");
            return false;
        }

        error = null;
        return true;
    }

    private static CloudApiResult<T> Fail<T>(string message) =>
        new(false, default, message);

    private static string BuildSafeTitle(HistoryEntry entry)
    {
        var source = string.IsNullOrWhiteSpace(entry.SourceLabel) ? "Capture" : entry.SourceLabel.Trim();
        var title = $"{source} — {entry.CreatedAt.LocalDateTime:yyyy-MM-dd HH:mm}";
        return Truncate(title, 195);
    }

    private static string BuildSafeOcrPayload(HistoryEntry entry)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(entry.InputPreview))
        {
            sb.AppendLine(entry.InputPreview.Trim());
        }

        if (!string.IsNullOrWhiteSpace(entry.ResponseText))
        {
            if (sb.Length > 0)
            {
                sb.AppendLine();
                sb.AppendLine("---");
            }
            sb.Append(entry.ResponseText.Trim());
        }

        return Truncate(sb.ToString(), 30000);
    }

    private static string MapSourceType(string? sourceLabel)
    {
        if (string.IsNullOrWhiteSpace(sourceLabel))
            return "ScreenSnip";

        var lower = sourceLabel.ToLowerInvariant();
        if (lower.Contains("pdf")) return "FilePdf";
        if (lower.Contains("pano") || lower.Contains("clipboard"))
            return lower.Contains("görsel") || lower.Contains("image") ? "ClipboardImage" : "ClipboardText";
        if (lower.Contains("dosya") || lower.Contains("file"))
            return lower.Contains("görsel") || lower.Contains("image") ? "FileImage" : "FileText";
        return "ScreenSnip";
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
