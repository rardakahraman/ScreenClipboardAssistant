using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ScreenClipboardAssistant.Application.Interfaces;
using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Domain.Enums;
using ScreenClipboardAssistant.Infrastructure.Identity;

namespace ScreenClipboardAssistant.Infrastructure.Persistence.Seed;

/// <summary>
/// Idempotent startup database seeder for roles, configured seed users, global prompt templates, and sample captures.
/// </summary>
public sealed class DatabaseSeeder
{
    private const string AdminRole = "Admin";
    private const string UserRole = "User";

    private static readonly (string LegacyEnglishTitle, string Title, string PromptText)[] DefaultGlobalTemplates =
    [
        (
            "Summarize & Extract Key Points",
            "Özetle ve Ana Noktaları Çıkar",
            "Yakalanan içeriği temel kararlar, aksiyon maddeleri ve teslim tarihlerini öne çıkararak kısa maddeler hâlinde özetle."
        ),
        (
            "Extract Structured Table",
            "Yapılandırılmış Tablo Çıkar",
            "Yakalanan metin veya görseli analiz et ve tablo verilerini net sütun başlıklarıyla temiz bir Markdown tablosuna dönüştür."
        ),
        (
            "Explain Error or Code Snippet",
            "Hata veya Kod Parçacığını Açıkla",
            "Yakalamadaki hata mesajını veya kod parçacığını belirle, kök nedenini açıkça anlat ve uygulanabilir bir çözüm öner."
        )
    ];

    public static async Task SeedAsync(
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger<DatabaseSeeder>();
        var configuration = serviceProvider.GetRequiredService<IConfiguration>();
        var dbContext = serviceProvider.GetRequiredService<AppDbContext>();
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var privacyGuard = serviceProvider.GetRequiredService<IPrivacyGuardService>();

        await EnsureRoleExistsAsync(roleManager, AdminRole, logger);
        await EnsureRoleExistsAsync(roleManager, UserRole, logger);

        var adminUser = await EnsureSeedUserAsync(
            userManager,
            configuration,
            sectionKey: "SeedAdmin",
            roleName: AdminRole,
            defaultDisplayName: "System Administrator",
            logger);

        var standardUser = await EnsureSeedUserAsync(
            userManager,
            configuration,
            sectionKey: "SeedUser",
            roleName: UserRole,
            defaultDisplayName: "Standard User",
            logger);

        await EnsureGlobalPromptTemplatesAsync(dbContext, cancellationToken);

        var sampleOwnerId = standardUser?.Id ?? adminUser?.Id;
        await EnsureSampleCaptureRecordsAsync(dbContext, privacyGuard, sampleOwnerId, logger, cancellationToken);
    }

