using System.Linq.Expressions;
using YogaMarketplace.Domain;

namespace YogaMarketplace.Api.Services;

/// <summary>Public listing predicates shared by browse and the catalog price range.</summary>
public static class ProviderListingRules
{
    /// <summary>Listed Online with a rate and an active service; inactive place stays out.</summary>
    public static readonly Expression<Func<Provider, bool>> IsOnlineEligible = p =>
        p.OffersOnline
        && p.OnlineRate != null
        && p.Services.Any(s => s.IsActive)
        && p.Area!.IsActive
        && p.Area.City!.IsActive
        && p.Area.City.State!.IsActive;

    public static Expression<Func<Provider, bool>> IsInCity(Guid cityId) => p =>
        p.Area!.CityId == cityId
        && p.Area.IsActive
        && p.Area.City!.IsActive
        && p.Area.City.State!.IsActive;

    public static Expression<Func<Provider, bool>> InCityOrOnline(Guid cityId, Guid? areaId) =>
        areaId is Guid neighbourhood
            ? p =>
                (p.Area!.CityId == cityId
                    && p.AreaId == neighbourhood
                    && p.Area.IsActive
                    && p.Area.City!.IsActive
                    && p.Area.City.State!.IsActive
                    && (p.OffersHome || p.OffersStudio || (p.OffersOnline && p.OnlineRate != null && p.Services.Any(s => s.IsActive))))
                || (p.OffersOnline
                    && p.OnlineRate != null
                    && p.Services.Any(s => s.IsActive)
                    && p.Area!.IsActive
                    && p.Area.City!.IsActive
                    && p.Area.City.State!.IsActive)
            : p =>
                (p.Area!.CityId == cityId
                    && p.Area.IsActive
                    && p.Area.City!.IsActive
                    && p.Area.City.State!.IsActive
                    && (p.OffersHome || p.OffersStudio || (p.OffersOnline && p.OnlineRate != null && p.Services.Any(s => s.IsActive))))
                || (p.OffersOnline
                    && p.OnlineRate != null
                    && p.Services.Any(s => s.IsActive)
                    && p.Area!.IsActive
                    && p.Area.City!.IsActive
                    && p.Area.City.State!.IsActive);

    public static IQueryable<Provider> ForCity(IQueryable<Provider> listed, Guid cityId, SessionMode? mode)
    {
        if (mode == SessionMode.Online)
            return listed.Where(IsOnlineEligible);
        if (mode == SessionMode.Home)
            return listed.Where(IsInCity(cityId)).Where(p => p.OffersHome);
        if (mode == SessionMode.Studio)
            return listed.Where(IsInCity(cityId)).Where(p => p.OffersStudio);
        return listed.Where(InCityOrOnline(cityId, null));
    }
}
