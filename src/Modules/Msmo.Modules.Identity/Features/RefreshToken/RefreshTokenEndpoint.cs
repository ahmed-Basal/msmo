using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Identity.Infrastructure;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;

namespace Msmo.Modules.Identity.Features.RefreshToken;

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed class RefreshTokenValidator : AbstractValidator<RefreshTokenRequest>
{
    public RefreshTokenValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public static class RefreshTokenEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/refresh", HandleAsync)
            .AddEndpointFilter<ValidationFilter<RefreshTokenRequest>>()
            .AllowAnonymous()
            .WithSummary("Rotate refresh token and issue a new JWT access token");
    }

    private static async Task<IResult> HandleAsync(
        RefreshTokenRequest request,
        IdentityDbContext db,
        JwtTokenService jwtService,
        TimeProvider timeProvider,
        CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var hash = JwtTokenService.HashRefreshToken(request.RefreshToken);
        var existing = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (existing is null || !existing.IsActive(now))
        {
            if (existing is { IsRevoked: true })
            {
                // Possible token reuse: revoke all active tokens for that user
                await jwtService.RevokeAllForUserAsync(existing.UserId, ct);
            }
            return Error.Unauthorized("INVALID_REFRESH_TOKEN", "انتهت الجلسة، يرجى تسجيل الدخول مرة أخرى.").ToProblem();
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == existing.UserId, ct);
        if (user is null)
            return Error.Unauthorized("INVALID_REFRESH_TOKEN", "المستخدم غير موجود.").ToProblem();

        var newPair = await jwtService.IssueTokensAsync(user, ct);
        var newHash = JwtTokenService.HashRefreshToken(newPair.RefreshToken);
        var newEntity = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == newHash, ct);
        existing.Revoke(now, newEntity?.Id);
        await db.SaveChangesAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(
            new AuthResponse(newPair.AccessToken, newPair.RefreshToken, newPair.ExpiresAt, UserProfileDto.FromEntity(user)));
    }
}
