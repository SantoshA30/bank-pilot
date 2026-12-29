using BankPilot.Auth.Dto;
using BankPilot.Auth.Entity;
using BankPilot.Auth.Exceptions;
using BankPilot.Auth.Repository;
using BankPilot.Auth.Security;
using BankPilot.Profile.Service;
using Microsoft.EntityFrameworkCore;

namespace BankPilot.Auth.Service;

public class AuthServiceImpl : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IProfileService _profileService;
    private readonly IPasswordEncoder _passwordEncoder;
    private readonly ApiKeyGenerator _apiKeyGenerator;
    private readonly ApiKeyHasher _apiKeyHasher;

    // Checked for unknown usernames so login timing does not reveal whether a user exists.
    private readonly string _dummyPasswordHash;

    public AuthServiceImpl(IUserRepository userRepository, IProfileService profileService,
        IPasswordEncoder passwordEncoder, ApiKeyGenerator apiKeyGenerator, ApiKeyHasher apiKeyHasher)
    {
        _userRepository = userRepository;
        _profileService = profileService;
        _passwordEncoder = passwordEncoder;
        _apiKeyGenerator = apiKeyGenerator;
        _apiKeyHasher = apiKeyHasher;
        _dummyPasswordHash = passwordEncoder.Encode(Guid.NewGuid().ToString());
    }

    public AuthResponse SignUp(SignUpRequest request)
    {
        // Profile creation and user save must commit or roll back together.
        using var tx = _userRepository.BeginTransaction();

        if (_userRepository.ExistsByUsername(request.Username!))
        {
            throw new UsernameTakenException();
        }

        bool customer = request.UserType == UserType.CUSTOMER;
        var user = new User
        {
            UserType = request.UserType!.Value,
            Name = request.Name!,
            Email = request.Email!,
            Phone = request.Phone!,
            Username = request.Username!,
            PasswordHash = _passwordEncoder.Encode(request.Password!),
            EmployeeId = customer ? null : request.EmployeeId,
            ProfileId = customer
                ? _profileService.CreateCustomerProfile(request.Name!, request.Email!, request.Phone!)
                : null,
        };
        string apiKey = IssueApiKey(user);
        try
        {
            _userRepository.SaveAndFlush(user);
        }
        catch (DbUpdateException ex)
        {
            if (ViolatesUsernameConstraint(ex))
            {
                throw new UsernameTakenException();
            }

            throw;
        }

        tx.Commit();
        return ToAuthResponse(user, apiKey);
    }

    private static bool ViolatesUsernameConstraint(Exception ex)
    {
        for (Exception? cause = ex; cause is not null; cause = cause.InnerException)
        {
            string message = cause.Message;
            if (message.Contains(User.UsernameUniqueConstraint, StringComparison.OrdinalIgnoreCase)
                || message.Contains("users.username", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public AuthResponse LogIn(LoginRequest request)
    {
        var found = _userRepository.FindByUsername(request.Username!);
        bool passwordMatches = _passwordEncoder.Matches(request.Password!, found?.PasswordHash ?? _dummyPasswordHash);
        if (found is null || !passwordMatches)
        {
            throw new InvalidCredentialsException();
        }

        string apiKey = IssueApiKey(found);
        _userRepository.Save(found);
        return ToAuthResponse(found, apiKey);
    }

    public UserResponse ResolveApiKey(string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new UnauthorizedException();
        }

        var user = _userRepository.FindByApiKeyHash(_apiKeyHasher.Hash(apiKey));
        return user is null ? throw new UnauthorizedException() : ToUserResponse(user);
    }

    private string IssueApiKey(User user)
    {
        string apiKey = _apiKeyGenerator.Generate();
        user.ApiKeyHash = _apiKeyHasher.Hash(apiKey);
        return apiKey;
    }

    private static AuthResponse ToAuthResponse(User user, string apiKey) =>
        new(user.Id, user.UserType, user.Username, apiKey, user.ProfileId);

    private static UserResponse ToUserResponse(User user) =>
        new(user.Id, user.UserType, user.Username, user.Name, user.Email, user.Phone, user.EmployeeId, user.ProfileId);
}
