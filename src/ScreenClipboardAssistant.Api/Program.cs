using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ScreenClipboardAssistant.Api.Middleware;
using ScreenClipboardAssistant.Application;
using ScreenClipboardAssistant.Infrastructure;
using ScreenClipboardAssistant.Infrastructure.Persistence;
using ScreenClipboardAssistant.Infrastructure.Persistence.Seed;

var builder = WebApplication.CreateBuilder(args);

var configuredPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(configuredPort) &&
    int.TryParse(configuredPort.Trim(), out var parsedPort) &&
    parsedPort is > 0 and <= 65535)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{parsedPort}");
}

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

var jwtIssuer = ValidateRequiredSetting(builder.Configuration["Jwt:Issuer"], "Jwt:Issuer");
var jwtAudience = ValidateRequiredSetting(builder.Configuration["Jwt:Audience"], "Jwt:Audience");
var jwtKey = ValidateJwtKey(builder.Configuration["Jwt:Key"]);

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = ClaimTypes.NameIdentifier,
            RoleClaimType = ClaimTypes.Role
        };
    });

builder.Services.AddAuthorization();

var allowedOrigins = (builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .Where(origin => !string.IsNullOrWhiteSpace(origin))
    .Select(origin => origin.Trim())
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowedOrigins", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ScreenClipboardAssistant API",
        Version = "v1",
        Description = "RESTful API for ScreenClipboardAssistant v3.0.0"
    });

    var securityScheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Enter JWT Bearer token (e.g., Bearer {token})",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference
        {
            Type = ReferenceType.SecurityScheme,
            Id = "Bearer"
        }
    };

    options.AddSecurityDefinition("Bearer", securityScheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            securityScheme,
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

if (!app.Configuration.GetValue<bool>("Database:SkipMigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (dbContext.Database.IsRelational())
    {
        await dbContext.Database.MigrateAsync();
    }

    await DatabaseSeeder.SeedAsync(scope.ServiceProvider);
}

app.UseExceptionHandler();
app.UseCors("AllowedOrigins");

if (app.Configuration.GetValue<bool?>("Swagger:Enabled") ?? true)
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "ScreenClipboardAssistant API v1");
    });
}

app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "ScreenClipboardAssistant.Api",
    timestamp = DateTimeOffset.UtcNow
})).AllowAnonymous();
app.MapControllers();

await app.RunAsync();

static string ValidateRequiredSetting(string? value, string keyName)
{
    if (string.IsNullOrWhiteSpace(value) || IsPlaceholder(value))
    {
        throw new InvalidOperationException(
            $"Configuration setting '{keyName}' must be configured via environment variables or User Secrets.");
    }

    return value.Trim();
}

static string ValidateJwtKey(string? value)
{
    const int minimumBytes = 32;

    if (string.IsNullOrWhiteSpace(value) || IsPlaceholder(value) || Encoding.UTF8.GetByteCount(value) < minimumBytes)
    {
        throw new InvalidOperationException(
            $"Configuration setting 'Jwt:Key' must be configured (not a placeholder) and at least {minimumBytes} bytes (256 bits) long.");
    }

    return value;
}

static bool IsPlaceholder(string value)
{
    var trimmed = value.Trim();
    return trimmed.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase) ||
           trimmed.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase) ||
           string.Equals(trimmed, "placeholder", StringComparison.OrdinalIgnoreCase);
}

public partial class Program
{
}
