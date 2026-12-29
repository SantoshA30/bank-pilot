using BankPilot.Loan.Dto;
using BankPilot.Loan.Entity;
using BankPilot.Loan.Exceptions;
using BankPilot.Loan.Service;
using Microsoft.AspNetCore.Mvc;

namespace BankPilot.Loan.Controller;

internal static class LoanEnumParser
{
    /// <summary>Exact, case-sensitive enum name match (no numeric values), like Spring's String-to-enum conversion.</summary>
    public static T? ParseExact<T>(string? raw, string name) where T : struct, Enum
    {
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        foreach (var value in Enum.GetValues<T>())
        {
            if (string.Equals(value.ToString(), raw, StringComparison.Ordinal))
            {
                return value;
            }
        }

        throw new InvalidLoanRequestException(name + " is invalid");
    }
}

[ApiController]
[Route("loan-applications")]
public class LoanApplicationController(ILoanApplicationService applicationService, ILoanDocumentService documentService)
    : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(LoanApplicationResponse), StatusCodes.Status201Created)]
    public IActionResult CreateLoanApplication([FromBody] CreateLoanApplicationRequest request) =>
        StatusCode(StatusCodes.Status201Created, applicationService.CreateApplication(request));

    [HttpPost("{applicationId}/submit")]
    public LoanApplicationResponse SubmitLoanApplication(Guid applicationId) => applicationService.Submit(applicationId);

    [HttpPost("{applicationId}/documents")]
    [ProducesResponseType(typeof(DocumentResponse), StatusCodes.Status201Created)]
    public IActionResult UploadDocument(Guid applicationId)
    {
        if (!Request.HasFormContentType)
        {
            throw new UnsupportedMediaTypeException();
        }

        IFormCollection form;
        try
        {
            form = Request.ReadFormAsync().GetAwaiter().GetResult();
        }
        catch (InvalidDataException ex) when (ex.Message.Contains("limit", StringComparison.OrdinalIgnoreCase))
        {
            throw new UploadTooLargeException();
        }

        var documentType = LoanEnumParser.ParseExact<DocumentType>(form["documentType"].FirstOrDefault(), "documentType")
            ?? throw new InvalidLoanRequestException("documentType is mandatory");
        var file = form.Files.GetFile("file") ?? throw new InvalidLoanRequestException("file is mandatory");
        return StatusCode(StatusCodes.Status201Created, documentService.Upload(applicationId, documentType, file));
    }
}

[ApiController]
[Route("loan-needs")]
public class LoanNeedController(ILoanNeedAnalysisService analysisService) : ControllerBase
{
    [HttpPost("analyze")]
    public NeedAnalysisResponse AnalyzeLoanNeed([FromBody] AnalyzeNeedRequest request) => analysisService.Analyze(request);
}

[ApiController]
[Route("loan-products")]
public class LoanProductController(ILoanProductService loanProductService) : ControllerBase
{
    [HttpGet]
    public List<LoanProductResponse> ListLoanProducts([FromQuery] string? category) =>
        loanProductService.ListProducts(LoanEnumParser.ParseExact<LoanCategory>(category, "category"));
}
