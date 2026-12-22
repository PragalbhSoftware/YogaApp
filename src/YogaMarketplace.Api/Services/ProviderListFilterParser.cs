using System.Globalization;
using YogaMarketplace.Domain;

namespace YogaMarketplace.Api.Services;

/// <summary>Parses listing filter query strings so invalid values return <c>filter_invalid</c>.</summary>
public static class ProviderListFilterParser
{
    public static ProviderListFilters Parse(
        string? minPrice,
        string? maxPrice,
        string? minRating,
        string? gender,
        string? availableToday)
    {
        var parsedMin = ParsePrice(minPrice, "minPrice");
        var parsedMax = ParsePrice(maxPrice, "maxPrice");
        if (parsedMin is decimal min && parsedMax is decimal max && min > max)
            throw Invalid("minPrice cannot be greater than maxPrice.");

        return new ProviderListFilters
        {
            MinPrice = parsedMin,
            MaxPrice = parsedMax,
            MinRating = ParseRating(minRating),
            Gender = ParseGender(gender),
            AvailableToday = ParseAvailableToday(availableToday)
        };
    }

    private static decimal? ParsePrice(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (!decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var price))
            throw Invalid($"{name} must be a number.");
        if (price < 0)
            throw Invalid($"{name} cannot be negative.");
        return price;
    }

    private static decimal? ParseRating(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (!decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var rating))
            throw Invalid("minRating must be a number.");
        if (rating is < 1 or > 5)
            throw Invalid("minRating must be between 1 and 5.");
        return rating;
    }

    private static Gender? ParseGender(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var name = value.Trim();
        if (!Enum.GetNames<Gender>().Any(item => item.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw Invalid("Gender must be Female, Male, or Other.");
        return Enum.Parse<Gender>(name, ignoreCase: true);
    }

    private static bool ParseAvailableToday(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        if (bool.TryParse(value.Trim(), out var parsed))
            return parsed;
        throw Invalid("availableToday must be true or false.");
    }

    private static DomainException Invalid(string message) =>
        new(message, code: "filter_invalid");
}
