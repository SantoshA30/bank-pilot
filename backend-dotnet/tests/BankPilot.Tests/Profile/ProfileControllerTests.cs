using System.Text.Json.Nodes;
using BankPilot.Auth.Dto;
using BankPilot.Auth.Entity;
using BankPilot.Auth.Exceptions;
using BankPilot.Auth.Service;
using BankPilot.Profile.Dto;
using BankPilot.Profile.Entity;
using BankPilot.Profile.Exceptions;
using BankPilot.Profile.Service;
using BankPilot.Tests.Auth;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace BankPilot.Tests.Profile;

/// <summary>Controller behaviour with mocked <see cref="IProfileService"/> and <see cref="IAuthService"/>.</summary>
public sealed class ProfileControllerTests : IDisposable
{
    private const string Key = "bp_valid";
    private static readonly Guid ProfileId = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");
    private static readonly Guid LinkId = Guid.Parse("9b2d7a1e-4c3f-4f55-8a0e-5d1c2b3a4e6f");
    private static readonly Guid ApplicationId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
    private static readonly DateTime CreatedAt = new(2026, 12, 7, 10, 15, 30, DateTimeKind.Utc);

    private readonly IProfileService _profileService = Substitute.For<IProfileService>();
    private readonly IAuthService _authService = Substitute.For<IAuthService>();
    private readonly ApiFactory _factory;

    public ProfileControllerTests()
    {
        _authService.ResolveApiKey(Key).Returns(new UserResponse(Guid.NewGuid(), UserType.CUSTOMER, "priya.sharma",
            "Priya Sharma", "priya.sharma@example.com", "+919876543210", null, ProfileId));
        _authService.ResolveApiKey(Arg.Is<string?>(k => k != Key)).Throws(new UnauthorizedException());
        _factory = new ApiFactory(s =>
        {
            s.AddScoped(_ => _authService);
            s.AddScoped(_ => _profileService);
        });
    }

    public void Dispose() => _factory.Dispose();

    private static JsonObject ProfileBody() => new()
    {
        ["profileType"] = "INDIVIDUAL",
        ["name"] = "Priya Sharma",
        ["email"] = "priya.sharma@example.com",
        ["phone"] = "+919876543210",
    };

    private static JsonObject LinkBody() => new() { ["productType"] = "LOAN", ["productNumber"] = "LN-2024-000456" };

    private static ProfileResponse ProfileResponseOf() => new(ProfileId, ProfileType.INDIVIDUAL, "Priya Sharma",
        "priya.sharma@example.com", "+919876543210", Tier.STANDARD, CreatedAt);

    private static LinkedProductResponse LinkResponse(LinkedProductType type, Guid? applicationId) =>
        new(LinkId, ProfileId, type, "LN-2024-000456", applicationId, LinkedProductStatus.ACTIVE, 0d, "INR");

    // 64-char local part plus dotted labels of at most 63 chars so only the total length varies.
    private static string EmailOfLength(int total) =>
        new string('a', 64) + "@" + new string('b', 63) + "." + new string('b', 63) + "."
        + new string('b', total - 64 - 1 - 63 - 1 - 63 - 1 - 4) + ".com";

    private Task<ApiResult> Post(string path, object? body, string? key = Key) =>
        _factory.SendAsync(HttpMethod.Post, path, body is JsonNode n ? n.ToJsonString() : body, key);

    private Task<ApiResult> Get(string path, string? key = Key) => _factory.SendAsync(HttpMethod.Get, path, apiKey: key);

    private static string Links(Guid id) => $"/profiles/{id}/linked-products";

    private void AssertNoServiceCalls() => Assert.Empty(_profileService.ReceivedCalls());

    private static void AssertUnauthorized(ApiResult r)
    {
        Assert.Equal(401, r.Status);
        Assert.Equal("UNAUTHORIZED", r.Code);
        Assert.Equal("Missing or invalid API key", r.Message);
    }

    // ---- POST /profiles ----

