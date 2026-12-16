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

        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        services.AddDbContext<TContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", schemaName)));

        return services;
    }
}
