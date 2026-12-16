namespace Msmo.Shared.Abstractions;

public sealed record EmailMessage(
    string ToEmail,
    string ToName,
    string Subject,
    string HtmlBody,
    string? PlainTextBody = null);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

public sealed record MediaUploadResult(
    string Url,
    string PublicId,
    long Bytes);

public interface IMediaStorageService
{
    Task<MediaUploadResult> UploadImageAsync(Stream stream, string fileName, string folder, CancellationToken ct = default);
    Task DeleteAsync(string publicId, CancellationToken ct = default);
}

public sealed record PushNotificationPayload(
    string Title,
    string Body,
    IReadOnlyDictionary<string, string>? Data = null);

public interface IPushNotificationService
{
    Task SendToTokensAsync(IReadOnlyCollection<string> fcmTokens, PushNotificationPayload payload, CancellationToken ct = default);
}
