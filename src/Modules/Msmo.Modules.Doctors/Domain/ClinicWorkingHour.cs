using Msmo.Shared.Persistence;

namespace Msmo.Modules.Doctors.Domain;

public sealed class ClinicWorkingHour : BaseEntity
{
    public Guid DoctorId { get; private set; }
    public DayOfWeek DayOfWeek { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public int SlotDurationMinutes { get; private set; } = 30;

    private ClinicWorkingHour() { }

    public static ClinicWorkingHour Create(
        Guid doctorId,
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        int slotDurationMinutes = 30) => new()
    {
        DoctorId = doctorId,
        DayOfWeek = dayOfWeek,
        StartTime = startTime,
        EndTime = endTime,
        SlotDurationMinutes = slotDurationMinutes > 0 ? slotDurationMinutes : 30
    };
}
