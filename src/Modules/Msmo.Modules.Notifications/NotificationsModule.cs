using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Msmo.Modules.Notifications.EventHandlers;
using Msmo.Modules.Notifications.Features;
using Msmo.Modules.Notifications.Infrastructure;
using Msmo.Shared.Events;
using Msmo.Shared.Persistence;

namespace Msmo.Modules.Notifications;

public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<NotificationsDbContext>(configuration, "notifications");
        services.AddScoped<NotificationDispatcherHelper>();
        services.AddScoped<IDomainEventHandler<BookingCreatedEvent>, BookingCreatedNotificationHandler>();
        services.AddScoped<IDomainEventHandler<BookingAcceptedEvent>, BookingAcceptedNotificationHandler>();
        services.AddScoped<IDomainEventHandler<BookingCancelledEvent>, BookingCancelledNotificationHandler>();
        services.AddScoped<IDomainEventHandler<ChatMessageSentEvent>, ChatMessageNotificationHandler>();
        services.AddValidatorsFromAssemblyContaining<RegisterDeviceTokenValidator>();
        return services;
    }

    public static IEndpointRouteBuilder MapNotificationsEndpoints(this IEndpointRouteBuilder app)
    {
        NotificationsEndpoints.Map(app);
        return app;
    }

    public static async Task EnsureNotificationsDatabaseAsync(this IServiceProvider services, bool isInMemory)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        if (isInMemory)
            await db.Database.EnsureCreatedAsync();
        else
            await db.Database.MigrateAsync();
    }
}
