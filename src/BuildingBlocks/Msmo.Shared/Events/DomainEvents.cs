namespace Msmo.Shared.Events;

public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}

public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken ct);
}

public interface IDomainEventDispatcher
{
    Task DispatchAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default)
        where TEvent : IDomainEvent;
}

public sealed record DoctorRegisteredEvent(
    Guid UserId,
    string FullName,
    string Title,
    string Specialty,
    string? ClinicAddress,
    string? ClinicHoursSummary,
    string? ClinicPhone,
    decimal ConsultationFee) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record BookingCreatedEvent(
    Guid BookingId,
    Guid PatientId,
    string PatientName,
    Guid DoctorId,
    DateTimeOffset ScheduledAt,
    string Complaint) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record BookingAcceptedEvent(
    Guid BookingId,
    Guid PatientId,
    Guid DoctorId,
    string DoctorName,
    DateTimeOffset ScheduledAt) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record BookingCancelledEvent(
    Guid BookingId,
    Guid PatientId,
    Guid DoctorId,
    string CancelledByRole,
    string ActorName,
    DateTimeOffset ScheduledAt) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record ChatMessageSentEvent(
    Guid ConversationId,
    Guid MessageId,
    Guid SenderId,
    string SenderName,
    Guid RecipientId,
    string Preview) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}
