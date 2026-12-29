using BankPilot.Auth.Dto;
using BankPilot.Auth.Entity;
using BankPilot.Auth.Exceptions;
using BankPilot.Auth.Repository;
using BankPilot.Auth.Security;
using BankPilot.Auth.Service;
using BankPilot.Profile.Service;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace BankPilot.Tests.Auth;

public class AuthServiceImplTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid ProfileId = Guid.NewGuid();

    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IProfileService _profileService = Substitute.For<IProfileService>();
    private readonly IPasswordEncoder _passwordEncoder = Substitute.For<IPasswordEncoder>();
    private readonly ApiKeyGenerator _apiKeyGenerator = Substitute.For<ApiKeyGenerator>();
    private readonly ApiKeyHasher _apiKeyHasher = Substitute.For<ApiKeyHasher>();
    private readonly AuthServiceImpl _service;

    public AuthServiceImplTests()
    {
        _service = new AuthServiceImpl(_userRepository, _profileService, _passwordEncoder, _apiKeyGenerator,
            _apiKeyHasher);
    }

    private static SignUpRequest Request(UserType type, string? employeeId) =>
        new(type, "Priya Sharma", "priya@example.com", "+91", "priya.sharma", "Pass@1234", employeeId);

    private void StubCommonSignUp()
    {
        _userRepository.ExistsByUsername("priya.sharma").Returns(false);
        _passwordEncoder.Encode("Pass@1234").Returns("bcrypt-hash");
        _apiKeyGenerator.Generate().Returns("bp_plainkey");
        _apiKeyHasher.Hash("bp_plainkey").Returns("sha-hash");
    }

    private void StubSave() =>
        _userRepository.SaveAndFlush(Arg.Any<User>()).Returns(call =>
        {
            var user = call.Arg<User>();
            user.Id = UserId;
            return user;
        });

    private static User ExistingUser() => new()
    {
        Id = UserId,
        UserType = UserType.CUSTOMER,
        Username = "priya.sharma",
        PasswordHash = "bcrypt-hash",
        ApiKeyHash = "old-hash",
        ProfileId = ProfileId,
    };

    [Fact]
    public void CustomerSignUpCreatesProfileAndStoresOnlyHashes()
    {
        StubCommonSignUp();
        StubSave();
        _profileService.CreateCustomerProfile("Priya Sharma", "priya@example.com", "+91").Returns(ProfileId);

        var response = _service.SignUp(Request(UserType.CUSTOMER, "IGNORED-EMP"));

        Assert.Equal(UserId, response.UserId);
        Assert.Equal(UserType.CUSTOMER, response.UserType);
        Assert.Equal("priya.sharma", response.Username);
        Assert.Equal("bp_plainkey", response.ApiKey);
        Assert.Equal(ProfileId, response.ProfileId);
        _userRepository.Received(1).SaveAndFlush(Arg.Is<User>(u =>
            u.PasswordHash == "bcrypt-hash" && u.ApiKeyHash == "sha-hash" && u.EmployeeId == null
            && u.ProfileId == ProfileId));
    }

    [Fact]
    public void EmployeeSignUpSkipsProfileAndKeepsEmployeeId()
    {
        StubCommonSignUp();
        StubSave();

        var response = _service.SignUp(Request(UserType.BANK_EMPLOYEE, "EMP-1001"));

        Assert.Null(response.ProfileId);
        Assert.Equal(UserType.BANK_EMPLOYEE, response.UserType);
        Assert.Empty(_profileService.ReceivedCalls());
        _userRepository.Received(1).SaveAndFlush(Arg.Is<User>(u => u.EmployeeId == "EMP-1001"));
    }

    [Fact]
    public void SignUpWithExistingUsernameIsRejectedBeforeAnySideEffect()
    {
        _userRepository.ExistsByUsername("priya.sharma").Returns(true);

        var ex = Assert.Throws<UsernameTakenException>(() => _service.SignUp(Request(UserType.CUSTOMER, null)));

        Assert.Equal("Username already exists", ex.Message);
        Assert.Empty(_profileService.ReceivedCalls());
        _userRepository.DidNotReceive().SaveAndFlush(Arg.Any<User>());
    }

    [Fact]
    public void UniqueConstraintRaceIsReportedAsUsernameTaken()
    {
        StubCommonSignUp();
        _userRepository.SaveAndFlush(Arg.Any<User>()).Throws(new DbUpdateException("dup",
            new InvalidOperationException("SQLite Error 19: 'UNIQUE constraint failed: users.username'.")));

        Assert.Throws<UsernameTakenException>(() => _service.SignUp(Request(UserType.BANK_EMPLOYEE, "EMP-1")));
    }

    [Fact]
    public void OtherIntegrityViolationsAreNotReportedAsUsernameTaken()
    {
        StubCommonSignUp();
        var other = new DbUpdateException("dup",
            new InvalidOperationException("SQLite Error 19: 'UNIQUE constraint failed: users.api_key_hash'."));
        _userRepository.SaveAndFlush(Arg.Any<User>()).Throws(other);

        Assert.Same(other, Assert.Throws<DbUpdateException>(() => _service.SignUp(Request(UserType.BANK_EMPLOYEE, "EMP-1"))));
    }

    [Fact]
    public void ProfileCreationFailureAbortsSignUpWithoutSavingUser()
    {
        _userRepository.ExistsByUsername("priya.sharma").Returns(false);
        _passwordEncoder.Encode("Pass@1234").Returns("bcrypt-hash");
        _profileService.CreateCustomerProfile(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Throws(new InvalidOperationException("db"));

        Assert.Throws<InvalidOperationException>(() => _service.SignUp(Request(UserType.CUSTOMER, null)));
        _userRepository.DidNotReceive().SaveAndFlush(Arg.Any<User>());
    }

    [Fact]
    public void LoginReplacesApiKeyAndReturnsNewOne()
    {
        var user = ExistingUser();
        _userRepository.FindByUsername("priya.sharma").Returns(user);
        _passwordEncoder.Matches("Pass@1234", "bcrypt-hash").Returns(true);
        _apiKeyGenerator.Generate().Returns("bp_newkey");
        _apiKeyHasher.Hash("bp_newkey").Returns("new-hash");

        var response = _service.LogIn(new LoginRequest("priya.sharma", "Pass@1234"));

        Assert.Equal("bp_newkey", response.ApiKey);
        Assert.Equal(UserId, response.UserId);
        Assert.Equal(ProfileId, response.ProfileId);
        Assert.Equal("new-hash", user.ApiKeyHash);
        _userRepository.Received(1).Save(user);
    }

    [Fact]
    public void LoginWithWrongPasswordIsRejectedAndKeyUntouched()
    {
        var user = ExistingUser();
        _userRepository.FindByUsername("priya.sharma").Returns(user);
        _passwordEncoder.Matches("wrong-pass", "bcrypt-hash").Returns(false);

        var ex = Assert.Throws<InvalidCredentialsException>(() =>
            _service.LogIn(new LoginRequest("priya.sharma", "wrong-pass")));

        Assert.Equal("Invalid username or password", ex.Message);
        Assert.Equal("old-hash", user.ApiKeyHash);
        _userRepository.DidNotReceive().Save(Arg.Any<User>());
        Assert.Empty(_apiKeyGenerator.ReceivedCalls());
    }

    [Fact]
    public void LoginWithUnknownUserFailsIdenticallyAndStillChecksPassword()
    {
        _userRepository.FindByUsername("ghost").Returns((User?)null);

        var ex = Assert.Throws<InvalidCredentialsException>(() =>
            _service.LogIn(new LoginRequest("ghost", "Pass@1234")));

        Assert.Equal("Invalid username or password", ex.Message);
        _passwordEncoder.Received(1).Matches("Pass@1234", Arg.Any<string>());
        _userRepository.DidNotReceive().Save(Arg.Any<User>());
    }

    [Fact]
    public void ResolvesUserForValidKeyWithoutExposingSecrets()
    {
        var user = ExistingUser();
        user.Name = "Priya Sharma";
        user.Email = "priya@example.com";
        user.Phone = "+91";
        _apiKeyHasher.Hash("bp_valid").Returns("old-hash");
        _userRepository.FindByApiKeyHash("old-hash").Returns(user);

        var response = _service.ResolveApiKey("bp_valid");

        Assert.Equal(UserId, response.UserId);
        Assert.Equal(UserType.CUSTOMER, response.UserType);
        Assert.Equal("priya.sharma", response.Username);
        Assert.Equal("Priya Sharma", response.Name);
        Assert.Equal("priya@example.com", response.Email);
        Assert.Equal("+91", response.Phone);
        Assert.Equal(ProfileId, response.ProfileId);
        Assert.Null(response.EmployeeId);
        Assert.DoesNotContain("bcrypt-hash", response.ToString());
        Assert.DoesNotContain("old-hash", response.ToString());
    }

    [Fact]
    public void ResolveRejectsUnknownKey()
    {
        _apiKeyHasher.Hash("bp_unknown").Returns("h");
        _userRepository.FindByApiKeyHash("h").Returns((User?)null);

        Assert.Throws<UnauthorizedException>(() => _service.ResolveApiKey("bp_unknown"));
    }

    [Fact]
    public void ResolveRejectsNullAndBlankKeysWithoutLookup()
    {
        Assert.Throws<UnauthorizedException>(() => _service.ResolveApiKey(null));
        Assert.Throws<UnauthorizedException>(() => _service.ResolveApiKey("   "));
        Assert.Empty(_userRepository.ReceivedCalls());
        Assert.Empty(_apiKeyHasher.ReceivedCalls());
    }
}
