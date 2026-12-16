using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Msmo.Shared.Abstractions;

namespace Msmo.Shared.Infrastructure;

public sealed class FirebaseOptions
{
    public const string SectionName = "Firebase";
    public string CredentialsPath { get; set; } = string.Empty;
    public string CredentialsJson { get; set; } = string.Empty;
}

public sealed class FcmPushNotificationService(
    IOptions<FirebaseOptions> options,
    ILogger<FcmPushNotificationService> logger) : IPushNotificationService
{
    private static readonly Lock AppLock = new();
    private static FirebaseApp? _app;

    public async Task SendToTokensAsync(
        IReadOnlyCollection<string> fcmTokens,
        PushNotificationPayload payload,
        CancellationToken ct = default)
    {
        if (fcmTokens.Count == 0)
            return;

        var messaging = TryGetMessaging(options.Value);
        if (messaging is null)
        {
            logger.LogInformation(
                "[DEV PUSH FALLBACK - FCM] Tokens: {Count} | Title: {Title} | Body: {Body}",
                fcmTokens.Count,
                payload.Title,
                payload.Body);
            return;
        }

        var messages = fcmTokens.Select(token => new Message
        {
            Token = token,
            Notification = new Notification
            {
                Title = payload.Title,
                Body = payload.Body
            },
            Data = payload.Data?.ToDictionary(k => k.Key, v => v.Value)
        }).ToList();

        var response = await messaging.SendEachAsync(messages, ct);
        if (response.FailureCount > 0)
        {
            logger.LogWarning(
                "FCM multicast completed with {SuccessCount} successes and {FailureCount} failures.",
                response.SuccessCount,
                response.FailureCount);
        }
    }

    private FirebaseMessaging? TryGetMessaging(FirebaseOptions opts)
    {
        if (string.IsNullOrWhiteSpace(opts.CredentialsPath) && string.IsNullOrWhiteSpace(opts.CredentialsJson))
            return null;

        lock (AppLock)
        {
            if (_app is null)
            {
                if (FirebaseApp.DefaultInstance is not null)
                {
                    _app = FirebaseApp.DefaultInstance;
                }
                else
                {
                    GoogleCredential credential = !string.IsNullOrWhiteSpace(opts.CredentialsJson)
                        ? CredentialFactory.FromJson<ServiceAccountCredential>(opts.CredentialsJson).ToGoogleCredential()
                        : CredentialFactory.FromFile<ServiceAccountCredential>(opts.CredentialsPath).ToGoogleCredential();

                    _app = FirebaseApp.Create(new AppOptions { Credential = credential });
                }
            }
        }

        return FirebaseMessaging.GetMessaging(_app);
    }
}
