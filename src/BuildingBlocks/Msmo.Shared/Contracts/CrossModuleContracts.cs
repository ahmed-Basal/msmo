namespace Msmo.Shared.Contracts;

public sealed record UserSummaryDto(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    string? AvatarUrl,
    string Language,
    bool NotificationsEnabled);

public interface IUserLookupContract
{
    Task<UserSummaryDto?> GetUserByIdAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, UserSummaryDto>> GetUsersByIdsAsync(IEnumerable<Guid> userIds, CancellationToken ct = default);
    Task<bool> IsNotificationsEnabledAsync(Guid userId, CancellationToken ct = default);
}

public sealed record DoctorBookingInfoDto(
    Guid DoctorId,
    string DisplayName,
    string Title,
    string Specialty,
    string? ClinicAddress,
    decimal ConsultationFee,
    bool IsAcceptingBookings);

public interface IDoctorScheduleContract
{
    Task<DoctorBookingInfoDto?> GetDoctorBookingInfoAsync(Guid doctorId, CancellationToken ct = default);
    Task<bool> IsSlotWithinWorkingHoursAsync(Guid doctorId, DateTimeOffset scheduledAt, CancellationToken ct = default);
}

public interface IBookingSlotQueryContract
{
    Task<IReadOnlyList<DateTimeOffset>> GetTakenSlotsAsync(Guid doctorId, DateOnly date, CancellationToken ct = default);
}
