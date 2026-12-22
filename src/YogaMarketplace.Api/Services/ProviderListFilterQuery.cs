using YogaMarketplace.Domain;
using YogaMarketplace.Infrastructure.Persistence;

namespace YogaMarketplace.Api.Services;

/// <summary>Applies listing filters in SQL before ordering and paging.</summary>
public static class ProviderListFilterQuery
{
    private static readonly BookingStatus[] Occupying =
        Enum.GetValues<BookingStatus>().Where(BookingRules.OccupiesSlot).ToArray();

    public static IQueryable<Provider> Apply(
        IQueryable<Provider> query,
        YogaDbContext db,
        ProviderListFilters filters,
        SessionMode? mode,
        Guid? cityId,
        DateTimeOffset now)
    {
        query = ApplyPrice(query, filters.MinPrice, filters.MaxPrice, mode, cityId);
        query = ApplyRating(query, db, filters.MinRating);
        query = ApplyGender(query, filters.Gender);
        query = ApplyAvailableToday(query, db, filters.AvailableToday, mode, cityId, now);
        return query;
    }

    private static IQueryable<Provider> ApplyPrice(
        IQueryable<Provider> query,
        decimal? min,
        decimal? max,
        SessionMode? mode,
        Guid? cityId)
    {
        if (min is null && max is null)
            return query;

        if (mode == SessionMode.Home)
            return query.Where(p => p.HomeRate != null
                && (min == null || p.HomeRate >= min)
                && (max == null || p.HomeRate <= max));
        if (mode == SessionMode.Studio)
            return query.Where(p => p.StudioRate != null
                && (min == null || p.StudioRate >= min)
                && (max == null || p.StudioRate <= max));
        if (mode == SessionMode.Online)
            return query.Where(p => p.OnlineRate != null
                && (min == null || p.OnlineRate >= min)
                && (max == null || p.OnlineRate <= max));

        if (cityId is Guid id)
        {
            return query.Where(p =>
                p.Area!.CityId != id
                    ? p.OffersOnline && p.OnlineRate != null
                        && (min == null || p.OnlineRate >= min)
                        && (max == null || p.OnlineRate <= max)
                    : (p.OffersHome && p.HomeRate != null
                            && (min == null || p.HomeRate >= min)
                            && (max == null || p.HomeRate <= max))
                        || (p.OffersStudio && p.StudioRate != null
                            && (min == null || p.StudioRate >= min)
                            && (max == null || p.StudioRate <= max))
                        || (p.OffersOnline && p.OnlineRate != null
                            && (min == null || p.OnlineRate >= min)
                            && (max == null || p.OnlineRate <= max)));
        }

        return query.Where(p =>
            (p.OffersHome && p.HomeRate != null
                && (min == null || p.HomeRate >= min)
                && (max == null || p.HomeRate <= max))
            || (p.OffersStudio && p.StudioRate != null
                && (min == null || p.StudioRate >= min)
                && (max == null || p.StudioRate <= max))
            || (p.OffersOnline && p.OnlineRate != null
                && (min == null || p.OnlineRate >= min)
                && (max == null || p.OnlineRate <= max)));
    }

    private static IQueryable<Provider> ApplyRating(IQueryable<Provider> query, YogaDbContext db, decimal? minRating)
    {
        if (minRating is not decimal rating)
            return query;
        var threshold = (double)rating;
        return query.Where(p => db.Reviews.Where(r => r.ProviderId == p.Id).Average(r => (double?)r.Rating) >= threshold);
    }

    private static IQueryable<Provider> ApplyGender(IQueryable<Provider> query, Gender? gender)
    {
        if (gender is not Gender parsed)
            return query;
        return query.Where(p => p.User!.Gender == parsed);
    }

    private static IQueryable<Provider> ApplyAvailableToday(
        IQueryable<Provider> query,
        YogaDbContext db,
        bool availableToday,
        SessionMode? mode,
        Guid? cityId,
        DateTimeOffset now)
    {
        if (!availableToday)
            return query;

        var today = MarketClock.Today(now);
        var localTime = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now.UtcDateTime, MarketClock.Zone));

        if (mode is SessionMode slotMode)
        {
            return query.Where(p => p.Slots.Any(s =>
                s.Mode == slotMode
                && s.Date == today
                && s.StartTime > localTime
                && !s.IsBlocked
                && !db.Bookings.Any(b => b.SlotId == s.Id && Occupying.Contains(b.Status))));
        }

        if (cityId is Guid id)
        {
            return query.Where(p => p.Slots.Any(s =>
                s.Date == today
                && s.StartTime > localTime
                && !s.IsBlocked
                && !db.Bookings.Any(b => b.SlotId == s.Id && Occupying.Contains(b.Status))
                && (
                    (p.Area!.CityId != id
                        && s.Mode == SessionMode.Online
                        && p.OffersOnline
                        && p.OnlineRate != null)
                    || (p.Area!.CityId == id && (
                        (s.Mode == SessionMode.Home && p.OffersHome && p.HomeRate != null)
                        || (s.Mode == SessionMode.Studio && p.OffersStudio && p.StudioRate != null)
                        || (s.Mode == SessionMode.Online && p.OffersOnline && p.OnlineRate != null))))));
        }

        return query.Where(p => p.Slots.Any(s =>
            s.Date == today
            && s.StartTime > localTime
            && !s.IsBlocked
            && !db.Bookings.Any(b => b.SlotId == s.Id && Occupying.Contains(b.Status))
            && (
                (s.Mode == SessionMode.Home && p.OffersHome && p.HomeRate != null)
                || (s.Mode == SessionMode.Studio && p.OffersStudio && p.StudioRate != null)
                || (s.Mode == SessionMode.Online && p.OffersOnline && p.OnlineRate != null))));
    }
}
