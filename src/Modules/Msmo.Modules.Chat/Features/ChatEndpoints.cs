using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Chat.Domain;
using Msmo.Modules.Chat.Hubs;
using Msmo.Modules.Chat.Infrastructure;
using Msmo.Shared.Auth;
using Msmo.Shared.Contracts;
using Msmo.Shared.Events;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;

namespace Msmo.Modules.Chat.Features;

public sealed record SendMessageRequest(string Content);

public sealed class SendMessageValidator : AbstractValidator<SendMessageRequest>
{
    public SendMessageValidator()
    {
        RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
    }
}

public static class ChatEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/chats")
            .WithTags("Chat (Patient <-> Doctor)")
            .RequireAuthorization();

        group.MapGet("/", GetConversationsAsync)
            .WithSummary("List conversations for current user");

        group.MapPost("/with/{otherUserId:guid}", GetOrCreateConversationAsync)
            .WithSummary("Get or create conversation between Patient and Doctor");

        group.MapGet("/{conversationId:guid}/messages", GetMessagesAsync)
            .WithSummary("Get paginated messages in a conversation");

        group.MapPost("/{conversationId:guid}/messages", SendMessageAsync)
            .AddEndpointFilter<ValidationFilter<SendMessageRequest>>()
            .WithSummary("Send message via REST (broadcasts on SignalR + FCM push if offline)");

        group.MapPost("/{conversationId:guid}/read", MarkConversationReadAsync)
            .WithSummary("Mark all incoming messages in a conversation as Read");
    }

    private static async Task<IResult> GetConversationsAsync(
        ICurrentUser currentUser,
        ChatDbContext db,
        IUserLookupContract userLookup,
        CancellationToken ct)
    {
        var uid = currentUser.UserId;
        var convs = await db.Conversations
            .AsNoTracking()
            .Where(c => c.PatientId == uid || c.DoctorId == uid)
            .OrderByDescending(c => c.LastMessageAt ?? c.CreatedAt)
            .ToListAsync(ct);

        var peerIds = convs.Select(c => c.PatientId == uid ? c.DoctorId : c.PatientId).Distinct().ToList();
        var peers = await userLookup.GetUsersByIdsAsync(peerIds, ct);

        var convIds = convs.Select(c => c.Id).ToList();
        var unreadCounts = await db.Messages
            .AsNoTracking()
            .Where(m => convIds.Contains(m.ConversationId) && m.SenderId != uid && m.DeliveryStatus != MessageDeliveryStatus.Read)
            .GroupBy(m => m.ConversationId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var result = convs.Select(c =>
        {
            var peerId = c.PatientId == uid ? c.DoctorId : c.PatientId;
            peers.TryGetValue(peerId, out var peer);
            return new
            {
                id = c.Id,
                peerId,
                peerName = peer?.FullName ?? "مستخدم",
                peerRole = peer?.Role ?? string.Empty,
                peerAvatarUrl = peer?.AvatarUrl,
                lastMessagePreview = c.LastMessagePreview,
                lastMessageAt = c.LastMessageAt,
                unreadCount = unreadCounts.GetValueOrDefault(c.Id, 0)
            };
        });

        return Microsoft.AspNetCore.Http.Results.Ok(result);
    }

    private static async Task<IResult> GetOrCreateConversationAsync(
        Guid otherUserId,
        ICurrentUser currentUser,
        ChatDbContext db,
        IUserLookupContract userLookup,
        CancellationToken ct)
    {
        if (otherUserId == currentUser.UserId)
            return Error.Validation("INVALID_PEER", "لا يمكنك بدء محادثة مع نفسك.").ToProblem();

        var otherUser = await userLookup.GetUserByIdAsync(otherUserId, ct);
        if (otherUser is null)
            return Error.NotFound("USER_NOT_FOUND", "المستخدم غير موجود.").ToProblem();

        if (string.Equals(otherUser.Role, currentUser.Role, StringComparison.OrdinalIgnoreCase))
            return Error.Validation("INVALID_PEER_ROLE", "المحادثة مسموحة فقط بين مريض ودكتور.").ToProblem();

        var (patientId, doctorId) = currentUser.Role == AppRoles.Patient
            ? (currentUser.UserId, otherUserId)
            : (otherUserId, currentUser.UserId);

        var existing = await db.Conversations
            .FirstOrDefaultAsync(c => c.PatientId == patientId && c.DoctorId == doctorId, ct);

        if (existing is not null)
            return Microsoft.AspNetCore.Http.Results.Ok(new { id = existing.Id, patientId, doctorId });

        var conv = Conversation.Create(patientId, doctorId);
        db.Conversations.Add(conv);
        await db.SaveChangesAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Created($"/api/chats/{conv.Id}", new { id = conv.Id, patientId, doctorId });
    }

    private static async Task<IResult> GetMessagesAsync(
        Guid conversationId,
        int page = 1,
        int pageSize = 30,
        ICurrentUser currentUser = null!,
        ChatDbContext db = null!,
        CancellationToken ct = default)
    {
        var conv = await db.Conversations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == conversationId, ct);
        if (conv is null || !conv.IsParticipant(currentUser.UserId))
            return Error.Forbidden("FORBIDDEN", "المحادثة غير موجودة أو غير مصرح بها.").ToProblem();

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var total = await db.Messages.CountAsync(m => m.ConversationId == conversationId, ct);
        var items = await db.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.SentAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .OrderBy(m => m.SentAt)
            .Select(m => new
            {
                id = m.Id,
                conversationId = m.ConversationId,
                senderId = m.SenderId,
                content = m.Content,
                deliveryStatus = m.DeliveryStatus.ToString(),
                sentAt = m.SentAt,
                deliveredAt = m.DeliveredAt,
                readAt = m.ReadAt
            })
            .ToListAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new { total, page, pageSize, items });
    }

    private static async Task<IResult> SendMessageAsync(
        Guid conversationId,
        SendMessageRequest request,
        ICurrentUser currentUser,
        ChatDbContext db,
        IChatPresenceTracker presence,
        IHubContext<ChatHub> hubContext,
        IUserLookupContract userLookup,
        IDomainEventDispatcher dispatcher,
        TimeProvider timeProvider,
        CancellationToken ct)
    {
        var conv = await db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId, ct);
        if (conv is null || !conv.IsParticipant(currentUser.UserId))
            return Error.Forbidden("FORBIDDEN", "المحادثة غير موجودة أو غير مصرح بها.").ToProblem();

        var now = timeProvider.GetUtcNow();
        var msg = ChatMessage.Create(conv.Id, currentUser.UserId, request.Content, now);
        var recipientId = conv.GetRecipientId(currentUser.UserId);

        if (presence.IsOnline(recipientId))
            msg.MarkDelivered(now);

        conv.UpdateLastMessage(msg.Content, now);
        db.Messages.Add(msg);
        await db.SaveChangesAsync(ct);

        var payload = new
        {
            id = msg.Id,
            conversationId = msg.ConversationId,
            senderId = msg.SenderId,
            content = msg.Content,
            deliveryStatus = msg.DeliveryStatus.ToString(),
            sentAt = msg.SentAt
        };

        await hubContext.Clients.Group($"conv:{conversationId}").SendAsync("MessageReceived", payload, ct);
        await hubContext.Clients.Group($"user:{recipientId}").SendAsync("MessageReceived", payload, ct);

        if (!presence.IsOnline(recipientId))
        {
            var sender = await userLookup.GetUserByIdAsync(currentUser.UserId, ct);
            await dispatcher.DispatchAsync(new ChatMessageSentEvent(
                conv.Id,
                msg.Id,
                currentUser.UserId,
                sender?.FullName ?? currentUser.Email,
                recipientId,
                conv.LastMessagePreview ?? msg.Content), ct);
        }

        return Microsoft.AspNetCore.Http.Results.Created($"/api/chats/{conversationId}/messages", payload);
    }

    private static async Task<IResult> MarkConversationReadAsync(
        Guid conversationId,
        ICurrentUser currentUser,
        ChatDbContext db,
        IHubContext<ChatHub> hubContext,
        TimeProvider timeProvider,
        CancellationToken ct)
    {
        var conv = await db.Conversations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == conversationId, ct);
        if (conv is null || !conv.IsParticipant(currentUser.UserId))
            return Error.Forbidden("FORBIDDEN", "المحادثة غير موجودة أو غير مصرح بها.").ToProblem();

        var now = timeProvider.GetUtcNow();
        var unread = await db.Messages
            .Where(m => m.ConversationId == conversationId && m.SenderId != currentUser.UserId && m.DeliveryStatus != MessageDeliveryStatus.Read)
            .ToListAsync(ct);

        if (unread.Count > 0)
        {
            foreach (var m in unread)
                m.MarkRead(now);
            await db.SaveChangesAsync(ct);

            await hubContext.Clients.Group($"conv:{conversationId}").SendAsync("MessageStatusUpdated", new
            {
                conversationId,
                messageIds = unread.Select(u => u.Id).ToList(),
                deliveryStatus = MessageDeliveryStatus.Read.ToString(),
                readAt = now
            }, ct);
        }

        return Microsoft.AspNetCore.Http.Results.Ok(new { markedCount = unread.Count });
    }
}
