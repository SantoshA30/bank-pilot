using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BankPilot.Tests.Booking;

public abstract class BookingApiTestBase(WebApplicationFactory<Program> factory) : IAsyncLifetime
{
    protected readonly HttpClient Client = factory.CreateClient();
    protected string ApiKey = "";
    protected string ProfileId = "";

    public async Task InitializeAsync() => await SignUp();

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task SignUp()
    {
        var body = new Dictionary<string, object?>
        {
            ["userType"] = "CUSTOMER",
            ["name"] = "Booking Customer",
            ["email"] = "booking-" + Guid.NewGuid() + "@example.com",
            ["phone"] = "+910000000003",
            ["username"] = "booking-" + Guid.NewGuid(),
            ["password"] = "Integ@Pass-9876",
        };
        var response = await Client.PostAsJsonAsync("/api/v1/auth/signup", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        ApiKey = doc.RootElement.GetProperty("apiKey").GetString()!;
        ProfileId = doc.RootElement.GetProperty("profileId").GetString()!;
    }

    protected Task<HttpResponseMessage> Send(HttpMethod method, string path, string? json = null, bool withKey = true)
    {
        var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (withKey)
        {
            request.Headers.Add("x-api-key", ApiKey);
        }
        if (json != null)
        {
            request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        }
        return Client.SendAsync(request);
    }

    protected static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    protected static string Serialize(Dictionary<string, object?> body) => JsonSerializer.Serialize(body);
}

public class BookingApiIntegrationTest(WebApplicationFactory<Program> factory)
    : BookingApiTestBase(factory), IClassFixture<WebApplicationFactory<Program>>
{
    private const string Officer = "OFF-103";

    private Dictionary<string, object?> BookingBody(string mode, DateTime slotStart) => new()
    {
        ["profileId"] = ProfileId,
        ["officerId"] = Officer,
        ["mode"] = mode,
        ["slotStart"] = slotStart.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
        ["topic"] = "Home loan restructuring",
    };

    private Dictionary<string, object?> FeedbackBody(string targetType, int rating) => new()
    {
        ["profileId"] = ProfileId,
        ["targetType"] = targetType,
        ["targetId"] = Guid.NewGuid().ToString(),
        ["rating"] = rating,
        ["comment"] = "Officer was very helpful.",
    };

    private async Task<List<string>> AvailableSlots()
    {
        var json = await Json(await Send(HttpMethod.Get, "/officers?branchId=BR-002"));
        foreach (var officer in json.EnumerateArray())
        {
            if (officer.GetProperty("officerId").GetString() == Officer)
            {
                return officer.GetProperty("availableSlots").EnumerateArray().Select(e => e.GetString()!).ToList();
            }
        }
        throw new InvalidOperationException("officer not listed");
    }

    [Fact]
    public async Task VideoAndBranchVisitBookingsAreConfirmedAndSlotsAreConsumedOnce()
    {
        var before = await AvailableSlots();
        var videoSlot = DateTime.Parse(before[0], null, System.Globalization.DateTimeStyles.AdjustToUniversal);
        var visitSlot = DateTime.Parse(before[1], null, System.Globalization.DateTimeStyles.AdjustToUniversal);

        var created = await Send(HttpMethod.Post, "/bookings", Serialize(BookingBody("VIDEO", videoSlot)));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var json = await Json(created);
        Assert.NotEqual(Guid.Empty, json.GetProperty("bookingId").GetGuid());
        Assert.Equal("CONFIRMED", json.GetProperty("status").GetString());
        Assert.Equal("VIDEO", json.GetProperty("mode").GetString());
        Assert.Equal(Officer, json.GetProperty("officerId").GetString());
        Assert.Equal(before[0], json.GetProperty("slotStart").GetString());
        Assert.False(json.TryGetProperty("branchId", out var branchId) && branchId.ValueKind != JsonValueKind.Null);
        Assert.Matches(@"^https://meet\.bankpilot\.example\.com/[a-z]{3}-[a-z]{4}-[a-z]{3}$",
            json.GetProperty("meetingLink").GetString()!);

        var after = await AvailableSlots();
        Assert.DoesNotContain(before[0], after);
        Assert.Contains(before[1], after);

        var conflict = await Send(HttpMethod.Post, "/bookings", Serialize(BookingBody("VIDEO", videoSlot)));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        var conflictJson = await Json(conflict);
        Assert.Equal("SLOT_UNAVAILABLE", conflictJson.GetProperty("code").GetString());
        Assert.Equal("Selected slot is already booked", conflictJson.GetProperty("message").GetString());

        var visit = await Send(HttpMethod.Post, "/bookings", Serialize(BookingBody("BRANCH_VISIT", visitSlot)));
        Assert.Equal(HttpStatusCode.Created, visit.StatusCode);
        var visitJson = await Json(visit);
        Assert.Equal("CONFIRMED", visitJson.GetProperty("status").GetString());
        Assert.Equal("BR-002", visitJson.GetProperty("branchId").GetString());
        Assert.False(visitJson.TryGetProperty("meetingLink", out var link) && link.ValueKind != JsonValueKind.Null);
    }

    [Fact]
    public async Task SlotNotOfferedByOfficerReturns409()
    {
        var offHours = DateTime.UtcNow.AddDays(2).Date.AddHours(3);
        var response = await Send(HttpMethod.Post, "/bookings", Serialize(BookingBody("VIDEO", offHours)));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("SLOT_UNAVAILABLE", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task InvalidBookingRequestsReturn400()
    {
        var future = DateTime.UtcNow.AddDays(1);
        var noMode = BookingBody("VIDEO", future);
        noMode.Remove("mode");
        await AssertBadRequest("/bookings", Serialize(noMode), "mode is mandatory");
        await AssertBadRequest("/bookings", Serialize(BookingBody("PHONE", future)), "Malformed request body");
        await AssertBadRequest("/bookings", "{bad", "Malformed request body");
        await AssertBadRequest("/bookings", Serialize(BookingBody("VIDEO", DateTime.UtcNow.AddDays(-1))),
            "slotStart must be in the future");
    }

    private async Task AssertBadRequest(string path, string body, string message)
    {
        var response = await Send(HttpMethod.Post, path, body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await Json(response);
        Assert.Equal("BAD_REQUEST", json.GetProperty("code").GetString());
        Assert.Equal(message, json.GetProperty("message").GetString());
    }

    [Fact]
    public async Task UnknownProfileOfficerOrApplicationReturn404()
    {
        var future = DateTime.UtcNow.AddDays(1);

        var unknownProfile = BookingBody("VIDEO", future);
        unknownProfile["profileId"] = Guid.NewGuid().ToString();
        var r1 = await Send(HttpMethod.Post, "/bookings", Serialize(unknownProfile));
        Assert.Equal(HttpStatusCode.NotFound, r1.StatusCode);
        Assert.Equal("Profile not found", (await Json(r1)).GetProperty("message").GetString());

        var unknownOfficer = BookingBody("VIDEO", future);
        unknownOfficer["officerId"] = "OFF-999";
        var r2 = await Send(HttpMethod.Post, "/bookings", Serialize(unknownOfficer));
        Assert.Equal(HttpStatusCode.NotFound, r2.StatusCode);
        var j2 = await Json(r2);
        Assert.Equal("NOT_FOUND", j2.GetProperty("code").GetString());
        Assert.Equal("Officer not found", j2.GetProperty("message").GetString());

        var unknownApplication = BookingBody("VIDEO", future);
        unknownApplication["applicationId"] = Guid.NewGuid().ToString();
        var r3 = await Send(HttpMethod.Post, "/bookings", Serialize(unknownApplication));
        Assert.Equal(HttpStatusCode.NotFound, r3.StatusCode);
        Assert.Equal("Application not found", (await Json(r3)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task BookingWithoutKeyReturns401()
    {
        var response = await Send(HttpMethod.Post, "/bookings",
            Serialize(BookingBody("VIDEO", DateTime.UtcNow.AddDays(1))), withKey: false);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("UNAUTHORIZED", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task FeedbackIsRecordedForValidRatingEdges()
    {
        foreach (int rating in new[] { 1, 5 })
        {
            var response = await Send(HttpMethod.Post, "/feedback", Serialize(FeedbackBody("CONSULTATION", rating)));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var json = await Json(response);
            Assert.NotEqual(Guid.Empty, json.GetProperty("feedbackId").GetGuid());
            Assert.Equal(ProfileId, json.GetProperty("profileId").GetString());
            Assert.Equal("CONSULTATION", json.GetProperty("targetType").GetString());
            Assert.Equal(rating, json.GetProperty("rating").GetInt32());
            Assert.Equal("Officer was very helpful.", json.GetProperty("comment").GetString());
            Assert.False(string.IsNullOrEmpty(json.GetProperty("createdAt").GetString()));
        }

        var ai = await Send(HttpMethod.Post, "/feedback", Serialize(FeedbackBody("AI_GUIDANCE", 3)));
        Assert.Equal(HttpStatusCode.Created, ai.StatusCode);
        Assert.Equal("AI_GUIDANCE", (await Json(ai)).GetProperty("targetType").GetString());
    }

    [Fact]
    public async Task InvalidFeedbackReturns400Or404()
    {
        foreach (int rating in new[] { 0, 6 })
        {
            await AssertBadRequest("/feedback", Serialize(FeedbackBody("CONSULTATION", rating)),
                "rating must be between 1 and 5");
        }

        var noTarget = FeedbackBody("CONSULTATION", 4);
        noTarget.Remove("targetId");
        await AssertBadRequest("/feedback", Serialize(noTarget), "targetId is mandatory");
        await AssertBadRequest("/feedback", Serialize(FeedbackBody("OTHER", 4)), "Malformed request body");

        var unknownProfile = FeedbackBody("CONSULTATION", 4);
        unknownProfile["profileId"] = Guid.NewGuid().ToString();
        var notFound = await Send(HttpMethod.Post, "/feedback", Serialize(unknownProfile));
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal("Profile not found", (await Json(notFound)).GetProperty("message").GetString());

        var unauthorized = await Send(HttpMethod.Post, "/feedback", Serialize(FeedbackBody("CONSULTATION", 4)), withKey: false);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
    }
}

public class BranchOfficerApiIntegrationTest(WebApplicationFactory<Program> factory)
    : BookingApiTestBase(factory), IClassFixture<WebApplicationFactory<Program>>
{
    private Task<HttpResponseMessage> Get(string path) => Send(HttpMethod.Get, path);

    private static async Task AssertBadRequest(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await Json(response);
        Assert.Equal("BAD_REQUEST", json.GetProperty("code").GetString());
        Assert.Equal(message, json.GetProperty("message").GetString());
    }

    [Fact]
    public async Task BranchesByPinCodeAreSortedByDistanceWithNearestFirst()
    {
        var response = await Get("/branches?pinCode=560001");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        var first = body[0];
        Assert.Equal("BR-001", first.GetProperty("branchId").GetString());
        Assert.Equal("BankPilot MG Road Branch", first.GetProperty("name").GetString());
        Assert.Equal("BRANCH", first.GetProperty("locationType").GetString());
        Assert.Equal(0.0, first.GetProperty("distanceKm").GetDouble());
        Assert.Contains("Home Loans", first.GetProperty("services").EnumerateArray().Select(e => e.GetString()));
        Assert.DoesNotContain("BR-005", body.EnumerateArray().Select(e => e.GetProperty("branchId").GetString()));

        var wide = await Json(await Get("/branches?pinCode=560001&radiusKm=50"));
        double previous = -1;
        foreach (var branch in wide.EnumerateArray())
        {
            double km = branch.GetProperty("distanceKm").GetDouble();
            Assert.True(km >= previous);
            previous = km;
        }
    }

    [Fact]
    public async Task BranchesByCoordinatesFilterByLocationTypeAndRadius()
    {
        var atm = await Json(await Get("/branches?latitude=12.9756&longitude=77.6050&locationType=ATM"));
        Assert.Equal(1, atm.GetArrayLength());
        Assert.Equal("BR-003", atm[0].GetProperty("branchId").GetString());

        var near = await Json(await Get("/branches?latitude=12.9756&longitude=77.6050&radiusKm=0.5"));
        Assert.Equal(1, near.GetArrayLength());
        Assert.Equal("BR-001", near[0].GetProperty("branchId").GetString());
    }

    [Fact]
    public async Task UnknownPinCodeReturnsEmptyList()
    {
        var response = await Get("/branches?pinCode=999999");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, (await Json(response)).GetArrayLength());
    }

    [Fact]
    public async Task BranchesWithoutPinCodeOrCoordinatesReturn400() =>
        await AssertBadRequest(await Get("/branches"), "Provide pinCode or latitude and longitude");

    [Fact]
    public async Task InvalidBranchQueryReturns400()
    {
        await AssertBadRequest(await Get("/branches?latitude=12.9"), "latitude and longitude must both be provided");
        await AssertBadRequest(await Get("/branches?latitude=95&longitude=77"), "latitude must be between -90 and 90");
        await AssertBadRequest(await Get("/branches?pinCode=560001&radiusKm=0"), "radiusKm must be greater than 0");
        await AssertBadRequest(await Get("/branches?pinCode=560001&locationType=MOON"), "locationType is invalid");
    }

    [Fact]
    public async Task BranchesWithoutKeyReturn401()
    {
        var response = await Send(HttpMethod.Get, "/branches?pinCode=560001", withKey: false);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("UNAUTHORIZED", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task OfficersListSeededDataWithAvailableSlots()
    {
        var response = await Get("/officers");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var first = (await Json(response))[0];
        Assert.Equal("OFF-101", first.GetProperty("officerId").GetString());
        Assert.Equal("Rahul Mehta", first.GetProperty("name").GetString());
        Assert.Equal("LOAN_OFFICER", first.GetProperty("role").GetString());
        Assert.Equal("HOME", first.GetProperty("specializations")[0].GetString());
        Assert.Equal("BR-001", first.GetProperty("branchId").GetString());
        Assert.Equal("BankPilot MG Road Branch", first.GetProperty("branchName").GetString());
        Assert.Equal("rahul.mehta@bankpilot.example.com", first.GetProperty("email").GetString());
        Assert.Equal("+918012345678", first.GetProperty("phone").GetString());
        Assert.True(first.GetProperty("availableSlots").GetArrayLength() > 0);
    }

    [Fact]
    public async Task OfficersFilterByProductCategoryAndBranch()
    {
        var business = await Json(await Get("/officers?productCategory=BUSINESS"));
        Assert.True(business.GetArrayLength() > 0);
        foreach (var officer in business.EnumerateArray())
        {
            Assert.Contains("BUSINESS", officer.GetProperty("specializations").GetRawText());
        }

        var education = await Json(await Get("/officers?branchId=BR-001&productCategory=EDUCATION"));
        Assert.Equal(1, education.GetArrayLength());
        Assert.Equal("OFF-102", education[0].GetProperty("officerId").GetString());

        Assert.Equal(0, (await Json(await Get("/officers?branchId=NOPE"))).GetArrayLength());
    }

    [Fact]
    public async Task OfficersWithInvalidCategoryReturn400() =>
        await AssertBadRequest(await Get("/officers?productCategory=GOLD"), "productCategory is invalid");

    [Fact]
    public async Task OfficersWithoutKeyReturn401()
    {
        var response = await Send(HttpMethod.Get, "/officers", withKey: false);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
