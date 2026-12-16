using Msmo.Modules.Doctors.Domain;
using Msmo.Modules.Doctors.Infrastructure;
using Msmo.Shared.Events;

namespace Msmo.Modules.Doctors.EventHandlers;

public sealed class DoctorRegisteredEventHandler(DoctorsDbContext db) : IDomainEventHandler<DoctorRegisteredEvent>
{
    public async Task HandleAsync(DoctorRegisteredEvent domainEvent, CancellationToken ct)
    {
        var existing = await db.DoctorProfiles.FindAsync([domainEvent.UserId], ct);
        if (existing is not null)
            return;

        var profile = DoctorProfile.Create(
            domainEvent.UserId,
            domainEvent.FullName,
            domainEvent.Title,
            domainEvent.Specialty,
            domainEvent.ClinicAddress,
            domainEvent.ClinicHoursSummary,
            domainEvent.ClinicPhone,
            domainEvent.ConsultationFee);

        db.DoctorProfiles.Add(profile);
        await db.SaveChangesAsync(ct);
    }
}
