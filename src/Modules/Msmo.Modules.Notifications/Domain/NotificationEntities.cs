using Msmo.Shared.Persistence;

namespace Msmo.Modules.Notifications.Domain;

public sealed class UserDeviceToken : BaseEntity
{
    public Guid UserId { get; private set; }
    public string FcmToken { get; private set; } = string.Empty;
    public string Platform { get; private set; } = "Android"; // Android | iOS | Web

    private UserDeviceToken() { }

    public static UserDeviceToken Create(Guid userId, string fcmToken, string platform) => new()
    {
        UserId = userId,
        FcmToken = fcmToken.Trim(),
        Platform = platform.Trim()
    };

    public void Reassign(Guid userId, string platform)
    {
        UserId = userId;
        Platform = platform.Trim();
        Touch();
    }
}

public sealed class NotificationItem : BaseEntity
{
    public Guid UserId { get; private set; }
    public string Type { get; private set; } = string.Empty;
    public string TitleAr { get; private set; } = string.Empty;
    public string BodyAr { get; private set; } = string.Empty;
    public string? MetadataJson { get; private set; }
    public bool IsRead { get; private set; }

    private NotificationItem() { }

    public static NotificationItem Create(
        Guid userId,
        string type,
        string titleAr,
        string bodyAr,
        string? metadataJson = null) => new()
    {
        UserId = userId,
        Type = type,
        TitleAr = titleAr,
        BodyAr = bodyAr,
        MetadataJson = metadataJson,
        IsRead = false
    };

    public void MarkRead()
    {
        if (!IsRead)
        {
            IsRead = true;
            Touch();
        }
    }
}
