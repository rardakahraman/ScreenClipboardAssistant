using System.Linq.Expressions;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ScreenClipboardAssistant.Application.DTOs.Auth;
using ScreenClipboardAssistant.Application.DTOs.Captures;
using ScreenClipboardAssistant.Application.Interfaces;
using ScreenClipboardAssistant.Application.Services;
using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Domain.Enums;
using ScreenClipboardAssistant.Domain.Interfaces;
using ScreenClipboardAssistant.Infrastructure.Services;

namespace ScreenClipboardAssistant.Tests;

public sealed class ChallengerRegressionTests
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("\"unexpected-string\"")]
    [InlineData("{\"candidates\":[null]}")]
    [InlineData("{\"candidates\":[{\"content\":[]}]}")]
    [InlineData("{\"candidates\":[{\"content\":{\"parts\":[null]}}]}")]
    public async Task GeminiAnalysisService_NonObjectJsonShapes_ReturnsWarningWithoutCrashingCaptureSave(string jsonPayload)
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
        });
        using var httpClient = new HttpClient(handler);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:ApiKey"] = "synthetic-test-gemini-key" })
            .Build();

        var gemini = new GeminiAnalysisService(httpClient, config, NullLogger<GeminiAnalysisService>.Instance);
        var repository = new InMemoryCaptureRepository();
        var captureService = new CaptureService(repository, new PrivacyGuardService(), gemini);

        var result = await captureService.CreateAsync(
            "user-1",
            new CreateCaptureCommand(
                Title: "Malformed Gemini shape",
                SourceType: CaptureSourceType.ClipboardText,
                OcrText: "Contact alice@example.com",
                PromptUsed: "Summarize",
                RunGeminiAnalysis: true));

        Assert.Null(result.AnalysisResult);
        Assert.False(string.IsNullOrWhiteSpace(result.AnalysisWarning));
        Assert.Equal("Contact [REDACTED: EMAIL]", result.RedactedOcrText);
        Assert.Single(repository.Records);
        Assert.Equal(1, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task GeminiAnalysisService_ResponseStreamIOException_ReturnsWarningWithoutCrashingCaptureSave()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new ThrowingReadStream())
        });
        using var httpClient = new HttpClient(handler);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:ApiKey"] = "synthetic-test-gemini-key" })
            .Build();

        var gemini = new GeminiAnalysisService(httpClient, config, NullLogger<GeminiAnalysisService>.Instance);
        var repository = new InMemoryCaptureRepository();
        var captureService = new CaptureService(repository, new PrivacyGuardService(), gemini);

        var result = await captureService.CreateAsync(
            "user-1",
            new CreateCaptureCommand(
                Title: "Truncated Gemini stream",
                SourceType: CaptureSourceType.ClipboardText,
                OcrText: "Contact bob@example.com",
                PromptUsed: "Summarize",
                RunGeminiAnalysis: true));

        Assert.Null(result.AnalysisResult);
        Assert.False(string.IsNullOrWhiteSpace(result.AnalysisWarning));
        Assert.Equal("Contact [REDACTED: EMAIL]", result.RedactedOcrText);
        Assert.Single(repository.Records);
        Assert.Equal(1, repository.SaveChangesCallCount);
    }

    [Fact]
    public async Task AuthRegister_WhitespacePaddedSingleCharDisplayName_ReturnsBadRequest()
    {
        await using var factory = new RegressionApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequestDto
        {
            Email = $"padded-{Guid.NewGuid():N}@example.test",
            Password = $"StrongPass!{Guid.NewGuid():N}",
            DisplayName = " A "
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }

    private sealed class ThrowingReadStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
            => throw new IOException("Simulated stream reset.");

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
            => ValueTask.FromException<int>(new IOException("Simulated stream reset."));

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class InMemoryCaptureRepository : ICaptureRepository
    {
        public List<CaptureRecord> Records { get; } = [];
        public int SaveChangesCallCount { get; private set; }

        public Task<CaptureRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Records.FirstOrDefault(r => r.Id == id));

        public Task<CaptureRecord?> GetByIdWithImagesAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Records.FirstOrDefault(r => r.Id == id));

        public Task<CaptureImage?> GetImageAsync(Guid captureId, Guid? imageId, CancellationToken cancellationToken = default)
            => Task.FromResult<CaptureImage?>(null);

        public Task<(IReadOnlyList<CaptureRecord> Items, int TotalCount)> GetPagedByUserAsync(
            string userId,
            int page,
            int pageSize,
            string? search,
            CaptureSourceType? sourceType,
            CancellationToken cancellationToken = default)
            => Task.FromResult<(IReadOnlyList<CaptureRecord>, int)>(([], 0));

        public Task<IReadOnlyList<CaptureRecord>> ListAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<CaptureRecord>>(Records.ToList());

        public Task<IReadOnlyList<CaptureRecord>> FindAsync(
            Expression<Func<CaptureRecord, bool>> predicate,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<CaptureRecord>>(Records.Where(predicate.Compile()).ToList());

        public Task<CaptureRecord> AddAsync(CaptureRecord entity, CancellationToken cancellationToken = default)
        {
            Records.Add(entity);
            return Task.FromResult(entity);
        }

        public void Update(CaptureRecord entity)
        {
        }

        public void Remove(CaptureRecord entity)
            => Records.Remove(entity);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class RegressionApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"sca-reg-{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
                ["Database:Provider"] = "Sqlite",
                ["Database:SkipMigrateOnStartup"] = "false",
                ["Jwt:Issuer"] = "ScreenClipboardAssistant.Tests",
                ["Jwt:Audience"] = "ScreenClipboardAssistant.Tests.Clients",
                ["Jwt:Key"] = $"{Guid.NewGuid():N}{Guid.NewGuid():N}",
                ["Swagger:Enabled"] = "false"
            };

            foreach (var pair in settings)
            {
                builder.UseSetting(pair.Key, pair.Value);
            }

            builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(settings));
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
                }
            }
        }
    }
}
