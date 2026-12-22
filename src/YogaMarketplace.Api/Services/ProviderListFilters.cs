using YogaMarketplace.Domain;

namespace YogaMarketplace.Api.Services;

/// <summary>Parsed optional listing filters. Null or false means the filter is off.</summary>
public sealed class ProviderListFilters
{
    public decimal? MinPrice { get; init; }
    public decimal? MaxPrice { get; init; }
    public decimal? MinRating { get; init; }
    public Gender? Gender { get; init; }
    public bool AvailableToday { get; init; }

    public bool Any =>
        MinPrice is not null
        || MaxPrice is not null
        || MinRating is not null
        || Gender is not null
        || AvailableToday;
}
