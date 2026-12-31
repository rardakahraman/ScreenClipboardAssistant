using System.Globalization;
using Npgsql;

namespace ScreenClipboardAssistant.Infrastructure.Persistence;

/// <summary>
/// Supported relational database providers for ScreenClipboardAssistant backend persistence.
/// </summary>
public enum DatabaseProviderKind
{
    Sqlite,
    PostgreSql
}

/// <summary>
/// Resolves database provider settings and normalizes cloud PostgreSQL URI connection strings.
/// </summary>
public static class DatabaseConfigurationHelper
{
    public static DatabaseProviderKind ResolveProvider(string? providerSetting)
    {
        if (string.IsNullOrWhiteSpace(providerSetting))
        {
            return DatabaseProviderKind.Sqlite;
        }

        return providerSetting.Trim().ToLowerInvariant() switch
        {
            "sqlite" => DatabaseProviderKind.Sqlite,
            "postgresql" or "postgres" or "npgsql" => DatabaseProviderKind.PostgreSql,
            _ => throw new InvalidOperationException(
                $"Unsupported database provider '{providerSetting.Trim()}'. Supported providers: Sqlite, PostgreSql.")
        };
    }

    public static string NormalizePostgreSqlConnectionString(string rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            throw new InvalidOperationException(
                "PostgreSQL connection string cannot be empty.");
        }

        var trimmed = rawConnectionString.Trim();

        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            var existingBuilder = new NpgsqlConnectionStringBuilder(trimmed);
            if (string.IsNullOrWhiteSpace(existingBuilder.Host))
            {
                throw new InvalidOperationException(
                    "PostgreSQL connection string must specify a Host.");
            }

            if (string.IsNullOrWhiteSpace(existingBuilder.Database))
            {
                throw new InvalidOperationException(
                    "PostgreSQL connection string must specify a Database.");
            }

            return existingBuilder.ConnectionString;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            throw new InvalidOperationException(
                "Invalid PostgreSQL URI connection string format.");
        }

        if (string.IsNullOrWhiteSpace(uri.Host))
        {
            throw new InvalidOperationException(
                "PostgreSQL URI connection string must contain a valid host.");
        }

        var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        if (string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException(
                "PostgreSQL URI connection string must contain a database name in the path.");
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = database,
            SslMode = SslMode.Require
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var userInfoParts = uri.UserInfo.Split(':', 2);
            builder.Username = Uri.UnescapeDataString(userInfoParts[0]);
            if (userInfoParts.Length == 2)
            {
                builder.Password = Uri.UnescapeDataString(userInfoParts[1]);
            }
        }

        ApplyQueryParameters(uri.Query, builder);

        return builder.ConnectionString;
    }

    private static void ApplyQueryParameters(string query, NpgsqlConnectionStringBuilder builder)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return;
        }

        var pairs = query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var pair in pairs)
        {
            var kvp = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(kvp[0]).Trim().ToLowerInvariant();
            var value = kvp.Length == 2 ? Uri.UnescapeDataString(kvp[1]).Trim() : string.Empty;

            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(value))
            {
                continue;
            }

            switch (key)
            {
                case "sslmode":
                case "ssl mode":
                    builder.SslMode = ParseSslMode(value);
                    break;
                case "timeout":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var timeout) && timeout >= 0)
                    {
                        builder.Timeout = timeout;
                    }
                    break;
                case "commandtimeout":
                case "command timeout":
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var cmdTimeout) && cmdTimeout >= 0)
                    {
                        builder.CommandTimeout = cmdTimeout;
                    }
                    break;
                case "pooling":
                    if (bool.TryParse(value, out var pooling))
                    {
                        builder.Pooling = pooling;
                    }
                    break;
                case "searchpath":
                case "search path":
                    builder.SearchPath = value;
                    break;
            }
        }
    }

    private static SslMode ParseSslMode(string value)
    {
        return value.Trim().ToLowerInvariant().Replace("-", string.Empty, StringComparison.Ordinal) switch
        {
            "disable" => SslMode.Disable,
            "allow" => SslMode.Allow,
            "prefer" => SslMode.Prefer,
            "require" => SslMode.Require,
            "verifyca" => SslMode.VerifyCA,
            "verifyfull" => SslMode.VerifyFull,
            _ => SslMode.Require
        };
    }
}
