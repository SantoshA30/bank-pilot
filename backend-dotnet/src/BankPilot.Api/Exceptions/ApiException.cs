using System.Net;

namespace BankPilot.Exceptions;

/// <summary>Base for domain exceptions that map to an HTTP status and an <see cref="ApiError"/> code.</summary>
public abstract class ApiException : Exception
{
    protected ApiException(HttpStatusCode status, string code, string message, Exception? inner = null)
        : base(message, inner)
    {
        Status = status;
        Code = code;
    }

    public HttpStatusCode Status { get; }

    public string Code { get; }
}
