using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Identity.Domain;
using Msmo.Modules.Identity.Infrastructure;
using Msmo.Shared.Auth;
using Msmo.Shared.Events;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;

namespace Msmo.Modules.Identity.Features.RegisterDoctor;

public sealed record RegisterDoctorRequest(
    string FullName,
    string Email,
    string Password,
    string Specialty,
    string Title,
    string? ClinicAddress,
    string? ClinicHoursSummary,
    string? ClinicPhone,
    decimal ConsultationFee);

public sealed class RegisterDoctorValidator : AbstractValidator<RegisterDoctorRequest>
{
    public RegisterDoctorValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
        RuleFor(x => x.Specialty).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Title)
            .Must(t => t is "Consultant" or "Specialist")
            .WithMessage("Title must be Consultant or Specialist.");
        RuleFor(x => x.ConsultationFee).GreaterThanOrEqualTo(0);
    }
}

public static class RegisterDoctorEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/register/doctor", HandleAsync)
            .AddEndpointFilter<ValidationFilter<RegisterDoctorRequest>>()
            .AllowAnonymous()
            .WithSummary("Register a new Doctor account + clinic info (Email-only) and send 10-minute verification OTP");
    }

    private static async Task<IResult> HandleAsync(
        RegisterDoctorRequest request,
        IdentityDbContext db,
        IPasswordHasher<AppUser> passwordHasher,
        OtpService otpService,
        IDomainEventDispatcher dispatcher,
        CancellationToken ct)
    {
        var normalized = AppUser.NormalizeEmail(request.Email);
        var exists = await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct);
        if (exists)
            return Error.Conflict("EMAIL_ALREADY_EXISTS", "هذا البريد الإلكتروني مسجل بالفعل.").ToProblem();

        var user = AppUser.Create(request.Email, request.FullName, AppRoles.Doctor, isEmailVerified: false);
        user.SetPasswordHash(passwordHasher.HashPassword(user, request.Password));

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        await dispatcher.DispatchAsync(
            new DoctorRegisteredEvent(
                user.Id,
                user.FullName,
                request.Title,
                request.Specialty,
                request.ClinicAddress,
                request.ClinicHoursSummary,
                request.ClinicPhone,
                request.ConsultationFee),
            ct);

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
