using Msmo.Shared.Persistence;

namespace Msmo.Modules.Chat.Domain;

public sealed class Conversation : BaseEntity
{
    public Guid PatientId { get; private set; }
    public Guid DoctorId { get; private set; }
    public string? LastMessagePreview { get; private set; }
    public DateTimeOffset? LastMessageAt { get; private set; }

    public List<ChatMessage> Messages { get; private set; } = [];

    private Conversation() { }

    public static Conversation Create(Guid patientId, Guid doctorId) => new()
    {
        PatientId = patientId,
        DoctorId = doctorId
    };

    public bool IsParticipant(Guid userId) => PatientId == userId || DoctorId == userId;

    public Guid GetRecipientId(Guid senderId) => senderId == PatientId ? DoctorId : PatientId;

    public void UpdateLastMessage(string content, DateTimeOffset sentAt)
    {
        LastMessagePreview = content.Length > 100 ? content[..100] : content;
        LastMessageAt = sentAt;
        Touch();
    }
}
