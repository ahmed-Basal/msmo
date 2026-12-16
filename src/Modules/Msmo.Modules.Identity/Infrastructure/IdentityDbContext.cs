using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Identity.Domain;

namespace Msmo.Modules.Identity.Infrastructure;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<EmailOtpCode> EmailOtps => Set<EmailOtpCode>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("identity");

        modelBuilder.Entity<AppUser>(b =>
        {
            b.ToTable("app_users");
            b.HasKey(x => x.Id);
            b.Property(x => x.Email).HasMaxLength(256).IsRequired();
            b.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
            b.HasIndex(x => x.NormalizedEmail).IsUnique();
            b.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
            b.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            b.Property(x => x.Role).HasMaxLength(32).IsRequired();
            b.Property(x => x.AvatarUrl).HasMaxLength(1000);
            b.Property(x => x.Language).HasMaxLength(10).IsRequired();
        });

        modelBuilder.Entity<EmailOtpCode>(b =>
        {
            b.ToTable("email_otps");
            b.HasKey(x => x.Id);
            b.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
            b.Property(x => x.CodeHash).HasMaxLength(128).IsRequired();
            b.Property(x => x.Salt).HasMaxLength(64).IsRequired();
            b.Property(x => x.Purpose).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.HasIndex(x => new { x.NormalizedEmail, x.Purpose, x.IsUsed, x.ExpiresAt });
        });

        modelBuilder.Entity<RefreshToken>(b =>
        {
            b.ToTable("refresh_tokens");
            b.HasKey(x => x.Id);
            b.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasIndex(x => x.UserId);
        });
    }
}
