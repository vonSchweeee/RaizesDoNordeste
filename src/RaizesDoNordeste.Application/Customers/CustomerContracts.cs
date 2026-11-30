using RaizesDoNordeste.Application.Loyalty;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Privacy;

namespace RaizesDoNordeste.Application.Customers;

public sealed record CustomerProfileResponse(
    Guid Id,
    string Email,
    string FullName,
    string? Phone,
    DateOnly? BirthDate,
    bool HasLoyaltyConsent,
    bool HasMarketingConsent,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AnonymizedAt);

public sealed record UpdateCustomerProfileRequest(string FullName, string? Phone, DateOnly? BirthDate);

public sealed record ChangeConsentRequest(ConsentPurpose? Purpose, bool? Granted);

public sealed record ConsentResponse(ConsentPurpose Purpose, bool Granted, string PolicyVersion, DateTimeOffset RecordedAt);

public sealed record ConsentsResponse(string CurrentPolicyVersion, IReadOnlyList<ConsentResponse> Current, IReadOnlyList<ConsentResponse> History);

public sealed record AnonymizeCustomerRequest(string Reason);

public sealed record CustomerDataExportResponse(
    DateTimeOffset ExportedAt,
    string Format,
    CustomerProfileResponse Profile,
    IReadOnlyList<ConsentResponse> Consents,
    int LoyaltyPointsBalance,
    IReadOnlyList<LoyaltyTransactionResponse> LoyaltyTransactions,
    IReadOnlyList<ExportedOrderResponse> Orders);

public sealed record ExportedOrderResponse(
    Guid Id,
    Guid UnitId,
    string UnitName,
    OrderChannel Channel,
    OrderStatus Status,
    decimal Total,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ExportedOrderItemResponse> Items);

public sealed record ExportedOrderItemResponse(string ProductName, int Quantity, decimal UnitPrice);
