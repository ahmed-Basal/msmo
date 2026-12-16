using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Translation.Domain;

namespace Msmo.Modules.Translation.Infrastructure;

public sealed class TranslationDbContext(DbContextOptions<TranslationDbContext> options) : DbContext(options)
{
    public DbSet<TranslationRecord> Records => Set<TranslationRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("translation");

        modelBuilder.Entity<TranslationRecord>(b =>
        {
            b.ToTable("translation_records");
            b.HasKey(x => x.Id);
            b.Property(x => x.Direction).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.InputText).HasMaxLength(2000);
            b.Property(x => x.OutputText).HasMaxLength(2000);
            b.HasIndex(x => new { x.UserId, x.CreatedAt });
        });
    }
}
