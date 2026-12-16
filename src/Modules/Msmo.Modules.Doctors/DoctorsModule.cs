using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Msmo.Modules.Doctors.EventHandlers;
using Msmo.Modules.Doctors.Features;
using Msmo.Modules.Doctors.Infrastructure;
using Msmo.Shared.Contracts;
using Msmo.Shared.Events;
using Msmo.Shared.Persistence;

namespace Msmo.Modules.Doctors;

public static class DoctorsModule
{
    public static IServiceCollection AddDoctorsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<DoctorsDbContext>(configuration, "doctors");
        services.AddScoped<IDoctorScheduleContract, DoctorScheduleContractImpl>();
        services.AddScoped<IDomainEventHandler<DoctorRegisteredEvent>, DoctorRegisteredEventHandler>();
        services.AddValidatorsFromAssemblyContaining<UpdateDoctorProfileValidator>();
        return services;
    }

    public static IEndpointRouteBuilder MapDoctorsEndpoints(this IEndpointRouteBuilder app)
    {
        DoctorsEndpoints.Map(app);
        return app;
    }

    public static async Task EnsureDoctorsDatabaseAsync(this IServiceProvider services, bool isInMemory)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DoctorsDbContext>();
        if (isInMemory)
            await db.Database.EnsureCreatedAsync();
        else
            await db.Database.MigrateAsync();
    }
}
