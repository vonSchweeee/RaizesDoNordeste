using System.Data.Common;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Api.ErrorHandling;

public sealed class ApiExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    private const string DeadlockDetected = "40P01";
    private const string SerializationFailure = "40001";
    private const string RetryAfterSeconds = "5";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        var problem = Translate(exception);
        if (problem.Status >= StatusCodes.Status500InternalServerError && exception is DomainException or PaymentGatewayUnavailableException or PaymentGatewayRejectedException)
        {
            logger.LogWarning("Request {Method} {Path} failed with {ErrorCode}: {Message}", httpContext.Request.Method, httpContext.Request.Path, problem.Extensions[ApiProblems.ErrorCodeKey], exception.Message);
        }
        else if (problem.Status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}.", httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogInformation("Request {Method} {Path} rejected with {ErrorCode}.", httpContext.Request.Method, httpContext.Request.Path, problem.Extensions[ApiProblems.ErrorCodeKey]);
        }

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        if (problem.Status == StatusCodes.Status503ServiceUnavailable)
        {
            httpContext.Response.Headers.RetryAfter = RetryAfterSeconds;
        }

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private static ProblemDetails Translate(Exception exception) => exception switch
    {
        DomainException domain => ApiProblems.FromDomain(domain),
        DbUpdateConcurrencyException => ApiProblems.Create(
            StatusCodes.Status409Conflict,
            ErrorCodes.ConcurrencyConflict,
            "The resource was changed by another request. Reload it and try again."),
        _ when IsConcurrencyFailure(exception) => ApiProblems.Create(
            StatusCodes.Status409Conflict,
            ErrorCodes.ConcurrencyConflict,
            "The request conflicted with a concurrent operation. Retry it with the same Idempotency-Key."),
        BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } => ApiProblems.Create(
            StatusCodes.Status413PayloadTooLarge,
            "PAYLOAD_TOO_LARGE",
            "The request body is too large."),
        BadHttpRequestException { StatusCode: StatusCodes.Status415UnsupportedMediaType } => ApiProblems.Create(
            StatusCodes.Status415UnsupportedMediaType,
            "UNSUPPORTED_MEDIA_TYPE",
            "The request body must be sent as application/json."),
        BadHttpRequestException badRequest => ApiProblems.Create(
            StatusCodes.Status400BadRequest,
            ErrorCodes.MalformedRequest,
            DescribeBadRequest(badRequest)),
        JsonException json => ApiProblems.Create(
            StatusCodes.Status400BadRequest,
            ErrorCodes.MalformedRequest,
            DescribeJson(json)),
        PaymentGatewayUnavailableException => ApiProblems.Create(
            StatusCodes.Status503ServiceUnavailable,
            ErrorCodes.PaymentGatewayUnavailable,
            "The payment provider is unavailable. Retry later."),
        PaymentGatewayRejectedException => ApiProblems.Create(
            StatusCodes.Status502BadGateway,
            ErrorCodes.PaymentProviderRejected,
            "The payment provider rejected the request."),
        _ when IsDatabaseUnavailable(exception) => ApiProblems.Create(
            StatusCodes.Status503ServiceUnavailable,
            ErrorCodes.DependencyUnavailable,
            "The service is temporarily unavailable. Retry later."),
        _ => ApiProblems.Create(
            StatusCodes.Status500InternalServerError,
            ErrorCodes.InternalError,
            "An unexpected error occurred. Use the traceId when contacting support.")
    };

    private static bool IsConcurrencyFailure(Exception exception) =>
        Chain(exception).Any(inner => inner is DbException { SqlState: DeadlockDetected or SerializationFailure });

    private static bool IsDatabaseUnavailable(Exception exception) =>
        Chain(exception).Any(inner => inner is DbException { IsTransient: true });

    private static IEnumerable<Exception> Chain(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            yield return current;
        }
    }

    private static string DescribeBadRequest(BadHttpRequestException exception) =>
        exception.InnerException is JsonException json ? DescribeJson(json) : exception.Message;

    private static string DescribeJson(JsonException exception) =>
        string.IsNullOrEmpty(exception.Path) || exception.Path == "$"
            ? "The request body is not valid JSON for this operation."
            : $"The request body is not valid JSON for this operation: invalid value at '{exception.Path}'.";
}
