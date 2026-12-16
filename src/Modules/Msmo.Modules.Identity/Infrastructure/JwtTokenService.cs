using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Msmo.Modules.Identity.Domain;

namespace Msmo.Modules.Identity.Infrastructure;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string SigningKey { get; set; } = "DEV_ONLY_FALLBACK_KEY_32_CHARS_MINIMUM_LENGTH";
    public string Issuer { get; set; } = "Masmo.Api";
    public string Audience { get; set; } = "Masmo.Clients";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
}

public sealed record TokenPair(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt);

public sealed class JwtTokenService(
    IdentityDbContext db,
    IOptions<JwtOptions> options,
    TimeProvider timeProvider)
{
    public async Task<TokenPair> IssueTokensAsync(AppUser user, CancellationToken ct)
    {
        var opts = options.Value;
        var now = timeProvider.GetUtcNow();
        var accessExpires = now.AddMinutes(opts.AccessTokenMinutes);

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opts.SigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: opts.Issuer,
            audience: opts.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: accessExpires.UtcDateTime,
            signingCredentials: creds);

        var accessToken = new JwtSecurityTokenHandler().WriteToken(token);

        var rawRefresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var refreshHash = HashRefreshToken(rawRefresh);
        var refreshEntity = Domain.RefreshToken.Create(user.Id, refreshHash, now.AddDays(opts.RefreshTokenDays));
        db.RefreshTokens.Add(refreshEntity);
        await db.SaveChangesAsync(ct);

        return new TokenPair(accessToken, rawRefresh, accessExpires);
    }

    public static string HashRefreshToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToBase64String(bytes);
    }

    public async Task RevokeAllForUserAsync(Guid userId, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var active = await db.RefreshTokens
            .Where(t => t.UserId == userId && !t.IsRevoked)
            .ToListAsync(ct);
        foreach (var t in active)
            t.Revoke(now);
        await db.SaveChangesAsync(ct);
    }
}
