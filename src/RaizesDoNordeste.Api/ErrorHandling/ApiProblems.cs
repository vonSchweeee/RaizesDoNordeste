using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using RaizesDoNordeste.Api.Hosting;
using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Api.ErrorHandling;

public static class ApiProblems
{
    public const string ErrorCodeKey = "errorCode";
    public const string ErrorsKey = "errors";
    public const string DetailsKey = "details";

    private static readonly Dictionary<int, string> DefaultCodes = new()
    {
        [StatusCodes.Status400BadRequest] = ErrorCodes.MalformedRequest,
        [StatusCodes.Status401Unauthorized] = ErrorCodes.Unauthenticated,
        [StatusCodes.Status403Forbidden] = ErrorCodes.Forbidden,
        [StatusCodes.Status404NotFound] = ErrorCodes.NotFound,
        [StatusCodes.Status405MethodNotAllowed] = "METHOD_NOT_ALLOWED",
        [StatusCodes.Status409Conflict] = ErrorCodes.ConcurrencyConflict,
        [StatusCodes.Status413PayloadTooLarge] = "PAYLOAD_TOO_LARGE",
        [StatusCodes.Status415UnsupportedMediaType] = "UNSUPPORTED_MEDIA_TYPE",
        [StatusCodes.Status429TooManyRequests] = ErrorCodes.RateLimitExceeded,
        [StatusCodes.Status500InternalServerError] = ErrorCodes.InternalError,
        [StatusCodes.Status503ServiceUnavailable] = ErrorCodes.DependencyUnavailable
    };

    private static readonly Dictionary<int, string> DefaultDetails = new()
    {
        [StatusCodes.Status401Unauthorized] = "Authentication is required. Send a valid bearer token.",
        [StatusCodes.Status403Forbidden] = "You are not allowed to perform this operation.",
        [StatusCodes.Status404NotFound] = "The requested resource was not found.",
        [StatusCodes.Status405MethodNotAllowed] = "The HTTP method is not allowed for this resource.",
        [StatusCodes.Status413PayloadTooLarge] = "The request body is too large.",
        [StatusCodes.Status415UnsupportedMediaType] = "The request body must be sent as application/json.",
        [StatusCodes.Status429TooManyRequests] = "Too many requests. Retry later."
    };

    public static int StatusFor(ErrorKind kind) => kind switch
    {
        ErrorKind.Validation => StatusCodes.Status400BadRequest,
        ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorKind.PaymentDeclined => StatusCodes.Status402PaymentRequired,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        ErrorKind.BusinessRule => StatusCodes.Status422UnprocessableEntity,
        ErrorKind.BadGateway => StatusCodes.Status502BadGateway,
        ErrorKind.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError
    };

    public static ProblemDetails FromDomain(DomainException exception)
    {
        var problem = new ProblemDetails
        {
            Status = StatusFor(exception.Kind),
            Detail = exception.Message
        };
        problem.Extensions[ErrorCodeKey] = exception.Code;
        if (exception.Details is { Count: > 0 } details)
        {
            problem.Extensions[exception.Kind == ErrorKind.Validation ? ErrorsKey : DetailsKey] = details;
        }

        return problem;
    }

    public static ProblemDetails Create(int status, string errorCode, string detail)
    {
        var problem = new ProblemDetails { Status = status, Detail = detail };
        problem.Extensions[ErrorCodeKey] = errorCode;
        return problem;
    }

    public static void Enrich(ProblemDetails problem, HttpContext context)
    {
        var status = problem.Status ?? context.Response.StatusCode;
        problem.Status = status;
        problem.Type = $"https://httpstatuses.io/{status}";
        problem.Title ??= ReasonPhrases.GetReasonPhrase(status);
        problem.Instance ??= context.Request.Path;
        if (string.IsNullOrEmpty(problem.Detail) && DefaultDetails.TryGetValue(status, out var detail))
        {
            problem.Detail = detail;
        }

        if (!problem.Extensions.ContainsKey(ErrorCodeKey))
        {
            problem.Extensions[ErrorCodeKey] = DefaultCodes.GetValueOrDefault(status, ErrorCodes.InternalError);
        }

        problem.Extensions.Remove("traceId");
        problem.Extensions.Remove("requestId");
        problem.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
        problem.Extensions["correlationId"] = CorrelationIdMiddleware.Get(context);
        problem.Extensions["timestamp"] = context.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
    }
}
