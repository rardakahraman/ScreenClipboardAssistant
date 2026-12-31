using Npgsql;
using ScreenClipboardAssistant.Infrastructure.Persistence;

namespace ScreenClipboardAssistant.Tests;

public sealed class DatabaseConfigurationTests
{
    [Theory]
    [InlineData(null, DatabaseProviderKind.Sqlite)]
    [InlineData("", DatabaseProviderKind.Sqlite)]
    [InlineData("   ", DatabaseProviderKind.Sqlite)]
    [InlineData("Sqlite", DatabaseProviderKind.Sqlite)]
    [InlineData("sqlite", DatabaseProviderKind.Sqlite)]
    [InlineData("PostgreSql", DatabaseProviderKind.PostgreSql)]
    [InlineData("postgresql", DatabaseProviderKind.PostgreSql)]
    [InlineData("postgres", DatabaseProviderKind.PostgreSql)]
    [InlineData("npgsql", DatabaseProviderKind.PostgreSql)]
    public void ResolveProvider_ReturnsExpectedProvider(string? input, DatabaseProviderKind expected)
    {
        var actual = DatabaseConfigurationHelper.ResolveProvider(input);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("MySql")]
    [InlineData("SqlServer")]
    [InlineData("Oracle")]
    public void ResolveProvider_ThrowsForUnsupportedProvider(string unsupported)
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConfigurationHelper.ResolveProvider(unsupported));

        Assert.Contains("Unsupported database provider", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NormalizePostgreSqlConnectionString_ConvertsRenderPostgresUri_WithDefaultSslRequire()
    {
        const string uri = "postgres://demo_user:demo_pass@dpg-example.oregon-postgres.render.com:5432/screenclipboard";

        var normalized = DatabaseConfigurationHelper.NormalizePostgreSqlConnectionString(uri);
        var builder = new NpgsqlConnectionStringBuilder(normalized);

        Assert.Equal("dpg-example.oregon-postgres.render.com", builder.Host);
        Assert.Equal(5432, builder.Port);
        Assert.Equal("screenclipboard", builder.Database);
        Assert.Equal("demo_user", builder.Username);
        Assert.Equal("demo_pass", builder.Password);
        Assert.Equal(SslMode.Require, builder.SslMode);
    }

    [Fact]
    public void NormalizePostgreSqlConnectionString_ConvertsNeonPostgreSqlUri_WithEncodedCredentialsAndQueryParams()
    {
        const string uri = "postgresql://neon_user:p%40ss%3Aword@ep-cool-host.us-east-2.aws.neon.tech/neondb?sslmode=verify-full&channel_binding=require&timeout=20";

        var normalized = DatabaseConfigurationHelper.NormalizePostgreSqlConnectionString(uri);
        var builder = new NpgsqlConnectionStringBuilder(normalized);

        Assert.Equal("ep-cool-host.us-east-2.aws.neon.tech", builder.Host);
        Assert.Equal(5432, builder.Port);
        Assert.Equal("neondb", builder.Database);
        Assert.Equal("neon_user", builder.Username);
        Assert.Equal("p@ss:word", builder.Password);
        Assert.Equal(SslMode.VerifyFull, builder.SslMode);
        Assert.Equal(20, builder.Timeout);
    }

    [Fact]
    public void NormalizePostgreSqlConnectionString_PreservesKeyValueConnectionString()
    {
        const string raw = "Host=db.supabase.co;Port=6543;Database=postgres;Username=postgres;Password=secret_val;SSL Mode=Require";

        var normalized = DatabaseConfigurationHelper.NormalizePostgreSqlConnectionString(raw);
        var builder = new NpgsqlConnectionStringBuilder(normalized);

        Assert.Equal("db.supabase.co", builder.Host);
        Assert.Equal(6543, builder.Port);
        Assert.Equal("postgres", builder.Database);
        Assert.Equal("postgres", builder.Username);
        Assert.Equal("secret_val", builder.Password);
        Assert.Equal(SslMode.Require, builder.SslMode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("postgres://user:pass@localhost:5432/")]
    [InlineData("postgresql://user:pass@localhost")]
    public void NormalizePostgreSqlConnectionString_ThrowsForInvalidInput(string invalid)
    {
        Assert.Throws<InvalidOperationException>(() =>
            DatabaseConfigurationHelper.NormalizePostgreSqlConnectionString(invalid));
    }
}
