namespace YogaMarketplace.Domain;

/// <summary>
/// Contact and session-location fields stay hidden until the instructor accepts.
/// <see cref="BookingStatus.Upcoming"/>, <see cref="BookingStatus.Completed"/> and
/// <see cref="BookingStatus.NoShow"/> are accepted. Pending, declined and cancelled (including after accept) stay hidden.
/// </summary>
public static class BookingVisibility
{
    public static bool ContactShared(BookingStatus status) =>
        status is BookingStatus.Upcoming
            or BookingStatus.Completed
            or BookingStatus.NoShow;

    public static string? SharedContact(BookingStatus status, string? value) =>
        ContactShared(status) && !string.IsNullOrWhiteSpace(value) ? value : null;

    /// <summary>
    /// The customer always sees the full home address they submitted. The instructor sees it only after accept.
    /// </summary>
    public static bool InstructorSeesFullHomeAddress(BookingStatus status) => ContactShared(status);
}
