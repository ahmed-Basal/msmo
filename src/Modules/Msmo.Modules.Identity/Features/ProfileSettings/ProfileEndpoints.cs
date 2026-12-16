using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Identity.Infrastructure;
using Msmo.Shared.Abstractions;
using Msmo.Shared.Auth;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;

namespace Msmo.Modules.Identity.Features.ProfileSettings;

public sealed record UpdateProfileRequest(string FullName, string? AvatarUrl);

public sealed class UpdateProfileValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(150);
        RuleFor(x => x.AvatarUrl).MaximumLength(1000);
    }
}

public sealed record UpdatePreferencesRequest(string? Language, bool? NotificationsEnabled, bool? DarkMode);

public sealed class UpdatePreferencesValidator : AbstractValidator<UpdatePreferencesRequest>
{
    public UpdatePreferencesValidator()
    {
        RuleFor(x => x.Language)
            .Must(l => l is null || l is "ar" or "en")
            .WithMessage("Language must be 'ar' or 'en'.");
    }
}

public static class ProfileEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var profile = app.MapGroup("/api/profile")
            .WithTags("Profile & Settings")
            .RequireAuthorization();

        profile.MapGet("/me", GetMeAsync)
            .WithSummary("Get current user profile and preferences");

        profile.MapPut("/me", UpdateMeAsync)
            .AddEndpointFilter<ValidationFilter<UpdateProfileRequest>>()
            .WithSummary("Update full name and optional avatar URL");

        profile.MapPatch("/preferences", UpdatePreferencesAsync)
            .AddEndpointFilter<ValidationFilter<UpdatePreferencesRequest>>()
            .WithSummary("Update language (ar/en), notifications toggle, and dark mode");

        var media = app.MapGroup("/api/media")
            .WithTags("Media")
            .RequireAuthorization();

        media.MapPost("/avatar", UploadAvatarAsync)
            .DisableAntiforgery()
            .WithSummary("Upload user avatar image to Cloudinary");
    }

    private static async Task<IResult> GetMeAsync(
        ICurrentUser currentUser,
        IdentityDbContext db,
        CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == currentUser.UserId, ct);
        return user is null
            ? Error.NotFound("USER_NOT_FOUND", "المستخدم غير موجود.").ToProblem()
            : Microsoft.AspNetCore.Http.Results.Ok(UserProfileDto.FromEntity(user));
    }

    private static async Task<IResult> UpdateMeAsync(
        UpdateProfileRequest request,
        ICurrentUser currentUser,
        IdentityDbContext db,
        CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == currentUser.UserId, ct);
        if (user is null)
            return Error.NotFound("USER_NOT_FOUND", "المستخدم غير موجود.").ToProblem();

        user.UpdateProfile(request.FullName, request.AvatarUrl);
        await db.SaveChangesAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(UserProfileDto.FromEntity(user));
    }

    private static async Task<IResult> UpdatePreferencesAsync(
        UpdatePreferencesRequest request,
        ICurrentUser currentUser,
        IdentityDbContext db,
        CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == currentUser.UserId, ct);
        if (user is null)
            return Error.NotFound("USER_NOT_FOUND", "المستخدم غير موجود.").ToProblem();

        user.UpdatePreferences(request.Language, request.NotificationsEnabled, request.DarkMode);
        await db.SaveChangesAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(UserProfileDto.FromEntity(user));
    }

    private static async Task<IResult> UploadAvatarAsync(
        IFormFile file,
        ICurrentUser currentUser,
        IdentityDbContext db,
        IMediaStorageService mediaStorage,
        CancellationToken ct)
    {
        if (file.Length == 0 || file.Length > 5 * 1024 * 1024)
            return Error.Validation("INVALID_FILE", "حجم الصورة يجب أن يكون بين 1 بايت و 5 ميجابايت.").ToProblem();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == currentUser.UserId, ct);
        if (user is null)
            return Error.NotFound("USER_NOT_FOUND", "المستخدم غير موجود.").ToProblem();

        await using var stream = file.OpenReadStream();
        var uploaded = await mediaStorage.UploadImageAsync(stream, file.FileName, "masmo/avatars", ct);
        user.SetAvatarUrl(uploaded.Url);
        await db.SaveChangesAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new { avatarUrl = uploaded.Url, publicId = uploaded.PublicId });
    }
}
