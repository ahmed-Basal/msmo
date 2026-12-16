using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Notifications.Domain;
using Msmo.Modules.Notifications.Infrastructure;
using Msmo.Shared.Abstractions;
using Msmo.Shared.Auth;
using Msmo.Shared.Contracts;
using Msmo.Shared.Events;

namespace Msmo.Modules.Notifications.EventHandlers;

public sealed class NotificationDispatcherHelper(
    NotificationsDbContext db,
    IUserLookupContract userLookup,
    IPushNotificationService fcm)
{
    public async Task NotifyAsync(
        Guid targetUserId,
        string type,
        string titleAr,
        string bodyAr,
        object metadata,
        CancellationToken ct)
    {
        var metaJson = JsonSerializer.Serialize(metadata);
        var item = NotificationItem.Create(targetUserId, type, titleAr, bodyAr, metaJson);
        db.Notifications.Add(item);
        await db.SaveChangesAsync(ct);

        var enabled = await userLookup.IsNotificationsEnabledAsync(targetUserId, ct);
        if (!enabled)
            return;

        var tokens = await db.DeviceTokens
            .AsNoTracking()
            .Where(t => t.UserId == targetUserId)
            .Select(t => t.FcmToken)
            .ToListAsync(ct);

        if (tokens.Count == 0)
            return;

        var data = new Dictionary<string, string>
        {
            ["type"] = type,
            ["notificationId"] = item.Id.ToString(),
            ["metadata"] = metaJson
        };

        await fcm.SendToTokensAsync(tokens, new PushNotificationPayload(titleAr, bodyAr, data), ct);
    }
}

public sealed class BookingCreatedNotificationHandler(NotificationDispatcherHelper helper)
    : IDomainEventHandler<BookingCreatedEvent>
{
    public Task HandleAsync(BookingCreatedEvent e, CancellationToken ct) =>
        helper.NotifyAsync(
            e.DoctorId,
            "BookingCreated",
            "حجز جديد",
            $"طلب حجز جديد من {e.PatientName} بتاريخ {e.ScheduledAt:yyyy-MM-dd HH:mm}.",
            new { e.BookingId, e.PatientId, e.ScheduledAt },
            ct);
}

public sealed class BookingAcceptedNotificationHandler(NotificationDispatcherHelper helper)
    : IDomainEventHandler<BookingAcceptedEvent>
{
    public Task HandleAsync(BookingAcceptedEvent e, CancellationToken ct) =>
        helper.NotifyAsync(
            e.PatientId,
            "BookingAccepted",
            "تم قبول الحجز",
            $"وافق {e.DoctorName} على موعدك بتاريخ {e.ScheduledAt:yyyy-MM-dd HH:mm}.",
            new { e.BookingId, e.DoctorId, e.ScheduledAt },
            ct);
}

public sealed class BookingCancelledNotificationHandler(NotificationDispatcherHelper helper)
    : IDomainEventHandler<BookingCancelledEvent>
{
    public Task HandleAsync(BookingCancelledEvent e, CancellationToken ct)
    {
        var targetId = e.CancelledByRole == AppRoles.Doctor ? e.PatientId : e.DoctorId;
        return helper.NotifyAsync(
            targetId,
            "BookingCancelled",
            "تم إلغاء الحجز",
            $"تم إلغاء موعد {e.ScheduledAt:yyyy-MM-dd HH:mm} بواسطة {e.ActorName}.",
            new { e.BookingId, e.CancelledByRole, e.ScheduledAt },
            ct);
    }
}

public sealed class ChatMessageNotificationHandler(NotificationDispatcherHelper helper)
    : IDomainEventHandler<ChatMessageSentEvent>
{
    public Task HandleAsync(ChatMessageSentEvent e, CancellationToken ct) =>
        helper.NotifyAsync(
            e.RecipientId,
            "NewMessage",
            $"رسالة جديدة من {e.SenderName}",
            e.Preview,
            new { e.ConversationId, e.MessageId, e.SenderId },
            ct);
}
