using System.Text.Json.Nodes;
using BankPilot.Profile.Service;
using BankPilot.Tests.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace BankPilot.Tests.Profile;

public sealed class ProfileApiIntegrationTests : IClassFixture<ApiFactory>
{
    private const string Password = "Integ@Pass-9876";
    private readonly ApiFactory _factory;
    private readonly string _apiKey;
    private readonly string _signUpProfileId;

    public ProfileApiIntegrationTests(ApiFactory factory)
    {
        _factory = factory;
        var body = new JsonObject
        {
            ["userType"] = "CUSTOMER",
            ["name"] = "Journey Customer",
            ["email"] = $"signup-{Guid.NewGuid()}@example.com",
            ["phone"] = "+910000000000",
            ["username"] = "cust-" + Guid.NewGuid(),
            ["password"] = Password,
        };
        var signUp = factory.SendAsync(HttpMethod.Post, "/auth/signup", body.ToJsonString()).GetAwaiter().GetResult();
        Assert.Equal(201, signUp.Status);
        _apiKey = signUp.Str("apiKey");
        _signUpProfileId = signUp.Str("profileId");
    }

    private Task<ApiResult> Call(HttpMethod method, string path, object? body = null) =>
        _factory.SendAsync(method, path, body is JsonNode n ? n.ToJsonString() : body, _apiKey);

    private static JsonObject ProfileBody(string email, string phone) => new()
    {
        ["profileType"] = "JOINT",
        ["name"] = "Priya and Rahul",
        ["email"] = email,
        ["phone"] = phone,
    };

    private static JsonObject LinkBody(string type, string number) =>
        new() { ["productType"] = type, ["productNumber"] = number };

    private async Task<string> CreateProfile()
    {
        var created = await Call(HttpMethod.Post, "/profiles", ProfileBody($"p-{Guid.NewGuid()}@example.com", "+911111111111"));
        Assert.Equal(201, created.Status);
        return created.Str("profileId");
    }

    private static void AssertError(ApiResult r, int status, string code)
    {
        Assert.Equal(status, r.Status);
        Assert.Equal(code, r.Code);
    }

    [Fact]
    public async Task FullProfileJourneyCreateGetLinkListFilterAndEmptyList()
    {
        string email = $"journey-{Guid.NewGuid()}@example.com";
        string phone = "+91" + Random.Shared.NextInt64(1_000_000_000L, 9_999_999_999L);

        var created = await Call(HttpMethod.Post, "/profiles", ProfileBody(email, phone));
        Assert.Equal(201, created.Status);
        string profileId = created.Str("profileId");
        Assert.Equal("JOINT", created.Str("profileType"));
        Assert.Equal(email, created.Str("email"));
        Assert.Equal("STANDARD", created.Str("tier"));
        Assert.True(DateTimeOffset.Parse(created.Str("createdAt")) <= DateTimeOffset.UtcNow);
        Assert.EndsWith("Z", created.Str("createdAt"));

        var fetched = await Call(HttpMethod.Get, "/profiles/" + profileId);
        Assert.Equal(200, fetched.Status);
        Assert.True(JsonNode.DeepEquals(created.Json, fetched.Json));

        string path = $"/profiles/{profileId}/linked-products";
        var account = await Call(HttpMethod.Post, path, LinkBody("ACCOUNT", "AC-0001"));
        var duplicate = await Call(HttpMethod.Post, path, LinkBody("ACCOUNT", "AC-0001"));
        var card = await Call(HttpMethod.Post, path, LinkBody("CARD", "CD-0001"));
        foreach (var link in new[] { account, duplicate, card })
        {
            Assert.Equal(201, link.Status);
            Assert.Equal(profileId, link.Str("profileId"));
            Assert.Equal("ACTIVE", link.Str("status"));
            Assert.Equal(0d, link.Json!["balance"]!.GetValue<double>());
            Assert.Equal("INR", link.Str("currency"));
            Assert.Null(link.Json["applicationId"]);
        }

        Assert.NotEqual(account.Str("linkId"), duplicate.Str("linkId"));

        var all = (await Call(HttpMethod.Get, path)).Json!.AsArray();
        Assert.Equal(3, all.Count);
        Assert.Equal(account.Str("linkId"), all[0]!["linkId"]!.GetValue<string>());
        Assert.Equal("CD-0001", all[2]!["productNumber"]!.GetValue<string>());

        var accountsOnly = (await Call(HttpMethod.Get, path + "?productType=ACCOUNT")).Json!.AsArray();
        Assert.Equal(2, accountsOnly.Count);
        Assert.All(accountsOnly, i => Assert.Equal("ACCOUNT", i!["productType"]!.GetValue<string>()));
        Assert.Empty((await Call(HttpMethod.Get, path + "?productType=LOAN")).Json!.AsArray());

        var empty = await Call(HttpMethod.Get, $"/profiles/{await CreateProfile()}/linked-products");
        Assert.Equal(200, empty.Status);
        Assert.Empty(empty.Json!.AsArray());
    }

