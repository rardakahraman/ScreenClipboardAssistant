using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ScreenClipboardAssistant.Application.DTOs.Admin;
using ScreenClipboardAssistant.Application.DTOs.Auth;
using ScreenClipboardAssistant.Application.DTOs.Captures;
using ScreenClipboardAssistant.Application.DTOs.Common;
using ScreenClipboardAssistant.Application.DTOs.PromptTemplates;
using ScreenClipboardAssistant.Application.Interfaces;
using ScreenClipboardAssistant.Domain.Enums;
using ScreenClipboardAssistant.Infrastructure.Persistence.Seed;

namespace ScreenClipboardAssistant.Tests;

public sealed class ApiIntegrationTests
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    [Fact]
    public async Task HealthEndpoint_AllowsAnonymousAccess_AndReturnsOkJson()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ok", doc.RootElement.GetProperty("status").GetString());
        Assert.Equal("ScreenClipboardAssistant.Api", doc.RootElement.GetProperty("service").GetString());
    }

    [Fact]
    public async Task Startup_RunsMigrationsAndIdempotentSeeding_WithConfiguredAccountsTemplatesAndSamples()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        // Seeded User can log in and has standard User role + 3 sample captures
        var userAuth = await LoginAsync(client, factory.SeedUserEmail, factory.SeedUserPassword);
        Assert.Equal(["User"], userAuth.User.Roles);

        using (var userClient = CreateAuthenticatedClient(factory, userAuth.AccessToken))
        {
            var capturesResponse = await userClient.GetAsync("/api/v1/captures?page=1&pageSize=20");
            Assert.Equal(HttpStatusCode.OK, capturesResponse.StatusCode);

            var captures = await capturesResponse.Content.ReadFromJsonAsync<PagedResultDto<CaptureSummaryDto>>(JsonOptions);
            Assert.NotNull(captures);
            Assert.Equal(3, captures.TotalCount);

            var templatesResponse = await userClient.GetAsync("/api/v1/prompt-templates?page=1&pageSize=20");
            Assert.Equal(HttpStatusCode.OK, templatesResponse.StatusCode);

            var templates = await templatesResponse.Content.ReadFromJsonAsync<PagedResultDto<PromptTemplateDto>>(JsonOptions);
            Assert.NotNull(templates);
            Assert.Equal(3, templates.TotalCount);
            Assert.All(templates.Items, t => Assert.True(t.IsGlobal));
        }

        // Seeded Admin can log in and has Admin role
        var adminAuth = await LoginAsync(client, factory.SeedAdminEmail, factory.SeedAdminPassword);
        Assert.Contains("Admin", adminAuth.User.Roles);

        // Re-running DatabaseSeeder.SeedAsync must be idempotent (no duplicate templates or captures)
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await DatabaseSeeder.SeedAsync(scope.ServiceProvider);
        }

        using var adminClient = CreateAuthenticatedClient(factory, adminAuth.AccessToken);
        var stats = await adminClient.GetFromJsonAsync<AdminStatsDto>("/api/v1/admin/stats", JsonOptions);
        Assert.NotNull(stats);
        Assert.Equal(2, stats.TotalUsers);
        Assert.Equal(3, stats.TotalCaptures);
        Assert.Equal(3, stats.TotalGlobalTemplates);
        Assert.Equal(0, stats.TotalPersonalTemplates);
    }

    [Fact]
    public async Task DatabaseSeeder_MigratesLegacyEnglishTemplatesAndSamplesIdempotentlyWithRedaction()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        // Simulate legacy production DB state (old English template titles + old English sample captures with unmasked IBAN/email)
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ScreenClipboardAssistant.Infrastructure.Persistence.AppDbContext>();
            var globals = db.PromptTemplates.Where(p => p.UserId == null).ToList();
            Assert.Equal(3, globals.Count);

            globals[0].Title = "Summarize & Extract Key Points";
            globals[1].Title = "Extract Structured Table";
            globals[2].Title = "Explain Error or Code Snippet";

            var samples = db.CaptureRecords.OrderBy(c => c.CreatedAt).ToList();
            Assert.Equal(3, samples.Count);
            samples[0].Title = "Sprint Planning Action Items";
            samples[1].Title = "API Configuration Diagnostic";
            samples[2].Title = "Vendor Payment Summary";
            samples[2].RedactedOcrText = "Transfer reference TR330006100519786457841326 for cloud hosting renewal — contact ops@example.org.";
            await db.SaveChangesAsync();

            await DatabaseSeeder.SeedAsync(scope.ServiceProvider);
        }

        // Verify no duplicates were created, templates & sample captures are Turkish, and sensitive values are masked
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ScreenClipboardAssistant.Infrastructure.Persistence.AppDbContext>();
            var globals = db.PromptTemplates.Where(p => p.UserId == null).Select(p => p.Title).ToList();
            Assert.Equal(3, globals.Count);
            Assert.Contains("Özetle ve Ana Noktaları Çıkar", globals);
            Assert.Contains("Yapılandırılmış Tablo Çıkar", globals);
            Assert.Contains("Hata veya Kod Parçacığını Açıkla", globals);

            var captures = db.CaptureRecords.ToList();
            Assert.Equal(3, captures.Count);
            Assert.Contains(captures, c => c.Title == "Sprint Planlama Aksiyon Maddeleri");
            Assert.Contains(captures, c => c.Title == "API Yapılandırma Tanılaması");

            var vendor = captures.First(c => c.Title == "Tedarikçi Ödeme Özeti");
            Assert.NotNull(vendor.RedactedOcrText);
            Assert.DoesNotContain("TR330006100519786457841326", vendor.RedactedOcrText);
            Assert.DoesNotContain("ops@example.org", vendor.RedactedOcrText);
            Assert.Contains("[REDACTED: IBAN]", vendor.RedactedOcrText);
            Assert.Contains("[REDACTED: EMAIL]", vendor.RedactedOcrText);
        }
    }

    [Fact]
    public async Task AuthEndpoints_RegisterLoginMeLogout_EnforceRolesConflictsAndCredentials()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var email = $"newuser-{Guid.NewGuid():N}@example.test";
        var password = $"TestPass!{Guid.NewGuid():N}";

        // Register -> 201 Created, User role only
        var registerResponse = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequestDto
        {
            Email = email,
            Password = password,
            DisplayName = "Integration User"
        });
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var registerPayload = await registerResponse.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        Assert.NotNull(registerPayload);
        Assert.False(string.IsNullOrWhiteSpace(registerPayload.AccessToken));
        Assert.Equal(email, registerPayload.User.Email);
        Assert.Equal(["User"], registerPayload.User.Roles);

        // Duplicate email -> 409 Conflict
        var duplicateResponse = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequestDto
        {
            Email = email,
            Password = password,
            DisplayName = "Duplicate User"
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        // Bad password -> 401 Unauthorized
        var badLoginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequestDto
        {
            Email = email,
            Password = "WrongPassword123!"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, badLoginResponse.StatusCode);

        // Valid login -> 200 OK
        var loginAuth = await LoginAsync(client, email, password);
        Assert.Equal(email, loginAuth.User.Email);

        // Unauthenticated /me -> 401 Unauthorized
        var unauthMe = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthMe.StatusCode);

        // Authenticated /me -> 200 OK & logout -> 204 NoContent
        using var authClient = CreateAuthenticatedClient(factory, loginAuth.AccessToken);
        var meResponse = await authClient.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        var profile = await meResponse.Content.ReadFromJsonAsync<UserProfileDto>(JsonOptions);
        Assert.NotNull(profile);
        Assert.Equal(email, profile.Email);
        Assert.Equal("Integration User", profile.DisplayName);

        var logoutResponse = await authClient.PostAsync("/api/v1/auth/logout", content: null);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);
    }

    [Fact]
    public async Task CreateCapture_WithGeminiRequestedAndNoApiKey_MasksTextAndReturnsWarning()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();
        var auth = await RegisterUserAsync(client, "capture-no-key");
        using var authClient = CreateAuthenticatedClient(factory, auth.AccessToken);

        var response = await authClient.PostAsJsonAsync("/api/v1/captures", new CreateCaptureRequestDto
        {
            Title = "Privacy Shield Check",
            SourceType = CaptureSourceType.ClipboardText,
            OcrText = "TCKN 10000000146, Email private@example.test, IBAN TR330006100519786457841326",
            PromptUsed = "Summarize for owner@example.test",
            RunGeminiAnalysis = true
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var detail = await response.Content.ReadFromJsonAsync<CaptureDetailDto>(JsonOptions);
        Assert.NotNull(detail);
        Assert.Equal("TCKN [REDACTED: NATIONAL_ID], Email [REDACTED: EMAIL], IBAN [REDACTED: IBAN]", detail.RedactedOcrText);
        Assert.Equal("Summarize for [REDACTED: EMAIL]", detail.PromptUsed);
        Assert.Null(detail.AnalysisResult);
        Assert.False(string.IsNullOrWhiteSpace(detail.AnalysisWarning));
        Assert.Equal(4, detail.PrivacyFindingsCount);

        // Verify persisted record can be fetched
        var getResponse = await authClient.GetAsync($"/api/v1/captures/{detail.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<CaptureDetailDto>(JsonOptions);
        Assert.NotNull(fetched);
        Assert.Null(fetched.AnalysisResult);
        Assert.Equal(detail.RedactedOcrText, fetched.RedactedOcrText);
    }

    [Fact]
    public async Task CapturesLifecycle_UploadImageGetImageFilterDelete_AndCrossUserIsolation()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var ownerAuth = await RegisterUserAsync(client, "capture-owner");
        var otherAuth = await RegisterUserAsync(client, "capture-other");

        using var ownerClient = CreateAuthenticatedClient(factory, ownerAuth.AccessToken);
        using var otherClient = CreateAuthenticatedClient(factory, otherAuth.AccessToken);

        var pngBytes = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 1, 2, 3, 4 };
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("Uploaded Screenshot"), "Title");
        form.Add(new StringContent(CaptureSourceType.ScreenSnip.ToString()), "SourceType");
        form.Add(new StringContent("OCR invoice ref alpha@example.test"), "OcrText");
        form.Add(new StringContent("false"), "RunGeminiAnalysis");

        var fileContent = new ByteArrayContent(pngBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(fileContent, "Image", "snip-test.png");

        var uploadResponse = await ownerClient.PostAsync("/api/v1/captures/upload", form);
        Assert.Equal(HttpStatusCode.Created, uploadResponse.StatusCode);

        var uploaded = await uploadResponse.Content.ReadFromJsonAsync<CaptureDetailDto>(JsonOptions);
        Assert.NotNull(uploaded);
        Assert.Single(uploaded.Images);
        Assert.Equal("OCR invoice ref [REDACTED: EMAIL]", uploaded.RedactedOcrText);

        // Create a second capture with a different source type to test pagination/filtering
        var secondResponse = await ownerClient.PostAsJsonAsync("/api/v1/captures", new CreateCaptureRequestDto
        {
            Title = "Text Note",
            SourceType = CaptureSourceType.FileText,
            OcrText = "Plain file notes",
            RunGeminiAnalysis = false
        });
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);

        // Filter by search & sourceType
        var filtered = await ownerClient.GetFromJsonAsync<PagedResultDto<CaptureSummaryDto>>(
            "/api/v1/captures?page=1&pageSize=10&search=Screenshot&sourceType=ScreenSnip",
            JsonOptions);
        Assert.NotNull(filtered);
        var match = Assert.Single(filtered.Items);
        Assert.Equal(uploaded.Id, match.Id);
        Assert.Equal(1, match.ImageCount);

        // Owner downloads image
        var imageResponse = await ownerClient.GetAsync($"/api/v1/captures/{uploaded.Id}/image");
        Assert.Equal(HttpStatusCode.OK, imageResponse.StatusCode);
        Assert.Equal("image/png", imageResponse.Content.Headers.ContentType?.MediaType);
        var downloadedBytes = await imageResponse.Content.ReadAsByteArrayAsync();
        Assert.Equal(pngBytes, downloadedBytes);

        // Cross-user IDOR isolation -> 403 Forbidden for detail, image, and delete
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/v1/captures/{uploaded.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/v1/captures/{uploaded.Id}/image")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.DeleteAsync($"/api/v1/captures/{uploaded.Id}")).StatusCode);

        // Owner deletes -> 204 NoContent, then 404 NotFound
        var deleteResponse = await ownerClient.DeleteAsync($"/api/v1/captures/{uploaded.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ownerClient.GetAsync($"/api/v1/captures/{uploaded.Id}")).StatusCode);
    }

    [Fact]
    public async Task PromptTemplatesAndAdminEndpoints_EnforceRoleAndOwnershipRules()
    {
        await using var factory = new TestApiFactory();
        using var client = factory.CreateClient();

        var userAuth = await RegisterUserAsync(client, "template-user");
        var adminAuth = await LoginAsync(client, factory.SeedAdminEmail, factory.SeedAdminPassword);

        using var userClient = CreateAuthenticatedClient(factory, userAuth.AccessToken);
        using var adminClient = CreateAuthenticatedClient(factory, adminAuth.AccessToken);

        // Standard user gets 403 Forbidden on all /api/v1/admin/* endpoints
        Assert.Equal(HttpStatusCode.Forbidden, (await userClient.GetAsync("/api/v1/admin/stats")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await userClient.GetAsync("/api/v1/admin/prompt-templates")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await userClient.PostAsJsonAsync("/api/v1/admin/prompt-templates", new CreatePromptTemplateRequestDto
        {
            Title = "Unauthorized Global",
            PromptText = "Should fail with 403"
        })).StatusCode);

        // Standard user can create & delete a personal template
        var createPersonalResponse = await userClient.PostAsJsonAsync("/api/v1/prompt-templates", new CreatePromptTemplateRequestDto
        {
            Title = "Personal Bug Summary",
            PromptText = "Summarize the error logs."
        });
        Assert.Equal(HttpStatusCode.Created, createPersonalResponse.StatusCode);
        var personal = await createPersonalResponse.Content.ReadFromJsonAsync<PromptTemplateDto>(JsonOptions);
        Assert.NotNull(personal);
        Assert.False(personal.IsGlobal);

        // Admin creates a global template -> 201 Created
        var createGlobalResponse = await adminClient.PostAsJsonAsync("/api/v1/admin/prompt-templates", new CreatePromptTemplateRequestDto
        {
            Title = "Admin Global Template",
            PromptText = "Translate capture into structured action items."
        });
        Assert.Equal(HttpStatusCode.Created, createGlobalResponse.StatusCode);
        var globalTemplate = await createGlobalResponse.Content.ReadFromJsonAsync<PromptTemplateDto>(JsonOptions);
        Assert.NotNull(globalTemplate);
        Assert.True(globalTemplate.IsGlobal);

        // Standard user cannot delete global template -> 403 Forbidden
        var userDeleteGlobal = await userClient.DeleteAsync($"/api/v1/prompt-templates/{globalTemplate.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, userDeleteGlobal.StatusCode);

        // Standard user sees global + own personal template (3 seeded global + 1 admin global + 1 personal = 5)
        var accessible = await userClient.GetFromJsonAsync<PagedResultDto<PromptTemplateDto>>("/api/v1/prompt-templates?page=1&pageSize=20", JsonOptions);
        Assert.NotNull(accessible);
        Assert.Equal(5, accessible.TotalCount);

        // Admin stats reflect 4 global + 1 personal + 3 users
        var stats = await adminClient.GetFromJsonAsync<AdminStatsDto>("/api/v1/admin/stats", JsonOptions);
        Assert.NotNull(stats);
        Assert.Equal(4, stats.TotalGlobalTemplates);
        Assert.Equal(1, stats.TotalPersonalTemplates);

        // Admin lists & deletes the global template -> 204 NoContent
        var adminGlobals = await adminClient.GetFromJsonAsync<PagedResultDto<PromptTemplateDto>>("/api/v1/admin/prompt-templates?page=1&pageSize=20", JsonOptions);
        Assert.NotNull(adminGlobals);
        Assert.Equal(4, adminGlobals.TotalCount);

        Assert.Equal(HttpStatusCode.NoContent, (await adminClient.DeleteAsync($"/api/v1/admin/prompt-templates/{globalTemplate.Id}")).StatusCode);

        // User deletes own personal template -> 204 NoContent
        Assert.Equal(HttpStatusCode.NoContent, (await userClient.DeleteAsync($"/api/v1/prompt-templates/{personal.Id}")).StatusCode);
    }

    [Fact]
    public async Task SwaggerAndCors_EnabledInProduction_RespectConfiguration()
    {
        await using var factory = new TestApiFactory(
            environmentName: "Production",
            swaggerEnabled: true,
            allowedOrigins: ["https://client.example.test"]);
        using var client = factory.CreateClient();

        // Swagger JSON accessible even in Production when Swagger:Enabled = true
        var swaggerResponse = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, swaggerResponse.StatusCode);
        var swaggerJson = await swaggerResponse.Content.ReadAsStringAsync();
        Assert.Contains("ScreenClipboardAssistant API", swaggerJson);
        Assert.Contains("Bearer", swaggerJson);

        // Allowed origin receives Access-Control-Allow-Origin header
        using var allowedRequest = new HttpRequestMessage(HttpMethod.Get, "/swagger/v1/swagger.json");
        allowedRequest.Headers.Add("Origin", "https://client.example.test");
        var allowedCorsResponse = await client.SendAsync(allowedRequest);
        Assert.True(allowedCorsResponse.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowedHeaders));
        Assert.Contains("https://client.example.test", allowedHeaders);

        // Disallowed origin does NOT receive Access-Control-Allow-Origin header
        using var disallowedRequest = new HttpRequestMessage(HttpMethod.Get, "/swagger/v1/swagger.json");
        disallowedRequest.Headers.Add("Origin", "https://untrusted.example.test");
        var disallowedCorsResponse = await client.SendAsync(disallowedRequest);
        Assert.False(disallowedCorsResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task ProblemDetails_ProductionEnvironment_ReturnsTraceIdAndSuppressesStackTraces()
    {
        const string secretInternalDetail = "INTERNAL_SQL_PATH_C:\\secret\\db_failure_details";

        await using var factory = new TestApiFactory(
            environmentName: "Production",
            configureTestServices: services =>
            {
                services.RemoveAll<ICaptureService>();
                services.AddScoped<ICaptureService>(_ => new ThrowingCaptureService(secretInternalDetail));
            });

        using var client = factory.CreateClient();
        var auth = await RegisterUserAsync(client, "problem-details");
        using var authClient = CreateAuthenticatedClient(factory, auth.AccessToken);

        var response = await authClient.GetAsync("/api/v1/captures");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(secretInternalDetail, body);
        Assert.DoesNotContain("ThrowingCaptureService", body);
        Assert.DoesNotContain("exceptionType", body);

        using var doc = JsonDocument.Parse(body);
        Assert.Equal(500, doc.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("Internal Server Error", doc.RootElement.GetProperty("title").GetString());
        Assert.True(doc.RootElement.TryGetProperty("traceId", out var traceId));
        Assert.False(string.IsNullOrWhiteSpace(traceId.GetString()));
    }

    private static HttpClient CreateAuthenticatedClient(WebApplicationFactory<Program> factory, string accessToken)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private static async Task<AuthResponseDto> RegisterUserAsync(HttpClient client, string prefix)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequestDto
        {
            Email = $"{prefix}-{Guid.NewGuid():N}@example.test",
            Password = $"UserPass!{Guid.NewGuid():N}",
            DisplayName = $"User {prefix}"
        });
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        return auth ?? throw new InvalidOperationException("Expected AuthResponseDto payload.");
    }

    private static async Task<AuthResponseDto> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequestDto
        {
            Email = email,
            Password = password
        });
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        return auth ?? throw new InvalidOperationException("Expected AuthResponseDto payload.");
    }

    private sealed class ThrowingCaptureService(string internalError) : ICaptureService
    {
        public Task<PagedResultDto<CaptureSummaryDto>> GetPagedAsync(
            string userId,
            int page,
            int pageSize,
            string? search,
            CaptureSourceType? sourceType,
            CancellationToken cancellationToken = default)
            => throw new InvalidOperationException(internalError);

        public Task<CaptureDetailDto> GetByIdAsync(Guid id, string userId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException(internalError);

        public Task<CaptureImageContentDto> GetImageAsync(Guid captureId, Guid? imageId, string userId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException(internalError);

        public Task<CaptureDetailDto> CreateAsync(string userId, CreateCaptureCommand command, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException(internalError);

        public Task DeleteAsync(Guid id, string userId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException(internalError);
    }

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbPath;
        private readonly string _environmentName;
        private readonly bool _swaggerEnabled;
        private readonly string[] _allowedOrigins;
        private readonly Action<IServiceCollection>? _configureTestServices;
        private readonly string _jwtSigningKey;

        public string SeedAdminEmail { get; } = $"admin-{Guid.NewGuid():N}@example.test";
        public string SeedAdminPassword { get; } = $"Admin!{Guid.NewGuid():N}";
        public string SeedUserEmail { get; } = $"user-{Guid.NewGuid():N}@example.test";
        public string SeedUserPassword { get; } = $"User!{Guid.NewGuid():N}";

        public TestApiFactory(
            string environmentName = "Development",
            bool swaggerEnabled = true,
            string[]? allowedOrigins = null,
            Action<IServiceCollection>? configureTestServices = null)
        {
            _dbPath = Path.Combine(Path.GetTempPath(), $"sca-test-{Guid.NewGuid():N}.db");
            _environmentName = environmentName;
            _swaggerEnabled = swaggerEnabled;
            _allowedOrigins = allowedOrigins ?? ["http://localhost:5173"];
            _configureTestServices = configureTestServices;
            _jwtSigningKey = $"{Guid.NewGuid():N}{Guid.NewGuid():N}";
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(_environmentName);

            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
                ["Database:Provider"] = "Sqlite",
                ["Database:SkipMigrateOnStartup"] = "false",
                ["Jwt:Issuer"] = "ScreenClipboardAssistant.Tests",
                ["Jwt:Audience"] = "ScreenClipboardAssistant.Tests.Clients",
                ["Jwt:Key"] = _jwtSigningKey,
                ["Jwt:ExpiryMinutes"] = "30",
                ["Gemini:ApiKey"] = "",
                ["GEMINI_API_KEY"] = "",
                ["Swagger:Enabled"] = _swaggerEnabled ? "true" : "false",
                ["SeedAdmin:Email"] = SeedAdminEmail,
                ["SeedAdmin:Password"] = SeedAdminPassword,
                ["SeedAdmin:DisplayName"] = "Test Admin",
                ["SeedUser:Email"] = SeedUserEmail,
                ["SeedUser:Password"] = SeedUserPassword,
                ["SeedUser:DisplayName"] = "Test Standard User"
            };

            for (var i = 0; i < _allowedOrigins.Length; i++)
            {
                settings[$"Cors:AllowedOrigins:{i}"] = _allowedOrigins[i];
            }

            foreach (var pair in settings)
            {
                builder.UseSetting(pair.Key, pair.Value);
            }

            builder.ConfigureAppConfiguration((_, configBuilder) =>
            {
                configBuilder.AddInMemoryCollection(settings);
            });

            if (_configureTestServices is not null)
            {
                builder.ConfigureServices(_configureTestServices);
            }
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            CleanupSqliteFiles();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                CleanupSqliteFiles();
            }
        }

        private void CleanupSqliteFiles()
        {
            SqliteConnection.ClearAllPools();

            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var path = _dbPath + suffix;
                try
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
                catch (IOException)
                {
                    // Best-effort temp file cleanup on Windows if an async handle is still finalizing.
                }
            }
        }
    }
}
