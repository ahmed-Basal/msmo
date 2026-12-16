using Msmo.Shared.Persistence;

namespace Msmo.Modules.Doctors.Domain;

public sealed class DoctorProfile : BaseEntity
{
    public Guid UserId { get; private set; }
    public string DisplayName { get; private set; } = string.Empty;
    public string Title { get; private set; } = "Specialist"; // Consultant | Specialist
    public string Specialty { get; private set; } = "أمراض التخاطب";
    public string? ClinicAddress { get; private set; }
    public string? ClinicHoursSummary { get; private set; }
    public string? ClinicPhone { get; private set; } // Optional public clinic contact only (NOT auth)
    public decimal ConsultationFee { get; private set; }
    public bool IsAcceptingBookings { get; private set; } = true;

    public List<ClinicWorkingHour> WorkingHours { get; private set; } = [];

    private DoctorProfile() { }

    public static DoctorProfile Create(
        Guid userId,
        string displayName,
        string title,
        string specialty,
        string? clinicAddress,
        string? clinicHoursSummary,
        string? clinicPhone,
        decimal consultationFee)
    {
        var profile = new DoctorProfile
        {
            Id = userId,
            UserId = userId,
            DisplayName = displayName.Trim(),
            Title = title,
            Specialty = specialty.Trim(),
            ClinicAddress = clinicAddress?.Trim(),
            ClinicHoursSummary = clinicHoursSummary?.Trim(),
            ClinicPhone = string.IsNullOrWhiteSpace(clinicPhone) ? null : clinicPhone.Trim(),
            ConsultationFee = consultationFee,
            IsAcceptingBookings = true
        };

        // Default Sat–Thu 16:00–21:00 (30-min slots)
        var defaultDays = new[]
        {
            DayOfWeek.Saturday, DayOfWeek.Sunday, DayOfWeek.Monday,
            DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday
        };
        foreach (var day in defaultDays)
        {
            profile.WorkingHours.Add(ClinicWorkingHour.Create(userId, day, new TimeOnly(16, 0), new TimeOnly(21, 0), 30));
        }

        return profile;
    }

    public void Update(
        string displayName,
        string title,
        string specialty,
        string? clinicAddress,
        string? clinicHoursSummary,
        string? clinicPhone,
        decimal consultationFee,
        bool isAcceptingBookings)
    {
        DisplayName = displayName.Trim();
        Title = title;
        Specialty = specialty.Trim();
        ClinicAddress = clinicAddress?.Trim();
        ClinicHoursSummary = clinicHoursSummary?.Trim();
        ClinicPhone = string.IsNullOrWhiteSpace(clinicPhone) ? null : clinicPhone.Trim();
        ConsultationFee = consultationFee;
        IsAcceptingBookings = isAcceptingBookings;
        Touch();
    }
}
