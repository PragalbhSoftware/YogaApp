using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using YogaMarketplace.Domain;
using YogaMarketplace.Infrastructure.Persistence;

namespace YogaMarketplace.Api.Tests;

public class CatalogPriceRangeTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Price_range_follows_listing_rates_for_the_city_and_mode()
    {
        await using var factory = new YogaApiFactory();
        var local = await AddLocalAsync(factory, "Range Local", home: 400, studio: 450, online: 420);
        var remote = await AddRemoteOnlineAsync(factory, "Range Remote", online: 300, home: 2000);

        var anon = factory.CreateClient();
        var city = TestWorld.CityId;

        var all = await GetRangeAsync(anon, $"cityId={city}");
        Assert.Equal(300m, all.MinPrice);
        Assert.Equal(899m, all.MaxPrice);

        var home = await GetRangeAsync(anon, $"cityId={city}&mode=Home");
        Assert.Equal(400m, home.MinPrice);
        Assert.Equal(899m, home.MaxPrice);

        var studio = await GetRangeAsync(anon, $"cityId={city}&mode=Studio");
        Assert.Equal(450m, studio.MinPrice);
        Assert.Equal(749m, studio.MaxPrice);

        var online = await GetRangeAsync(anon, $"cityId={city}&mode=Online");
        Assert.Equal(300m, online.MinPrice);
        Assert.Equal(599m, online.MaxPrice);

        _ = local;
        _ = remote;
    }

    [Fact]
    public async Task Price_range_is_null_when_nothing_is_listed_and_rejects_bad_city_or_mode()
    {
        await using var factory = new YogaApiFactory();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
            var provider = await db.Providers.SingleAsync(p => p.Id == SeedIds.AnanyaProviderId);
            provider.Status = ProviderStatus.Pending;
            await db.SaveChangesAsync();
        }

        var anon = factory.CreateClient();
        var empty = await GetRangeAsync(anon, $"cityId={TestWorld.CityId}");
        Assert.Null(empty.MinPrice);
        Assert.Null(empty.MaxPrice);

        var missing = await anon.GetAsync("/api/catalog/price-range");
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Contains("Pick a city", await missing.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        var unknown = await anon.GetAsync($"/api/catalog/price-range?cityId={Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        var badMode = await anon.GetAsync($"/api/catalog/price-range?cityId={TestWorld.CityId}&mode=Garden");
        Assert.Equal(HttpStatusCode.BadRequest, badMode.StatusCode);

        var numericMode = await anon.GetAsync($"/api/catalog/price-range?cityId={TestWorld.CityId}&mode=0");
        Assert.Equal(HttpStatusCode.BadRequest, numericMode.StatusCode);

        var admin = await SignInAdminAsync(factory);
        await PatchAsync(admin, $"/api/admin/cities/{TestWorld.CityId}", new { isActive = false });
        var inactive = await anon.GetAsync($"/api/catalog/price-range?cityId={TestWorld.CityId}");
        Assert.Equal(HttpStatusCode.BadRequest, inactive.StatusCode);
    }

    private static async Task<RangeBody> GetRangeAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/catalog/price-range?{query}");
        var payload = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, payload);
        return JsonSerializer.Deserialize<RangeBody>(payload, Json)!;
    }

    private static async Task<Guid> AddLocalAsync(YogaApiFactory factory, string name, decimal home, decimal studio, decimal online)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
        return await AddProviderAsync(db, name, SeedIds.AreaAndheri, true, true, true, home, studio, online);
    }

    private static async Task<Guid> AddRemoteOnlineAsync(YogaApiFactory factory, string name, decimal online, decimal home)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
        var state = new State { Id = Guid.NewGuid(), Name = name + " State", Code = UniqueStateCode(), IsActive = true };
        var city = new City { Id = Guid.NewGuid(), Name = name + " City", StateId = state.Id, IsActive = true, Slug = Guid.NewGuid().ToString("N") };
        var area = new Area { Id = Guid.NewGuid(), CityId = city.Id, Name = name + " Area", Pincode = "560002", IsActive = true };
        db.States.Add(state);
        db.Cities.Add(city);
        db.Areas.Add(area);
        await db.SaveChangesAsync();
        return await AddProviderAsync(db, name, area.Id, true, false, true, home, null, online);
    }

    private static async Task<Guid> AddProviderAsync(
        YogaDbContext db,
        string name,
        Guid areaId,
        bool home,
        bool studio,
        bool online,
        decimal? homeRate,
        decimal? studioRate,
        decimal? onlineRate)
    {
        var userId = Guid.NewGuid();
        var providerId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        db.Users.Add(new User
        {
            Id = userId,
            Phone = "+9195" + Random.Shared.Next(10000000, 99999999),
            Name = name,
            Role = UserRole.Provider,
            CreatedAt = now
        });
        db.Providers.Add(new Provider
        {
            Id = providerId,
            UserId = userId,
            Status = ProviderStatus.Verified,
            DisplayName = name,
            AreaId = areaId,
            OffersHome = home,
            OffersStudio = studio,
            OffersOnline = online,
            HomeRate = homeRate,
            StudioRate = studioRate,
            OnlineRate = onlineRate,
            GoogleMeetLink = online ? "https://meet.google.com/abc-defg-hij" : null,
            CreatedAt = now,
            ReviewedAt = now
        });
        db.Services.Add(new Service
        {
            Id = Guid.NewGuid(),
            ProviderId = providerId,
            CategoryId = SeedIds.YogaCategoryId,
            Title = "Session",
            IsActive = true
        });
        await db.SaveChangesAsync();
        return providerId;
    }

    private static async Task<HttpClient> SignInAdminAsync(YogaApiFactory factory)
    {
        var client = factory.CreateClient();
        var otp = await client.PostAsJsonAsync("/api/auth/otp/request", new { phone = SeedIds.AdminPhone, isNewUser = false });
        var challenge = await otp.Content.ReadFromJsonAsync<OtpBody>(Json);
        var authResponse = await client.PostAsJsonAsync("/api/auth/otp/verify", new { phone = SeedIds.AdminPhone, code = challenge!.DevCode });
        var auth = await authResponse.Content.ReadFromJsonAsync<AuthBody>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    private static async Task PatchAsync(HttpClient client, string url, object body)
    {
        var response = await client.PatchAsJsonAsync(url, body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static string UniqueStateCode()
    {
        const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        return new string(Enumerable.Range(0, 8).Select(_ => letters[Random.Shared.Next(letters.Length)]).ToArray());
    }

    private sealed record RangeBody(decimal? MinPrice, decimal? MaxPrice);
    private sealed record OtpBody(string? DevCode);
    private sealed record AuthBody(string Token);
}
