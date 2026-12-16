using Microsoft.EntityFrameworkCore;
using Msmo.Shared.Contracts;

namespace Msmo.Modules.Doctors.Infrastructure;

public sealed class DoctorScheduleContractImpl(DoctorsDbContext db) : IDoctorScheduleContract
{
    public async Task<DoctorBookingInfoDto?> GetDoctorBookingInfoAsync(Guid doctorId, CancellationToken ct = default)
    {
        return await db.DoctorProfiles
            .AsNoTracking()
            .Where(d => d.UserId == doctorId)
            .Select(d => new DoctorBookingInfoDto(
                d.UserId,
                d.DisplayName,
                d.Title,
                d.Specialty,
                d.ClinicAddress,
                d.ConsultationFee,
                d.IsAcceptingBookings))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<bool> IsSlotWithinWorkingHoursAsync(Guid doctorId, DateTimeOffset scheduledAt, CancellationToken ct = default)
    {
        var utc = scheduledAt.ToUniversalTime();
        var day = utc.DayOfWeek;
        var time = TimeOnly.FromDateTime(utc.DateTime);

        var hours = await db.WorkingHours
            .AsNoTracking()
            .Where(w => w.DoctorId == doctorId && w.DayOfWeek == day)
            .ToListAsync(ct);

        if (hours.Count == 0)
            return false;

        return hours.Any(h =>
        {
            if (time < h.StartTime || time.AddMinutes(h.SlotDurationMinutes) > h.EndTime)
                return false;

            var minutesFromStart = (int)(time.ToTimeSpan() - h.StartTime.ToTimeSpan()).TotalMinutes;
            return minutesFromStart % h.SlotDurationMinutes == 0;
        });
    }
}
