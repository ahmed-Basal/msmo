using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Bookings.Domain;
using Msmo.Shared.Contracts;

namespace Msmo.Modules.Bookings.Infrastructure;

public sealed class BookingSlotQueryContractImpl(BookingsDbContext db) : IBookingSlotQueryContract
{
    public async Task<IReadOnlyList<DateTimeOffset>> GetTakenSlotsAsync(
        Guid doctorId,
        DateOnly date,
        CancellationToken ct = default)
    {
        var dayStart = new DateTimeOffset(DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc), TimeSpan.Zero);
        var dayEnd = dayStart.AddDays(1);

        return await db.Bookings
            .AsNoTracking()
            .Where(b =>
                b.DoctorId == doctorId &&
                b.Status != BookingStatus.Cancelled &&
                b.ScheduledAt >= dayStart &&
                b.ScheduledAt < dayEnd)
            .Select(b => b.ScheduledAt)
            .ToListAsync(ct);
    }
}
