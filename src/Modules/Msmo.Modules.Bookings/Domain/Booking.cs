using Msmo.Shared.Persistence;
using Msmo.Shared.Results;

namespace Msmo.Modules.Bookings.Domain;

public enum BookingStatus
{
    Pending = 1,
    Accepted = 2,
    Cancelled = 3
}

public sealed class Booking : BaseEntity
{
    public Guid PatientId { get; private set; }
    public Guid DoctorId { get; private set; }
    public DateTimeOffset ScheduledAt { get; private set; }
    public int DurationMinutes { get; private set; } = 30;
    public string Complaint { get; private set; } = string.Empty;
    public BookingStatus Status { get; private set; } = BookingStatus.Pending;
    public string? CancelledBy { get; private set; }
    public string? CancelReason { get; private set; }
    public decimal FeeSnapshot { get; private set; }
    public string PaymentMethod { get; private set; } = "CashAtClinic";

    private Booking() { }

    public static Booking Create(
        Guid patientId,
        Guid doctorId,
        DateTimeOffset scheduledAt,
        string complaint,
        decimal feeSnapshot,
        int durationMinutes = 30)
    {
        return new Booking
        {
            PatientId = patientId,
            DoctorId = doctorId,
            ScheduledAt = scheduledAt.ToUniversalTime(),
            DurationMinutes = durationMinutes,
            Complaint = complaint.Trim(),
            Status = BookingStatus.Pending,
            FeeSnapshot = feeSnapshot,
            PaymentMethod = "CashAtClinic"
        };
    }

    public Result Accept()
    {
        if (Status == BookingStatus.Cancelled)
            return Error.Conflict("BOOKING_CANCELLED", "لا يمكن قبول حجز تم إلغاؤه.");
        if (Status == BookingStatus.Accepted)
            return Error.Conflict("BOOKING_ALREADY_ACCEPTED", "الحجز مقبول بالفعل.");

        Status = BookingStatus.Accepted;
        Touch();
        return Result.Success();
    }

    public Result Cancel(string cancelledByRole, string? reason)
    {
        if (Status == BookingStatus.Cancelled)
            return Error.Conflict("BOOKING_ALREADY_CANCELLED", "الحجز ملغى بالفعل.");

        Status = BookingStatus.Cancelled;
        CancelledBy = cancelledByRole;
        CancelReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        Touch();
        return Result.Success();
    }
}