    [Fact]
    public async Task DisbursedLoanHookLinkIsVisibleInListAndFilterWithApplicationId()
    {
        string profileId = await CreateProfile();
        var applicationId = Guid.NewGuid();
        await Call(HttpMethod.Post, $"/profiles/{profileId}/linked-products", LinkBody("ACCOUNT", "AC-9"));
        using (var scope = _factory.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<IProfileService>()
                .LinkDisbursedLoan(Guid.Parse(profileId), applicationId, "LN-2024-000456");
        }

        var all = (await Call(HttpMethod.Get, $"/profiles/{profileId}/linked-products")).Json!.AsArray();
        Assert.Equal(2, all.Count);
        Assert.Equal("LOAN", all[1]!["productType"]!.GetValue<string>());
        Assert.Equal(applicationId.ToString(), all[1]!["applicationId"]!.GetValue<string>());
        Assert.Equal("LN-2024-000456", all[1]!["productNumber"]!.GetValue<string>());
        Assert.Null(all[0]!["applicationId"]);

        var loans = (await Call(HttpMethod.Get, $"/profiles/{profileId}/linked-products?productType=LOAN")).Json!.AsArray();
        Assert.Single(loans);
    }

    [Fact]
    public async Task CustomerSignUpProfileIsRetrievableThroughTheProfileApi()
    {
        var r = await Call(HttpMethod.Get, "/profiles/" + _signUpProfileId);

        Assert.Equal(200, r.Status);
        Assert.Equal(_signUpProfileId, r.Str("profileId"));
        Assert.Equal("INDIVIDUAL", r.Str("profileType"));
        Assert.Equal("STANDARD", r.Str("tier"));
        Assert.Equal("Journey Customer", r.Str("name"));
    }

    [Fact]
    public async Task AllFourEndpointsRejectMissingAndInvalidKeysWith401()
    {
        string id = Guid.NewGuid().ToString();
        foreach (string? key in new string?[] { null, "bp_00000000000000000000000000000000" })
        {
            var results = new[]
            {
                await _factory.SendAsync(HttpMethod.Post, "/profiles", ProfileBody("a@example.com", "1").ToJsonString(), key),
                await _factory.SendAsync(HttpMethod.Get, "/profiles/" + id, null, key),
                await _factory.SendAsync(HttpMethod.Get, $"/profiles/{id}/linked-products", null, key),
                await _factory.SendAsync(HttpMethod.Post, $"/profiles/{id}/linked-products",
                    LinkBody("ACCOUNT", "AC-1").ToJsonString(), key),
            };
            foreach (var r in results)
            {
                AssertError(r, 401, "UNAUTHORIZED");
                Assert.Equal("Missing or invalid API key", r.Message);
            }
        }
    }

