using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Msmo.Shared.Abstractions;
using Msmo.Shared.Auth;
using Msmo.Shared.Events;
using Msmo.Shared.Infrastructure;

namespace Msmo.Shared;

public static class SharedServiceCollectionExtensions
{
    public static IServiceCollection AddMsmoShared(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddScoped<IDomainEventDispatcher, InProcessDomainEventDispatcher>();

        services.Configure<BrevoOptions>(configuration.GetSection(BrevoOptions.SectionName));
        services.Configure<CloudinaryOptions>(configuration.GetSection(CloudinaryOptions.SectionName));
        services.Configure<FirebaseOptions>(configuration.GetSection(FirebaseOptions.SectionName));

        services.AddHttpClient<IEmailSender, BrevoEmailSender>();
        services.AddSingleton<IMediaStorageService, CloudinaryMediaStorageService>();
        services.AddSingleton<IPushNotificationService, FcmPushNotificationService>();

        return services;
    }
}
