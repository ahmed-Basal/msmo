using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Identity.Domain;
using Msmo.Modules.Identity.Infrastructure;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;

namespace Msmo.Modules.Identity.Features.VerifyEmailOtp;

public sealed record VerifyEmailOtpRequest(string Email, string Code, OtpPurpose Purpose);

public sealed class VerifyEmailOtpValidator : AbstractValidator<VerifyEmailOtpRequest>
{
    public VerifyEmailOtpValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Code).NotEmpty().Length(6).Matches(@"^\d{6}$");
        RuleFor(x => x.Purpose)
            .Must(p => p is OtpPurpose.EmailVerification or OtpPurpose.Login)
            .WithMessage("Purpose must be EmailVerification or Login.");
    }
}

public static class VerifyEmailOtpEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/otp/verify", HandleAsync)
            .AddEndpointFilter<ValidationFilter<VerifyEmailOtpRequest>>()
            .RequireRateLimiting("otp")
            .AllowAnonymous()
            .WithSummary("Verify 6-digit Email OTP (10-min TTL) and sign in with JWT");
    }

    private static async Task<IResult> HandleAsync(
        VerifyEmailOtpRequest request,
        IdentityDbContext db,
        OtpService otpService,
        JwtTokenService jwtService,
        CancellationToken ct)
    {
        var verifyResult = await otpService.VerifyAsync(request.Email, request.Code, request.Purpose, ct);
        if (verifyResult.IsFailure)
            return verifyResult.Error.ToProblem();

        var normalized = AppUser.NormalizeEmail(request.Email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
        if (user is null)
            return Error.NotFound("USER_NOT_FOUND", "الحساب غير موجود.").ToProblem();

        user.MarkEmailVerified();
        await db.SaveChangesAsync(ct);

        var tokens = await jwtService.IssueTokensAsync(user, ct);
        return Microsoft.AspNetCore.Http.Results.Ok(
            new AuthResponse(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresAt, UserProfileDto.FromEntity(user)));
    }
}
