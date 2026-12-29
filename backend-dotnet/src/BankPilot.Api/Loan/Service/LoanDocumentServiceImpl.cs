using System.Text.RegularExpressions;
using BankPilot.Common;
using BankPilot.Loan.Dto;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Event;
using BankPilot.Loan.Exceptions;
using BankPilot.Loan.Repository;

namespace BankPilot.Loan.Service;

/// <summary>
/// Stores document metadata only; the uploaded bytes are never persisted and neither content nor file name is
/// logged. The uploaded document is stored as PENDING; the status API computes the validation result on read
/// through the <see cref="IDocumentValidator"/>.
/// </summary>
public partial class LoanDocumentServiceImpl(
    ILoanDocumentRepository documentRepository,
    ILoanApplicationRepository applicationRepository,
    IDocumentValidator documentValidator,
    IEventPublisher eventPublisher,
    ILoanTransaction transaction) : ILoanDocumentService
{
    public const int MaxFileNameLength = 255;
    public const string DefaultFileName = "document";

    [GeneratedRegex(@"\p{Cc}")]
    private static partial Regex ControlCharacters();

    public DocumentResponse Upload(Guid applicationId, DocumentType documentType, IFormFile file) =>
        transaction.Execute(() =>
        {
            if (file.Length == 0)
            {
                throw new InvalidLoanRequestException("file is mandatory");
            }

            if (!applicationRepository.ExistsById(applicationId))
            {
                throw new ApplicationNotFoundException();
            }

            var fileName = SanitizeFileName(file.FileName);

            // Extension point: the result is deliberately not applied here; uploads always start as PENDING.
            documentValidator.Validate(documentType, fileName, file.Length);

            var now = DateTime.UtcNow;
            var document = new LoanDocument
            {
                ApplicationId = applicationId,
                DocumentType = documentType,
                FileName = fileName,
                ContentType = Truncate(file.ContentType),
                SizeBytes = file.Length,
                ValidationStatus = ValidationStatus.PENDING,
                Issues = [],
                UploadedAt = new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc)
            };
            var saved = documentRepository.Save(document);
            eventPublisher.Publish(new DocumentUploadedEvent(applicationId));
            return new DocumentResponse(saved.DocumentId, saved.ApplicationId, saved.DocumentType, saved.FileName,
                saved.ValidationStatus, saved.UploadedAt);
        });

    /// <summary>Keeps only the base name, drops control characters, and caps the length.</summary>
    public static string SanitizeFileName(string? original)
    {
        if (original is null)
        {
            return DefaultFileName;
        }

        var name = ControlCharacters().Replace(original, string.Empty);
        name = name[(Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\')) + 1)..].Trim();
        if (name.Length == 0 || name == "." || name == "..")
        {
            return DefaultFileName;
        }

        return name.Length > MaxFileNameLength ? name[..MaxFileNameLength] : name;
    }

    private static string? Truncate(string? value)
    {
        if (value is null)
        {
            return null;
        }

        return value.Length > MaxFileNameLength ? value[..MaxFileNameLength] : value;
    }
}
