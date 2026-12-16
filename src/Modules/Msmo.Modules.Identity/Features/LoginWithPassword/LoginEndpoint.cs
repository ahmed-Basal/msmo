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

namespace Msmo.Modules.Identity.Features.LoginWithPassword;

public sealed record LoginRequest(string Email, string Password);

public sealed class LoginValidator : AbstractValidator<LoginRequest>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public static class LoginEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/login", HandleAsync)
            .AddEndpointFilter<ValidationFilter<LoginRequest>>()
            .AllowAnonymous()
            .WithSummary("Sign in with Email and Password");
    }

    private static async Task<IResult> HandleAsync(
        LoginRequest request,
        IdentityDbContext db,
        IPasswordHasher<AppUser> passwordHasher,
        JwtTokenService jwtService,
        CancellationToken ct)
    {
        var normalized = AppUser.NormalizeEmail(request.Email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
        if (user is null)
            return Error.Unauthorized("INVALID_CREDENTIALS", "البريد الإلكتروني أو كلمة السر غير صحيحة.").ToProblem();

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
            return Error.Unauthorized("INVALID_CREDENTIALS", "البريد الإلكتروني أو كلمة السر غير صحيحة.").ToProblem();

        if (!user.IsEmailVerified)
            return Error.Forbidden("EMAIL_NOT_VERIFIED", "يرجى تأكيد بريدك الإلكتروني بالكود المرسل أولاً.").ToProblem();

        var tokens = await jwtService.IssueTokensAsync(user, ct);
        return Microsoft.AspNetCore.Http.Results.Ok(
            new AuthResponse(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresAt, UserProfileDto.FromEntity(user)));
    }
}
