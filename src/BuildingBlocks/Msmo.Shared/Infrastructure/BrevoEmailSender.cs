using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Msmo.Shared.Abstractions;

namespace Msmo.Shared.Infrastructure;

public sealed class BrevoOptions
{
    public const string SectionName = "Brevo";
    public string ApiKey { get; set; } = string.Empty;
    public string SenderEmail { get; set; } = "noreply@masmo.app";
    public string SenderName { get; set; } = "Masmo - مسموع";
}

public sealed class BrevoEmailSender(
    HttpClient httpClient,
    IOptions<BrevoOptions> options,
    ILogger<BrevoEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var opts = options.Value;
        if (string.IsNullOrWhiteSpace(opts.ApiKey))
        {
            logger.LogInformation(
                "[DEV EMAIL FALLBACK - Brevo] To: {ToEmail} | Subject: {Subject} | Body: {Body}",
                message.ToEmail,
                message.Subject,
                message.PlainTextBody ?? message.HtmlBody);
            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        request.Headers.Add("api-key", opts.ApiKey);
        request.Content = JsonContent.Create(new
        {
            sender = new { name = opts.SenderName, email = opts.SenderEmail },
            to = new[] { new { email = message.ToEmail, name = message.ToName } },
            subject = message.Subject,
            htmlContent = message.HtmlBody,
            textContent = message.PlainTextBody
        });

        using var response = await httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            logger.LogError("Brevo email send failed ({StatusCode}): {Body}", response.StatusCode, body);
            throw new InvalidOperationException($"Failed to send email via Brevo: {response.StatusCode}");
        }
    }
}
