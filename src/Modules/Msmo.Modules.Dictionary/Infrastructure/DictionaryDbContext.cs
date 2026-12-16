using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Dictionary.Domain;

namespace Msmo.Modules.Dictionary.Infrastructure;

public sealed class DictionaryDbContext(DbContextOptions<DictionaryDbContext> options) : DbContext(options)
{
    public DbSet<SignCategory> Categories => Set<SignCategory>();
    public DbSet<SignWord> Words => Set<SignWord>();
    public DbSet<FaqItem> Faqs => Set<FaqItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("dictionary");

        modelBuilder.Entity<SignCategory>(b =>
        {
            b.ToTable("sign_categories");
            b.HasKey(x => x.Id);
            b.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            b.HasIndex(x => x.Slug).IsUnique();
            b.Property(x => x.NameAr).HasMaxLength(100).IsRequired();
            b.Property(x => x.NameEn).HasMaxLength(100).IsRequired();

            b.HasMany(x => x.Words)
                .WithOne()
                .HasForeignKey(w => w.CategoryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SignWord>(b =>
        {
            b.ToTable("sign_words");
            b.HasKey(x => x.Id);
            b.Property(x => x.WordAr).HasMaxLength(150).IsRequired();
            b.Property(x => x.WordEn).HasMaxLength(150).IsRequired();
            b.Property(x => x.MediaUrl).HasMaxLength(1000).IsRequired();
            b.Property(x => x.ThumbnailUrl).HasMaxLength(1000).IsRequired();
            b.Property(x => x.CloudinaryPublicId).HasMaxLength(300);
            b.HasIndex(x => new { x.CategoryId, x.WordAr });
        });

        modelBuilder.Entity<FaqItem>(b =>
        {
            b.ToTable("faq_items");
            b.HasKey(x => x.Id);
            b.Property(x => x.Role).HasMaxLength(32).IsRequired();
            b.Property(x => x.QuestionAr).HasMaxLength(300).IsRequired();
            b.Property(x => x.AnswerAr).HasMaxLength(1500).IsRequired();
        });
    }
}
