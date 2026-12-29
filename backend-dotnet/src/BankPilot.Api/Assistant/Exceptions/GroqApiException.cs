using System.Net;
using BankPilot.Exceptions;

namespace BankPilot.Assistant.Exceptions;

/// <summary>
/// Raised when GROQ API calls fail. The client only ever sees a generic message; the real cause is kept in
/// <see cref="Detail"/> and the inner exception for logging.
/// </summary>
public class GroqApiException : ApiException
{
    public GroqApiException(string detail, Exception? inner = null)
        : base(HttpStatusCode.BadGateway, "AI_SERVICE_ERROR", "AI assistant is temporarily unavailable", inner)
    {
        Detail = detail;
    }

    public string Detail { get; }

    public override string ToString() => $"{GetType().FullName}: {Detail}{Environment.NewLine}{base.ToString()}";
}
