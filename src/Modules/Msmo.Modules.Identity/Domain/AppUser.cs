using Msmo.Shared.Persistence;

namespace Msmo.Modules.Identity.Domain;

public sealed class AppUser : BaseEntity
{
    public string Email { get; private set; } = string.Empty;
    public string NormalizedEmail { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string Role { get; private set; } = string.Empty;
    public bool IsEmailVerified { get; private set; }
    public string? AvatarUrl { get; private set; }
    public string Language { get; private set; } = "ar";
    public bool NotificationsEnabled { get; private set; } = true;
    public bool DarkMode { get; private set; }

    private AppUser() { }

    public static AppUser Create(string email, string fullName, string role, bool isEmailVerified = false)
    {
        var trimmedEmail = email.Trim();
        return new AppUser
        {
            Email = trimmedEmail,
            NormalizedEmail = NormalizeEmail(trimmedEmail),
            FullName = fullName.Trim(),
            Role = role,
            IsEmailVerified = isEmailVerified
        };
    }

    public static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();

    public void SetPasswordHash(string hash)
    {
        PasswordHash = hash;
        Touch();
    }

    public void MarkEmailVerified()
    {
        if (!IsEmailVerified)
        {
            IsEmailVerified = true;
            Touch();
        }
    }

    public void UpdateProfile(string fullName, string? avatarUrl)
    {
        FullName = fullName.Trim();
        if (avatarUrl is not null)
            AvatarUrl = string.IsNullOrWhiteSpace(avatarUrl) ? null : avatarUrl.Trim();
        Touch();
    }

    public void SetAvatarUrl(string? avatarUrl)
    {
        AvatarUrl = avatarUrl;
        Touch();
    }

    public void UpdatePreferences(string? language, bool? notificationsEnabled, bool? darkMode)
    {
        if (!string.IsNullOrWhiteSpace(language))
            Language = language.Trim().ToLowerInvariant();
        if (notificationsEnabled.HasValue)
            NotificationsEnabled = notificationsEnabled.Value;
        if (darkMode.HasValue)
            DarkMode = darkMode.Value;
        Touch();
    }
}