    [Fact]
    public async Task UnknownProfileReturns404ForGetListAndLink()
    {
        string unknown = Guid.NewGuid().ToString();
        var results = new[]
        {
            await Call(HttpMethod.Get, "/profiles/" + unknown),
            await Call(HttpMethod.Get, $"/profiles/{unknown}/linked-products"),
            await Call(HttpMethod.Post, $"/profiles/{unknown}/linked-products", LinkBody("ACCOUNT", "AC-1")),
        };

        foreach (var r in results)
        {
            AssertError(r, 404, "NOT_FOUND");
            Assert.Equal("Profile not found", r.Message);
        }
    }

    [Fact]
    public async Task NonUuidProfileIdReturns400()
    {
        AssertError(await Call(HttpMethod.Get, "/profiles/not-a-uuid"), 400, "BAD_REQUEST");
        AssertError(await Call(HttpMethod.Get, "/profiles/not-a-uuid/linked-products"), 400, "BAD_REQUEST");
        AssertError(await Call(HttpMethod.Post, "/profiles/not-a-uuid/linked-products", LinkBody("ACCOUNT", "AC-1")),
            400, "BAD_REQUEST");
    }

    [Fact]
    public async Task InvalidEnumsInBodyAndQueryReturn400()
    {
        string profileId = await CreateProfile();
        var badProfileType = ProfileBody("a@example.com", "1");
        badProfileType["profileType"] = "CORPORATE";
        AssertError(await Call(HttpMethod.Post, "/profiles", badProfileType), 400, "BAD_REQUEST");
        AssertError(await Call(HttpMethod.Post, $"/profiles/{profileId}/linked-products", LinkBody("MORTGAGE", "X-1")),
            400, "BAD_REQUEST");

        var badQuery = await Call(HttpMethod.Get, $"/profiles/{profileId}/linked-products?productType=FOO");
        AssertError(badQuery, 400, "BAD_REQUEST");
        Assert.Equal("productType is invalid", badQuery.Message);
    }

    [Fact]
    public async Task MissingFieldsInvalidEmailAndOversizeValuesReturn400()
    {
        string profileId = await CreateProfile();
        string linkPath = $"/profiles/{profileId}/linked-products";
        var noName = ProfileBody("a@example.com", "1");
        noName.Remove("name");
        var noNumber = LinkBody("ACCOUNT", "AC-1");
        noNumber.Remove("productNumber");

        var missingName = await Call(HttpMethod.Post, "/profiles", noName);
        AssertError(missingName, 400, "BAD_REQUEST");
        Assert.Equal("name is mandatory", missingName.Message);
        AssertError(await Call(HttpMethod.Post, "/profiles", ProfileBody("nope", "1")), 400, "BAD_REQUEST");
        AssertError(await Call(HttpMethod.Post, "/profiles", ProfileBody("a@example.com", new string('9', 256))),
            400, "BAD_REQUEST");
        AssertError(await Call(HttpMethod.Post, linkPath, noNumber), 400, "BAD_REQUEST");
        AssertError(await Call(HttpMethod.Post, linkPath, LinkBody("ACCOUNT", new string('x', 256))), 400, "BAD_REQUEST");
        Assert.Equal(201, (await Call(HttpMethod.Post, linkPath, LinkBody("ACCOUNT", new string('x', 255)))).Status);
    }

    [Fact]
    public async Task InvalidLinkBodyForUnknownProfileReturns400BeforeLookup()
    {
        var noType = LinkBody("ACCOUNT", "AC-1");
        noType.Remove("productType");

        AssertError(await Call(HttpMethod.Post, $"/profiles/{Guid.NewGuid()}/linked-products", noType), 400, "BAD_REQUEST");
    }

    [Fact]
    public async Task MalformedJsonReturns400OnBothPostEndpoints()
    {
        string profileId = await CreateProfile();

        foreach (var r in new[]
        {
            await Call(HttpMethod.Post, "/profiles", "{not json"),
            await Call(HttpMethod.Post, $"/profiles/{profileId}/linked-products", "["),
        })
        {
            AssertError(r, 400, "BAD_REQUEST");
            Assert.Equal("Malformed request body", r.Message);
        }
    }
}
