using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Identity.Domain;
using Msmo.Modules.Identity.Infrastructure;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;

namespace Msmo.Modules.Identity.Features.ResetPassword;

public sealed record ResetPasswordRequest(string Email, string Code, string NewPassword);

public sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Code).NotEmpty().Length(6).Matches(@"^\d{6}$");
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8).MaximumLength(128);
    }
}

public static class ResetPasswordEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/password/reset", HandleAsync)
            .AddEndpointFilter<ValidationFilter<ResetPasswordRequest>>()
            .RequireRateLimiting("otp")
            .AllowAnonymous()
            .WithSummary("Reset password using 10-minute Email OTP");
    }

    private static async Task<IResult> HandleAsync(
        ResetPasswordRequest request,
        IdentityDbContext db,
        OtpService otpService,
        IPasswordHasher<AppUser> passwordHasher,
        JwtTokenService jwtService,
        CancellationToken ct)
    {
        var verifyResult = await otpService.VerifyAsync(request.Email, request.Code, OtpPurpose.PasswordReset, ct);
        if (verifyResult.IsFailure)
            return verifyResult.Error.ToProblem();

        var normalized = AppUser.NormalizeEmail(request.Email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
        if (user is null)
            return Error.NotFound("USER_NOT_FOUND", "الحساب غير موجود.").ToProblem();

        user.SetPasswordHash(passwordHasher.HashPassword(user, request.NewPassword));
        user.MarkEmailVerified();
        await db.SaveChangesAsync(ct);

        await jwtService.RevokeAllForUserAsync(user.Id, ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new { message = "تم تغيير كلمة السر بنجاح." });
    }
}
