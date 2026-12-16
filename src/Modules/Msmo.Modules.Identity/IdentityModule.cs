using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Msmo.Modules.Identity.Domain;
using Msmo.Modules.Identity.Features.LoginWithPassword;
using Msmo.Modules.Identity.Features.Logout;
using Msmo.Modules.Identity.Features.ProfileSettings;
using Msmo.Modules.Identity.Features.RefreshToken;
using Msmo.Modules.Identity.Features.RegisterDoctor;
using Msmo.Modules.Identity.Features.RegisterPatient;
using Msmo.Modules.Identity.Features.RequestEmailOtp;
using Msmo.Modules.Identity.Features.ResetPassword;
using Msmo.Modules.Identity.Features.VerifyEmailOtp;
using Msmo.Modules.Identity.Infrastructure;
using Msmo.Shared.Contracts;
using Msmo.Shared.Persistence;

namespace Msmo.Modules.Identity;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<IdentityDbContext>(configuration, "identity");
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        services.AddScoped<OtpService>();
        services.AddScoped<JwtTokenService>();
        services.AddScoped<IUserLookupContract, UserLookupContractImpl>();

        services.AddValidatorsFromAssemblyContaining<RegisterPatientValidator>();

        return services;
    }

    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Auth (Email-only & 10-min OTP)");

        RegisterPatientEndpoint.Map(auth);
        RegisterDoctorEndpoint.Map(auth);
        LoginEndpoint.Map(auth);
        RequestEmailOtpEndpoint.Map(auth);
        VerifyEmailOtpEndpoint.Map(auth);
        ResetPasswordEndpoint.Map(auth);
        RefreshTokenEndpoint.Map(auth);
        LogoutEndpoint.Map(auth);

        ProfileEndpoints.Map(app);

        return app;
    }

    public static async Task EnsureIdentityDatabaseAsync(this IServiceProvider services, bool isInMemory)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        if (isInMemory)
            await db.Database.EnsureCreatedAsync();
        else
            await db.Database.MigrateAsync();
    }
}
