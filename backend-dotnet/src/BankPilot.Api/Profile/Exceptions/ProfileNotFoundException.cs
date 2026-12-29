using System.Net;
using BankPilot.Exceptions;

namespace BankPilot.Profile.Exceptions;

/// <summary>Raised when a customer profile id does not exist; mapped to HTTP 404.</summary>
public class ProfileNotFoundException() : ApiException(HttpStatusCode.NotFound, "NOT_FOUND", "Profile not found");
