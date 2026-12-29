using System.Text.Json.Nodes;
using BankPilot.Auth.Entity;
using BankPilot.Auth.Repository;
using BankPilot.Auth.Security;
using BankPilot.Data;
using Microsoft.Extensions.DependencyInjection;

namespace BankPilot.Tests.Auth;

public sealed class AuthApiIntegrationTests : IClassFixture<ApiFactory>
{
    private const string Password = "Integ@Pass-9876";
    private readonly ApiFactory _factory;

    public AuthApiIntegrationTests(ApiFactory factory) => _factory = factory;

    private static string Unique(string prefix) => prefix + "-" + Guid.NewGuid();

    private static JsonObject SignUpBody(string userType, string username, string? employeeId = null)
    {
        var body = new JsonObject
        {
            ["userType"] = userType,
            ["name"] = "Integration User",
            ["email"] = "integration@example.com",
            ["phone"] = "+919876543210",
            ["username"] = username,
            ["password"] = Password,
        };
        if (employeeId is not null)
        {
            body["employeeId"] = employeeId;
        }

        return body;
    }

    private Task<ApiResult> SignUp(JsonObject body) => _factory.SendAsync(HttpMethod.Post, "/auth/signup", body.ToJsonString());

    private Task<ApiResult> Login(string username, string password) => _factory.SendAsync(HttpMethod.Post,
        "/auth/login", new JsonObject { ["username"] = username, ["password"] = password }.ToJsonString());

    private Task<ApiResult> Me(string? key) => _factory.SendAsync(HttpMethod.Get, "/auth/me", apiKey: key);

    private User? StoredUser(string username)
    {
        using var scope = _factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IUserRepository>().FindByUsername(username);
    }

    [Fact]
    public async Task CustomerJourneySignUpThenMeCreatesProfileAndStoresOnlyHashes()
    {
        string username = Unique("cust");
        var signUp = await SignUp(SignUpBody("CUSTOMER", username));

        Assert.Equal(201, signUp.Status);
        Assert.Equal("CUSTOMER", signUp.Str("userType"));
        Assert.Equal(username, signUp.Str("username"));
        string apiKey = signUp.Str("apiKey");
        Assert.Matches("^bp_[0-9a-f]{32}$", apiKey);
        Assert.NotNull(signUp.Json!["profileId"]);
        Assert.Null(signUp.Json["password"]);

        var me = await Me(apiKey);
        Assert.Equal(200, me.Status);
        Assert.Equal("CUSTOMER", me.Str("userType"));
        Assert.Equal(signUp.Str("profileId"), me.Str("profileId"));
        Assert.Null(me.Json!["employeeId"]);

        var stored = StoredUser(username)!;
        using (var scope = _factory.Services.CreateScope())
        {
            var profiles = scope.ServiceProvider.GetRequiredService<BankPilot.Profile.Repository.IProfileRepository>();
            Assert.True(profiles.ExistsById(stored.ProfileId!.Value));
        }

        Assert.Equal(new ApiKeyHasher().Hash(apiKey), stored.ApiKeyHash);
        Assert.NotEqual(apiKey, stored.ApiKeyHash);
        Assert.StartsWith("$2", stored.PasswordHash);
        Assert.NotEqual(Password, stored.PasswordHash);
    }

    [Fact]
    public async Task EmployeeSignUpHasNullProfileIdAndEmployeeIdIsReturnedByMe()
    {
        var signUp = await SignUp(SignUpBody("BANK_EMPLOYEE", Unique("emp"), "EMP-1001"));

        Assert.Equal(201, signUp.Status);
        Assert.Null(signUp.Json!["profileId"]);
        var me = await Me(signUp.Str("apiKey"));
        Assert.Equal("BANK_EMPLOYEE", me.Str("userType"));
        Assert.Equal("EMP-1001", me.Str("employeeId"));
        Assert.Null(me.Json!["profileId"]);
    }

    [Fact]
    public async Task EmployeeSignUpWithoutEmployeeIdReturns400()
    {
        var r = await SignUp(SignUpBody("BANK_EMPLOYEE", Unique("emp")));

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
        Assert.Equal("employeeId is required for BANK_EMPLOYEE", r.Message);
    }

    [Fact]
    public async Task LoginIssuesNewKeyAndInvalidatesThePreviousOne()
    {
        string username = Unique("cust");
        string oldKey = (await SignUp(SignUpBody("CUSTOMER", username))).Str("apiKey");

        var login = await Login(username, Password);

        Assert.Equal(200, login.Status);
        string newKey = login.Str("apiKey");
        Assert.NotEqual(oldKey, newKey);
        var old = await Me(oldKey);
        Assert.Equal(401, old.Status);
        Assert.Equal("UNAUTHORIZED", old.Code);
        Assert.Equal(200, (await Me(newKey)).Status);
    }

    [Fact]
    public async Task DuplicateUsernameReturns409ButDifferentCaseIsAccepted()
    {
        string username = Unique("dup");
        Assert.Equal(201, (await SignUp(SignUpBody("CUSTOMER", username))).Status);

        var duplicate = await SignUp(SignUpBody("CUSTOMER", username));
        var otherCase = await SignUp(SignUpBody("CUSTOMER", username.ToUpperInvariant()));

        Assert.Equal(409, duplicate.Status);
        Assert.Equal("USERNAME_TAKEN", duplicate.Code);
        Assert.Equal(201, otherCase.Status);
    }

