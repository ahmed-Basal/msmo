using Msmo.Shared.Persistence;

namespace Msmo.Modules.Dictionary.Domain;

public sealed class SignCategory : BaseEntity
{
    public string Slug { get; private set; } = string.Empty;
    public string NameAr { get; private set; } = string.Empty;
    public string NameEn { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }

    public List<SignWord> Words { get; private set; } = [];

    private SignCategory() { }

    public static SignCategory Create(string slug, string nameAr, string nameEn, int sortOrder) => new()
    {
        Slug = slug.Trim().ToLowerInvariant(),
        NameAr = nameAr.Trim(),
        NameEn = nameEn.Trim(),
        SortOrder = sortOrder
    };
}

public sealed class SignWord : BaseEntity
{
    public Guid CategoryId { get; private set; }
    public string WordAr { get; private set; } = string.Empty;
    public string WordEn { get; private set; } = string.Empty;
    public string MediaUrl { get; private set; } = string.Empty;
    public string ThumbnailUrl { get; private set; } = string.Empty;
    public string? CloudinaryPublicId { get; private set; }

    private SignWord() { }

    public static SignWord Create(
        Guid categoryId,
        string wordAr,
        string wordEn,
        string mediaUrl,
        string thumbnailUrl,
        string? cloudinaryPublicId = null) => new()
    {
        CategoryId = categoryId,
        WordAr = wordAr.Trim(),
        WordEn = wordEn.Trim(),
        MediaUrl = mediaUrl.Trim(),
        ThumbnailUrl = thumbnailUrl.Trim(),
        CloudinaryPublicId = cloudinaryPublicId
    };
}

public sealed class FaqItem : BaseEntity
{
    public string Role { get; private set; } = "Patient"; // Patient | Doctor
    public string QuestionAr { get; private set; } = string.Empty;
    public string AnswerAr { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }

    private FaqItem() { }

    public static FaqItem Create(string role, string questionAr, string answerAr, int sortOrder) => new()
    {
        Role = role,
        QuestionAr = questionAr.Trim(),
        AnswerAr = answerAr.Trim(),
        SortOrder = sortOrder
    };
}
