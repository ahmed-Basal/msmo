using Msmo.Modules.Bookings.Domain;
using Xunit;

namespace Msmo.UnitTests;

public sealed class BookingDomainTests
{
    [Fact]
    public void BookingLifecycle_ValidTransitionsAndCashAtClinic()
    {
        var booking = Booking.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 20, 17, 0, 0, TimeSpan.Zero),
            "تأتأة في الكلام",
            430m);

        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Equal("CashAtClinic", booking.PaymentMethod);
        Assert.Equal(430m, booking.FeeSnapshot);

        Assert.True(booking.Accept().IsSuccess);
        Assert.Equal(BookingStatus.Accepted, booking.Status);

        Assert.True(booking.Cancel("Doctor", "ظرف طارئ").IsSuccess);
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal("Doctor", booking.CancelledBy);

        var acceptAfterCancel = booking.Accept();
        Assert.True(acceptAfterCancel.IsFailure);
        Assert.Equal("BOOKING_CANCELLED", acceptAfterCancel.Error.Code);
    }
}
