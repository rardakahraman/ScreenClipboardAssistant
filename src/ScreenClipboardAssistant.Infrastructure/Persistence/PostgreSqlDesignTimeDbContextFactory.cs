using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ScreenClipboardAssistant.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for generating and managing PostgreSQL-specific EF Core migrations.
/// </summary>
public sealed class PostgreSqlDesignTimeDbContextFactory : IDesignTimeDbContextFactory<PostgreSqlAppDbContext>
{
    public PostgreSqlAppDbContext CreateDbContext(string[] args)
    {
        var rawConnectionString =
            Environment.GetEnvironmentVariable("POSTGRES_DESIGN_CONNECTION")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=screenclipboard_design;Username=postgres;Password=postgres";

        var normalized = rawConnectionString.StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase)
            ? "Host=localhost;Port=5432;Database=screenclipboard_design;Username=postgres;Password=postgres"
            : DatabaseConfigurationHelper.NormalizePostgreSqlConnectionString(rawConnectionString);

        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlAppDbContext>();
        optionsBuilder.UseNpgsql(normalized);

        return new PostgreSqlAppDbContext(optionsBuilder.Options);
    }
}
