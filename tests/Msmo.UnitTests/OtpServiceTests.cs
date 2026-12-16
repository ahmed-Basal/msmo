using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Msmo.Modules.Identity.Domain;
using Msmo.Modules.Identity.Infrastructure;
using Msmo.Shared.Abstractions;
using Xunit;

namespace Msmo.UnitTests;

public sealed class OtpServiceTests
{
    private sealed class FakeEmailSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];
        public Task SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class MutableTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    private static IdentityDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"otp_unit_{Guid.NewGuid():N}")
            .Options;
        return new IdentityDbContext(opts);
    }

    private static string ExtractSixDigits(string text)
    {
        var match = System.Text.RegularExpressions.Regex.Match(text, @"\b\d{6}\b");
        Assert.True(match.Success, $"Expected 6-digit OTP in: {text}");
        return match.Value;
    }

    [Fact]
    public async Task IssueAndVerify_WithinTenMinutes_Succeeds()
    {
        await using var db = CreateDb();
        var emailSender = new FakeEmailSender();
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero));
        var service = new OtpService(db, emailSender, clock);

        var user = AppUser.Create("patient@masmo.app", "محمد علي", "Patient");
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var issueResult = await service.IssueAndSendAsync(user, OtpPurpose.EmailVerification, CancellationToken.None);
        Assert.True(issueResult.IsSuccess);
        Assert.Single(emailSender.Sent);

        var code = ExtractSixDigits(emailSender.Sent[0].PlainTextBody!);
        clock.Advance(TimeSpan.FromMinutes(9).Add(TimeSpan.FromSeconds(59)));

        var verifyResult = await service.VerifyAsync(user.Email, code, OtpPurpose.EmailVerification, CancellationToken.None);
        Assert.True(verifyResult.IsSuccess);
    }

    [Fact]
    public async Task Verify_AfterTenMinutes_ReturnsOtpExpired()
    {
        await using var db = CreateDb();
        var emailSender = new FakeEmailSender();
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero));
        var service = new OtpService(db, emailSender, clock);

        var user = AppUser.Create("expired@masmo.app", "سارة حسن", "Patient");
        db.Users.Add(user);
        await db.SaveChangesAsync();

        await service.IssueAndSendAsync(user, OtpPurpose.Login, CancellationToken.None);
        var code = ExtractSixDigits(emailSender.Sent[0].PlainTextBody!);

        clock.Advance(TimeSpan.FromMinutes(10).Add(TimeSpan.FromSeconds(1)));

        var verifyResult = await service.VerifyAsync(user.Email, code, OtpPurpose.Login, CancellationToken.None);
        Assert.True(verifyResult.IsFailure);
        Assert.Equal("OTP_EXPIRED", verifyResult.Error.Code);
    }

    [Fact]
    public async Task Verify_FiveWrongAttempts_LocksOtp()
    {
        await using var db = CreateDb();
        var emailSender = new FakeEmailSender();
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero));
        var service = new OtpService(db, emailSender, clock);

        var user = AppUser.Create("lock@masmo.app", "أحمد محمود", "Patient");
        db.Users.Add(user);
        await db.SaveChangesAsync();

        await service.IssueAndSendAsync(user, OtpPurpose.Login, CancellationToken.None);
        var realCode = ExtractSixDigits(emailSender.Sent[0].PlainTextBody!);
        var wrongCode = realCode == "000000" ? "111111" : "000000";

        for (var i = 0; i < 5; i++)
        {
            var r = await service.VerifyAsync(user.Email, wrongCode, OtpPurpose.Login, CancellationToken.None);
            Assert.True(r.IsFailure);
        }

        var lockedResult = await service.VerifyAsync(user.Email, realCode, OtpPurpose.Login, CancellationToken.None);
        Assert.True(lockedResult.IsFailure);
        Assert.Equal("OTP_LOCKED", lockedResult.Error.Code);
    }

    [Fact]
    public async Task Issue_WithinCooldown_ReturnsTooManyRequests()
    {
        await using var db = CreateDb();
        var emailSender = new FakeEmailSender();
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero));
        var service = new OtpService(db, emailSender, clock);

        var user = AppUser.Create("cool@masmo.app", "د. آسر", "Doctor");
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var first = await service.IssueAndSendAsync(user, OtpPurpose.Login, CancellationToken.None);
        Assert.True(first.IsSuccess);

        clock.Advance(TimeSpan.FromSeconds(30));
        var second = await service.IssueAndSendAsync(user, OtpPurpose.Login, CancellationToken.None);
        Assert.True(second.IsFailure);
        Assert.Equal("OTP_COOLDOWN", second.Error.Code);
    }
}
