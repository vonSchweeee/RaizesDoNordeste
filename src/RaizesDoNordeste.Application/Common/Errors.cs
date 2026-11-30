using RaizesDoNordeste.Domain.Common;

namespace RaizesDoNordeste.Application.Common;

public static class Errors
{
    public static DomainException InvalidField(string field, string message) =>
        new(
            ErrorKind.Validation,
            ErrorCodes.ValidationFailed,
            "One or more validation errors occurred.",
            new Dictionary<string, object?> { [field] = new[] { message } });

    public static DomainException IdempotencyKeyRequired() =>
        DomainException.Validation(ErrorCodes.IdempotencyKeyRequired, "The Idempotency-Key header is required (1 to 100 characters).");

    public static string RequireIdempotencyKey(string? idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 100)
        {
            throw IdempotencyKeyRequired();
        }

        return idempotencyKey.Trim();
    }
}
