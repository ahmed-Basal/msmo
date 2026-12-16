using Msmo.Shared.Persistence;

namespace Msmo.Modules.Identity.Domain;

public enum OtpPurpose
{
    EmailVerification = 1,
    Login = 2,
    PasswordReset = 3
}

public sealed class EmailOtpCode : BaseEntity
{
    public static readonly TimeSpan ValidityDuration = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    public const int MaxFailedAttempts = 5;

    public Guid UserId { get; private set; }
    public string NormalizedEmail { get; private set; } = string.Empty;
    public string CodeHash { get; private set; } = string.Empty;
    public string Salt { get; private set; } = string.Empty;
    public OtpPurpose Purpose { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public int FailedAttempts { get; private set; }
    public bool IsUsed { get; private set; }
    public DateTimeOffset? UsedAt { get; private set; }

    private EmailOtpCode() { }

    public static EmailOtpCode Create(
        Guid userId,
        string normalizedEmail,
        string codeHash,
        string salt,
        OtpPurpose purpose,
        DateTimeOffset now)
    {
        return new EmailOtpCode
        {
            UserId = userId,
            NormalizedEmail = normalizedEmail,
            CodeHash = codeHash,
            Salt = salt,
            Purpose = purpose,
            CreatedAt = now,
            ExpiresAt = now.Add(ValidityDuration),
            FailedAttempts = 0,
            IsUsed = false
        };
    }

    public bool IsExpired(DateTimeOffset now) => now > ExpiresAt;
    public bool IsLockedOut => FailedAttempts >= MaxFailedAttempts;

    public void RecordFailedAttempt()
    {
        FailedAttempts++;
        Touch();
    }

    public void MarkUsed(DateTimeOffset now)
    {
        IsUsed = true;
        UsedAt = now;
        Touch();
    }
}
