using System.Text;
using FluentValidation;
using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Api.ErrorHandling;

public sealed class ValidationFilter<TRequest>(IValidator<TRequest> validator) : IEndpointFilter where TRequest : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.Arguments.OfType<TRequest>().FirstOrDefault();
        if (request is null)
        {
            throw new DomainException(ErrorKind.Validation, ErrorCodes.MalformedRequest, "The request body is required.");
        }

        var result = await validator.ValidateAsync(request, context.HttpContext.RequestAborted);
        if (!result.IsValid)
        {
            var errors = result.Errors
                .GroupBy(failure => ToCamelCasePath(failure.PropertyName))
                .ToDictionary(group => group.Key, object? (group) => group.Select(failure => failure.ErrorMessage).Distinct().ToArray());
            throw new DomainException(ErrorKind.Validation, ErrorCodes.ValidationFailed, "One or more validation errors occurred.", errors);
        }

        return await next(context);
    }

    private static string ToCamelCasePath(string propertyName)
    {
        if (string.IsNullOrEmpty(propertyName))
        {
            return "body";
        }

        var builder = new StringBuilder(propertyName.Length);
        var startOfSegment = true;
        foreach (var character in propertyName)
        {
            builder.Append(startOfSegment ? char.ToLowerInvariant(character) : character);
            startOfSegment = character == '.';
        }

        return builder.ToString();
    }
}

public static class ValidationFilterExtensions
{
    public static RouteHandlerBuilder Validate<TRequest>(this RouteHandlerBuilder builder) where TRequest : class =>
        builder.AddEndpointFilter<ValidationFilter<TRequest>>().ProducesValidationProblem();
}
