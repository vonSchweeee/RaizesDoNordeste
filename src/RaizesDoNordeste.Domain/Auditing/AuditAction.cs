namespace RaizesDoNordeste.Domain.Auditing;

public enum AuditAction
{
    LoginSucceeded,
    LoginFailed,
    UserCreated,
    UserStatusChanged,
    UnitCreated,
    UnitUpdated,
    GoalSet,
    ProductCreated,
    ProductUpdated,
    PriceChanged,
    OfferingChanged,
    OfferingAvailabilityChanged,
    StockAdjusted,
    OrderCancelled,
    ManualDiscountApplied,
    PaymentApproved,
    PaymentDeclined,
    PaymentRefunded,
    CampaignCreated,
    ConsentChanged,
    PersonalDataAccessed,
    PersonalDataExported,
    CustomerAnonymized
}
