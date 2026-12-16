using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Msmo.Modules.Chat.Features;
using Msmo.Modules.Chat.Hubs;
using Msmo.Modules.Chat.Infrastructure;
using Msmo.Shared.Persistence;

namespace Msmo.Modules.Chat;

public static class ChatModule
{
    public static IServiceCollection AddChatModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<ChatDbContext>(configuration, "chat");
        services.AddSingleton<IChatPresenceTracker, InMemoryChatPresenceTracker>();
        services.AddValidatorsFromAssemblyContaining<SendMessageValidator>();
        return services;
    }

    public static IEndpointRouteBuilder MapChatEndpoints(this IEndpointRouteBuilder app)
    {
        ChatEndpoints.Map(app);
        app.MapHub<ChatHub>("/hubs/chat");
        return app;
    }

    public static async Task EnsureChatDatabaseAsync(this IServiceProvider services, bool isInMemory)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
        if (isInMemory)
            await db.Database.EnsureCreatedAsync();
        else
            await db.Database.MigrateAsync();
    }
}
