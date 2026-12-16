using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Doctors.Domain;
using Msmo.Modules.Doctors.Infrastructure;
using Msmo.Shared.Auth;
using Msmo.Shared.Contracts;
using Msmo.Shared.Results;
using Msmo.Shared.Validation;

namespace Msmo.Modules.Doctors.Features;

public sealed record WorkingHourDto(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime, int SlotDurationMinutes = 30);

public sealed record DoctorListItemDto(
    Guid DoctorId,
    string DisplayName,
    string Title,
    string Specialty,
    string? ClinicAddress,
    string? ClinicHoursSummary,
    decimal ConsultationFee,
    bool IsAcceptingBookings);

public sealed record DoctorDetailDto(
    Guid DoctorId,
    string DisplayName,
    string Title,
    string Specialty,
    string? ClinicAddress,
    string? ClinicHoursSummary,
    string? ClinicPhone,
    decimal ConsultationFee,
    bool IsAcceptingBookings,
    string PaymentMethod,
    IReadOnlyList<WorkingHourDto> WorkingHours);

public sealed record UpdateDoctorProfileRequest(
    string DisplayName,
    string Title,
    string Specialty,
    string? ClinicAddress,
    string? ClinicHoursSummary,
    string? ClinicPhone,
    decimal ConsultationFee,
    bool IsAcceptingBookings,
    IReadOnlyList<WorkingHourDto>? WorkingHours);

public sealed class UpdateDoctorProfileValidator : AbstractValidator<UpdateDoctorProfileRequest>
{
    public UpdateDoctorProfileValidator()
    {
        RuleFor(x => x.DisplayName).NotEmpty().MinimumLength(2).MaximumLength(150);
        RuleFor(x => x.Title).Must(t => t is "Consultant" or "Specialist");
        RuleFor(x => x.Specialty).NotEmpty().MaximumLength(150);
        RuleFor(x => x.ConsultationFee).GreaterThanOrEqualTo(0);
        RuleForEach(x => x.WorkingHours).ChildRules(w =>
        {
            w.RuleFor(i => i.EndTime).GreaterThan(i => i.StartTime);
            w.RuleFor(i => i.SlotDurationMinutes).InclusiveBetween(10, 120);
        });
    }
}

