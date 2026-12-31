using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ScreenClipboardAssistant.Domain.Entities;
using ScreenClipboardAssistant.Infrastructure.Identity;

namespace ScreenClipboardAssistant.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core database context combining ASP.NET Core Identity with ScreenClipboardAssistant domain entities.
/// </summary>
public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    protected AppDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<CaptureRecord> CaptureRecords => Set<CaptureRecord>();
    public DbSet<CaptureImage> CaptureImages => Set<CaptureImage>();
    public DbSet<PromptTemplate> PromptTemplates => Set<PromptTemplate>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // SQLite does not natively support ORDER BY on DateTimeOffset columns; store as sortable binary longs.
        if (Database.IsSqlite())
        {
            var converter = new DateTimeOffsetToBinaryConverter();
            foreach (var entityType in builder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties())
                {
                    if (property.ClrType == typeof(DateTimeOffset) || property.ClrType == typeof(DateTimeOffset?))
                    {
                        property.SetValueConverter(converter);
                    }
                }
            }
        }
    }
}
