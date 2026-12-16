using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Identity.Domain;
using Msmo.Modules.Identity.Infrastructure;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;

namespace Msmo.Modules.Identity.Features.RequestEmailOtp;

public sealed record RequestEmailOtpRequest(string Email, OtpPurpose Purpose);

public sealed class RequestEmailOtpValidator : AbstractValidator<RequestEmailOtpRequest>
{
    public RequestEmailOtpValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Purpose).IsInEnum();
    }
}

public static class RequestEmailOtpEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/otp/request", HandleAsync)
            .AddEndpointFilter<ValidationFilter<RequestEmailOtpRequest>>()
            .RequireRateLimiting("otp")
            .AllowAnonymous()
            .WithSummary("Request a 6-digit Email OTP valid for 10 minutes");
    }

    private static async Task<IResult> HandleAsync(
        RequestEmailOtpRequest request,
        IdentityDbContext db,
        OtpService otpService,
        CancellationToken ct)
    {
        var normalized = AppUser.NormalizeEmail(request.Email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);

        if (user is null)
        {
            // Anti-enumeration: always return 202 for PasswordReset & Login
            return Microsoft.AspNetCore.Http.Results.Accepted(
                value: new OtpRequestedResponse(
                    "إذا كان البريد الإلكتروني مسجلاً، فسيصلك كود مكون من 6 أرقام صالح لمدة 10 دقائق.",
                    (int)EmailOtpCode.ValidityDuration.TotalSeconds,
                    (int)EmailOtpCode.ResendCooldown.TotalSeconds));
        }

        var result = await otpService.IssueAndSendAsync(user, request.Purpose, ct);
        if (result.IsFailure)
            return result.Error.ToProblem();

        return Microsoft.AspNetCore.Http.Results.Accepted(
            value: new OtpRequestedResponse(
                "تم إرسال الكود إلى بريدك الإلكتروني (صالح لمدة 10 دقائق).",
                (int)EmailOtpCode.ValidityDuration.TotalSeconds,
                (int)EmailOtpCode.ResendCooldown.TotalSeconds));
    }
}
