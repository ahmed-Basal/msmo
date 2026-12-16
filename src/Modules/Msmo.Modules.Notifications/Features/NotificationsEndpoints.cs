using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Notifications.Domain;
using Msmo.Modules.Notifications.Infrastructure;
using Msmo.Shared.Auth;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;

namespace Msmo.Modules.Notifications.Features;

public sealed record RegisterDeviceTokenRequest(string FcmToken, string Platform);

public sealed class RegisterDeviceTokenValidator : AbstractValidator<RegisterDeviceTokenRequest>
{
    public RegisterDeviceTokenValidator()
    {
        RuleFor(x => x.FcmToken).NotEmpty().MaximumLength(512);
        RuleFor(x => x.Platform).Must(p => p is "Android" or "iOS" or "Web");
    }
}

public static class NotificationsEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/notifications")
            .WithTags("Notifications & FCM")
            .RequireAuthorization();

        group.MapPost("/device-tokens", RegisterTokenAsync)
            .AddEndpointFilter<ValidationFilter<RegisterDeviceTokenRequest>>()
            .WithSummary("Register or update Firebase FCM device token");

        group.MapDelete("/device-tokens/{token}", RemoveTokenAsync)
            .WithSummary("Unregister Firebase FCM device token");

        group.MapGet("/", GetNotificationsAsync)
            .WithSummary("Get user's in-app notifications and unread count");

        group.MapPatch("/{id:guid}/read", MarkReadAsync)
            .WithSummary("Mark a notification as read");
    }

    private static async Task<IResult> RegisterTokenAsync(
        RegisterDeviceTokenRequest request,
        ICurrentUser currentUser,
        NotificationsDbContext db,
        CancellationToken ct)
    {
        var existing = await db.DeviceTokens.FirstOrDefaultAsync(t => t.FcmToken == request.FcmToken.Trim(), ct);
        if (existing is not null)
        {
            existing.Reassign(currentUser.UserId, request.Platform);
        }
        else
        {
            db.DeviceTokens.Add(UserDeviceToken.Create(currentUser.UserId, request.FcmToken, request.Platform));
        }

        await db.SaveChangesAsync(ct);
        return Microsoft.AspNetCore.Http.Results.NoContent();
    }

    private static async Task<IResult> RemoveTokenAsync(
        string token,
        ICurrentUser currentUser,
        NotificationsDbContext db,
        CancellationToken ct)
    {
        var existing = await db.DeviceTokens.FirstOrDefaultAsync(
            t => t.FcmToken == token && t.UserId == currentUser.UserId, ct);

        if (existing is not null)
        {
            db.DeviceTokens.Remove(existing);
            await db.SaveChangesAsync(ct);
        }

        return Microsoft.AspNetCore.Http.Results.NoContent();
    }

    private static async Task<IResult> GetNotificationsAsync(
        int page = 1,
        int pageSize = 20,
        ICurrentUser currentUser = null!,
        NotificationsDbContext db = null!,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = db.Notifications.AsNoTracking().Where(n => n.UserId == currentUser.UserId);
        var unreadCount = await query.CountAsync(n => !n.IsRead, ct);
        var items = await query
            .OrderByDescending(n => n.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new
            {
                id = n.Id,
                type = n.Type,
                titleAr = n.TitleAr,
                bodyAr = n.BodyAr,
                metadataJson = n.MetadataJson,
                isRead = n.IsRead,
                createdAt = n.CreatedAt
            })
            .ToListAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new { unreadCount, page, pageSize, items });
    }

    private static async Task<IResult> MarkReadAsync(
        Guid id,
        ICurrentUser currentUser,
        NotificationsDbContext db,
        CancellationToken ct)
    {
        var item = await db.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == currentUser.UserId, ct);
        if (item is null)
            return Error.NotFound("NOTIFICATION_NOT_FOUND", "الإشعار غير موجود.").ToProblem();

        item.MarkRead();
        await db.SaveChangesAsync(ct);
        return Microsoft.AspNetCore.Http.Results.NoContent();
    }
}
