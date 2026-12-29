using System.Net;
using BankPilot.Exceptions;

namespace BankPilot.Auth.Exceptions;

public abstract class AuthException(HttpStatusCode status, string code, string message)
    : ApiException(status, code, message);

public class InvalidCredentialsException()
    : AuthException(HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS", "Invalid username or password");

public class UnauthorizedException()
    : AuthException(HttpStatusCode.Unauthorized, "UNAUTHORIZED", "Missing or invalid API key");

public class UsernameTakenException()
    : AuthException(HttpStatusCode.Conflict, "USERNAME_TAKEN", "Username already exists");
