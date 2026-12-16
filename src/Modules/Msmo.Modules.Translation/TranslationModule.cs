using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Msmo.Modules.Translation.Features;
using Msmo.Modules.Translation.Infrastructure;
using Msmo.Shared.Persistence;

namespace Msmo.Modules.Translation;

public static class TranslationModule
{
    public static IServiceCollection AddTranslationModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<TranslationDbContext>(configuration, "translation");
        services.Configure<AiServiceOptions>(configuration.GetSection(AiServiceOptions.SectionName));

        services.AddHttpClient<IPythonAiClient, PythonAiClient>((sp, client) =>
        {
            var timeout = configuration.GetValue<int?>("AiService:TimeoutSeconds") ?? 30;
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(timeout, 5, 120));
        });

        services.AddValidatorsFromAssemblyContaining<TextToSignValidator>();
        return services;
    }

    public static IEndpointRouteBuilder MapTranslationEndpoints(this IEndpointRouteBuilder app)
    {
        TranslationEndpoints.Map(app);
        return app;
    }

    public static async Task EnsureTranslationDatabaseAsync(this IServiceProvider services, bool isInMemory)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TranslationDbContext>();
        if (isInMemory)
            await db.Database.EnsureCreatedAsync();
        else
            await db.Database.MigrateAsync();
    }
}
