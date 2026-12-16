using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Msmo.Shared.Persistence;

public static class DbContextExtensions
{
    public static IServiceCollection AddModuleDbContext<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string schemaName)
        where TContext : DbContext
    {
        var provider = configuration["Database:Provider"];
        if (string.Equals(provider, "InMemory", StringComparison.OrdinalIgnoreCase))
        {
            var dbPrefix = configuration["Database:InMemoryName"] ?? "msmo_test";
            services.AddDbContext<TContext>(options =>
                options.UseInMemoryDatabase($"{dbPrefix}_{schemaName}"));
            return services;
        }

        var rawConn = configuration.GetConnectionString("Default");
        var envDatabaseUrl = configuration["DATABASE_URL"];
        if (!string.IsNullOrWhiteSpace(envDatabaseUrl) &&
            (string.IsNullOrWhiteSpace(rawConn) || rawConn.Contains("Host=localhost", StringComparison.OrdinalIgnoreCase)))
        {
            rawConn = envDatabaseUrl;
        }

        if (string.IsNullOrWhiteSpace(rawConn))
            throw new InvalidOperationException("ConnectionStrings:Default or DATABASE_URL is not configured.");

        var connectionString = NormalizeNpgsqlConnectionString(rawConn);

        services.AddDbContext<TContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", schemaName)));

        return services;
    }

    public static string NormalizeNpgsqlConnectionString(string raw)
    {
        if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return raw;
        }

        var uri = new Uri(raw);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
            SslMode = Npgsql.SslMode.Prefer
        };

        return builder.ConnectionString;
    }
}
