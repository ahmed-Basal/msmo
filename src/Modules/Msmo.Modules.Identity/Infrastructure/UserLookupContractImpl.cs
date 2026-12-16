using Microsoft.EntityFrameworkCore;
using Msmo.Shared.Contracts;

namespace Msmo.Modules.Identity.Infrastructure;

public sealed class UserLookupContractImpl(IdentityDbContext db) : IUserLookupContract
{
    public async Task<UserSummaryDto?> GetUserByIdAsync(Guid userId, CancellationToken ct = default)
    {
        return await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserSummaryDto(u.Id, u.Email, u.FullName, u.Role, u.AvatarUrl, u.Language, u.NotificationsEnabled))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, UserSummaryDto>> GetUsersByIdsAsync(
        IEnumerable<Guid> userIds,
        CancellationToken ct = default)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<Guid, UserSummaryDto>();

        var users = await db.Users
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new UserSummaryDto(u.Id, u.Email, u.FullName, u.Role, u.AvatarUrl, u.Language, u.NotificationsEnabled))
            .ToListAsync(ct);

        return users.ToDictionary(u => u.Id);
    }

    public async Task<bool> IsNotificationsEnabledAsync(Guid userId, CancellationToken ct = default)
    {
        return await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.NotificationsEnabled)
            .FirstOrDefaultAsync(ct);
    }
}
