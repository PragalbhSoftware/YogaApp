using YogaMarketplace.Domain;

namespace YogaMarketplace.Api.Tests;

public class BookingVisibilityTests
{
    [Theory]
    [InlineData(BookingStatus.Upcoming, true)]
    [InlineData(BookingStatus.Completed, true)]
    [InlineData(BookingStatus.NoShow, true)]
    [InlineData(BookingStatus.PendingAccept, false)]
    [InlineData(BookingStatus.Declined, false)]
    [InlineData(BookingStatus.Cancelled, false)]
    public void Contact_is_shared_only_after_accept(BookingStatus status, bool shared)
    {
        Assert.Equal(shared, BookingVisibility.ContactShared(status));
        Assert.Equal(shared, BookingVisibility.InstructorSeesFullHomeAddress(status));
        Assert.Equal(shared ? "secret" : null, BookingVisibility.SharedContact(status, "secret"));
        Assert.Null(BookingVisibility.SharedContact(status, "  "));
    }
}
