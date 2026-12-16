using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Identity.Infrastructure;
using Msmo.Shared.Auth;

namespace Msmo.Modules.Identity.Features.Logout;

public sealed record LogoutRequest(string? RefreshToken);

public static class LogoutEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/logout", HandleAsync)
            .RequireAuthorization()
            .WithSummary("Revoke refresh token(s) on logout");
    }

    private static async Task<IResult> HandleAsync(
        [Microsoft.AspNetCore.Mvc.FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] LogoutRequest? request,
        ICurrentUser currentUser,
        IdentityDbContext db,
        JwtTokenService jwtService,
        TimeProvider timeProvider,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request?.RefreshToken))
        {
            var hash = JwtTokenService.HashRefreshToken(request.RefreshToken);
            var token = await db.RefreshTokens.FirstOrDefaultAsync(
                t => t.TokenHash == hash && t.UserId == currentUser.UserId, ct);
            if (token is not null)
            {
                token.Revoke(timeProvider.GetUtcNow());
                await db.SaveChangesAsync(ct);
            }
        }
        else
        {
            await jwtService.RevokeAllForUserAsync(currentUser.UserId, ct);
        }

        return Microsoft.AspNetCore.Http.Results.NoContent();
    }
}
