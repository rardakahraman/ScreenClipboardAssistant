using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ScreenClipboardAssistant.Application.Interfaces;
using ScreenClipboardAssistant.Domain.Interfaces;
using ScreenClipboardAssistant.Infrastructure.Identity;
using ScreenClipboardAssistant.Infrastructure.Persistence;
using ScreenClipboardAssistant.Infrastructure.Persistence.Repositories;
using ScreenClipboardAssistant.Infrastructure.Persistence.Seed;
using ScreenClipboardAssistant.Infrastructure.Services;

namespace ScreenClipboardAssistant.Infrastructure;

/// <summary>
/// Dependency injection registration extensions for the Infrastructure layer.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'ConnectionStrings:DefaultConnection' is not configured.");
        }

        var provider = DatabaseConfigurationHelper.ResolveProvider(configuration["Database:Provider"]);

        switch (provider)
        {
            case DatabaseProviderKind.Sqlite:
                services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));
                break;

            case DatabaseProviderKind.PostgreSql:
                var normalizedConnectionString =
                    DatabaseConfigurationHelper.NormalizePostgreSqlConnectionString(connectionString);
                services.AddDbContext<PostgreSqlAppDbContext>(options =>
                    options.UseNpgsql(normalizedConnectionString));
                services.AddScoped<AppDbContext>(sp => sp.GetRequiredService<PostgreSqlAppDbContext>());
                break;
        }

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredLength = 8;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<ICaptureRepository, CaptureRepository>();
        services.AddScoped<IPromptTemplateRepository, PromptTemplateRepository>();

        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<DatabaseSeeder>();

        services.AddHttpClient<IGeminiAnalysisService, GeminiAnalysisService>();

        return services;
    }
}
