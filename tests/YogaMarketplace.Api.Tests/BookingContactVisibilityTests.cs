using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using YogaMarketplace.Domain;
using YogaMarketplace.Infrastructure.Persistence;

namespace YogaMarketplace.Api.Tests;

public class BookingContactVisibilityTests : IClassFixture<YogaApiFactory>
{
    private const string KeySecret = "dev-only-not-a-live-key-secret";
    private const string StudioAddress = "Lotus Studio, Bandra West, Mumbai";
    private const string MeetLink = "https://meet.google.com/abc-defg-hij";
    private const string InstructorEmail = "ananya@example.com";
    private const string HomeAddress = "14th Road, Bandra West";
    private const string Landmark = "Near the station";
    private const string HomeArea = "Bandra";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly YogaApiFactory _factory;
    private static int _slotCounter;

    public BookingContactVisibilityTests(YogaApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Public_provider_detail_hides_studio_address_for_anonymous_and_accepted_customers()
    {
        AssertPublicProfileHidesContact(await _factory.CreateClient().GetStringAsync($"/api/providers/{SeedIds.AnanyaProviderId}"));

        var customer = await CustomerAsync("Accepted Viewer", "accepted.viewer@example.com");
        var booked = await BookAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Studio"), "Studio");
        var instructor = await InstructorAsync();
        await PostJsonAsync(instructor.Client, $"/api/bookings/{booked.Id}/accept");

        AssertPublicProfileHidesContact(await customer.Client.GetStringAsync($"/api/providers/{SeedIds.AnanyaProviderId}"));

        var listJson = await _factory.CreateClient().GetStringAsync($"/api/providers?cityId={TestWorld.CityId}");
        Assert.DoesNotContain(StudioAddress, listJson, StringComparison.Ordinal);
        Assert.DoesNotContain("meet.google.com", listJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(SeedIds.AnanyaPhone, listJson, StringComparison.Ordinal);
        Assert.DoesNotContain(InstructorEmail, listJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pending_bookings_hide_contact_and_instructor_home_address_on_lists_and_checkout()
    {
        var customer = await CustomerAsync("Pending Customer", "pending.customer@example.com");
        var instructor = await InstructorAsync();

        var studioOrder = await CreateOrderAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Studio"), "Studio");
        var studioConfirm = await customer.Client.PostAsJsonAsync("/api/bookings/confirm", ConfirmBody(studioOrder.OrderId, "pay_vis_studio"));
        var studioJson = await studioConfirm.Content.ReadAsStringAsync();
        Assert.True(studioConfirm.IsSuccessStatusCode, studioJson);
        var studio = JsonSerializer.Deserialize<BookingBody>(studioJson, Json)!;
        Assert.Equal("PendingAccept", studio.Status);
        AssertHiddenContact(studioJson);
        Assert.DoesNotContain(StudioAddress, studioJson, StringComparison.Ordinal);

        var onlineOrder = await CreateOrderAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Online"), "Online");
        var onlineLocal = await customer.Client.PostAsJsonAsync("/api/bookings/local-confirm", new { orderId = onlineOrder.OrderId });
        var onlineJson = await onlineLocal.Content.ReadAsStringAsync();
        Assert.True(onlineLocal.IsSuccessStatusCode, onlineJson);
        var online = JsonSerializer.Deserialize<BookingBody>(onlineJson, Json)!;
        Assert.Equal("PendingAccept", online.Status);
        AssertHiddenContact(onlineJson);
        Assert.DoesNotContain("meet.google.com", onlineJson, StringComparison.OrdinalIgnoreCase);

        var home = await BookAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Home"), "Home");
        var customerMine = await customer.Client.GetStringAsync("/api/bookings/me");
        AssertHiddenContact(BookingJson(customerMine, studio.Id));
        AssertHiddenContact(BookingJson(customerMine, online.Id));
        var customerHome = BookingJson(customerMine, home.Id);
        AssertHiddenContact(customerHome);
        using (var homeDoc = JsonDocument.Parse(customerHome))
        {
            Assert.Equal(HomeAddress, homeDoc.RootElement.GetProperty("homeAddress").GetString());
            Assert.Equal(Landmark, homeDoc.RootElement.GetProperty("landmark").GetString());
            Assert.Equal(HomeArea, homeDoc.RootElement.GetProperty("homeArea").GetString());
        }

        var instructorList = await instructor.Client.GetStringAsync("/api/bookings/instructor");
        AssertHiddenContact(BookingJson(instructorList, studio.Id));
        AssertHiddenContact(BookingJson(instructorList, online.Id));
        var instructorHome = BookingJson(instructorList, home.Id);
        AssertHiddenContact(instructorHome);
        AssertJsonNull(instructorHome, "homeAddress");
        AssertJsonNull(instructorHome, "landmark");
        using (var instructorHomeDoc = JsonDocument.Parse(instructorHome))
            Assert.Equal(HomeArea, instructorHomeDoc.RootElement.GetProperty("homeArea").GetString());
        Assert.DoesNotContain(HomeAddress, instructorHome, StringComparison.Ordinal);
        Assert.DoesNotContain(Landmark, instructorHome, StringComparison.Ordinal);

        var creditCustomer = await CustomerAsync("Credit Customer", "credit.customer@example.com");
        await BuyStudioCreditAsync(creditCustomer.Client);
        var creditResponse = await creditCustomer.Client.PostAsJsonAsync(
            "/api/bookings/credit",
            new { slotId = await FirstOpenSlotAsync(creditCustomer.Client, "Studio") });
        var creditJson = await creditResponse.Content.ReadAsStringAsync();
        Assert.True(creditResponse.IsSuccessStatusCode, creditJson);
        Assert.Equal("PendingAccept", JsonSerializer.Deserialize<BookingBody>(creditJson, Json)!.Status);
        AssertHiddenContact(creditJson);
        Assert.DoesNotContain(StudioAddress, creditJson, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("accept")]
    [InlineData("complete")]
    [InlineData("noshow")]
    public async Task Accepted_bookings_reveal_contact_and_the_full_home_address(string settle)
    {
        var customer = await CustomerAsync("Accepted Customer " + settle, $"accepted.{settle}@example.com");
        var instructor = await InstructorAsync();

        var studio = await BookAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Studio"), "Studio");
        var online = await BookAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Online"), "Online");
        var home = await BookAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Home"), "Home");

        await PostJsonAsync(instructor.Client, $"/api/bookings/{studio.Id}/accept");
        await PostJsonAsync(instructor.Client, $"/api/bookings/{online.Id}/accept");
        var acceptedHome = await PostJsonAsync(instructor.Client, $"/api/bookings/{home.Id}/accept");
        Assert.Contains(HomeAddress, acceptedHome, StringComparison.Ordinal);

        if (settle != "accept")
        {
            await PostJsonAsync(instructor.Client, $"/api/bookings/{studio.Id}/{settle}");
            await PostJsonAsync(instructor.Client, $"/api/bookings/{online.Id}/{settle}");
            await PostJsonAsync(instructor.Client, $"/api/bookings/{home.Id}/{settle}");
        }

        var expected = settle switch
        {
            "complete" => "Completed",
            "noshow" => "NoShow",
            _ => "Upcoming"
        };

        var mine = await customer.Client.GetStringAsync("/api/bookings/me");
        AssertRevealed(BookingJson(mine, studio.Id), expected, instructor, studio: StudioAddress);
        AssertRevealed(BookingJson(mine, online.Id), expected, instructor, meet: MeetLink);
        var customerHome = BookingJson(mine, home.Id);
        AssertRevealed(customerHome, expected, instructor);
        using (var doc = JsonDocument.Parse(customerHome))
        {
            Assert.Equal(HomeAddress, doc.RootElement.GetProperty("homeAddress").GetString());
            Assert.Equal(Landmark, doc.RootElement.GetProperty("landmark").GetString());
        }

        var listed = await instructor.Client.GetStringAsync("/api/bookings/instructor");
        AssertRevealed(BookingJson(listed, studio.Id), expected, customer, studio: StudioAddress);
        AssertRevealed(BookingJson(listed, online.Id), expected, customer, meet: MeetLink);
        var instructorHome = BookingJson(listed, home.Id);
        AssertRevealed(instructorHome, expected, customer);
        using (var doc = JsonDocument.Parse(instructorHome))
        {
            Assert.Equal(HomeAddress, doc.RootElement.GetProperty("homeAddress").GetString());
            Assert.Equal(Landmark, doc.RootElement.GetProperty("landmark").GetString());
        }
    }

    [Fact]
    public async Task Declined_and_cancelled_bookings_keep_contact_and_instructor_home_address_hidden()
    {
        var customer = await CustomerAsync("Hidden After End", "hidden.end@example.com");
        var instructor = await InstructorAsync();

        var declinedHome = await BookAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Home"), "Home");
        var declineJson = await PostJsonAsync(instructor.Client, $"/api/bookings/{declinedHome.Id}/decline");
        Assert.Equal("Declined", JsonSerializer.Deserialize<BookingBody>(declineJson, Json)!.Status);
        AssertHiddenContact(declineJson);
        AssertJsonNull(declineJson, "homeAddress");
        AssertJsonNull(declineJson, "landmark");
        Assert.DoesNotContain(HomeAddress, declineJson, StringComparison.Ordinal);

        var pendingCancel = await BookAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Studio"), "Studio");
        var pendingCancelJson = await PostJsonAsync(customer.Client, $"/api/bookings/{pendingCancel.Id}/cancel");
        Assert.Equal("Cancelled", JsonSerializer.Deserialize<BookingBody>(pendingCancelJson, Json)!.Status);
        AssertHiddenContact(pendingCancelJson);
        Assert.DoesNotContain(StudioAddress, pendingCancelJson, StringComparison.Ordinal);

        var accepted = await BookAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Online"), "Online");
        await PostJsonAsync(instructor.Client, $"/api/bookings/{accepted.Id}/accept");
        var afterAcceptCancel = await PostJsonAsync(customer.Client, $"/api/bookings/{accepted.Id}/cancel");
        Assert.Equal("Cancelled", JsonSerializer.Deserialize<BookingBody>(afterAcceptCancel, Json)!.Status);
        AssertHiddenContact(afterAcceptCancel);
        Assert.DoesNotContain("meet.google.com", afterAcceptCancel, StringComparison.OrdinalIgnoreCase);

        var mine = await customer.Client.GetStringAsync("/api/bookings/me");
        AssertHiddenContact(BookingJson(mine, declinedHome.Id));
        AssertHiddenContact(BookingJson(mine, pendingCancel.Id));
        AssertHiddenContact(BookingJson(mine, accepted.Id));

        var listed = await instructor.Client.GetStringAsync("/api/bookings/instructor");
        var instructorDeclined = BookingJson(listed, declinedHome.Id);
        AssertHiddenContact(instructorDeclined);
        AssertJsonNull(instructorDeclined, "homeAddress");
        AssertJsonNull(instructorDeclined, "landmark");
        AssertHiddenContact(BookingJson(listed, pendingCancel.Id));
        AssertHiddenContact(BookingJson(listed, accepted.Id));
    }

    [Fact]
    public async Task A_non_party_never_receives_another_bookings_contact_or_location()
    {
        var customer = await CustomerAsync("Party Customer", "party.customer@example.com");
        var booked = await BookAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Home"), "Home");

        var stranger = await CustomerAsync("Stranger", "stranger@example.com");
        var mine = await stranger.Client.GetStringAsync("/api/bookings/me");
        Assert.DoesNotContain(booked.Id.ToString(), mine, StringComparison.OrdinalIgnoreCase);
        AssertNoLeakedContact(mine, customer.Phone);

        var instructorList = await stranger.Client.GetAsync("/api/bookings/instructor");
        var instructorJson = await instructorList.Content.ReadAsStringAsync();
        Assert.True(
            instructorList.StatusCode is HttpStatusCode.OK or HttpStatusCode.Forbidden or HttpStatusCode.NotFound,
            instructorJson);
        Assert.DoesNotContain(booked.Id.ToString(), instructorJson, StringComparison.OrdinalIgnoreCase);
        AssertNoLeakedContact(instructorJson, customer.Phone);

        foreach (var path in new[]
                 {
                     $"/api/bookings/{booked.Id}/accept",
                     $"/api/bookings/{booked.Id}/decline",
                     $"/api/bookings/{booked.Id}/cancel"
                 })
        {
            var response = await stranger.Client.PostAsJsonAsync(path, new { });
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound, body);
            AssertNoLeakedContact(body, customer.Phone);
        }

        var quote = await stranger.Client.GetAsync($"/api/bookings/{booked.Id}/cancel-quote");
        var quoteBody = await quote.Content.ReadAsStringAsync();
        Assert.True(quote.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound, quoteBody);
        AssertNoLeakedContact(quoteBody, customer.Phone);

        var guest = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/api/bookings/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/api/bookings/instructor")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsJsonAsync($"/api/bookings/{booked.Id}/accept", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsJsonAsync($"/api/bookings/{booked.Id}/cancel", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync($"/api/bookings/{booked.Id}/cancel-quote")).StatusCode);
    }

    [Fact]
    public async Task Own_profile_and_admin_booking_detail_still_show_contact()
    {
        var customer = await CustomerAsync("Own Profile", "own.profile@example.com");
        var booked = await BookAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Studio"), "Studio");

        var profile = await customer.Client.GetStringAsync("/api/profile");
        Assert.Contains(customer.Phone, profile, StringComparison.Ordinal);

        var instructor = await InstructorAsync();
        var me = await instructor.Client.GetStringAsync("/api/providers/me");
        Assert.Contains(InstructorEmail, me, StringComparison.Ordinal);
        Assert.Contains(StudioAddress, me, StringComparison.Ordinal);
        Assert.Contains("meet.google.com", me, StringComparison.OrdinalIgnoreCase);

        var admin = await SignInAsync(SeedIds.AdminPhone);
        var detail = await admin.GetStringAsync($"/api/admin/bookings/{booked.Id}");
        Assert.Contains(StudioAddress, detail, StringComparison.Ordinal);
        Assert.Contains(customer.Phone, detail, StringComparison.Ordinal);
        Assert.Contains("PendingAccept", detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Home_area_is_required_for_a_typed_address_and_saved_fallback_uses_the_saved_area()
    {
        var customer = await CustomerAsync("Area Rules", "area.rules@example.com");
        var slotId = await FirstOpenSlotAsync(customer.Client, "Home");

        var missing = await customer.Client.PostAsJsonAsync("/api/bookings/orders", new
        {
            slotId,
            homeAddress = HomeAddress,
            landmark = Landmark
        });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Contains("area", (await missing.Content.ReadFromJsonAsync<ErrorBody>(Json))!.Error, StringComparison.OrdinalIgnoreCase);

        var blank = await customer.Client.PostAsJsonAsync("/api/bookings/orders", new
        {
            slotId,
            homeAddress = HomeAddress,
            landmark = Landmark,
            homeArea = "  "
        });
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Contains("area", (await blank.Content.ReadFromJsonAsync<ErrorBody>(Json))!.Error, StringComparison.OrdinalIgnoreCase);

        await PutVisitAddressAsync(customer.Client, "12 Hill Road", "Bandra West", "Near the station");
        var typed = await CreateOrderAsync(customer.Client, slotId, "Home", HomeAddress, Landmark, "Andheri");
        await ConfirmAsync(customer.Client, typed.OrderId, "pay_area_mismatch");
        var stored = await LoadBookingBySlotAsync(slotId);
        Assert.Equal("Andheri", stored.HomeArea);
        Assert.Equal(HomeAddress, stored.HomeAddress);

        var fallbackCustomer = await CustomerAsync("Saved Area", "saved.area@example.com");
        await PutVisitAddressAsync(fallbackCustomer.Client, "12 Hill Road", "Powai", "Near the lake");
        var fallbackSlot = await FirstOpenSlotAsync(fallbackCustomer.Client, "Home");
        var fallbackOrder = await PostAsync<CheckoutBody>(fallbackCustomer.Client, "/api/bookings/orders", new { slotId = fallbackSlot });
        var fallbackBooking = await ConfirmAsync(fallbackCustomer.Client, fallbackOrder.OrderId, "pay_area_saved");
        Assert.Equal("Powai", fallbackBooking.HomeArea);
        var saved = await LoadBookingBySlotAsync(fallbackSlot);
        Assert.Equal("Powai", saved.HomeArea);
        Assert.Contains("Powai", saved.HomeAddress, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Instructor_pending_view_does_not_guess_area_when_the_snapshot_is_missing()
    {
        var customer = await CustomerAsync("Legacy Home", "legacy.home@example.com");
        var instructor = await InstructorAsync();
        var booked = await BookAsync(customer.Client, await FirstOpenSlotAsync(customer.Client, "Home"), "Home");
        await ClearHomeAreaAsync(booked.Id);

        var listed = await instructor.Client.GetStringAsync("/api/bookings/instructor");
        var row = BookingJson(listed, booked.Id);
        AssertJsonNull(row, "homeArea");
        AssertJsonNull(row, "homeAddress");
        AssertJsonNull(row, "landmark");
        Assert.DoesNotContain(HomeAddress, row, StringComparison.Ordinal);

        var mine = BookingJson(await customer.Client.GetStringAsync("/api/bookings/me"), booked.Id);
        using var doc = JsonDocument.Parse(mine);
        Assert.Equal(HomeAddress, doc.RootElement.GetProperty("homeAddress").GetString());
        Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("homeArea").ValueKind);
    }

    private static void AssertPublicProfileHidesContact(string json)
    {
        AssertJsonNull(json, "studioAddress");
        Assert.DoesNotContain(StudioAddress, json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"phone\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"email\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("meet.google.com", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("googleMeetLink", json, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertHiddenContact(string json)
    {
        AssertJsonNull(json, "otherPartyPhone");
        AssertJsonNull(json, "otherPartyEmail");
        AssertJsonNull(json, "studioAddress");
        AssertJsonNull(json, "meetLink");
    }

    private static void AssertRevealed(string json, string status, SignedIn other, string? studio = null, string? meet = null)
    {
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(status, doc.RootElement.GetProperty("status").GetString());
        Assert.Equal(other.Phone, doc.RootElement.GetProperty("otherPartyPhone").GetString());
        Assert.Equal(other.Email, doc.RootElement.GetProperty("otherPartyEmail").GetString());
        if (studio is not null)
            Assert.Equal(studio, doc.RootElement.GetProperty("studioAddress").GetString());
        if (meet is not null)
            Assert.Equal(meet, doc.RootElement.GetProperty("meetLink").GetString());
    }

    private static void AssertJsonNull(string json, string key)
    {
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.TryGetProperty(key, out var value), json);
        Assert.Equal(JsonValueKind.Null, value.ValueKind);
        Assert.DoesNotContain($"\"{key}\": \"\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain($"\"{key}\":\"\"", json, StringComparison.Ordinal);
        Assert.True(
            json.Contains($"\"{key}\": null", StringComparison.Ordinal)
            || json.Contains($"\"{key}\":null", StringComparison.Ordinal),
            json);
    }

    private static string BookingJson(string listJson, Guid id)
    {
        using var doc = JsonDocument.Parse(listJson);
        foreach (var row in doc.RootElement.EnumerateArray())
        {
            if (row.GetProperty("id").GetGuid() == id)
                return row.GetRawText();
        }

        throw new InvalidOperationException($"Booking {id} was not in the list.");
    }

    private static void AssertNoLeakedContact(string json, string customerPhone)
    {
        Assert.DoesNotContain(StudioAddress, json, StringComparison.Ordinal);
        Assert.DoesNotContain("meet.google.com", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(HomeAddress, json, StringComparison.Ordinal);
        Assert.DoesNotContain(customerPhone, json, StringComparison.Ordinal);
        Assert.DoesNotContain(SeedIds.AnanyaPhone, json, StringComparison.Ordinal);
        Assert.DoesNotContain(InstructorEmail, json, StringComparison.Ordinal);
    }

    private async Task<SignedIn> CustomerAsync(string name, string email)
    {
        var client = _factory.CreateClient();
        var (token, phone) = await SignUpAsync(client, name, "Female");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await SetEmailAsync(phone, email);
        return new SignedIn(client, phone, email);
    }

    private async Task<SignedIn> InstructorAsync()
    {
        var client = await SignInAsync(SeedIds.AnanyaPhone);
        return new SignedIn(client, SeedIds.AnanyaPhone, InstructorEmail);
    }

    private async Task SetEmailAsync(string phone, string email)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
        var user = await db.Users.SingleAsync(u => u.Phone == phone);
        user.Email = email;
        await db.SaveChangesAsync();
    }

    private async Task ClearHomeAreaAsync(Guid bookingId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
        var booking = await db.Bookings.SingleAsync(b => b.Id == bookingId);
        booking.HomeArea = null;
        await db.SaveChangesAsync();
    }

    private async Task BuyStudioCreditAsync(HttpClient customer)
    {
        var admin = await SignInAsync(SeedIds.AdminPhone);
        var pack = await PostAsync<IdBody>(admin, "/api/admin/packs", new
        {
            name = "Vis pack " + Guid.NewGuid().ToString("N")[..8],
            sessions = 2,
            price = 1600m,
            validityDays = 30,
            priceCap = 5000m
        });
        var order = await PostAsync<CheckoutBody>(customer, $"/api/packs/{pack.Id}/orders", new { });
        await PostAsync<JsonElement>(customer, "/api/packs/local-confirm", new { orderId = order.OrderId });
    }

    private async Task PutVisitAddressAsync(HttpClient client, string line1, string area, string landmark)
    {
        var response = await client.PutAsJsonAsync("/api/profile/visit-address", new
        {
            line1,
            area,
            city = TestWorld.CityName,
            pin = "400050",
            landmark
        });
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
    }

    private async Task<Booking> LoadBookingBySlotAsync(Guid slotId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
        return await db.Bookings.AsNoTracking().SingleAsync(b => b.SlotId == slotId);
    }

    private async Task<BookingBody> BookAsync(HttpClient client, Guid slotId, string mode)
    {
        var order = await CreateOrderAsync(client, slotId, mode);
        return await ConfirmAsync(client, order.OrderId, "pay_vis_" + Guid.NewGuid().ToString("N")[..10]);
    }

    private async Task<CheckoutBody> CreateOrderAsync(
        HttpClient client,
        Guid slotId,
        string mode,
        string? homeAddress = HomeAddress,
        string? landmark = Landmark,
        string? homeArea = HomeArea)
    {
        object body = mode == "Home"
            ? new { slotId, homeAddress, landmark, homeArea }
            : new { slotId };
        return await PostAsync<CheckoutBody>(client, "/api/bookings/orders", body);
    }

    private async Task<BookingBody> ConfirmAsync(HttpClient client, string orderId, string paymentId) =>
        await PostAsync<BookingBody>(client, "/api/bookings/confirm", ConfirmBody(orderId, paymentId));

    private static object ConfirmBody(string orderId, string paymentId) => new
    {
        orderId,
        paymentId,
        signature = SignPayment(orderId, paymentId)
    };

    private async Task<string> PostJsonAsync(HttpClient client, string url)
    {
        var response = await client.PostAsJsonAsync(url, new { });
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, json);
        return json;
    }

    private async Task<Guid> FirstOpenSlotAsync(HttpClient client, string mode)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<YogaDbContext>();
        var n = Interlocked.Increment(ref _slotCounter);
        var start = new TimeOnly(0, 5).AddMinutes(20 * (n % 50));
        var id = Guid.NewGuid();
        db.AvailabilitySlots.Add(new AvailabilitySlot
        {
            Id = id,
            ProviderId = SeedIds.AnanyaProviderId,
            Mode = Enum.Parse<SessionMode>(mode),
            Date = MarketClock.Today(DateTimeOffset.UtcNow).AddDays(3 + n / 50),
            StartTime = start,
            EndTime = start.AddMinutes(15)
        });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task<(string Token, string Phone)> SignUpAsync(HttpClient client, string name, string gender)
    {
        var phone = NewPhone();
        var otp = await PostAsync<OtpBody>(client, "/api/auth/otp/request", new { phone, name, gender, isNewUser = true, acceptedPolicies = true });
        var auth = await PostAsync<AuthBody>(client, "/api/auth/otp/verify", new { phone, code = otp.DevCode });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        await TestPreferredCity.PreferHarborAsync(client);
        return (auth.Token, phone);
    }

    private async Task<HttpClient> SignInAsync(string phone)
    {
        var client = _factory.CreateClient();
        var otp = await PostAsync<OtpBody>(client, "/api/auth/otp/request", new { phone, isNewUser = false });
        var auth = await PostAsync<AuthBody>(client, "/api/auth/otp/verify", new { phone, code = otp.DevCode });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    private static async Task<T> PostAsync<T>(HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body);
        var payload = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, payload);
        var parsed = JsonSerializer.Deserialize<T>(payload, Json);
        Assert.NotNull(parsed);
        return parsed!;
    }

    private static string SignPayment(string orderId, string paymentId) =>
        Sign(KeySecret, $"{orderId}|{paymentId}");

    private static string Sign(string secret, string payload)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    private static string NewPhone() => "+9195" + Random.Shared.Next(10000000, 99999999).ToString();

    private sealed record SignedIn(HttpClient Client, string Phone, string Email);
    private sealed record ErrorBody(string Error);
    private sealed record OtpBody(Guid ChallengeId, DateTimeOffset ExpiresAt, string? DevCode);
    private sealed record UserBody(Guid Id, string? Name, string Phone, string? Gender, string Role);
    private sealed record AuthBody(string Token, UserBody User);
    private sealed record CheckoutBody(Guid CheckoutId, string KeyId, string OrderId, long AmountPaise, decimal Amount, string Currency, bool LocalCapture);
    private sealed record IdBody(Guid Id);
    private sealed record BookingBody(Guid Id, string Status, string Mode, string? HomeAddress, string? Landmark, string? HomeArea, string? MeetLink, string? StudioAddress);
}
