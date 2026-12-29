using System.Text.Json.Nodes;
using BankPilot.Auth.Dto;
using BankPilot.Auth.Entity;
using BankPilot.Auth.Exceptions;
using BankPilot.Auth.Service;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace BankPilot.Tests.Auth;

/// <summary>Controller and API-key middleware behaviour with a mocked <see cref="IAuthService"/>.</summary>
public sealed class AuthControllerTests : IDisposable
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid ProfileId = Guid.NewGuid();

    private readonly IAuthService _authService = Substitute.For<IAuthService>();
    private readonly ApiFactory _factory;

    public AuthControllerTests()
    {
        _factory = new ApiFactory(s => s.AddScoped(_ => _authService));
    }

    public void Dispose() => _factory.Dispose();

    private static JsonObject SignUpBody() => new()
    {
        ["userType"] = "CUSTOMER",
        ["name"] = "Priya Sharma",
        ["email"] = "priya.sharma@example.com",
        ["phone"] = "+919876543210",
        ["username"] = "priya.sharma",
        ["password"] = "Pass@1234",
    };

    private static JsonObject LoginBody() => new() { ["username"] = "priya.sharma", ["password"] = "Pass@1234" };

    private Task<ApiResult> Post(string path, JsonNode body) =>
        _factory.SendAsync(HttpMethod.Post, path, body.ToJsonString());

    private void StubSignUp() =>
        _authService.SignUp(Arg.Any<SignUpRequest>()).Returns(
            new AuthResponse(UserId, UserType.CUSTOMER, "priya.sharma", "bp_key", ProfileId));

    [Fact]
    public async Task CustomerSignUpReturns201WithKeyAndProfileId()
    {
        StubSignUp();

        var r = await Post("/auth/signup", SignUpBody());

        Assert.Equal(201, r.Status);
        Assert.Equal(UserId.ToString(), r.Str("userId"));
        Assert.Equal("CUSTOMER", r.Str("userType"));
        Assert.Equal("priya.sharma", r.Str("username"));
        Assert.Equal("bp_key", r.Str("apiKey"));
        Assert.Equal(ProfileId.ToString(), r.Str("profileId"));
        Assert.Null(r.Json!["password"]);
    }

    [Fact]
    public async Task EmployeeSignUpReturns201WithNullProfileId()
    {
        _authService.SignUp(Arg.Any<SignUpRequest>()).Returns(
            new AuthResponse(UserId, UserType.BANK_EMPLOYEE, "rahul.mehta", "bp_key", null));
        var body = SignUpBody();
        body["userType"] = "BANK_EMPLOYEE";
        body["employeeId"] = "EMP-1001";

        var r = await Post("/auth/signup", body);

        Assert.Equal(201, r.Status);
        Assert.Equal("BANK_EMPLOYEE", r.Str("userType"));
        Assert.True(r.Json!.AsObject().ContainsKey("profileId"));
        Assert.Null(r.Json["profileId"]);
    }

    [Theory]
    [InlineData("userType")]
    [InlineData("name")]
    [InlineData("email")]
    [InlineData("phone")]
    [InlineData("username")]
    [InlineData("password")]
    public async Task SignUpMissingMandatoryFieldReturns400(string field)
    {
        var body = SignUpBody();
        body.Remove(field);

        var r = await Post("/auth/signup", body);

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
        Assert.Equal(field + " is mandatory", r.Message);
        _authService.DidNotReceive().SignUp(Arg.Any<SignUpRequest>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task SignUpEmployeeWithoutEmployeeIdReturns400(string? employeeId)
    {
        var body = SignUpBody();
        body["userType"] = "BANK_EMPLOYEE";
        body["employeeId"] = employeeId;

        var r = await Post("/auth/signup", body);

        Assert.Equal(400, r.Status);
        Assert.Equal("employeeId is required for BANK_EMPLOYEE", r.Message);
    }

    [Theory]
    [InlineData("email", "not-an-email", "email must be a valid email address")]
    [InlineData("username", "abc", "username must be between 4 and 255 characters")]
    [InlineData("password", "1234567", "password must be at least 8 characters")]
    [InlineData("userType", "ADMIN", null)]
    public async Task SignUpInvalidFieldReturns400(string field, string value, string? message)
    {
        var body = SignUpBody();
        body[field] = value;

        var r = await Post("/auth/signup", body);

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
        if (message is not null)
        {
            Assert.Equal(message, r.Message);
        }
    }

    [Fact]
    public async Task SignUpPasswordBytesBoundary()
    {
        StubSignUp();
        var body = SignUpBody();
        body["password"] = new string('a', 72);
        Assert.Equal(201, (await Post("/auth/signup", body)).Status);

        foreach (string pw in new[] { new string('a', 73), new string('\u00e9', 37) })
        {
            body["password"] = pw;
            var r = await Post("/auth/signup", body);
            Assert.Equal(400, r.Status);
            Assert.Equal("password must be at most 72 bytes", r.Message);
        }
    }

    [Fact]
    public async Task SignUpFieldLengthBoundaryIs255()
    {
        StubSignUp();
        var body = SignUpBody();
        body["name"] = new string('x', 255);
        body["phone"] = new string('9', 255);
        body["username"] = new string('u', 255);
        Assert.Equal(201, (await Post("/auth/signup", body)).Status);

        foreach (string field in new[] { "name", "phone", "username" })
        {
            var over = SignUpBody();
            over[field] = new string('x', 256);
            Assert.Equal(400, (await Post("/auth/signup", over)).Status);
        }
    }

    [Fact]
    public async Task SignUpUsernameOfFourCharactersIsAccepted()
    {
        StubSignUp();
        var body = SignUpBody();
        body["username"] = "abcd";
        Assert.Equal(201, (await Post("/auth/signup", body)).Status);
    }

    [Theory]
    [InlineData("/auth/signup", "{not json")]
    [InlineData("/auth/login", "[")]
    public async Task MalformedJsonReturns400(string path, string raw)
    {
        var r = await _factory.SendAsync(HttpMethod.Post, path, raw);

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
    }

    [Fact]
    public async Task SignUpDuplicateUsernameReturns409()
    {
        _authService.SignUp(Arg.Any<SignUpRequest>()).Throws(new UsernameTakenException());

        var r = await Post("/auth/signup", SignUpBody());

        Assert.Equal(409, r.Status);
        Assert.Equal("USERNAME_TAKEN", r.Code);
        Assert.Equal("Username already exists", r.Message);
    }

    [Fact]
    public async Task LoginReturns200WithApiKey()
    {
        _authService.LogIn(Arg.Any<LoginRequest>()).Returns(
            new AuthResponse(UserId, UserType.CUSTOMER, "priya.sharma", "bp_newkey", ProfileId));

        var r = await Post("/auth/login", LoginBody());

        Assert.Equal(200, r.Status);
        Assert.Equal("bp_newkey", r.Str("apiKey"));
        Assert.Null(r.Json!["password"]);
    }

    [Theory]
    [InlineData("username")]
    [InlineData("password")]
    public async Task LoginMissingFieldReturns400(string field)
    {
        var body = LoginBody();
        body.Remove(field);

        var r = await Post("/auth/login", body);

        Assert.Equal(400, r.Status);
        Assert.Equal(field + " is mandatory", r.Message);
    }

    [Fact]
    public async Task LoginPasswordOver72BytesReturns400()
    {
        var body = LoginBody();
        body["password"] = new string('a', 73);

        var r = await Post("/auth/login", body);

        Assert.Equal(400, r.Status);
        Assert.Equal("password must be at most 72 bytes", r.Message);
        _authService.DidNotReceive().LogIn(Arg.Any<LoginRequest>());
    }

    [Fact]
    public async Task LoginWithWrongCredentialsReturns401()
    {
        _authService.LogIn(Arg.Any<LoginRequest>()).Throws(new InvalidCredentialsException());

        var r = await Post("/auth/login", LoginBody());

        Assert.Equal(401, r.Status);
        Assert.Equal("INVALID_CREDENTIALS", r.Code);
        Assert.Equal("Invalid username or password", r.Message);
    }

    [Fact]
    public async Task MeReturnsCustomerDetailsForValidKey()
    {
        _authService.ResolveApiKey("bp_valid").Returns(new UserResponse(UserId, UserType.CUSTOMER, "priya.sharma",
            "Priya Sharma", "priya.sharma@example.com", "+919876543210", null, ProfileId));

        var r = await _factory.SendAsync(HttpMethod.Get, "/auth/me", apiKey: "bp_valid");

        Assert.Equal(200, r.Status);
        Assert.Equal(UserId.ToString(), r.Str("userId"));
        Assert.Equal("CUSTOMER", r.Str("userType"));
        Assert.Equal("Priya Sharma", r.Str("name"));
        Assert.Equal("priya.sharma@example.com", r.Str("email"));
        Assert.Equal("+919876543210", r.Str("phone"));
        Assert.Null(r.Json!["employeeId"]);
        Assert.Equal(ProfileId.ToString(), r.Str("profileId"));
        Assert.Null(r.Json["password"]);
    }

    [Fact]
    public async Task MeReturnsEmployeeDetailsWithNullProfileId()
    {
        _authService.ResolveApiKey("bp_emp").Returns(new UserResponse(UserId, UserType.BANK_EMPLOYEE, "rahul.mehta",
            "Rahul", "rahul@bankpilot.example.com", "+918012345678", "EMP-1001", null));

        var r = await _factory.SendAsync(HttpMethod.Get, "/auth/me", apiKey: "bp_emp");

        Assert.Equal(200, r.Status);
        Assert.Equal("EMP-1001", r.Str("employeeId"));
        Assert.Null(r.Json!["profileId"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("bp_invalid")]
    public async Task MeWithoutOrWithInvalidKeyReturns401(string? key)
    {
        _authService.ResolveApiKey(Arg.Any<string?>()).Throws(new UnauthorizedException());

        var r = await _factory.SendAsync(HttpMethod.Get, "/auth/me", apiKey: key);

        Assert.Equal(401, r.Status);
        Assert.Equal("UNAUTHORIZED", r.Code);
        Assert.Equal("Missing or invalid API key", r.Message);
    }

    // ---- ApiKeyAuthMiddleware ----

    private void RejectEveryKey() =>
        _authService.ResolveApiKey(Arg.Any<string?>()).Throws(new UnauthorizedException());

    [Fact]
    public async Task SignUpAndLoginArePublicForPost()
    {
        Assert.Equal(400, (await _factory.SendAsync(HttpMethod.Post, "/auth/signup", "{}")).Status);
        Assert.Equal(400, (await _factory.SendAsync(HttpMethod.Post, "/auth/login", "{}")).Status);
        _authService.DidNotReceive().ResolveApiKey(Arg.Any<string?>());
    }

    [Theory]
    [InlineData("/auth/signup")]
    [InlineData("/auth/login")]
    public async Task PublicPathsAreNotPublicForOtherMethods(string path)
    {
        RejectEveryKey();
        Assert.Equal(401, (await _factory.SendAsync(HttpMethod.Get, path)).Status);
    }

    [Theory]
    [InlineData("/swagger-ui.html")]
    [InlineData("/swagger-ui/index.html")]
    [InlineData("/v3/api-docs")]
    [InlineData("/v3/api-docs/swagger-config")]
    public async Task SwaggerPathsAreReachableWithoutKey(string path)
    {
        var r = await _factory.SendAsync(HttpMethod.Get, path);

        Assert.NotEqual(401, r.Status);
        _authService.DidNotReceive().ResolveApiKey(Arg.Any<string?>());
    }

    [Theory]
    [InlineData("/profiles/1")]
    [InlineData("/loan-products")]
    [InlineData("/auth/me")]
    [InlineData("/unknown/path")]
    [InlineData("/")]
    public async Task ProtectedPathsWithoutKeyReturn401(string path)
    {
        RejectEveryKey();

        var r = await _factory.SendAsync(HttpMethod.Get, path);

        Assert.Equal(401, r.Status);
        Assert.Equal("UNAUTHORIZED", r.Code);
        Assert.Equal("Missing or invalid API key", r.Message);
    }

    [Theory]
    [InlineData("/swagger-ui/../profiles/1")]
    [InlineData("/v3/api-docs/../auth/me")]
    [InlineData("/swagger-ui/%2e%2e/profiles")]
    [InlineData("/swagger-ui//x")]
    [InlineData("/swagger-ui/x;y=1")]
    [InlineData("/v3/api-docs;x=1")]
    [InlineData("/auth/login/")]
    [InlineData("/auth//login")]
    [InlineData("/auth/login;x=1")]
    [InlineData("/AUTH/login")]
    [InlineData("/swagger-ui")]
    public async Task PathTricksDoNotBypassEnforcement(string path)
    {
        RejectEveryKey();

        var r = await _factory.SendAsync(HttpMethod.Post, path, "{}");

        Assert.Equal(401, r.Status);
    }

    [Fact]
    public async Task BlankKeyIsRejected()
    {
        RejectEveryKey();

        var r = await _factory.SendAsync(HttpMethod.Get, "/profiles/1", apiKey: "  ");

        Assert.Equal(401, r.Status);
        _authService.Received(1).ResolveApiKey("  ");
    }

    [Fact]
    public async Task ValidKeyPassesTheMiddleware()
    {
        _authService.ResolveApiKey("bp_valid").Returns(new UserResponse(Guid.NewGuid(), UserType.CUSTOMER, "u", "n",
            "e@example.com", "1", null, null));

        var r = await _factory.SendAsync(HttpMethod.Get, "/no/such/path", apiKey: "bp_valid");

        Assert.Equal(404, r.Status);
        _authService.Received(1).ResolveApiKey("bp_valid");
    }
}
