using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Bookings.Domain;
using Msmo.Modules.Bookings.Infrastructure;
using Msmo.Shared.Auth;
using Msmo.Shared.Contracts;
using Msmo.Shared.Events;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;
using Npgsql;

namespace Msmo.Modules.Bookings.Features;

public sealed record CreateBookingRequest(Guid DoctorId, DateTimeOffset ScheduledAt, string Complaint);

public sealed class CreateBookingValidator : AbstractValidator<CreateBookingRequest>
{
    public CreateBookingValidator()
    {
        RuleFor(x => x.DoctorId).NotEmpty();
        RuleFor(x => x.ScheduledAt).NotEmpty();
        RuleFor(x => x.Complaint).NotEmpty().MinimumLength(3).MaximumLength(1000);
    }
}

public sealed record CancelBookingRequest(string? Reason);

public sealed record BookingDto(
    Guid Id,
    Guid PatientId,
    string PatientName,
    Guid DoctorId,
    string DoctorName,
    string? ClinicAddress,
    DateTimeOffset ScheduledAt,
    int DurationMinutes,
    string Complaint,
    string Status,
    string? CancelledBy,
    string? CancelReason,
    decimal FeeSnapshot,
    string PaymentMethod,
    DateTimeOffset CreatedAt);

public static class BookingsEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/bookings")
            .WithTags("Bookings & Doctor Calendar")
            .RequireAuthorization();

        group.MapPost("/", CreateBookingAsync)
            .RequireAuthorization(p => p.RequireRole(AppRoles.Patient))
            .AddEndpointFilter<ValidationFilter<CreateBookingRequest>>()
            .WithSummary("Create an in-clinic booking (CashAtClinic, double-booking protected)");

        group.MapGet("/my", GetMyBookingsAsync)
            .RequireAuthorization(p => p.RequireRole(AppRoles.Patient))
            .WithSummary("Get current patient's bookings");

        group.MapGet("/doctor", GetDoctorBookingsAsync)
            .RequireAuthorization(p => p.RequireRole(AppRoles.Doctor))
            .WithSummary("Get current doctor's bookings (Pending / Accepted / Cancelled)");

        group.MapPost("/{bookingId:guid}/accept", AcceptBookingAsync)
            .RequireAuthorization(p => p.RequireRole(AppRoles.Doctor))
            .WithSummary("Accept a pending booking (moves to Accepted & D-Calendar)");

        group.MapPost("/{bookingId:guid}/cancel", CancelBookingAsync)
            .WithSummary("Cancel a booking (by Patient or Doctor)");

        group.MapGet("/doctor/calendar", GetDoctorCalendarAsync)
            .RequireAuthorization(p => p.RequireRole(AppRoles.Doctor))
            .WithSummary("Get accepted appointments grouped by date for D-Calendar");
    }

    private static async Task<IResult> CreateBookingAsync(
        CreateBookingRequest request,
        ICurrentUser currentUser,
        IDoctorScheduleContract doctorContract,
        IUserLookupContract userLookup,
        BookingsDbContext db,
        IDomainEventDispatcher dispatcher,
        TimeProvider timeProvider,
        CancellationToken ct)
    {
        var utcSlot = request.ScheduledAt.ToUniversalTime();
        if (utcSlot <= timeProvider.GetUtcNow())
            return Error.Validation("SLOT_IN_PAST", "لا يمكن الحجز في موعد سابق.").ToProblem();

        var doctor = await doctorContract.GetDoctorBookingInfoAsync(request.DoctorId, ct);
        if (doctor is null)
            return Error.NotFound("DOCTOR_NOT_FOUND", "الدكتور غير موجود.").ToProblem();

        if (!doctor.IsAcceptingBookings)
            return Error.Conflict("DOCTOR_NOT_ACCEPTING", "الدكتور لا يستقبل حجوزات حالياً.").ToProblem();

        var withinHours = await doctorContract.IsSlotWithinWorkingHoursAsync(request.DoctorId, utcSlot, ct);
        if (!withinHours)
            return Error.Validation("OUTSIDE_WORKING_HOURS", "الموعد المختار خارج مواعيد عمل العيادة.").ToProblem();

        var conflict = await db.Bookings.AnyAsync(
            b => b.DoctorId == request.DoctorId &&
                 b.ScheduledAt == utcSlot &&
                 b.Status != BookingStatus.Cancelled,
            ct);

        if (conflict)
            return Error.Conflict("SLOT_ALREADY_BOOKED", "هذا الموعد محجوز بالفعل، اختر وقتاً آخر.").ToProblem();

        var booking = Booking.Create(
            currentUser.UserId,
            request.DoctorId,
            utcSlot,
            request.Complaint,
            doctor.ConsultationFee);

        db.Bookings.Add(booking);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Error.Conflict("SLOT_ALREADY_BOOKED", "هذا الموعد محجوز بالفعل، اختر وقتاً آخر.").ToProblem();
        }

        var patient = await userLookup.GetUserByIdAsync(currentUser.UserId, ct);
        var patientName = patient?.FullName ?? currentUser.Email;

        await dispatcher.DispatchAsync(
            new BookingCreatedEvent(booking.Id, booking.PatientId, patientName, booking.DoctorId, booking.ScheduledAt, booking.Complaint),
            ct);

        var dto = new BookingDto(
            booking.Id,
            booking.PatientId,
            patientName,
            booking.DoctorId,
            doctor.DisplayName,
            doctor.ClinicAddress,
            booking.ScheduledAt,
            booking.DurationMinutes,
            booking.Complaint,
            booking.Status.ToString(),
            booking.CancelledBy,
            booking.CancelReason,
            booking.FeeSnapshot,
            booking.PaymentMethod,
            booking.CreatedAt);

        return Microsoft.AspNetCore.Http.Results.Created($"/api/bookings/{booking.Id}", dto);
    }

    private static async Task<IResult> GetMyBookingsAsync(
        string? status,
        ICurrentUser currentUser,
        BookingsDbContext db,
        IDoctorScheduleContract doctorContract,
        IUserLookupContract userLookup,
        CancellationToken ct)
    {
        var query = db.Bookings.AsNoTracking().Where(b => b.PatientId == currentUser.UserId);
        if (Enum.TryParse<BookingStatus>(status, true, out var parsed))
            query = query.Where(b => b.Status == parsed);

        var list = await query.OrderByDescending(b => b.ScheduledAt).ToListAsync(ct);
        var patient = await userLookup.GetUserByIdAsync(currentUser.UserId, ct);
        var doctorCache = new Dictionary<Guid, DoctorBookingInfoDto?>();

        var dtos = new List<BookingDto>(list.Count);
        foreach (var b in list)
        {
            if (!doctorCache.TryGetValue(b.DoctorId, out var doc))
            {
                doc = await doctorContract.GetDoctorBookingInfoAsync(b.DoctorId, ct);
                doctorCache[b.DoctorId] = doc;
            }
            dtos.Add(new BookingDto(
                b.Id, b.PatientId, patient?.FullName ?? string.Empty,
                b.DoctorId, doc?.DisplayName ?? string.Empty, doc?.ClinicAddress,
                b.ScheduledAt, b.DurationMinutes, b.Complaint, b.Status.ToString(),
                b.CancelledBy, b.CancelReason, b.FeeSnapshot, b.PaymentMethod, b.CreatedAt));
        }

        return Microsoft.AspNetCore.Http.Results.Ok(dtos);
    }

    private static async Task<IResult> GetDoctorBookingsAsync(
        string? status,
        ICurrentUser currentUser,
        BookingsDbContext db,
        IDoctorScheduleContract doctorContract,
        IUserLookupContract userLookup,
        CancellationToken ct)
    {
        var query = db.Bookings.AsNoTracking().Where(b => b.DoctorId == currentUser.UserId);
        if (Enum.TryParse<BookingStatus>(status, true, out var parsed))
            query = query.Where(b => b.Status == parsed);

        var list = await query.OrderBy(b => b.ScheduledAt).ToListAsync(ct);
        var patients = await userLookup.GetUsersByIdsAsync(list.Select(b => b.PatientId), ct);
        var doc = await doctorContract.GetDoctorBookingInfoAsync(currentUser.UserId, ct);

        var dtos = list.Select(b => new BookingDto(
            b.Id,
            b.PatientId,
            patients.TryGetValue(b.PatientId, out var p) ? p.FullName : "مريض",
            b.DoctorId,
            doc?.DisplayName ?? string.Empty,
            doc?.ClinicAddress,
            b.ScheduledAt,
            b.DurationMinutes,
            b.Complaint,
            b.Status.ToString(),
            b.CancelledBy,
            b.CancelReason,
            b.FeeSnapshot,
            b.PaymentMethod,
            b.CreatedAt)).ToList();

        return Microsoft.AspNetCore.Http.Results.Ok(dtos);
    }

    private static async Task<IResult> AcceptBookingAsync(
        Guid bookingId,
        ICurrentUser currentUser,
        BookingsDbContext db,
        IDoctorScheduleContract doctorContract,
        IDomainEventDispatcher dispatcher,
        CancellationToken ct)
    {
        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId, ct);
        if (booking is null)
            return Error.NotFound("BOOKING_NOT_FOUND", "الحجز غير موجود.").ToProblem();

        if (booking.DoctorId != currentUser.UserId)
            return Error.Forbidden("FORBIDDEN", "غير مصرح لك بقبول هذا الحجز.").ToProblem();

        var result = booking.Accept();
        if (result.IsFailure)
            return result.Error.ToProblem();

        await db.SaveChangesAsync(ct);

        var doc = await doctorContract.GetDoctorBookingInfoAsync(currentUser.UserId, ct);
        await dispatcher.DispatchAsync(
            new BookingAcceptedEvent(booking.Id, booking.PatientId, booking.DoctorId, doc?.DisplayName ?? "الدكتور", booking.ScheduledAt),
            ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new { id = booking.Id, status = booking.Status.ToString() });
    }

    private static async Task<IResult> CancelBookingAsync(
        Guid bookingId,
        [Microsoft.AspNetCore.Mvc.FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] CancelBookingRequest? request,
        ICurrentUser currentUser,
        BookingsDbContext db,
        IUserLookupContract userLookup,
        IDomainEventDispatcher dispatcher,
        CancellationToken ct)
    {
        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId, ct);
        if (booking is null)
            return Error.NotFound("BOOKING_NOT_FOUND", "الحجز غير موجود.").ToProblem();

        if (booking.PatientId != currentUser.UserId && booking.DoctorId != currentUser.UserId)
            return Error.Forbidden("FORBIDDEN", "غير مصرح لك بإلغاء هذا الحجز.").ToProblem();

        var role = booking.DoctorId == currentUser.UserId ? AppRoles.Doctor : AppRoles.Patient;
        var result = booking.Cancel(role, request?.Reason);
        if (result.IsFailure)
            return result.Error.ToProblem();

        await db.SaveChangesAsync(ct);

        var actor = await userLookup.GetUserByIdAsync(currentUser.UserId, ct);
        await dispatcher.DispatchAsync(
            new BookingCancelledEvent(
                booking.Id,
                booking.PatientId,
                booking.DoctorId,
                role,
                actor?.FullName ?? currentUser.Email,
                booking.ScheduledAt),
            ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new { id = booking.Id, status = booking.Status.ToString() });
    }

    private static async Task<IResult> GetDoctorCalendarAsync(
        int? year,
        int? month,
        ICurrentUser currentUser,
        BookingsDbContext db,
        IUserLookupContract userLookup,
        CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var targetYear = year ?? now.Year;
        var targetMonth = month ?? now.Month;

        if (targetYear is < 2000 or > 2100 || targetMonth is < 1 or > 12)
            return Error.Validation("INVALID_DATE_RANGE", "السنة أو الشهر غير صالحين.").ToProblem();

        var start = new DateTimeOffset(new DateTime(targetYear, targetMonth, 1, 0, 0, 0, DateTimeKind.Utc), TimeSpan.Zero);
        var end = start.AddMonths(1);

        var accepted = await db.Bookings
            .AsNoTracking()
            .Where(b =>
                b.DoctorId == currentUser.UserId &&
                b.Status == BookingStatus.Accepted &&
                b.ScheduledAt >= start &&
                b.ScheduledAt < end)
            .OrderBy(b => b.ScheduledAt)
            .ToListAsync(ct);

        var patients = await userLookup.GetUsersByIdsAsync(accepted.Select(b => b.PatientId), ct);

        var days = accepted
            .GroupBy(b => b.ScheduledAt.UtcDateTime.Date)
            .Select(g => new
            {
                date = g.Key.ToString("yyyy-MM-dd"),
                appointments = g.Select(b => new
                {
                    bookingId = b.Id,
                    patientId = b.PatientId,
                    patientName = patients.TryGetValue(b.PatientId, out var p) ? p.FullName : "مريض",
                    scheduledAt = b.ScheduledAt,
                    complaint = b.Complaint
                })
            });

        return Microsoft.AspNetCore.Http.Results.Ok(new { year = targetYear, month = targetMonth, days });
    }
}