    private static async Task EnsureRoleExistsAsync(
        RoleManager<IdentityRole> roleManager,
        string roleName,
        ILogger logger)
    {
        if (await roleManager.RoleExistsAsync(roleName))
            return;

        var result = await roleManager.CreateAsync(new IdentityRole(roleName));
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            logger.LogWarning("Failed to create role '{RoleName}': {Errors}", roleName, errors);
        }
    }

    private static async Task<ApplicationUser?> EnsureSeedUserAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        string sectionKey,
        string roleName,
        string defaultDisplayName,
        ILogger logger)
    {
        if (!TryGetConfiguredAccount(
                configuration,
                sectionKey,
                defaultDisplayName,
                out var email,
                out var password,
                out var displayName))
        {
            logger.LogWarning(
                "Skipping seed user creation for '{SectionKey}' because Email or Password is missing or uses a placeholder value.",
                sectionKey);
            return null;
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                DisplayName = displayName,
                EmailConfirmed = true,
                CreatedAt = DateTimeOffset.UtcNow
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                logger.LogWarning(
                    "Failed to create seed user for '{SectionKey}': {Errors}",
                    sectionKey,
                    errors);
                return null;
            }
        }

        if (!await userManager.IsInRoleAsync(user, roleName))
        {
            var roleResult = await userManager.AddToRoleAsync(user, roleName);
            if (!roleResult.Succeeded)
            {
                var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                logger.LogWarning(
                    "Failed to assign role '{RoleName}' to seed user '{SectionKey}': {Errors}",
                    roleName,
                    sectionKey,
                    errors);
            }
        }

        return user;
    }

    private static async Task EnsureGlobalPromptTemplatesAsync(
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        var existingGlobals = await dbContext.PromptTemplates
            .Where(p => p.UserId == null)
            .ToListAsync(cancellationToken);

        var updatedOrAdded = false;
        var baseTime = DateTimeOffset.UtcNow;

        for (var i = 0; i < DefaultGlobalTemplates.Length; i++)
        {
            var (legacyEnglishTitle, title, promptText) = DefaultGlobalTemplates[i];

            var alreadyTurkish = existingGlobals.FirstOrDefault(
                p => string.Equals(p.Title, title, StringComparison.OrdinalIgnoreCase));
            if (alreadyTurkish is not null)
                continue;

            var legacyMatch = existingGlobals.FirstOrDefault(
                p => string.Equals(p.Title, legacyEnglishTitle, StringComparison.OrdinalIgnoreCase));
            if (legacyMatch is not null)
            {
                legacyMatch.Title = title;
                legacyMatch.PromptText = promptText;
                updatedOrAdded = true;
                continue;
            }

            var created = new PromptTemplate
            {
                Id = Guid.NewGuid(),
                UserId = null,
                Title = title,
                PromptText = promptText,
                CreatedAt = baseTime.AddMinutes(-DefaultGlobalTemplates.Length + i)
            };
            dbContext.PromptTemplates.Add(created);
            existingGlobals.Add(created);
            updatedOrAdded = true;
        }

        if (updatedOrAdded)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task EnsureSampleCaptureRecordsAsync(
        AppDbContext dbContext,
        IPrivacyGuardService privacyGuard,
        string? ownerUserId,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await dbContext.CaptureRecords.AnyAsync(cancellationToken))
        {
            // One-time idempotent fix for previously seeded Vendor Payment Summary if IBAN/email remained unmasked.
            var vendorRecords = await dbContext.CaptureRecords
                .Where(c => c.Title == "Vendor Payment Summary" && c.RedactedOcrText != null)
                .ToListAsync(cancellationToken);

            var fixedAny = false;
            foreach (var record in vendorRecords)
            {
                var sanitized = privacyGuard.MaskText(record.RedactedOcrText!, out var scanResult);
                if (scanResult.HasFindings && !string.Equals(sanitized, record.RedactedOcrText, StringComparison.Ordinal))
                {
                    record.RedactedOcrText = sanitized;
                    fixedAny = true;
                }
            }

            if (fixedAny)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(ownerUserId))
        {
            logger.LogWarning(
                "Skipping sample CaptureRecord seeding because no SeedUser or SeedAdmin account was configured.");
            return;
        }

        var now = DateTimeOffset.UtcNow;

        var rawSamples = new (string Title, CaptureSourceType SourceType, string RawOcrText, string Prompt, string Analysis, DateTimeOffset CreatedAt)[]
        {
            (
                "Sprint Planning Action Items",
                CaptureSourceType.ScreenSnip,
                "Meeting notes: Follow up with billing@example.com or +90 555 123 45 67 regarding Q3 invoice approval.",
                "Summarize & Extract Key Points",
                "Key action item: Confirm Q3 invoice approval with the billing contact after privacy redaction.",
                now.AddMinutes(-30)
            ),
            (
                "API Configuration Diagnostic",
                CaptureSourceType.ClipboardText,
                "Warning: Fallback key sk-demo1234567890abcdef123456 detected in local environment check.",
                "Explain Error or Code Snippet",
                "Sensitive credential tokens were masked automatically before leaving the client boundary.",
                now.AddMinutes(-20)
            ),
            (
                "Vendor Payment Summary",
                CaptureSourceType.FileText,
                "Transfer reference TR330006100519786457841326 for cloud hosting renewal — contact ops@example.org.",
                "Extract Structured Table",
                "Extracted vendor payment summary with sensitive IBAN and email identifiers redacted.",
                now.AddMinutes(-10)
            )
        };

        foreach (var sample in rawSamples)
        {
            var maskedOcr = privacyGuard.MaskText(sample.RawOcrText, out _);
            var maskedPrompt = privacyGuard.MaskText(sample.Prompt, out _);

            dbContext.CaptureRecords.Add(new CaptureRecord
            {
                Id = Guid.NewGuid(),
                UserId = ownerUserId,
                Title = sample.Title,
                SourceType = sample.SourceType,
                RedactedOcrText = maskedOcr,
                PromptUsed = maskedPrompt,
                AnalysisResult = sample.Analysis,
                CreatedAt = sample.CreatedAt
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static bool TryGetConfiguredAccount(
        IConfiguration configuration,
        string sectionKey,
        string defaultDisplayName,
        out string email,
        out string password,
        out string displayName)
    {
        var rawEmail = configuration[$"{sectionKey}:Email"]?.Trim();
        var rawPassword = configuration[$"{sectionKey}:Password"];
        var rawDisplayName = configuration[$"{sectionKey}:DisplayName"]?.Trim();

        displayName = TryGetConfiguredValue(rawDisplayName, out var configuredDisplayName)
            ? configuredDisplayName
            : defaultDisplayName;

        if (TryGetConfiguredValue(rawEmail, out var configuredEmail) &&
            TryGetConfiguredValue(rawPassword, out var configuredPassword))
        {
            email = configuredEmail;
            password = configuredPassword;
            return true;
        }

        email = string.Empty;
        password = string.Empty;
        return false;
    }

    private static bool TryGetConfiguredValue(string? rawValue, out string configuredValue)
    {
        if (rawValue?.Trim() is { Length: > 0 } trimmed &&
            !trimmed.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(trimmed, "placeholder", StringComparison.OrdinalIgnoreCase))
        {
            configuredValue = trimmed;
            return true;
        }

        configuredValue = string.Empty;
        return false;
    }
}
