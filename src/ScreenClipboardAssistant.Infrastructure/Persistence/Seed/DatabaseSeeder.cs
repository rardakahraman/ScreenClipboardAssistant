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
            defaultDisplayName: "Sistem Yöneticisi",
            legacyEnglishDisplayName: "System Administrator",
            logger);

        var standardUser = await EnsureSeedUserAsync(
            userManager,
            configuration,
            sectionKey: "SeedUser",
            roleName: UserRole,
            defaultDisplayName: "Standart Kullanıcı",
            legacyEnglishDisplayName: "Standard User",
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
        string legacyEnglishDisplayName,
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

        if (string.Equals(displayName, legacyEnglishDisplayName, StringComparison.OrdinalIgnoreCase))
        {
            displayName = defaultDisplayName;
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
        else if (string.Equals(user.DisplayName, legacyEnglishDisplayName, StringComparison.OrdinalIgnoreCase))
        {
            user.DisplayName = defaultDisplayName;
            await userManager.UpdateAsync(user);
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
        var now = DateTimeOffset.UtcNow;

        var rawSamples = new (string LegacyEnglishTitle, string Title, CaptureSourceType SourceType, string RawOcrText, string Prompt, string Analysis, DateTimeOffset CreatedAt)[]
        {
            (
                "Sprint Planning Action Items",
                "Sprint Planlama Aksiyon Maddeleri",
                CaptureSourceType.ScreenSnip,
                "Toplantı notları: 3. çeyrek fatura onayı için billing@example.com veya +90 555 123 45 67 üzerinden dönüş alınacak.",
                "Özetle ve Ana Noktaları Çıkar",
                "Ana aksiyon maddesi: Gizlilik maskelemesi sonrasında fatura sorumlusu ile 3. çeyrek fatura onayını teyit edin.",
                now.AddMinutes(-30)
            ),
            (
                "API Configuration Diagnostic",
                "API Yapılandırma Tanılaması",
                CaptureSourceType.ClipboardText,
                "Uyarı: Yerel ortam kontrolünde yedek anahtar sk-demo1234567890abcdef123456 tespit edildi.",
                "Hata veya Kod Parçacığını Açıkla",
                "Hassas kimlik doğrulama anahtarları istemci sınırından çıkmadan önce otomatik olarak maskelendi.",
                now.AddMinutes(-20)
            ),
            (
                "Vendor Payment Summary",
                "Tedarikçi Ödeme Özeti",
                CaptureSourceType.FileText,
                "Bulut barındırma yenilemesi için transfer referansı TR330006100519786457841326 — iletişim: ops@example.org.",
                "Yapılandırılmış Tablo Çıkar",
                "Hassas IBAN ve e-posta bilgileri maskelenerek tedarikçi ödeme özeti çıkarıldı.",
                now.AddMinutes(-10)
            )
        };

        if (await dbContext.CaptureRecords.AnyAsync(cancellationToken))
        {
            var legacyTitles = rawSamples.Select(s => s.LegacyEnglishTitle).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var turkishTitles = rawSamples.Select(s => s.Title).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var existingSamples = await dbContext.CaptureRecords
                .Where(c => legacyTitles.Contains(c.Title) || turkishTitles.Contains(c.Title))
                .ToListAsync(cancellationToken);

            var updatedAny = false;
            foreach (var sample in rawSamples)
            {
                var maskedOcr = privacyGuard.MaskText(sample.RawOcrText, out _);
                var maskedPrompt = privacyGuard.MaskText(sample.Prompt, out _);

                var legacyMatch = existingSamples.FirstOrDefault(
                    c => string.Equals(c.Title, sample.LegacyEnglishTitle, StringComparison.OrdinalIgnoreCase));
                if (legacyMatch is not null)
                {
                    legacyMatch.Title = sample.Title;
                    legacyMatch.RedactedOcrText = maskedOcr;
                    legacyMatch.PromptUsed = maskedPrompt;
                    legacyMatch.AnalysisResult = sample.Analysis;
                    updatedAny = true;
                    continue;
                }

                var turkishMatch = existingSamples.FirstOrDefault(
                    c => string.Equals(c.Title, sample.Title, StringComparison.OrdinalIgnoreCase));
                if (turkishMatch is not null && !string.IsNullOrWhiteSpace(turkishMatch.RedactedOcrText))
                {
                    var sanitized = privacyGuard.MaskText(turkishMatch.RedactedOcrText, out var scanResult);
                    if (scanResult.HasFindings && !string.Equals(sanitized, turkishMatch.RedactedOcrText, StringComparison.Ordinal))
                    {
                        turkishMatch.RedactedOcrText = sanitized;
                        updatedAny = true;
                    }
                }
            }

            if (updatedAny)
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
