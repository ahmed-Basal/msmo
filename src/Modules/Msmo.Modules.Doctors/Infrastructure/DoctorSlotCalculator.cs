using Msmo.Modules.Doctors.Domain;

namespace Msmo.Modules.Doctors.Infrastructure;

public sealed record AvailableSlotDto(
    string Time,
    DateTimeOffset ScheduledAt,
    bool IsAvailable);

public static class DoctorSlotCalculator
{
    public static IReadOnlyList<AvailableSlotDto> ComputeSlotsForDate(
        DateOnly date,
        IEnumerable<ClinicWorkingHour> workingHours,
        IReadOnlyCollection<DateTimeOffset> takenSlotsUtc)
    {
        var dayHours = workingHours
            .Where(w => w.DayOfWeek == date.DayOfWeek)
            .OrderBy(w => w.StartTime)
            .ToList();

        if (dayHours.Count == 0)
            return [];

        var takenSet = takenSlotsUtc.Select(t => t.UtcDateTime).ToHashSet();
        var results = new List<AvailableSlotDto>();

        foreach (var block in dayHours)
        {
            var step = TimeSpan.FromMinutes(block.SlotDurationMinutes > 0 ? block.SlotDurationMinutes : 30);
            var current = block.StartTime;
            while (current.Add(step) <= block.EndTime)
            {
                var dtUtc = DateTime.SpecifyKind(date.ToDateTime(current), DateTimeKind.Utc);
                var dto = new DateTimeOffset(dtUtc, TimeSpan.Zero);
                var isTaken = takenSet.Contains(dtUtc);

                results.Add(new AvailableSlotDto(
                    current.ToString("HH:mm"),
                    dto,
                    !isTaken));

                current = current.Add(step);
            }
        }

        return results;
    }
}
