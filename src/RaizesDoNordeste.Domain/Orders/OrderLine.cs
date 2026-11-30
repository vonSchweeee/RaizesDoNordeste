namespace RaizesDoNordeste.Domain.Orders;

public sealed record OrderLine(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity, string? Notes);