    [Fact]
    public async Task CreateProfileReturns201WithFullProfileAndStandardTier()
    {
        _profileService.CreateProfile(Arg.Any<CreateProfileRequest>()).Returns(ProfileResponseOf());

        var r = await Post("/profiles", ProfileBody());

        Assert.Equal(201, r.Status);
        Assert.Equal(ProfileId.ToString(), r.Str("profileId"));
        Assert.Equal("INDIVIDUAL", r.Str("profileType"));
        Assert.Equal("Priya Sharma", r.Str("name"));
        Assert.Equal("priya.sharma@example.com", r.Str("email"));
        Assert.Equal("+919876543210", r.Str("phone"));
        Assert.Equal("STANDARD", r.Str("tier"));
        Assert.Equal("2026-12-07T10:15:30Z", r.Str("createdAt"));
        _profileService.Received(1).CreateProfile(Arg.Is<CreateProfileRequest>(q =>
            q.ProfileType == ProfileType.INDIVIDUAL && q.Name == "Priya Sharma"));
    }

    [Theory]
    [InlineData("INDIVIDUAL")]
    [InlineData("JOINT")]
    [InlineData("SMALL_BUSINESS")]
    public async Task CreateProfileAcceptsEveryProfileType(string type)
    {
        _profileService.CreateProfile(Arg.Any<CreateProfileRequest>()).Returns(ProfileResponseOf());
        var body = ProfileBody();
        body["profileType"] = type;

        Assert.Equal(201, (await Post("/profiles", body)).Status);
    }

    [Theory]
    [InlineData("profileType")]
    [InlineData("name")]
    [InlineData("email")]
    [InlineData("phone")]
    public async Task CreateProfileMissingMandatoryFieldReturns400(string field)
    {
        var body = ProfileBody();
        body.Remove(field);

        var r = await Post("/profiles", body);

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
        Assert.Equal(field + " is mandatory", r.Message);
        AssertNoServiceCalls();
    }

    [Fact]
    public async Task CreateProfileBlankNameReturns400()
    {
        var body = ProfileBody();
        body["name"] = "   ";

        var r = await Post("/profiles", body);

        Assert.Equal(400, r.Status);
        Assert.Equal("name is mandatory", r.Message);
    }

    [Fact]
    public async Task CreateProfileInvalidEmailReturns400()
    {
        var body = ProfileBody();
        body["email"] = "not-an-email";

        var r = await Post("/profiles", body);

        Assert.Equal(400, r.Status);
        Assert.Equal("email is invalid", r.Message);
        AssertNoServiceCalls();
    }

    [Fact]
    public async Task CreateProfileInvalidProfileTypeReturns400()
    {
        var body = ProfileBody();
        body["profileType"] = "CORPORATE";

        var r = await Post("/profiles", body);

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
        AssertNoServiceCalls();
    }

    [Fact]
    public async Task CreateProfileTextFieldsOf255CharactersAreAccepted()
    {
        _profileService.CreateProfile(Arg.Any<CreateProfileRequest>()).Returns(ProfileResponseOf());
        var body = ProfileBody();
        body["name"] = new string('n', 255);
        body["phone"] = new string('9', 255);
        body["email"] = EmailOfLength(255);

        Assert.Equal(201, (await Post("/profiles", body)).Status);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("phone")]
    [InlineData("email")]
    public async Task CreateProfileTextFieldsOf256CharactersReturn400(string field)
    {
        var body = ProfileBody();
        body[field] = field == "email" ? EmailOfLength(256) : new string('x', 256);

        var r = await Post("/profiles", body);

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
        AssertNoServiceCalls();
    }

