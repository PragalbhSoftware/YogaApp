using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using YogaMarketplace.Domain;
using YogaMarketplace.Infrastructure.Persistence;

namespace YogaMarketplace.Api.Tests;

public class ProviderFilterTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Price_rating_gender_and_available_today_each_narrow_the_list()
    {
        var clock = ClockAtLocal(10, 0);
        await using var factory = new YogaApiFactory();
        var host = WithClock(factory, clock);
        var cheap = await AddInstructorAsync(host, "Cheap Home", Gender.Female, home: 400, studio: 400, online: 400);
        var dear = await AddInstructorAsync(host, "Dear Home", Gender.Male, home: 1200, studio: 1200, online: 1200);
        var other = await AddInstructorAsync(host, "Other Gender", Gender.Other, home: 700, studio: 700, online: 700);
        await AddReviewsAsync(host, cheap, 5, 5);
        await AddReviewsAsync(host, dear, 3, 3);
        await AddOpenSlotAsync(host, cheap, SessionMode.Home, LocalDate(clock), new TimeOnly(18, 0));
        await AddOpenSlotAsync(host, dear, SessionMode.Home, LocalDate(clock), new TimeOnly(18, 0));

        var anon = host.CreateClient();
        var city = TestWorld.CityId;

        var min = await BrowseAsync(anon, $"cityId={city}&minPrice=1000");
        Assert.Contains(min, p => p.Id == dear);
        Assert.DoesNotContain(min, p => p.Id == cheap);

        var max = await BrowseAsync(anon, $"cityId={city}&maxPrice=450");
        Assert.Contains(max, p => p.Id == cheap);
        Assert.DoesNotContain(max, p => p.Id == dear);
        Assert.DoesNotContain(max, p => p.Id == SeedIds.AnanyaProviderId);

        var both = await BrowseAsync(anon, $"cityId={city}&minPrice=650&maxPrice=750");
        Assert.Contains(both, p => p.Id == other);
        Assert.DoesNotContain(both, p => p.Id == cheap);
        Assert.DoesNotContain(both, p => p.Id == dear);

        var rating = await BrowseAsync(anon, $"cityId={city}&minRating=4.5");
        Assert.Contains(rating, p => p.Id == cheap);
        Assert.DoesNotContain(rating, p => p.Id == dear);
        Assert.DoesNotContain(rating, p => p.Id == SeedIds.AnanyaProviderId);

        foreach (var (gender, id) in new[] { ("Female", cheap), ("Male", dear), ("Other", other) })
        {
            var list = await BrowseAsync(anon, $"cityId={city}&gender={gender}");
            Assert.Contains(list, p => p.Id == id);
            Assert.DoesNotContain(list, p => p.Id == (id == cheap ? dear : cheap));
        }

        var today = await BrowseAsync(anon, $"cityId={city}&availableToday=true");
        Assert.Contains(today, p => p.Id == cheap);
        Assert.Contains(today, p => p.Id == dear);
        Assert.DoesNotContain(today, p => p.Id == other);
    }

    [Fact]
    public async Task Filters_combine_with_city_area_and_mode_including_out_of_city_online()
    {
        var clock = ClockAtLocal(9, 0);
        await using var factory = new YogaApiFactory();
        var host = WithClock(factory, clock);
        var local = await AddInstructorAsync(host, "Local Combo", Gender.Female, home: 800, studio: 800, online: 800, areaId: SeedIds.AreaAndheri);
        var remote = await AddOnlineInstructorAsync(host, "Remote Combo", Gender.Female, online: 500);
        await AddReviewsAsync(host, local, 5, 4);
        await AddReviewsAsync(host, remote, 5, 5);
        await AddOpenSlotAsync(host, local, SessionMode.Home, LocalDate(clock), new TimeOnly(16, 0));
        await AddOpenSlotAsync(host, remote, SessionMode.Online, LocalDate(clock), new TimeOnly(16, 0));

        var anon = host.CreateClient();
        var query =
            $"cityId={TestWorld.CityId}&areaId={SeedIds.AreaAndheri}&mode=Home&minPrice=700&maxPrice=900&minRating=4.5&gender=Female&availableToday=true";
        var home = await BrowseAsync(anon, query);
        Assert.Contains(home, p => p.Id == local);
        Assert.DoesNotContain(home, p => p.Id == remote);
        Assert.DoesNotContain(home, p => p.Id == SeedIds.AnanyaProviderId);

        var online = await BrowseAsync(
            anon,
            $"cityId={TestWorld.CityId}&mode=Online&minPrice=450&maxPrice=550&minRating=4.5&gender=Female&availableToday=true");
        Assert.Contains(online, p => p.Id == remote && p.IsOutOfCity);
        Assert.DoesNotContain(online, p => p.Id == local);
    }

    [Fact]
    public async Task Price_uses_the_selected_mode_any_priced_mode_or_online_rate_when_out_of_city()
    {
        await using var factory = new YogaApiFactory();
        var mixed = await AddInstructorAsync(factory, "Mixed Rates", Gender.Male, home: 900, studio: 500, online: 300);
        var remote = await AddOnlineInstructorAsync(factory, "Remote Rates", Gender.Male, online: 450, home: 2000);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
            var service = await db.Services.SingleAsync(s => s.ProviderId == mixed);
            service.TrialEnabled = true;
            service.TrialPrice = 99m;
            await db.SaveChangesAsync();
        }

        var anon = factory.CreateClient();
        var city = TestWorld.CityId;

        var home = await BrowseAsync(anon, $"cityId={city}&mode=Home&minPrice=900&maxPrice=900");
        Assert.Contains(home, p => p.Id == mixed);
        Assert.DoesNotContain(home, p => p.Id == remote);

        var studio = await BrowseAsync(anon, $"cityId={city}&mode=Studio&maxPrice=500");
        Assert.Contains(studio, p => p.Id == mixed);

        var online = await BrowseAsync(anon, $"cityId={city}&mode=Online&minPrice=300&maxPrice=300");
        Assert.Contains(online, p => p.Id == mixed);

        var anyMode = await BrowseAsync(anon, $"cityId={city}&minPrice=300&maxPrice=300");
        Assert.Contains(anyMode, p => p.Id == mixed);

        var trialIgnored = await BrowseAsync(anon, $"cityId={city}&maxPrice=99");
        Assert.DoesNotContain(trialIgnored, p => p.Id == mixed);

        var remoteHomeIgnored = await BrowseAsync(anon, $"cityId={city}&minPrice=1500");
        Assert.DoesNotContain(remoteHomeIgnored, p => p.Id == remote);

        var remoteOnline = await BrowseAsync(anon, $"cityId={city}&minPrice=450&maxPrice=450");
        Assert.Contains(remoteOnline, p => p.Id == remote && p.IsOutOfCity);

        var boundary = await BrowseAsync(anon, $"cityId={city}&mode=Studio&minPrice=500&maxPrice=500");
        Assert.Contains(boundary, p => p.Id == mixed);
    }

    [Fact]
    public async Task Filters_run_before_paging()
    {
        var clock = ClockAtLocal(20, 0);
        await using var factory = new YogaApiFactory();
        var host = WithClock(factory, clock);
        await AddInstructorAsync(host, "Aaa Page", Gender.Female, home: 400, studio: 400, online: 400);
        var target = await AddInstructorAsync(host, "Zzz Target", Gender.Male, home: 1500, studio: 1500, online: 1500);
        await AddReviewsAsync(host, target, 5, 5);
        await AddOpenSlotAsync(host, target, SessionMode.Home, LocalDate(clock), new TimeOnly(21, 0));

        var anon = host.CreateClient();
        var city = TestWorld.CityId;
        var first = await BrowseAsync(anon, $"cityId={city}&page=1&pageSize=1");
        Assert.DoesNotContain(first, p => p.Id == target);

        foreach (var filter in new[] { "minRating=4.5", "availableToday=true", "minPrice=1400", "gender=Male" })
        {
            var page = await BrowseAsync(anon, $"cityId={city}&page=1&pageSize=1&{filter}");
            Assert.Contains(page, p => p.Id == target);
        }
    }

    [Fact]
    public async Task Rating_filter_keeps_the_boundary_and_a_fractional_average_and_drops_no_reviews()
    {
        await using var factory = new YogaApiFactory();
        var exact = await AddInstructorAsync(factory, "Exact Four", Gender.Female, home: 600, studio: 600, online: 600);
        var fraction = await AddInstructorAsync(factory, "Four Point Five", Gender.Female, home: 600, studio: 600, online: 600);
        var below = await AddInstructorAsync(factory, "Below Four", Gender.Female, home: 600, studio: 600, online: 600);
        var none = await AddInstructorAsync(factory, "No Reviews", Gender.Female, home: 600, studio: 600, online: 600);
        await AddReviewsAsync(factory, exact, 4, 4);
        await AddReviewsAsync(factory, fraction, 4, 5);
        await AddReviewsAsync(factory, below, 4, 3);

        var anon = factory.CreateClient();
        var four = await BrowseAsync(anon, $"cityId={TestWorld.CityId}&minRating=4");
        Assert.Contains(four, p => p.Id == exact);
        Assert.Contains(four, p => p.Id == fraction);
        Assert.DoesNotContain(four, p => p.Id == below);
        Assert.DoesNotContain(four, p => p.Id == none);

        var half = await BrowseAsync(anon, $"cityId={TestWorld.CityId}&minRating=4.5");
        Assert.Contains(half, p => p.Id == fraction);
        Assert.DoesNotContain(half, p => p.Id == exact);
    }

    [Fact]
    public async Task Gender_filter_skips_blank_gender_and_listing_json_hides_gender()
    {
        await using var factory = new YogaApiFactory();
        var blank = await AddInstructorAsync(factory, "No Gender", gender: null, home: 600, studio: 600, online: 600);
        var female = await AddInstructorAsync(factory, "Saved Female", Gender.Female, home: 600, studio: 600, online: 600);

        var anon = factory.CreateClient();
        var unfiltered = await anon.GetAsync($"/api/providers?cityId={TestWorld.CityId}");
        var json = await unfiltered.Content.ReadAsStringAsync();
        Assert.DoesNotContain("\"gender\"", json, StringComparison.OrdinalIgnoreCase);

        var filtered = await BrowseAsync(anon, $"cityId={TestWorld.CityId}&gender=female");
        Assert.Contains(filtered, p => p.Id == female);
        Assert.DoesNotContain(filtered, p => p.Id == blank);
    }

    [Fact]
    public async Task Available_today_uses_the_market_clock_open_slots_and_mode_scope()
    {
        var clock = ClockAtLocal(10, 30);
        await using var factory = new YogaApiFactory();
        var host = WithClock(factory, clock);
        var later = await AddInstructorAsync(host, "Later Today", Gender.Female, home: 600, studio: 600, online: 600);
        var started = await AddInstructorAsync(host, "Already Started", Gender.Female, home: 600, studio: 600, online: 600);
        var blocked = await AddInstructorAsync(host, "Blocked Slot", Gender.Female, home: 600, studio: 600, online: 600);
        var pending = await AddInstructorAsync(host, "Held Pending", Gender.Female, home: 600, studio: 600, online: 600);
        var upcoming = await AddInstructorAsync(host, "Held Upcoming", Gender.Female, home: 600, studio: 600, online: 600);
        var declined = await AddInstructorAsync(host, "Held Declined", Gender.Female, home: 600, studio: 600, online: 600);
        var cancelled = await AddInstructorAsync(host, "Held Cancelled", Gender.Female, home: 600, studio: 600, online: 600);
        var tomorrow = await AddInstructorAsync(host, "Tomorrow Only", Gender.Female, home: 600, studio: 600, online: 600);
        var onlineOnly = await AddInstructorAsync(host, "Online Slot", Gender.Female, home: 600, studio: 600, online: 600);
        var unpricedHome = await AddInstructorAsync(host, "Unpriced Home Slot", Gender.Female, home: 600, studio: 600, online: 600);
        var remote = await AddOnlineInstructorAsync(host, "Remote Today", Gender.Female, online: 500, home: 600);

        var today = LocalDate(clock);
        await AddOpenSlotAsync(host, later, SessionMode.Home, today, new TimeOnly(18, 0));
        await AddOpenSlotAsync(host, started, SessionMode.Home, today, new TimeOnly(9, 0));
        await AddOpenSlotAsync(host, blocked, SessionMode.Home, today, new TimeOnly(18, 0), blocked: true);
        await HoldSlotAsync(host, pending, SessionMode.Home, today, new TimeOnly(18, 0), BookingStatus.PendingAccept);
        await HoldSlotAsync(host, upcoming, SessionMode.Home, today, new TimeOnly(18, 0), BookingStatus.Upcoming);
        await HoldSlotAsync(host, declined, SessionMode.Home, today, new TimeOnly(18, 0), BookingStatus.Declined);
        await HoldSlotAsync(host, cancelled, SessionMode.Home, today, new TimeOnly(18, 0), BookingStatus.Cancelled);
        await AddOpenSlotAsync(host, tomorrow, SessionMode.Home, today.AddDays(1), new TimeOnly(18, 0));
        await AddOpenSlotAsync(host, onlineOnly, SessionMode.Online, today, new TimeOnly(18, 0));
        await AddOpenSlotAsync(host, unpricedHome, SessionMode.Home, today, new TimeOnly(18, 0));
        await AddOpenSlotAsync(host, remote, SessionMode.Online, today, new TimeOnly(18, 0));
        await AddOpenSlotAsync(host, remote, SessionMode.Home, today, new TimeOnly(18, 0));

        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
            var provider = await db.Providers.SingleAsync(p => p.Id == unpricedHome);
            provider.OffersHome = true;
            provider.HomeRate = null;
            await db.SaveChangesAsync();
        }

        var anon = host.CreateClient();
        var city = TestWorld.CityId;
        var list = await BrowseAsync(anon, $"cityId={city}&availableToday=true");
        Assert.Contains(list, p => p.Id == later);
        Assert.Contains(list, p => p.Id == declined);
        Assert.Contains(list, p => p.Id == cancelled);
        Assert.Contains(list, p => p.Id == onlineOnly);
        Assert.Contains(list, p => p.Id == remote && p.IsOutOfCity);
        Assert.DoesNotContain(list, p => p.Id == started);
        Assert.DoesNotContain(list, p => p.Id == blocked);
        Assert.DoesNotContain(list, p => p.Id == pending);
        Assert.DoesNotContain(list, p => p.Id == upcoming);
        Assert.DoesNotContain(list, p => p.Id == tomorrow);
        Assert.DoesNotContain(list, p => p.Id == unpricedHome);

        var home = await BrowseAsync(anon, $"cityId={city}&mode=Home&availableToday=true");
        Assert.Contains(home, p => p.Id == later);
        Assert.DoesNotContain(home, p => p.Id == onlineOnly);
        Assert.DoesNotContain(home, p => p.Id == remote);

        var online = await BrowseAsync(anon, $"cityId={city}&mode=Online&availableToday=true");
        Assert.Contains(online, p => p.Id == onlineOnly);
        Assert.Contains(online, p => p.Id == remote);
        Assert.DoesNotContain(online, p => p.Id == later);
    }

    [Fact]
    public async Task Available_today_follows_the_market_date_across_the_utc_day_line()
    {
        var zone = MarketClock.Zone;
        var utcEvening = new DateTimeOffset(2026, 6, 15, 20, 0, 0, TimeSpan.Zero);
        var local = TimeZoneInfo.ConvertTimeFromUtc(utcEvening.UtcDateTime, zone);
        if (DateOnly.FromDateTime(local) == DateOnly.FromDateTime(utcEvening.UtcDateTime))
        {
            utcEvening = new DateTimeOffset(2026, 6, 15, 2, 0, 0, TimeSpan.Zero);
            local = TimeZoneInfo.ConvertTimeFromUtc(utcEvening.UtcDateTime, zone);
        }

        var clock = new TestClock(utcEvening);
        await using var factory = new YogaApiFactory();
        var host = WithClock(factory, clock);
        var marketToday = await AddInstructorAsync(host, "Market Today", Gender.Female, home: 600, studio: 600, online: 600);
        var utcToday = await AddInstructorAsync(host, "Utc Today", Gender.Female, home: 600, studio: 600, online: 600);
        var marketDate = DateOnly.FromDateTime(local);
        var utcDate = DateOnly.FromDateTime(utcEvening.UtcDateTime);
        await AddOpenSlotAsync(host, marketToday, SessionMode.Home, marketDate, new TimeOnly(23, 0));
        if (utcDate != marketDate)
            await AddOpenSlotAsync(host, utcToday, SessionMode.Home, utcDate, new TimeOnly(23, 0));

        var anon = host.CreateClient();
        var list = await BrowseAsync(anon, $"cityId={TestWorld.CityId}&availableToday=true");
        Assert.Contains(list, p => p.Id == marketToday);
        if (utcDate != marketDate)
            Assert.DoesNotContain(list, p => p.Id == utcToday);
    }

    [Theory]
    [InlineData("minPrice=-1")]
    [InlineData("minPrice=abc")]
    [InlineData("minPrice=800&maxPrice=100")]
    [InlineData("minRating=0.5")]
    [InlineData("minRating=5.5")]
    [InlineData("minRating=nope")]
    [InlineData("gender=Unknown")]
    [InlineData("gender=0")]
    [InlineData("availableToday=yes")]
    public async Task Invalid_filters_return_filter_invalid(string query)
    {
        await using var factory = new YogaApiFactory();
        var anon = factory.CreateClient();
        var response = await anon.GetAsync($"/api/providers?cityId={TestWorld.CityId}&{query}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("\"code\":\"filter_invalid\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Legacy_city_path_applies_the_new_filters_before_paging()
    {
        await using var factory = new YogaApiFactory();
        var cheap = await AddInstructorAsync(factory, "Legacy Cheap", Gender.Male, home: 350, studio: 350, online: 350);
        var list = await BrowseAsync(factory.CreateClient(), $"city={TestWorld.CityName}&maxPrice=360");
        Assert.Contains(list, p => p.Id == cheap);
        Assert.DoesNotContain(list, p => p.Id == SeedIds.AnanyaProviderId);
    }

    [SqlServerFact]
    public async Task SqlServer_keeps_a_fractional_rating_average_and_translates_available_today()
    {
        var clock = ClockAtLocal(10, 0);
        await using var factory = new SqlServerYogaApiFactory();
        var host = WithClock(factory, clock);
        var rated = await AddInstructorAsync(host, "Sql Rated", Gender.Female, home: 600, studio: 600, online: 600);
        var open = await AddInstructorAsync(host, "Sql Open", Gender.Male, home: 600, studio: 600, online: 600);
        await AddReviewsAsync(host, rated, 4, 5);
        await AddOpenSlotAsync(host, open, SessionMode.Home, LocalDate(clock), new TimeOnly(18, 0));

        var anon = host.CreateClient();
        var rating = await BrowseAsync(anon, $"cityId={TestWorld.CityId}&minRating=4.5");
        Assert.Contains(rating, p => p.Id == rated);

        var today = await BrowseAsync(anon, $"cityId={TestWorld.CityId}&availableToday=true");
        Assert.Contains(today, p => p.Id == open);
        Assert.DoesNotContain(today, p => p.Id == rated);
    }

    private static TestClock ClockAtLocal(int hour, int minute)
    {
        var local = new DateTime(2026, 6, 15, hour, minute, 0, DateTimeKind.Unspecified);
        var utc = TimeZoneInfo.ConvertTimeToUtc(local, MarketClock.Zone);
        return new TestClock(new DateTimeOffset(utc, TimeSpan.Zero));
    }

    private static DateOnly LocalDate(TestClock clock) =>
        MarketClock.Today(clock.GetUtcNow());

    private static WebApplicationFactory<Program> WithClock(YogaApiFactory factory, TestClock clock) =>
        factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock))));

    private static async Task<List<ProviderBody>> BrowseAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/providers?{query}");
        var payload = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, payload);
        return JsonSerializer.Deserialize<List<ProviderBody>>(payload, Json)!;
    }

    private static Task<Guid> AddInstructorAsync(
        WebApplicationFactory<Program> host,
        string name,
        Gender? gender,
        decimal home,
        decimal studio,
        decimal online,
        Guid? areaId = null) =>
        AddInstructorCoreAsync(host, name, gender, areaId ?? SeedIds.AreaBandra, true, true, true, home, studio, online);

    private static Task<Guid> AddOnlineInstructorAsync(
        WebApplicationFactory<Program> host,
        string name,
        Gender? gender,
        decimal online,
        decimal? home = null) =>
        AddRemoteOnlineAsync(host, name, gender, online, home);

    private static async Task<Guid> AddRemoteOnlineAsync(
        WebApplicationFactory<Program> host,
        string name,
        Gender? gender,
        decimal online,
        decimal? home)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
        var state = new State { Id = Guid.NewGuid(), Name = name + " State", Code = UniqueStateCode(), IsActive = true };
        var city = new City { Id = Guid.NewGuid(), Name = name + " City", StateId = state.Id, IsActive = true, Slug = Guid.NewGuid().ToString("N") };
        var area = new Area { Id = Guid.NewGuid(), CityId = city.Id, Name = name + " Area", Pincode = "560002", IsActive = true };
        db.States.Add(state);
        db.Cities.Add(city);
        db.Areas.Add(area);
        await db.SaveChangesAsync();
        return await AddInstructorCoreAsync(host, name, gender, area.Id, home is not null, false, true, home, null, online);
    }

    private static async Task<Guid> AddInstructorCoreAsync(
        WebApplicationFactory<Program> host,
        string name,
        Gender? gender,
        Guid areaId,
        bool offersHome,
        bool offersStudio,
        bool offersOnline,
        decimal? home,
        decimal? studio,
        decimal? online)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
        var userId = Guid.NewGuid();
        var providerId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        db.Users.Add(new User
        {
            Id = userId,
            Phone = "+9197" + Random.Shared.Next(10000000, 99999999),
            Name = name,
            Gender = gender,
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
            OffersHome = offersHome,
            OffersStudio = offersStudio,
            OffersOnline = offersOnline,
            HomeRate = home,
            StudioRate = studio,
            OnlineRate = online,
            StudioAddress = offersStudio ? "Studio" : null,
            GoogleMeetLink = offersOnline ? "https://meet.google.com/abc-defg-hij" : null,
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

    private static async Task AddOpenSlotAsync(
        WebApplicationFactory<Program> host,
        Guid providerId,
        SessionMode mode,
        DateOnly date,
        TimeOnly start,
        bool blocked = false)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
        db.AvailabilitySlots.Add(new AvailabilitySlot
        {
            Id = Guid.NewGuid(),
            ProviderId = providerId,
            Mode = mode,
            Date = date,
            StartTime = start,
            EndTime = start.AddHours(1),
            IsBlocked = blocked
        });
        await db.SaveChangesAsync();
    }

    private static async Task HoldSlotAsync(
        WebApplicationFactory<Program> host,
        Guid providerId,
        SessionMode mode,
        DateOnly date,
        TimeOnly start,
        BookingStatus status)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
        var slot = new AvailabilitySlot
        {
            Id = Guid.NewGuid(),
            ProviderId = providerId,
            Mode = mode,
            Date = date,
            StartTime = start,
            EndTime = start.AddHours(1)
        };
        db.AvailabilitySlots.Add(slot);
        var customerId = await AddCustomerAsync(db);
        var serviceId = await db.Services.Where(s => s.ProviderId == providerId).Select(s => s.Id).SingleAsync();
        db.Bookings.Add(BookingRow(customerId, providerId, serviceId, slot.Id, mode, status));
        await db.SaveChangesAsync();
    }

    private static async Task AddReviewsAsync(WebApplicationFactory<Program> host, Guid providerId, params int[] ratings)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
        var serviceId = await db.Services.Where(s => s.ProviderId == providerId).Select(s => s.Id).SingleAsync();
        var hour = 6;
        foreach (var rating in ratings)
        {
            var slot = new AvailabilitySlot
            {
                Id = Guid.NewGuid(),
                ProviderId = providerId,
                Mode = SessionMode.Online,
                Date = new DateOnly(2026, 1, 10),
                StartTime = new TimeOnly(hour, 0),
                EndTime = new TimeOnly(hour, 30)
            };
            hour++;
            db.AvailabilitySlots.Add(slot);
            var customerId = await AddCustomerAsync(db);
            var booking = BookingRow(customerId, providerId, serviceId, slot.Id, SessionMode.Online, BookingStatus.Completed);
            db.Bookings.Add(booking);
            db.Reviews.Add(new Review
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                CustomerId = customerId,
                ProviderId = providerId,
                Rating = rating,
                CreatedAt = DateTimeOffset.UtcNow
            });
        }
        await db.SaveChangesAsync();
    }

    private static async Task<Guid> AddCustomerAsync(YogaDbContext db)
    {
        var id = Guid.NewGuid();
        db.Users.Add(new User
        {
            Id = id,
            Phone = "+9196" + Random.Shared.Next(10000000, 99999999),
            Name = "Reviewer",
            Role = UserRole.Customer,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        return id;
    }

    private static Booking BookingRow(
        Guid customerId,
        Guid providerId,
        Guid serviceId,
        Guid slotId,
        SessionMode mode,
        BookingStatus status) => new()
    {
        Id = Guid.NewGuid(),
        CustomerId = customerId,
        ProviderId = providerId,
        ServiceId = serviceId,
        SlotId = slotId,
        Mode = mode,
        Status = status,
        Amount = 500,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };

    private static string UniqueStateCode()
    {
        const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        return new string(Enumerable.Range(0, 8).Select(_ => letters[Random.Shared.Next(letters.Length)]).ToArray());
    }

    private sealed record ProviderBody(Guid Id, string DisplayName, bool IsOutOfCity);
}
