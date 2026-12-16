using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Msmo.Shared.Abstractions;

namespace Msmo.IntegrationTests;

public sealed class CapturingEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailMessage> Messages { get; } = new();

    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        Messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public string GetLastOtpFor(string email)
    {
        var msg = Messages.Reverse().FirstOrDefault(m =>
            string.Equals(m.ToEmail, email, StringComparison.OrdinalIgnoreCase));
        if (msg is null)
            throw new InvalidOperationException($"No email captured for {email}");

        var match = Regex.Match(msg.PlainTextBody ?? msg.HtmlBody, @"\b\d{6}\b");
        if (!match.Success)
            throw new InvalidOperationException($"No 6-digit OTP found in email for {email}");

        return match.Value;
    }
}

public sealed class MsmoWebAppFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPrefix = $"msmo_it_{Guid.NewGuid():N}";
    public CapturingEmailSender EmailCapture { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Provider", "InMemory");
        builder.UseSetting("Database:InMemoryName", _dbPrefix);
        builder.UseSetting("Jwt:SigningKey", "INTEGRATION_TEST_SIGNING_KEY_AT_LEAST_32_CHARS");
        builder.UseSetting("RateLimiting:OtpPermitLimit", "100");
        builder.UseSetting("RateLimiting:AiPermitLimit", "100");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(EmailCapture);
        });
    }
}
