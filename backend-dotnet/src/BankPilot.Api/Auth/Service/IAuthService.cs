using BankPilot.Auth.Dto;

namespace BankPilot.Auth.Service;

public interface IAuthService
{
    AuthResponse SignUp(SignUpRequest request);

    AuthResponse LogIn(LoginRequest request);

    UserResponse ResolveApiKey(string? apiKey);
}
