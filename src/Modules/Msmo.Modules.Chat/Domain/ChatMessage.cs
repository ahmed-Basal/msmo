using Msmo.Shared.Persistence;

namespace Msmo.Modules.Chat.Domain;

public enum MessageDeliveryStatus
{
    Sent = 1,
    Delivered = 2,
    Read = 3
}

public sealed class ChatMessage : BaseEntity
{
    public Guid ConversationId { get; private set; }
    public Guid SenderId { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public MessageDeliveryStatus DeliveryStatus { get; private set; } = MessageDeliveryStatus.Sent;
    public DateTimeOffset SentAt { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }

    private ChatMessage() { }

    public static ChatMessage Create(Guid conversationId, Guid senderId, string content, DateTimeOffset now) => new()
    {
        ConversationId = conversationId,
        SenderId = senderId,
        Content = content.Trim(),
        DeliveryStatus = MessageDeliveryStatus.Sent,
        SentAt = now,
        CreatedAt = now
    };

    public void MarkDelivered(DateTimeOffset now)
    {
        if (DeliveryStatus < MessageDeliveryStatus.Delivered)
        {
            DeliveryStatus = MessageDeliveryStatus.Delivered;
            DeliveredAt = now;
            Touch();
        }
    }

    public void MarkRead(DateTimeOffset now)
    {
        if (DeliveryStatus < MessageDeliveryStatus.Read)
        {
            DeliveryStatus = MessageDeliveryStatus.Read;
            DeliveredAt ??= now;
            ReadAt = now;
            Touch();
        }
    }
}
