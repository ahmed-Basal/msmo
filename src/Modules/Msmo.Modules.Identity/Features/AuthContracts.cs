using Msmo.Modules.Identity.Domain;

namespace Msmo.Modules.Identity.Features;

public sealed record UserProfileDto(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    bool IsEmailVerified,
    string? AvatarUrl,
    string Language,
    bool NotificationsEnabled,
    bool DarkMode)
{
    public static UserProfileDto FromEntity(AppUser u) => new(
        u.Id, u.Email, u.FullName, u.Role, u.IsEmailVerified,
        u.AvatarUrl, u.Language, u.NotificationsEnabled, u.DarkMode);
}

public sealed record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset ExpiresAt,
    UserProfileDto User);

public sealed record OtpRequestedResponse(
    string Message,
    int ExpiresInSeconds,
    int ResendAfterSeconds);
