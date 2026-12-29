using System.Net;
using BankPilot.Exceptions;

namespace BankPilot.Booking.Exceptions;

/// <summary>Base type for booking errors; the global exception handler maps status, code and message.</summary>
public abstract class BookingException(HttpStatusCode status, string code, string message)
    : ApiException(status, code, message);

/// <summary>Raised for request rules that bean validation cannot express (HTTP 400).</summary>
public class InvalidBookingRequestException(string message)
    : BookingException(HttpStatusCode.BadRequest, "BAD_REQUEST", message);

/// <summary>Raised when an officer id does not exist (HTTP 404).</summary>
public class OfficerNotFoundException()
    : BookingException(HttpStatusCode.NotFound, "NOT_FOUND", "Officer not found");

/// <summary>Raised when the requested slot is not offered by the officer or is already booked (HTTP 409).</summary>
public class SlotUnavailableException()
    : BookingException(HttpStatusCode.Conflict, "SLOT_UNAVAILABLE", "Selected slot is already booked");
