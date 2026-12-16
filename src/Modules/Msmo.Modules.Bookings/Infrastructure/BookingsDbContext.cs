using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Bookings.Domain;

namespace Msmo.Modules.Bookings.Infrastructure;

public sealed class BookingsDbContext(DbContextOptions<BookingsDbContext> options) : DbContext(options)
{
    public DbSet<Booking> Bookings => Set<Booking>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("bookings");

        modelBuilder.Entity<Booking>(b =>
        {
            b.ToTable("bookings");
            b.HasKey(x => x.Id);
            b.Property(x => x.Complaint).HasMaxLength(1000).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.CancelledBy).HasMaxLength(32);
            b.Property(x => x.CancelReason).HasMaxLength(500);
            b.Property(x => x.FeeSnapshot).HasPrecision(10, 2);
            b.Property(x => x.PaymentMethod).HasMaxLength(32).IsRequired();

            b.HasIndex(x => x.PatientId);
            b.HasIndex(x => new { x.DoctorId, x.Status, x.ScheduledAt });

            // Partial unique index in PostgreSQL prevents double-booking at DB level
            b.HasIndex(x => new { x.DoctorId, x.ScheduledAt })
                .IsUnique()
                .HasDatabaseName("ix_bookings_doctor_slot_active")
                .HasFilter("\"Status\" IN ('Pending', 'Accepted')");
        });
    }
}
