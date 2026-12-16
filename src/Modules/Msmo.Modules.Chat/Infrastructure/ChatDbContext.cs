using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Chat.Domain;

namespace Msmo.Modules.Chat.Infrastructure;

public sealed class ChatDbContext(DbContextOptions<ChatDbContext> options) : DbContext(options)
{
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ChatMessage> Messages => Set<ChatMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("chat");

        modelBuilder.Entity<Conversation>(b =>
        {
            b.ToTable("conversations");
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.PatientId, x.DoctorId }).IsUnique();
            b.Property(x => x.LastMessagePreview).HasMaxLength(150);

            b.HasMany(x => x.Messages)
                .WithOne()
                .HasForeignKey(m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ChatMessage>(b =>
        {
            b.ToTable("chat_messages");
            b.HasKey(x => x.Id);
            b.Property(x => x.Content).HasMaxLength(2000).IsRequired();
            b.Property(x => x.DeliveryStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.HasIndex(x => new { x.ConversationId, x.SentAt });
        });
    }
}
