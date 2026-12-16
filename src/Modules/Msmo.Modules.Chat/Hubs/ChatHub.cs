using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Chat.Domain;
using Msmo.Modules.Chat.Infrastructure;
using Msmo.Shared.Contracts;
using Msmo.Shared.Events;

namespace Msmo.Modules.Chat.Hubs;

[Authorize]
public sealed class ChatHub(
    ChatDbContext db,
    IChatPresenceTracker presence,
    IUserLookupContract userLookup,
    IDomainEventDispatcher dispatcher,
    TimeProvider timeProvider) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        if (userId != Guid.Empty)
        {
            presence.AddConnection(userId, Context.ConnectionId);
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");
        }
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetUserId();
        if (userId != Guid.Empty)
        {
            presence.RemoveConnection(userId, Context.ConnectionId);
        }
        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinConversation(Guid conversationId)
    {
        var userId = GetUserId();
        var conv = await db.Conversations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == conversationId);
        if (conv is null || !conv.IsParticipant(userId))
            throw new HubException("Conversation not found or access denied.");

        await Groups.AddToGroupAsync(Context.ConnectionId, $"conv:{conversationId}");
    }

    public async Task SendMessage(Guid conversationId, string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new HubException("Message content cannot be empty.");

        var senderId = GetUserId();
        var conv = await db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId);
        if (conv is null || !conv.IsParticipant(senderId))
            throw new HubException("Conversation not found or access denied.");

        var now = timeProvider.GetUtcNow();
        var msg = ChatMessage.Create(conv.Id, senderId, content, now);
        var recipientId = conv.GetRecipientId(senderId);

        if (presence.IsOnline(recipientId))
            msg.MarkDelivered(now);

        conv.UpdateLastMessage(msg.Content, now);
        db.Messages.Add(msg);
        await db.SaveChangesAsync();

        var payload = new
        {
            id = msg.Id,
            conversationId = msg.ConversationId,
            senderId = msg.SenderId,
            content = msg.Content,
            deliveryStatus = msg.DeliveryStatus.ToString(),
            sentAt = msg.SentAt
        };

        await Clients.Group($"conv:{conversationId}").SendAsync("MessageReceived", payload);
        await Clients.Group($"user:{recipientId}").SendAsync("MessageReceived", payload);

        if (!presence.IsOnline(recipientId))
        {
            var sender = await userLookup.GetUserByIdAsync(senderId);
            await dispatcher.DispatchAsync(new ChatMessageSentEvent(
                conv.Id,
                msg.Id,
                senderId,
                sender?.FullName ?? "مستخدم",
                recipientId,
                conv.LastMessagePreview ?? msg.Content));
        }
    }

    public async Task AckDelivered(Guid messageId)
    {
        var userId = GetUserId();
        var msg = await db.Messages.FirstOrDefaultAsync(m => m.Id == messageId);
        if (msg is null || msg.SenderId == userId)
            return;

        var conv = await db.Conversations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == msg.ConversationId);
        if (conv is null || !conv.IsParticipant(userId))
            return;

        msg.MarkDelivered(timeProvider.GetUtcNow());
        await db.SaveChangesAsync();

        await Clients.Group($"conv:{msg.ConversationId}").SendAsync("MessageStatusUpdated", new
        {
            messageId = msg.Id,
            conversationId = msg.ConversationId,
            deliveryStatus = msg.DeliveryStatus.ToString(),
            deliveredAt = msg.DeliveredAt
        });
    }

    public async Task MarkRead(Guid conversationId)
    {
        var userId = GetUserId();
        var conv = await db.Conversations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == conversationId);
        if (conv is null || !conv.IsParticipant(userId))
            return;

        var now = timeProvider.GetUtcNow();
        var unread = await db.Messages
            .Where(m => m.ConversationId == conversationId && m.SenderId != userId && m.DeliveryStatus != MessageDeliveryStatus.Read)
            .ToListAsync();

        if (unread.Count == 0)
            return;

        foreach (var m in unread)
            m.MarkRead(now);

        await db.SaveChangesAsync();

        await Clients.Group($"conv:{conversationId}").SendAsync("MessageStatusUpdated", new
        {
            conversationId,
            messageIds = unread.Select(u => u.Id).ToList(),
            deliveryStatus = MessageDeliveryStatus.Read.ToString(),
            readAt = now
        });
    }

    private Guid GetUserId()
    {
        var raw = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? Context.User?.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id) ? id : Guid.Empty;
    }
}