public static class DoctorsEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/doctors")
            .WithTags("Doctors Directory & Clinic Schedule")
            .RequireAuthorization();

        group.MapGet("/", SearchDoctorsAsync)
            .WithSummary("Search and filter speech therapy doctors (All / Consultant / Specialist)");

        group.MapGet("/{doctorId:guid}", GetDoctorDetailsAsync)
            .WithSummary("Get public doctor & clinic profile with working hours");

        group.MapGet("/{doctorId:guid}/slots", GetAvailableSlotsAsync)
            .WithSummary("Get available 30-min booking slots for a date (YYYY-MM-DD)");

        group.MapPut("/me", UpdateMyClinicAsync)
            .RequireAuthorization(p => p.RequireRole(AppRoles.Doctor))
            .AddEndpointFilter<ValidationFilter<UpdateDoctorProfileRequest>>()
            .WithSummary("Update current doctor's clinic profile and structured working hours");
    }

    private static async Task<IResult> SearchDoctorsAsync(
        string? q,
        string? title,
        int page = 1,
        int pageSize = 20,
        DoctorsDbContext db = null!,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = db.DoctorProfiles.AsNoTracking().Where(d => d.IsAcceptingBookings);

        if (!string.IsNullOrWhiteSpace(title) && (title is "Consultant" or "Specialist"))
            query = query.Where(d => d.Title == title);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(d =>
                d.DisplayName.ToLower().Contains(term) ||
                d.Specialty.ToLower().Contains(term) ||
                (d.ClinicAddress != null && d.ClinicAddress.ToLower().Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(d => d.DisplayName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new DoctorListItemDto(
                d.UserId,
                d.DisplayName,
                d.Title,
                d.Specialty,
                d.ClinicAddress,
                d.ClinicHoursSummary,
                d.ConsultationFee,
                d.IsAcceptingBookings))
            .ToListAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new { total, page, pageSize, items });
    }

    private static async Task<IResult> GetDoctorDetailsAsync(
        Guid doctorId,
        DoctorsDbContext db,
        CancellationToken ct)
    {
        var doc = await db.DoctorProfiles
            .AsNoTracking()
            .Include(d => d.WorkingHours)
            .FirstOrDefaultAsync(d => d.UserId == doctorId, ct);

        if (doc is null)
            return Error.NotFound("DOCTOR_NOT_FOUND", "الدكتور غير موجود.").ToProblem();

        var hours = doc.WorkingHours
            .OrderBy(w => w.DayOfWeek)
            .ThenBy(w => w.StartTime)
            .Select(w => new WorkingHourDto(w.DayOfWeek, w.StartTime, w.EndTime, w.SlotDurationMinutes))
            .ToList();

        return Microsoft.AspNetCore.Http.Results.Ok(new DoctorDetailDto(
            doc.UserId,
            doc.DisplayName,
            doc.Title,
            doc.Specialty,
            doc.ClinicAddress,
            doc.ClinicHoursSummary,
            doc.ClinicPhone,
            doc.ConsultationFee,
            doc.IsAcceptingBookings,
            "CashAtClinic",
            hours));
    }

    private static async Task<IResult> GetAvailableSlotsAsync(
        Guid doctorId,
        DateOnly? date,
        DoctorsDbContext db,
        IBookingSlotQueryContract bookingSlots,
        CancellationToken ct)
    {
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var doc = await db.DoctorProfiles
            .AsNoTracking()
            .Include(d => d.WorkingHours)
            .FirstOrDefaultAsync(d => d.UserId == doctorId, ct);

        if (doc is null)
            return Error.NotFound("DOCTOR_NOT_FOUND", "الدكتور غير موجود.").ToProblem();

        var taken = await bookingSlots.GetTakenSlotsAsync(doctorId, targetDate, ct);
        var slots = DoctorSlotCalculator.ComputeSlotsForDate(targetDate, doc.WorkingHours, taken);

        return Microsoft.AspNetCore.Http.Results.Ok(new
        {
            doctorId,
            date = targetDate.ToString("yyyy-MM-dd"),
            slots
        });
    }

    private static async Task<IResult> UpdateMyClinicAsync(
        UpdateDoctorProfileRequest request,
        ICurrentUser currentUser,
        DoctorsDbContext db,
        CancellationToken ct)
    {
        var doc = await db.DoctorProfiles
            .Include(d => d.WorkingHours)
            .FirstOrDefaultAsync(d => d.UserId == currentUser.UserId, ct);

        if (doc is null)
        {
            doc = DoctorProfile.Create(
                currentUser.UserId,
                request.DisplayName,
                request.Title,
                request.Specialty,
                request.ClinicAddress,
                request.ClinicHoursSummary,
                request.ClinicPhone,
                request.ConsultationFee);
            db.DoctorProfiles.Add(doc);
        }
        else
        {
            doc.Update(
                request.DisplayName,
                request.Title,
                request.Specialty,
                request.ClinicAddress,
                request.ClinicHoursSummary,
                request.ClinicPhone,
                request.ConsultationFee,
                request.IsAcceptingBookings);
        }

        if (request.WorkingHours is not null)
        {
            db.WorkingHours.RemoveRange(doc.WorkingHours);
            doc.WorkingHours.Clear();
            foreach (var wh in request.WorkingHours)
            {
                doc.WorkingHours.Add(ClinicWorkingHour.Create(
                    doc.UserId, wh.DayOfWeek, wh.StartTime, wh.EndTime, wh.SlotDurationMinutes));
            }
        }

        await db.SaveChangesAsync(ct);

        return Microsoft.AspNetCore.Http.Results.Ok(new { message = "تم تحديث بيانات العيادة بنجاح." });
    }
}
