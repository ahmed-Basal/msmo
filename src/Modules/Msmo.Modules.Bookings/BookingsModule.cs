using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Msmo.Modules.Bookings.Features;
using Msmo.Modules.Bookings.Infrastructure;
using Msmo.Shared.Contracts;
using Msmo.Shared.Persistence;

namespace Msmo.Modules.Bookings;

public static class BookingsModule
{
    public static IServiceCollection AddBookingsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<BookingsDbContext>(configuration, "bookings");
        services.AddScoped<IBookingSlotQueryContract, BookingSlotQueryContractImpl>();
        services.AddValidatorsFromAssemblyContaining<CreateBookingValidator>();
        return services;
    }

    public static IEndpointRouteBuilder MapBookingsEndpoints(this IEndpointRouteBuilder app)
    {
        BookingsEndpoints.Map(app);
        return app;
    }

    public static async Task EnsureBookingsDatabaseAsync(this IServiceProvider services, bool isInMemory)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BookingsDbContext>();
        if (isInMemory)
            await db.Database.EnsureCreatedAsync();
        else
            await db.Database.MigrateAsync();
    }
}
