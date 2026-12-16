using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Msmo.Modules.Dictionary.Features;
using Msmo.Modules.Dictionary.Infrastructure;
using Msmo.Shared.Persistence;

namespace Msmo.Modules.Dictionary;

public static class DictionaryModule
{
    public static IServiceCollection AddDictionaryModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<DictionaryDbContext>(configuration, "dictionary");
        return services;
    }

    public static IEndpointRouteBuilder MapDictionaryEndpoints(this IEndpointRouteBuilder app)
    {
        DictionaryEndpoints.Map(app);
        return app;
    }

    public static async Task EnsureDictionaryDatabaseAsync(this IServiceProvider services, bool isInMemory)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DictionaryDbContext>();
        if (isInMemory)
            await db.Database.EnsureCreatedAsync();
        else
            await db.Database.MigrateAsync();

        await DictionarySeeder.SeedAsync(db);
    }
}
