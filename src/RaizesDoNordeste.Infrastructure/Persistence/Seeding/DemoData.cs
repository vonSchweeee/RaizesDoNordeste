namespace RaizesDoNordeste.Infrastructure.Persistence.Seeding;

public static class DemoData
{
    public static readonly Guid RecifeUnitId = Guid.Parse("01990000-0000-7000-8000-000000000001");
    public static readonly Guid SalvadorUnitId = Guid.Parse("01990000-0000-7000-8000-000000000002");
    public static readonly Guid SaoPauloUnitId = Guid.Parse("01990000-0000-7000-8000-000000000003");
    public static readonly Guid ManausUnitId = Guid.Parse("01990000-0000-7000-8000-000000000004");

    public static readonly Guid CoalhoTapiocaId = Guid.Parse("01990000-0000-7000-8000-000000000101");
    public static readonly Guid CarneDeSolTapiocaId = Guid.Parse("01990000-0000-7000-8000-000000000102");
    public static readonly Guid EggCouscousId = Guid.Parse("01990000-0000-7000-8000-000000000103");
    public static readonly Guid CarneDeSolCouscousId = Guid.Parse("01990000-0000-7000-8000-000000000104");
    public static readonly Guid CheeseBreadId = Guid.Parse("01990000-0000-7000-8000-000000000105");
    public static readonly Guid CornmealCakeId = Guid.Parse("01990000-0000-7000-8000-000000000106");
    public static readonly Guid CashewJuiceId = Guid.Parse("01990000-0000-7000-8000-000000000107");
    public static readonly Guid CoffeeWithMilkId = Guid.Parse("01990000-0000-7000-8000-000000000108");
    public static readonly Guid BreakfastComboId = Guid.Parse("01990000-0000-7000-8000-000000000109");
    public static readonly Guid CartolaId = Guid.Parse("01990000-0000-7000-8000-000000000110");
    public static readonly Guid CanjicaId = Guid.Parse("01990000-0000-7000-8000-000000000111");

    public static readonly Guid AdminId = Guid.Parse("01990000-0000-7000-8000-000000000201");
    public static readonly Guid RecifeManagerId = Guid.Parse("01990000-0000-7000-8000-000000000202");
    public static readonly Guid RecifeAttendantId = Guid.Parse("01990000-0000-7000-8000-000000000203");
    public static readonly Guid RecifeKitchenId = Guid.Parse("01990000-0000-7000-8000-000000000204");
    public static readonly Guid RecifeKioskId = Guid.Parse("01990000-0000-7000-8000-000000000205");
    public static readonly Guid SaoPauloManagerId = Guid.Parse("01990000-0000-7000-8000-000000000206");
    public static readonly Guid LoyalCustomerId = Guid.Parse("01990000-0000-7000-8000-000000000207");
    public static readonly Guid BasicCustomerId = Guid.Parse("01990000-0000-7000-8000-000000000208");

    public static readonly Guid YoungNortheastCampaignId = Guid.Parse("01990000-0000-7000-8000-000000000301");
    public static readonly Guid FrequentCustomersCampaignId = Guid.Parse("01990000-0000-7000-8000-000000000302");

    public const string AdminEmail = "admin@raizes.example";
    public const string AdminPassword = "Admin@12345";
    public const string ManagerEmail = "manager.recife@raizes.example";
    public const string ManagerPassword = "Manager@12345";
    public const string AttendantEmail = "attendant.recife@raizes.example";
    public const string AttendantPassword = "Attendant@12345";
    public const string KitchenEmail = "kitchen.recife@raizes.example";
    public const string KitchenPassword = "Kitchen@12345";
    public const string KioskEmail = "kiosk.recife@raizes.example";
    public const string KioskPassword = "Kiosk@12345";
    public const string SaoPauloManagerEmail = "manager.saopaulo@raizes.example";
    public const string SaoPauloManagerPassword = "Manager@12345";
    public const string CustomerEmail = "maria@customer.example";
    public const string CustomerPassword = "Customer@12345";
    public const string BasicCustomerEmail = "joao@customer.example";
    public const string BasicCustomerPassword = "Customer@12345";
}
