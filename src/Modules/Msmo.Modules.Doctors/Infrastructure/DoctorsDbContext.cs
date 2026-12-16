using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Doctors.Domain;

namespace Msmo.Modules.Doctors.Infrastructure;

public sealed class DoctorsDbContext(DbContextOptions<DoctorsDbContext> options) : DbContext(options)
{
    public DbSet<DoctorProfile> DoctorProfiles => Set<DoctorProfile>();
    public DbSet<ClinicWorkingHour> WorkingHours => Set<ClinicWorkingHour>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("doctors");

        modelBuilder.Entity<DoctorProfile>(b =>
        {
            b.ToTable("doctor_profiles");
            b.HasKey(x => x.UserId);
            b.Property(x => x.DisplayName).HasMaxLength(150).IsRequired();
            b.Property(x => x.Title).HasMaxLength(32).IsRequired();
            b.Property(x => x.Specialty).HasMaxLength(150).IsRequired();
            b.Property(x => x.ClinicAddress).HasMaxLength(300);
            b.Property(x => x.ClinicHoursSummary).HasMaxLength(300);
            b.Property(x => x.ClinicPhone).HasMaxLength(32);
            b.Property(x => x.ConsultationFee).HasPrecision(10, 2);

            b.HasMany(x => x.WorkingHours)
                .WithOne()
                .HasForeignKey(w => w.DoctorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ClinicWorkingHour>(b =>
        {
            b.ToTable("clinic_working_hours");
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.DoctorId, x.DayOfWeek });
        });
    }
}
