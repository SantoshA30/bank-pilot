using BankPilot.Auth.Dto;
using BankPilot.Auth.Service;
using Microsoft.AspNetCore.Mvc;

namespace BankPilot.Auth.Controller;

[ApiController]
[Route("auth")]
[Tags("Auth")]
public class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("signup")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    public IActionResult SignUp([FromBody] SignUpRequest request) =>
        StatusCode(StatusCodes.Status201Created, authService.SignUp(request));

    [HttpPost("login")]
    public AuthResponse LogIn([FromBody] LoginRequest request) => authService.LogIn(request);

    [HttpGet("me")]
    public UserResponse GetCurrentUser() => HttpContext.GetAuthenticatedUser();
}
