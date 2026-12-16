using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Identity.Domain;
using Msmo.Modules.Identity.Infrastructure;
using Msmo.Shared.Auth;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;

namespace Msmo.Modules.Identity.Features.RegisterPatient;

public sealed record RegisterPatientRequest(string FullName, string Email, string Password);

public sealed class RegisterPatientValidator : AbstractValidator<RegisterPatientRequest>
{
    public RegisterPatientValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
    }
}

public static class RegisterPatientEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/register/patient", HandleAsync)
            .AddEndpointFilter<ValidationFilter<RegisterPatientRequest>>()
            .AllowAnonymous()
            .WithSummary("Register a new Patient account (Email-only) and send 10-minute verification OTP");
    }

    private static async Task<IResult> HandleAsync(
        RegisterPatientRequest request,
        IdentityDbContext db,
        IPasswordHasher<AppUser> passwordHasher,
        OtpService otpService,
        CancellationToken ct)
    {
        var normalized = AppUser.NormalizeEmail(request.Email);
        var exists = await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct);
        if (exists)
            return Error.Conflict("EMAIL_ALREADY_EXISTS", "هذا البريد الإلكتروني مسجل بالفعل.").ToProblem();

        var user = AppUser.Create(request.Email, request.FullName, AppRoles.Patient, isEmailVerified: false);
        user.SetPasswordHash(passwordHasher.HashPassword(user, request.Password));

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        var otpResult = await otpService.IssueAndSendAsync(user, OtpPurpose.EmailVerification, ct);
        if (otpResult.IsFailure)
            return otpResult.Error.ToProblem();

        return Microsoft.AspNetCore.Http.Results.Accepted(
            value: new OtpRequestedResponse(
                "تم إرسال كود التأكيد إلى بريدك الإلكتروني (صالح لمدة 10 دقائق).",
                (int)EmailOtpCode.ValidityDuration.TotalSeconds,
                (int)EmailOtpCode.ResendCooldown.TotalSeconds));
    }
}
