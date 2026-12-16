using System.Diagnostics;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Translation.Domain;
using Msmo.Modules.Translation.Infrastructure;
using Msmo.Shared.Auth;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;

namespace Msmo.Modules.Translation.Features;

public sealed record SignToTextRequest(string? MediaBase64, string? LandmarksJson);

public sealed record TextToSignRequest(string Text);

public sealed class TextToSignValidator : AbstractValidator<TextToSignRequest>
{
    public TextToSignValidator()
    {
        RuleFor(x => x.Text).NotEmpty().MaximumLength(1000);
    }
}

public static class TranslationEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/translations")
            .WithTags("Sign Translation (Python AI Proxy)")
            .RequireAuthorization(p => p.RequireRole(AppRoles.Patient))
            .RequireRateLimiting("ai");

        group.MapPost("/sign-to-text", SignToTextAsync)
            .WithSummary("Proxy camera sign frame/landmarks to Python AI Service and log history");

        group.MapPost("/text-to-sign", TextToSignAsync)
            .AddEndpointFilter<ValidationFilter<TextToSignRequest>>()
            .WithSummary("Proxy Arabic text to Python AI Service and return sign sequence");

        group.MapPost("/audio-to-sign", AudioToSignAsync)
            .DisableAntiforgery()
            .WithSummary("Proxy voice recording to Python AI Service and return transcript + sign sequence");

        group.MapGet("/history", GetHistoryAsync)
            .WithSummary("Get current patient's translation history");
    }

    private static async Task<IResult> SignToTextAsync(
        SignToTextRequest request,
        ICurrentUser currentUser,
        IPythonAiClient aiClient,
        TranslationDbContext db,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.MediaBase64) && string.IsNullOrWhiteSpace(request.LandmarksJson))
            return Error.Validation("EMPTY_INPUT", "يجب إرسال صورة/فيديو أو إحداثيات اليد.").ToProblem();

        var sw = Stopwatch.StartNew();
        var aiResult = await aiClient.SignToTextAsync(request.MediaBase64, request.LandmarksJson, ct);
        sw.Stop();

        var record = TranslationRecord.Create(
            currentUser.UserId,
            TranslationDirection.SignToText,
            null,
            aiResult.Text,
            null,
            (int)sw.ElapsedMilliseconds);

        db.Records.Add(record);
        await db.SaveChangesAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new
        {
            id = record.Id,
            text = aiResult.Text,
            confidence = aiResult.Confidence,
            durationMs = record.DurationMs,
            isMock = aiResult.IsMock
        });
    }

    private static async Task<IResult> TextToSignAsync(
        TextToSignRequest request,
        ICurrentUser currentUser,
        IPythonAiClient aiClient,
        TranslationDbContext db,
        CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var aiResult = await aiClient.TextToSignAsync(request.Text, ct);
        sw.Stop();

        var payloadJson = JsonSerializer.Serialize(aiResult.Signs);
        var record = TranslationRecord.Create(
            currentUser.UserId,
            TranslationDirection.TextToSign,
            request.Text,
            null,
            payloadJson,
            (int)sw.ElapsedMilliseconds);

        db.Records.Add(record);
        await db.SaveChangesAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new
        {
            id = record.Id,
            text = aiResult.Text,
            signs = aiResult.Signs,
            durationMs = record.DurationMs,
            isMock = aiResult.IsMock
        });
    }

    private static async Task<IResult> AudioToSignAsync(
        IFormFile file,
        ICurrentUser currentUser,
        IPythonAiClient aiClient,
        TranslationDbContext db,
        CancellationToken ct)
    {
        if (file.Length == 0 || file.Length > 15 * 1024 * 1024)
            return Error.Validation("INVALID_AUDIO", "حجم الملف الصوتي غير صالح.").ToProblem();

        var sw = Stopwatch.StartNew();
        await using var stream = file.OpenReadStream();
        var aiResult = await aiClient.AudioToSignAsync(stream, file.FileName, ct);
        sw.Stop();

        var payloadJson = JsonSerializer.Serialize(aiResult.Signs);
        var record = TranslationRecord.Create(
            currentUser.UserId,
            TranslationDirection.AudioToSign,
            null,
            aiResult.Transcript,
            payloadJson,
            (int)sw.ElapsedMilliseconds);

        db.Records.Add(record);
        await db.SaveChangesAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new
        {
            id = record.Id,
            transcript = aiResult.Transcript,
            signs = aiResult.Signs,
            durationMs = record.DurationMs,
            isMock = aiResult.IsMock
        });
    }

    private static async Task<IResult> GetHistoryAsync(
        int page = 1,
        int pageSize = 20,
        ICurrentUser currentUser = null!,
        TranslationDbContext db = null!,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = db.Records.AsNoTracking().Where(r => r.UserId == currentUser.UserId);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new
            {
                id = r.Id,
                direction = r.Direction.ToString(),
                inputText = r.InputText,
                outputText = r.OutputText,
                durationMs = r.DurationMs,
                createdAt = r.CreatedAt
            })
            .ToListAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new { total, page, pageSize, items });
    }
}
