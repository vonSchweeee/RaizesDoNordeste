namespace RaizesDoNordeste.Domain.Common;

public sealed class DomainException(
    ErrorKind kind,
    string code,
    string message,
    IReadOnlyDictionary<string, object?>? details = null) : Exception(message)
{
    public ErrorKind Kind { get; } = kind;

    public string Code { get; } = code;

    public IReadOnlyDictionary<string, object?>? Details { get; } = details;

    public static DomainException NotFound(string code, string message) => new(ErrorKind.NotFound, code, message);

    public static DomainException Conflict(string code, string message, IReadOnlyDictionary<string, object?>? details = null) =>
        new(ErrorKind.Conflict, code, message, details);

    public static DomainException BusinessRule(string code, string message, IReadOnlyDictionary<string, object?>? details = null) =>
        new(ErrorKind.BusinessRule, code, message, details);

    public static DomainException Forbidden(string code, string message) => new(ErrorKind.Forbidden, code, message);

    public static DomainException Unauthorized(string code, string message) => new(ErrorKind.Unauthorized, code, message);

    public static DomainException Validation(string code, string message) => new(ErrorKind.Validation, code, message);
}
