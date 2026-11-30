namespace RaizesDoNordeste.Domain.Common;

public enum ErrorKind
{
    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    BusinessRule,
    PaymentDeclined,
    Unavailable,
    BadGateway
}
