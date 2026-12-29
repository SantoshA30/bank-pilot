using System.Net;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BankPilot.Exceptions;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const string BadRequest = "BAD_REQUEST";

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, error) = Map(exception);
        context.Response.StatusCode = (int)status;
        await context.Response.WriteAsJsonAsync(error, cancellationToken);
        return true;
    }

    private (HttpStatusCode, ApiError) Map(Exception ex)
    {
        switch (ex)
        {
            case ApiException api:
                if ((int)api.Status >= 500)
                {
                    logger.LogError(ex, "API error {Code}", api.Code);
                }
                return (api.Status, new ApiError(api.Code, api.Message));
            case DbUpdateConcurrencyException:
                return (HttpStatusCode.Conflict,
                    new ApiError("CONFLICT", "The resource was modified concurrently, please retry"));
            case BadHttpRequestException { StatusCode: 413 }:
                return (HttpStatusCode.RequestEntityTooLarge,
                    new ApiError("PAYLOAD_TOO_LARGE", "Uploaded file is too large"));
            case BadHttpRequestException:
                return (HttpStatusCode.BadRequest, new ApiError(BadRequest, "Malformed request body"));
            case InvalidDataException:
                return (HttpStatusCode.BadRequest, new ApiError(BadRequest, "Request must be valid multipart/form-data"));
            default:
                logger.LogError(ex, "Unhandled exception");
                return (HttpStatusCode.InternalServerError,
                    new ApiError("INTERNAL_ERROR", "Unexpected error occurred"));
        }
    }

    /// <summary>Builds the 400 response for invalid model state (validation, malformed body, bad route/query values).</summary>
    public static IActionResult InvalidModelState(ActionContext context)
    {
        var errors = context.ModelState
            .Where(e => e.Value?.Errors.Count > 0)
            .SelectMany(e => e.Value!.Errors.Select(err => (e.Key, Error: err)))
            .ToList();

        bool malformed = errors.Any(e => e.Key.StartsWith('$') || e.Key.Length == 0
            || e.Error.Exception is System.Text.Json.JsonException);
        if (malformed)
        {
            return new BadRequestObjectResult(new ApiError(BadRequest, "Malformed request body"));
        }

        var typeMismatch = errors.FirstOrDefault(e => e.Error.ErrorMessage.Contains("is not valid", StringComparison.Ordinal)
            || e.Error.ErrorMessage.Contains("must be a number", StringComparison.Ordinal));
        if (typeMismatch.Error is not null)
        {
            return new BadRequestObjectResult(new ApiError(BadRequest, typeMismatch.Key + " is invalid"));
        }

        string message = errors.Select(e => e.Error.ErrorMessage)
            .OrderBy(m => m, StringComparer.Ordinal)
            .FirstOrDefault() ?? "Invalid request";
        return new BadRequestObjectResult(new ApiError(BadRequest, message));
    }
}
