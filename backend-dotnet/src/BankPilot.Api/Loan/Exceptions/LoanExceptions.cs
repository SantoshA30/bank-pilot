using System.Net;
using BankPilot.Exceptions;

namespace BankPilot.Loan.Exceptions;

/// <summary>Base type for loan application errors; the global exception handler maps status, code and message.</summary>
public abstract class LoanException(HttpStatusCode status, string code, string message)
    : ApiException(status, code, message);

/// <summary>Raised when an operation needs a DRAFT application but it has already moved on (HTTP 409).</summary>
public class ApplicationNotDraftException()
    : LoanException(HttpStatusCode.Conflict, "APPLICATION_NOT_DRAFT", "Application is not in DRAFT");

/// <summary>Raised when a loan application id does not exist (HTTP 404).</summary>
public class ApplicationNotFoundException()
    : LoanException(HttpStatusCode.NotFound, "NOT_FOUND", "Application not found");

/// <summary>Raised on submit when required document types have not been uploaded (HTTP 409).</summary>
public class DocumentsMissingException(IEnumerable<string> missingDocumentTypes)
    : LoanException(HttpStatusCode.Conflict, "DOCUMENTS_MISSING",
        "Missing documents - " + string.Join(", ", missingDocumentTypes));

/// <summary>Raised for a syntactically valid request that breaks a business rule, such as an amount outside the product range.</summary>
public class InvalidLoanRequestException(string message)
    : LoanException(HttpStatusCode.BadRequest, "BAD_REQUEST", message);

/// <summary>Raised when a status change is not a legal step of the application lifecycle (HTTP 409).</summary>
public class InvalidStatusTransitionException : LoanException
{
    private const string ErrorCode = "INVALID_STATUS_TRANSITION";

    public InvalidStatusTransitionException(string from, string to)
        : base(HttpStatusCode.Conflict, ErrorCode, "Cannot move application from " + from + " to " + to)
    {
    }

    /// <summary>For an advance request from a status that has no next step.</summary>
    public InvalidStatusTransitionException(string from)
        : base(HttpStatusCode.Conflict, ErrorCode, "Cannot advance application from " + from)
    {
    }
}

/// <summary>Raised when a loan product id does not exist (HTTP 404).</summary>
public class LoanProductNotFoundException()
    : LoanException(HttpStatusCode.NotFound, "NOT_FOUND", "Product not found");

/// <summary>Raised when an uploaded file exceeds the multipart size limit (HTTP 413).</summary>
public class UploadTooLargeException()
    : LoanException(HttpStatusCode.RequestEntityTooLarge, "PAYLOAD_TOO_LARGE", "Uploaded file is too large");

/// <summary>Raised when a document upload is not sent as multipart/form-data (HTTP 415).</summary>
public class UnsupportedMediaTypeException()
    : LoanException(HttpStatusCode.UnsupportedMediaType, "UNSUPPORTED_MEDIA_TYPE",
        "Content type must be multipart/form-data");
