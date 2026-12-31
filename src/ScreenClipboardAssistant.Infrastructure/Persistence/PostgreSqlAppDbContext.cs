using Microsoft.EntityFrameworkCore;

namespace ScreenClipboardAssistant.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL-specific EF Core database context holding an isolated PostgreSQL migration set.
/// </summary>
public sealed class PostgreSqlAppDbContext : AppDbContext
{
    public PostgreSqlAppDbContext(DbContextOptions<PostgreSqlAppDbContext> options)
        : base(options)
    {
    }
}