    [Fact]
    public async Task WrongPasswordAndUnknownUserBothReturnInvalidCredentials()
    {
        string username = Unique("cust");
        await SignUp(SignUpBody("CUSTOMER", username));

        foreach (var r in new[] { await Login(username, "definitely-wrong"), await Login(Unique("ghost"), Password) })
        {
            Assert.Equal(401, r.Status);
            Assert.Equal("INVALID_CREDENTIALS", r.Code);
            Assert.Equal("Invalid username or password", r.Message);
        }
    }

    [Fact]
    public async Task InvalidSignUpPayloadsReturn400()
    {
        var shortUsername = SignUpBody("CUSTOMER", "abc");
        var shortPassword = SignUpBody("CUSTOMER", Unique("cust"));
        shortPassword["password"] = "1234567";
        var badEmail = SignUpBody("CUSTOMER", Unique("cust"));
        badEmail["email"] = "nope";
        var missingName = SignUpBody("CUSTOMER", Unique("cust"));
        missingName.Remove("name");

        foreach (var body in new[] { shortUsername, shortPassword, badEmail, missingName })
        {
            Assert.Equal(400, (await SignUp(body)).Status);
        }
    }

    [Fact]
    public async Task MaxLengthFieldsArePersistedAndOverlongPasswordsAreRejected()
    {
        var body = SignUpBody("BANK_EMPLOYEE", new string('u', 255), new string('e', 255));
        body["name"] = new string('n', 255);
        body["phone"] = new string('9', 255);
        var created = await SignUp(body);
        Assert.Equal(201, created.Status);
        Assert.Equal(255, created.Str("username").Length);

        var overlong = SignUpBody("CUSTOMER", Unique("cust"));
        overlong["password"] = new string('a', 73);
        var rejected = await SignUp(overlong);
        Assert.Equal(400, rejected.Status);
        Assert.Equal("password must be at most 72 bytes", rejected.Message);
        Assert.Equal(400, (await Login("someone", new string('a', 73))).Status);
    }

    [Fact]
    public async Task MalformedJsonReturns400WithErrorShape()
    {
        var r = await _factory.SendAsync(HttpMethod.Post, "/auth/signup", "{not json");

        Assert.Equal(400, r.Status);
        Assert.Equal("BAD_REQUEST", r.Code);
    }

    [Fact]
    public async Task ProtectedPathsRejectMissingAndInvalidKeys()
    {
        Assert.Equal(401, (await _factory.SendAsync(HttpMethod.Get, "/profiles/anything")).Status);
        Assert.Equal(401, (await _factory.SendAsync(HttpMethod.Get, "/loan-products", apiKey: "bp_bad")).Status);
        Assert.Equal(401, (await Me(null)).Status);
    }

    [Fact]
    public async Task SignUpRollsBackTheCustomerProfileWhenUserSaveFails()
    {
        using var factory = new ApiFactory(s => s.AddScoped<IUserRepository>(sp =>
            new FailingUserRepository(new UserRepository(sp.GetRequiredService<BankPilotDbContext>()))));
        string username = Unique("rollback");

        var r = await factory.SendAsync(HttpMethod.Post, "/auth/signup", SignUpBody("CUSTOMER", username).ToJsonString());

        Assert.Equal(500, r.Status);
        Assert.Equal("INTERNAL_ERROR", r.Code);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BankPilotDbContext>();
        Assert.Equal(0, db.Set<BankPilot.Profile.Entity.Profile>().Count(p => p.Name == "Integration User"));
        Assert.False(scope.ServiceProvider.GetRequiredService<IUserRepository>().ExistsByUsername(username));
    }

    [Fact]
    public async Task RealUsernameUniqueViolationIsReportedAs409AndLeavesNoProfile()
    {
        using var factory = new ApiFactory(s => s.AddScoped<IUserRepository>(sp =>
            new MissesExistingUserRepository(new UserRepository(sp.GetRequiredService<BankPilotDbContext>()))));
        string username = Unique("race");
        Assert.Equal(201, (await factory.SendAsync(HttpMethod.Post, "/auth/signup",
            SignUpBody("CUSTOMER", username).ToJsonString())).Status);
        int profilesBefore = CountProfiles(factory);

        var r = await factory.SendAsync(HttpMethod.Post, "/auth/signup", SignUpBody("CUSTOMER", username).ToJsonString());

        Assert.Equal(409, r.Status);
        Assert.Equal("USERNAME_TAKEN", r.Code);
        Assert.Equal(profilesBefore, CountProfiles(factory));
    }

    private static int CountProfiles(ApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<BankPilotDbContext>()
            .Set<BankPilot.Profile.Entity.Profile>().Count();
    }

    private class DelegatingUserRepository(IUserRepository inner) : IUserRepository
    {
        public virtual User? FindByUsername(string username) => inner.FindByUsername(username);

        public virtual User? FindByApiKeyHash(string apiKeyHash) => inner.FindByApiKeyHash(apiKeyHash);

        public virtual User? FindById(Guid id) => inner.FindById(id);

        public virtual bool ExistsByUsername(string username) => inner.ExistsByUsername(username);

        public virtual User Save(User user) => inner.Save(user);

        public virtual User SaveAndFlush(User user) => inner.SaveAndFlush(user);

        public virtual long Count() => inner.Count();

        public virtual IRepositoryTransaction BeginTransaction() => inner.BeginTransaction();
    }

    private sealed class FailingUserRepository(IUserRepository inner) : DelegatingUserRepository(inner)
    {
        public override User SaveAndFlush(User user) => throw new InvalidOperationException("unrelated failure");
    }

    // Simulates the race: the pre-check misses the existing user so the DB constraint fires on save.
    private sealed class MissesExistingUserRepository(IUserRepository inner) : DelegatingUserRepository(inner)
    {
        public override bool ExistsByUsername(string username) => false;
    }
}
