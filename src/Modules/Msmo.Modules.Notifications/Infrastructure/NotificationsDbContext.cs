using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Notifications.Domain;

namespace Msmo.Modules.Notifications.Infrastructure;

public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    public DbSet<UserDeviceToken> DeviceTokens => Set<UserDeviceToken>();
    public DbSet<NotificationItem> Notifications => Set<NotificationItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("notifications");

        modelBuilder.Entity<UserDeviceToken>(b =>
        {
            b.ToTable("user_device_tokens");
            b.HasKey(x => x.Id);
            b.Property(x => x.FcmToken).HasMaxLength(512).IsRequired();
            b.HasIndex(x => x.FcmToken).IsUnique();
            b.Property(x => x.Platform).HasMaxLength(32).IsRequired();
            b.HasIndex(x => x.UserId);
        });

        modelBuilder.Entity<NotificationItem>(b =>
        {
            b.ToTable("notification_items");
            b.HasKey(x => x.Id);
            b.Property(x => x.Type).HasMaxLength(64).IsRequired();
            b.Property(x => x.TitleAr).HasMaxLength(200).IsRequired();
            b.Property(x => x.BodyAr).HasMaxLength(500).IsRequired();
            b.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt });
        });
    }
}
