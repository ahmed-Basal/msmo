using Msmo.Modules.Doctors.Domain;
using Msmo.Modules.Doctors.Infrastructure;
using Xunit;

namespace Msmo.UnitTests;

public sealed class DoctorSlotCalculatorTests
{
    [Fact]
    public void ComputeSlots_GeneratesIntervalsAndMarksTakenUnavailable()
    {
        var doctorId = Guid.NewGuid();
        var saturday = new DateOnly(2026, 12, 19); // Saturday
        Assert.Equal(DayOfWeek.Saturday, saturday.DayOfWeek);

        var hours = new[]
        {
            ClinicWorkingHour.Create(doctorId, DayOfWeek.Saturday, new TimeOnly(21, 0), new TimeOnly(23, 0), 30)
        };

        var takenSlot = new DateTimeOffset(2026, 12, 19, 21, 30, 0, TimeSpan.Zero);
        var slots = DoctorSlotCalculator.ComputeSlotsForDate(saturday, hours, [takenSlot]);

        Assert.Equal(4, slots.Count); // 21:00, 21:30, 22:00, 22:30
        Assert.True(slots[0].IsAvailable);
        Assert.False(slots[1].IsAvailable);
        Assert.Equal("21:30", slots[1].Time);
        Assert.True(slots[2].IsAvailable);
        Assert.True(slots[3].IsAvailable);
    }

    [Fact]
    public void ComputeSlots_OnOffDay_ReturnsEmpty()
    {
        var doctorId = Guid.NewGuid();
        var friday = new DateOnly(2026, 12, 18); // Friday
        var hours = new[]
        {
            ClinicWorkingHour.Create(doctorId, DayOfWeek.Saturday, new TimeOnly(16, 0), new TimeOnly(20, 0), 30)
        };

        var slots = DoctorSlotCalculator.ComputeSlotsForDate(friday, hours, []);
        Assert.Empty(slots);
    }
}