    [Fact]
    public async Task CreateProfileMalformedJsonReturns400()
    {
        var r = await Post("/profiles", "{not json");

        Assert.Equal(400, r.Status);
        Assert.Equal("Malformed request body", r.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("bp_invalid")]
    public async Task CreateProfileWithoutOrWithInvalidKeyReturns401(string? key)
    {
        AssertUnauthorized(await Post("/profiles", ProfileBody(), key));
        AssertNoServiceCalls();
    }

    // ---- GET /profiles/{profileId} ----

    [Fact]
    public async Task GetProfileReturns200()
    {
        _profileService.GetProfile(ProfileId).Returns(ProfileResponseOf());

        var r = await Get("/profiles/" + ProfileId);

        Assert.Equal(200, r.Status);
        Assert.Equal(ProfileId.ToString(), r.Str("profileId"));
        Assert.Equal("STANDARD", r.Str("tier"));
        Assert.Equal("priya.sharma@example.com", r.Str("email"));
    }

    [Fact]
    public async Task GetProfileUnknownIdReturns404()
    {
        _profileService.GetProfile(ProfileId).Throws(new ProfileNotFoundException());

        var r = await Get("/profiles/" + ProfileId);

        Assert.Equal(404, r.Status);
        Assert.Equal("NOT_FOUND", r.Code);
        Assert.Equal("Profile not found", r.Message);
    }

    [Fact]
    public async Task GetProfileNonUuidReturns400()
    {
        var r = await Get("/profiles/not-a-uuid");

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
        Assert.Equal("profileId is invalid", r.Message);
        AssertNoServiceCalls();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("bp_invalid")]
    public async Task GetProfileWithoutOrWithInvalidKeyReturns401(string? key)
    {
        AssertUnauthorized(await Get("/profiles/" + ProfileId, key));
        AssertNoServiceCalls();
    }

    // ---- POST /profiles/{profileId}/linked-products ----

    [Fact]
    public async Task LinkProductReturns201WithLinkedProduct()
    {
        _profileService.LinkProduct(ProfileId, Arg.Any<LinkProductRequest>())
            .Returns(LinkResponse(LinkedProductType.LOAN, null));

        var r = await Post(Links(ProfileId), LinkBody());

        Assert.Equal(201, r.Status);
        Assert.Equal(LinkId.ToString(), r.Str("linkId"));
        Assert.Equal(ProfileId.ToString(), r.Str("profileId"));
        Assert.Equal("LOAN", r.Str("productType"));
        Assert.Equal("LN-2024-000456", r.Str("productNumber"));
        Assert.True(r.Json!.AsObject().ContainsKey("applicationId"));
        Assert.Null(r.Json["applicationId"]);
        Assert.Equal("ACTIVE", r.Str("status"));
        Assert.Equal(0d, r.Json["balance"]!.GetValue<double>());
        Assert.Equal("INR", r.Str("currency"));
        _profileService.Received(1).LinkProduct(ProfileId,
            Arg.Is<LinkProductRequest>(q => q == new LinkProductRequest(LinkedProductType.LOAN, "LN-2024-000456")));
    }

    [Theory]
    [InlineData("productType")]
    [InlineData("productNumber")]
    public async Task LinkProductMissingMandatoryFieldReturns400(string field)
    {
        var body = LinkBody();
        body.Remove(field);

        var r = await Post(Links(ProfileId), body);

        Assert.Equal(400, r.Status);
        Assert.Equal(field + " is mandatory", r.Message);
        AssertNoServiceCalls();
    }

    [Fact]
    public async Task LinkProductInvalidProductTypeReturns400()
    {
        var body = LinkBody();
        body["productType"] = "MORTGAGE";

        var r = await Post(Links(ProfileId), body);

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
        AssertNoServiceCalls();
    }

    [Fact]
    public async Task LinkProductNumberBoundaryIs255Characters()
    {
        _profileService.LinkProduct(ProfileId, Arg.Any<LinkProductRequest>())
            .Returns(LinkResponse(LinkedProductType.CARD, null));
        var body = LinkBody();
        body["productNumber"] = new string('x', 255);
        Assert.Equal(201, (await Post(Links(ProfileId), body)).Status);

        body["productNumber"] = new string('x', 256);
        var r = await Post(Links(ProfileId), body);
        Assert.Equal(400, r.Status);
        Assert.Equal("productNumber must be at most 255 characters", r.Message);
    }

    [Fact]
    public async Task LinkProductMalformedJsonReturns400()
    {
        var r = await Post(Links(ProfileId), "[");

        Assert.Equal(400, r.Status);
        Assert.Equal("Malformed request body", r.Message);
    }

    [Fact]
    public async Task LinkProductUnknownProfileReturns404()
    {
        _profileService.LinkProduct(ProfileId, Arg.Any<LinkProductRequest>()).Throws(new ProfileNotFoundException());

        var r = await Post(Links(ProfileId), LinkBody());

        Assert.Equal(404, r.Status);
        Assert.Equal("NOT_FOUND", r.Code);
        Assert.Equal("Profile not found", r.Message);
    }

    [Fact]
    public async Task LinkProductInvalidBodyAndUnknownProfileReturns400BecauseValidationRunsFirst()
    {
        _profileService.LinkProduct(Arg.Any<Guid>(), Arg.Any<LinkProductRequest>()).Throws(new ProfileNotFoundException());
        var body = LinkBody();
        body.Remove("productNumber");

        var r = await Post(Links(Guid.NewGuid()), body);

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
        AssertNoServiceCalls();
    }

    [Fact]
    public async Task LinkProductNonUuidProfileReturns400()
    {
        var r = await Post("/profiles/not-a-uuid/linked-products", LinkBody());

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("bp_invalid")]
    public async Task LinkProductWithoutOrWithInvalidKeyReturns401(string? key)
    {
        AssertUnauthorized(await Post(Links(ProfileId), LinkBody(), key));
        AssertNoServiceCalls();
    }

    // ---- GET /profiles/{profileId}/linked-products ----

    [Fact]
    public async Task ListLinkedProductsReturnsArrayWithoutFilter()
    {
        _profileService.ListLinkedProducts(ProfileId, null).Returns(
        [
            LinkResponse(LinkedProductType.LOAN, ApplicationId),
            LinkResponse(LinkedProductType.ACCOUNT, null),
        ]);

        var r = await Get(Links(ProfileId));

        Assert.Equal(200, r.Status);
        var array = r.Json!.AsArray();
        Assert.Equal(2, array.Count);
        Assert.Equal("LOAN", array[0]!["productType"]!.GetValue<string>());
        Assert.Equal(ApplicationId.ToString(), array[0]!["applicationId"]!.GetValue<string>());
        Assert.Equal("ACCOUNT", array[1]!["productType"]!.GetValue<string>());
        Assert.Null(array[1]!["applicationId"]);
    }

    [Fact]
    public async Task ListLinkedProductsReturnsEmptyArrayWhenNone()
    {
        _profileService.ListLinkedProducts(ProfileId, null).Returns([]);

        var r = await Get(Links(ProfileId));

        Assert.Equal(200, r.Status);
        Assert.Empty(r.Json!.AsArray());
    }

    [Fact]
    public async Task ListLinkedProductsPassesProductTypeFilterToService()
    {
        _profileService.ListLinkedProducts(ProfileId, LinkedProductType.LOAN)
            .Returns([LinkResponse(LinkedProductType.LOAN, ApplicationId)]);

        var r = await Get(Links(ProfileId) + "?productType=LOAN");

        Assert.Equal(200, r.Status);
        Assert.Single(r.Json!.AsArray());
        _profileService.Received(1).ListLinkedProducts(ProfileId, LinkedProductType.LOAN);
    }

    [Fact]
    public async Task ListLinkedProductsInvalidProductTypeReturns400()
    {
        var r = await Get(Links(ProfileId) + "?productType=FOO");

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
        Assert.Equal("productType is invalid", r.Message);
        AssertNoServiceCalls();
    }

    [Fact]
    public async Task ListLinkedProductsUnknownProfileReturns404()
    {
        _profileService.ListLinkedProducts(ProfileId, null).Throws(new ProfileNotFoundException());

        var r = await Get(Links(ProfileId));

        Assert.Equal(404, r.Status);
        Assert.Equal("Profile not found", r.Message);
    }

    [Fact]
    public async Task ListLinkedProductsNonUuidProfileReturns400()
    {
        var r = await Get("/profiles/not-a-uuid/linked-products");

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("bp_invalid")]
    public async Task ListLinkedProductsWithoutOrWithInvalidKeyReturns401(string? key)
    {
        AssertUnauthorized(await Get(Links(ProfileId), key));
        AssertNoServiceCalls();
    }
}
