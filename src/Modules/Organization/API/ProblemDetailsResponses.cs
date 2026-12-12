using AriaHR.Modules.Organization.Application.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Organization.API;

/// <summary>
/// Single place that builds the ProblemDetails bodies the center endpoints
/// return, so every error has the same shape and the same clean Persian text.
/// </summary>
public static class ProblemDetailsResponses
{
    /// <summary>Status returned when a center identity value already exists.</summary>
    public const int DuplicateStatus = StatusCodes.Status409Conflict;

    /// <summary>409 with the conflicting field in an <c>errors</c> dictionary.</summary>
    public static ConflictObjectResult Duplicate(DuplicateCenterException exception)
    {
        var message = CleanMessage(exception);

        var problem = new ProblemDetails
        {
            Status = DuplicateStatus,
            Title = "داده تکراری",
            Detail = message,
        };

        problem.Extensions["errors"] = new Dictionary<string, string[]>
        {
            [exception.FieldName] = new[] { message },
        };

        return new ConflictObjectResult(problem);
    }

    /// <summary>
    /// 400 for a rejected input value.
    ///
    /// <see cref="ArgumentException.Message"/> appends the CLR parameter suffix
    /// (for example " (Parameter 'Name')"), which is technical text, so only the
    /// leading sentence is returned to the client.
    /// </summary>
    public static BadRequestObjectResult Validation(ArgumentException exception)
    {
        return new BadRequestObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "ورودی نامعتبر",
            Detail = CleanMessage(exception),
        });
    }

    /// <summary>404 for a center that does not exist (or was deleted).</summary>
    public static NotFoundObjectResult NotFound(KeyNotFoundException exception)
    {
        return new NotFoundObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = "یافت نشد",
            Detail = CleanMessage(exception),
        });
    }

    /// <summary>Strips the CLR parameter suffix from an exception message.</summary>
    public static string CleanMessage(Exception exception)
    {
        var message = exception.Message ?? string.Empty;
        var suffixIndex = message.IndexOf(" (", StringComparison.Ordinal);

        return suffixIndex > 0 ? message[..suffixIndex].Trim() : message.Trim();
    }
}
