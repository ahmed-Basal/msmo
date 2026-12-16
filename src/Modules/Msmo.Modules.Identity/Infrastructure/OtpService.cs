using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Identity.Domain;
using Msmo.Shared.Abstractions;
using Msmo.Shared.Results;

namespace Msmo.Modules.Identity.Infrastructure;

public sealed class OtpService(IdentityDbContext db, IEmailSender emailSender, TimeProvider timeProvider)
{
    public static string GenerateSixDigitCode()
    {
        var value = RandomNumberGenerator.GetInt32(0, 1_000_000);
        return value.ToString("D6");
    }

    public static (string Hash, string Salt) HashCode(string code)
    {
        var saltBytes = RandomNumberGenerator.GetBytes(16);
        var salt = Convert.ToBase64String(saltBytes);
        var hash = ComputeHmac(code, saltBytes);
        return (hash, salt);
    }

    public static bool VerifyHash(string code, string salt, string expectedHash)
    {
        var saltBytes = Convert.FromBase64String(salt);
        var actualHash = ComputeHmac(code, saltBytes);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(actualHash),
            Encoding.UTF8.GetBytes(expectedHash));
    }

    private static string ComputeHmac(string code, byte[] saltBytes)
    {
        using var hmac = new HMACSHA256(saltBytes);
        var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(code));
        return Convert.ToBase64String(hashBytes);
    }

    public async Task<Result> IssueAndSendAsync(AppUser user, OtpPurpose purpose, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var normalizedEmail = user.NormalizedEmail;

        var latest = await db.EmailOtps
            .Where(o => o.NormalizedEmail == normalizedEmail && o.Purpose == purpose && !o.IsUsed)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (latest is not null && (now - latest.CreatedAt) < EmailOtpCode.ResendCooldown)
        {
            var remaining = (int)Math.Ceiling((EmailOtpCode.ResendCooldown - (now - latest.CreatedAt)).TotalSeconds);
            return Error.TooManyRequests(
                "OTP_COOLDOWN",
                $"يرجى الانتظار {remaining} ثانية قبل طلب كود جديد.");
        }

        // Invalidate any previous unused codes for the same email & purpose
        var activePrevious = await db.EmailOtps
            .Where(o => o.NormalizedEmail == normalizedEmail && o.Purpose == purpose && !o.IsUsed)
            .ToListAsync(ct);
        foreach (var prev in activePrevious)
        {
            prev.MarkUsed(now);
        }

        var rawCode = GenerateSixDigitCode();
        var (hash, salt) = HashCode(rawCode);
        var otp = EmailOtpCode.Create(user.Id, normalizedEmail, hash, salt, purpose, now);
        db.EmailOtps.Add(otp);
        await db.SaveChangesAsync(ct);

        var (subject, heading) = purpose switch
        {
            OtpPurpose.EmailVerification => ("تأكيد بريدك الإلكتروني - مسموع", "كود تفعيل حسابك في مسموع"),
            OtpPurpose.PasswordReset => ("إعادة تعيين كلمة السر - مسموع", "كود استعادة كلمة السر"),
            _ => ("كود تسجيل الدخول - مسموع", "كود الدخول السريع لحسابك في مسموع")
        };

        var html = $"""
            <div dir="rtl" style="font-family: 'Segoe UI', Tahoma, sans-serif; max-width: 480px; margin: auto; padding: 24px; border: 1px solid #e5e7eb; border-radius: 12px;">
              <h2 style="color: #0b5e57; margin-top: 0;">{heading}</h2>
              <p style="color: #374151; font-size: 15px;">أهلاً {System.Net.WebUtility.HtmlEncode(user.FullName)}،</p>
              <p style="color: #374151; font-size: 15px;">استخدم الكود التالي (صالح لمدة <strong>10 دقائق</strong>):</p>
              <div style="font-size: 32px; font-weight: bold; letter-spacing: 8px; text-align: center; padding: 16px; background: #f3f4f6; border-radius: 8px; color: #111827; margin: 16px 0;">
                {rawCode}
              </div>
              <p style="color: #6b7280; font-size: 13px;">لو لم تطلب هذا الكود، يمكنك تجاهل هذه الرسالة.</p>
            </div>
            """;

        var plain = $"كود مسموع ({purpose}): {rawCode} — صالح لمدة 10 دقائق.";
        await emailSender.SendAsync(new EmailMessage(user.Email, user.FullName, subject, html, plain), ct);

        return Result.Success();
    }

    public async Task<Result<EmailOtpCode>> VerifyAsync(string email, string code, OtpPurpose purpose, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var normalizedEmail = AppUser.NormalizeEmail(email);

        var otp = await db.EmailOtps
            .Where(o => o.NormalizedEmail == normalizedEmail && o.Purpose == purpose && !o.IsUsed)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (otp is null)
            return Error.Validation("OTP_INVALID", "الكود غير صحيح أو منتهي الصلاحية.");

        if (otp.IsExpired(now))
            return Error.Validation("OTP_EXPIRED", "انتهت صلاحية الكود (10 دقائق). اطلب كودًا جديدًا.");

        if (otp.IsLockedOut)
            return Error.Validation("OTP_LOCKED", "تجاوزت الحد الأقصى للمحاولات الخاطئة. اطلب كودًا جديدًا.");

        if (!VerifyHash(code.Trim(), otp.Salt, otp.CodeHash))
        {
            otp.RecordFailedAttempt();
            await db.SaveChangesAsync(ct);
            return Error.Validation("OTP_INVALID", "الكود غير صحيح.");
        }

        otp.MarkUsed(now);
        await db.SaveChangesAsync(ct);
        return Result.Success(otp);
    }
}
