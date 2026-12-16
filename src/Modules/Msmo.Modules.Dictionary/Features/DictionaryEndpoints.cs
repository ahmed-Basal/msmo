using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Dictionary.Infrastructure;
using Msmo.Shared.Auth;
using Msmo.Shared.Results;

namespace Msmo.Modules.Dictionary.Features;

public static class DictionaryEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var dict = app.MapGroup("/api/dictionary").WithTags("Sign Language Dictionary");

        dict.MapGet("/categories", GetCategoriesAsync)
            .AllowAnonymous()
            .WithSummary("Get all 8 sign language dictionary categories");

        dict.MapGet("/words", SearchWordsAsync)
            .AllowAnonymous()
            .WithSummary("Search Arabic sign language words with Cloudinary media URLs");

        dict.MapGet("/words/{wordId:guid}", GetWordByIdAsync)
            .AllowAnonymous()
            .WithSummary("Get a single sign word and its Cloudinary video/GIF URL");

        var help = app.MapGroup("/api/help").WithTags("Help & About");

        help.MapGet("/faqs", GetFaqsAsync)
            .AllowAnonymous()
            .WithSummary("Get Patient or Doctor FAQs (Email-only & 10-min OTP updated)");

        help.MapGet("/about", GetAbout)
            .AllowAnonymous()
            .WithSummary("Get Masmo app metadata");
    }

    private static async Task<IResult> GetCategoriesAsync(DictionaryDbContext db, CancellationToken ct)
    {
        var cats = await db.Categories
            .AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .Select(c => new { id = c.Id, slug = c.Slug, nameAr = c.NameAr, nameEn = c.NameEn, sortOrder = c.SortOrder })
            .ToListAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(cats);
    }

    private static async Task<IResult> SearchWordsAsync(
        string? categorySlug,
        string? q,
        int page = 1,
        int pageSize = 20,
        DictionaryDbContext db = null!,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = db.Words.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(categorySlug))
        {
            var slug = categorySlug.Trim().ToLowerInvariant();
            var catId = await db.Categories
                .Where(c => c.Slug == slug)
                .Select(c => (Guid?)c.Id)
                .FirstOrDefaultAsync(ct);

            if (catId is null)
                return Microsoft.AspNetCore.Http.Results.Ok(new { total = 0, page, pageSize, items = Array.Empty<object>() });

            query = query.Where(w => w.CategoryId == catId.Value);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(w => w.WordAr.ToLower().Contains(term) || w.WordEn.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(w => w.WordAr)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(w => new
            {
                id = w.Id,
                categoryId = w.CategoryId,
                wordAr = w.WordAr,
                wordEn = w.WordEn,
                mediaUrl = w.MediaUrl,
                thumbnailUrl = w.ThumbnailUrl
            })
            .ToListAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new { total, page, pageSize, items });
    }

    private static async Task<IResult> GetWordByIdAsync(Guid wordId, DictionaryDbContext db, CancellationToken ct)
    {
        var word = await db.Words.AsNoTracking().FirstOrDefaultAsync(w => w.Id == wordId, ct);
        if (word is null)
            return Error.NotFound("WORD_NOT_FOUND", "الكلمة غير موجودة.").ToProblem();

        return Microsoft.AspNetCore.Http.Results.Ok(new
        {
            id = word.Id,
            categoryId = word.CategoryId,
            wordAr = word.WordAr,
            wordEn = word.WordEn,
            mediaUrl = word.MediaUrl,
            thumbnailUrl = word.ThumbnailUrl
        });
    }

    private static async Task<IResult> GetFaqsAsync(string? role, DictionaryDbContext db, CancellationToken ct)
    {
        var targetRole = string.Equals(role, AppRoles.Doctor, StringComparison.OrdinalIgnoreCase)
            ? AppRoles.Doctor
            : AppRoles.Patient;

        var faqs = await db.Faqs
            .AsNoTracking()
            .Where(f => f.Role == targetRole)
            .OrderBy(f => f.SortOrder)
            .Select(f => new { id = f.Id, role = f.Role, questionAr = f.QuestionAr, answerAr = f.AnswerAr })
            .ToListAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(faqs);
    }

    private static IResult GetAbout() => Microsoft.AspNetCore.Http.Results.Ok(new
    {
        appName = "مسموع",
        tagline = "صوتك مسموع ومفهوم من غير ما تتكلم",
        version = "1.0",
        description = "مسموع بيساعد الشخص الأصم أو اللي مش بيتكلم يتواصل بلغة الإشارة العربية، خصوصًا في زيارات الدكتور."
    });
}
