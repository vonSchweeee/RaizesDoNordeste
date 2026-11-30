using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Catalog;
using RaizesDoNordeste.Domain.Goals;
using RaizesDoNordeste.Domain.Inventory;
using RaizesDoNordeste.Domain.Loyalty;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Privacy;
using RaizesDoNordeste.Domain.Units;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Infrastructure.Persistence.Seeding;

public sealed class DemoDataSeeder(
    AppDbContext db,
    IPasswordHasher passwordHasher,
    IOptions<PrivacyOptions> privacyOptions,
    TimeProvider timeProvider,
    ILogger<DemoDataSeeder> logger)
{
    private static readonly OrderChannel[] AllChannels =
        [OrderChannel.App, OrderChannel.Kiosk, OrderChannel.Counter, OrderChannel.Pickup, OrderChannel.Web];

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (await db.Units.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var units = CreateUnits(now);
        var products = CreateProducts(now);
        db.Units.AddRange(units);
        db.Products.AddRange(products);
        AddOfferingsAndStock(units, products, now);
        AddUsers(now);
        AddCampaigns(now);
        AddGoals(units, now);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Demo data seeded: {Units} units, {Products} products.", units.Count, products.Count);
        }
        catch (Exception exception) when (db.IsUniqueViolation(exception))
        {
            db.ClearChanges();
            logger.LogInformation("Demo data was seeded concurrently by another instance.");
        }
    }

    private static List<Unit> CreateUnits(DateTimeOffset now) =>
    [
        new Unit("REC-01", "Recife Boa Viagem", "Recife", "PE", Region.Northeast, KitchenType.Full, "America/Recife",
            new TimeOnly(0, 0), new TimeOnly(0, 0), AllChannels, now, DemoData.RecifeUnitId),
        new Unit("SSA-01", "Salvador Pelourinho", "Salvador", "BA", Region.Northeast, KitchenType.Full, "America/Bahia",
            new TimeOnly(7, 0), new TimeOnly(23, 0), AllChannels, now, DemoData.SalvadorUnitId),
        new Unit("SAO-01", "Sao Paulo Paulista", "Sao Paulo", "SP", Region.Southeast, KitchenType.Reduced, "America/Sao_Paulo",
            new TimeOnly(7, 0), new TimeOnly(22, 0), [OrderChannel.App, OrderChannel.Counter, OrderChannel.Pickup, OrderChannel.Web], now, DemoData.SaoPauloUnitId),
        new Unit("MAO-01", "Manaus Centro", "Manaus", "AM", Region.North, KitchenType.Reduced, "America/Manaus",
            new TimeOnly(18, 0), new TimeOnly(2, 0), [OrderChannel.App, OrderChannel.Counter], now, DemoData.ManausUnitId)
    ];

    private static List<Product> CreateProducts(DateTimeOffset now) =>
    [
        new Product("TAP-001", "Coalho Cheese Tapioca", "Tapioca filled with grilled coalho cheese.", ProductCategory.Tapioca, 18.90m, false, null, null, now, DemoData.CoalhoTapiocaId),
        new Product("TAP-002", "Carne de Sol Tapioca", "Tapioca with shredded carne de sol and cream cheese.", ProductCategory.Tapioca, 24.90m, false, null, null, now, DemoData.CarneDeSolTapiocaId),
        new Product("CUS-001", "Couscous with Egg", "Northeastern corn couscous with fried egg and butter.", ProductCategory.Couscous, 16.50m, false, null, null, now, DemoData.EggCouscousId),
        new Product("CUS-002", "Couscous with Carne de Sol", "Corn couscous with carne de sol, onions and coalho cheese.", ProductCategory.Couscous, 26.90m, true, null, null, now, DemoData.CarneDeSolCouscousId),
        new Product("BAK-001", "Cheese Bread", "Traditional cheese bread, baked every morning.", ProductCategory.Bakery, 6.50m, false, null, null, now, DemoData.CheeseBreadId),
        new Product("BAK-002", "Cornmeal Cake", "Seasonal cornmeal cake for the June festivities.", ProductCategory.Bakery, 9.90m, false, 6, 7, now, DemoData.CornmealCakeId),
        new Product("BEV-001", "Cashew Juice", "Fresh cashew fruit juice.", ProductCategory.Beverage, 9.50m, false, null, null, now, DemoData.CashewJuiceId),
        new Product("BEV-002", "Coffee with Milk", "Brewed coffee with steamed milk.", ProductCategory.Beverage, 7.00m, false, null, null, now, DemoData.CoffeeWithMilkId),
        new Product("BRK-001", "Regional Breakfast Combo", "Couscous, tapioca, fruit, juice and coffee.", ProductCategory.Breakfast, 39.90m, true, null, null, now, DemoData.BreakfastComboId),
        new Product("DES-001", "Cartola", "Fried banana with coalho cheese, sugar and cinnamon.", ProductCategory.Dessert, 14.90m, true, null, null, now, DemoData.CartolaId),
        new Product("DES-002", "Canjica", "Sweet white corn pudding served in the June festivities.", ProductCategory.Dessert, 12.00m, false, 6, 7, now, DemoData.CanjicaId)
    ];

    private void AddOfferingsAndStock(List<Unit> units, List<Product> products, DateTimeOffset now)
    {
        foreach (var unit in units)
        {
            foreach (var product in products)
            {
                var offering = new UnitProduct(unit.Id, product.Id);
                var priceOverride = unit.Id == DemoData.SaoPauloUnitId ? Math.Round(product.BasePrice * 1.10m, 2) : (decimal?)null;
                var notes = unit.Region == Region.Northeast && product.Id == DemoData.CoalhoTapiocaId
                    ? "Served with traditional regional clarified butter."
                    : null;
                offering.Configure(product, priceOverride, notes, true);
                db.UnitProducts.Add(offering);

                var quantity = unit.Id == DemoData.RecifeUnitId ? 500 : 60;
                if (product.Id == DemoData.CashewJuiceId && unit.Id == DemoData.SalvadorUnitId)
                {
                    quantity = 3;
                }

                db.InventoryItems.Add(new InventoryItem(unit.Id, product.Id, quantity, 10, now));
            }
        }
    }

    private void AddUsers(DateTimeOffset now)
    {
        AddStaff(DemoData.AdminId, DemoData.AdminEmail, DemoData.AdminPassword, UserRole.Admin, null, "HQ Administrator", now);
        AddStaff(DemoData.RecifeManagerId, DemoData.ManagerEmail, DemoData.ManagerPassword, UserRole.Manager, DemoData.RecifeUnitId, "Recife Manager", now);
        AddStaff(DemoData.RecifeAttendantId, DemoData.AttendantEmail, DemoData.AttendantPassword, UserRole.Attendant, DemoData.RecifeUnitId, "Recife Attendant", now);
        AddStaff(DemoData.RecifeKitchenId, DemoData.KitchenEmail, DemoData.KitchenPassword, UserRole.Kitchen, DemoData.RecifeUnitId, "Recife Kitchen", now);
        AddStaff(DemoData.RecifeKioskId, DemoData.KioskEmail, DemoData.KioskPassword, UserRole.Kiosk, DemoData.RecifeUnitId, "Recife Kiosk 1", now);
        AddStaff(DemoData.SaoPauloManagerId, DemoData.SaoPauloManagerEmail, DemoData.SaoPauloManagerPassword, UserRole.Manager, DemoData.SaoPauloUnitId, "Sao Paulo Manager", now);

        AddCustomer(DemoData.LoyalCustomerId, DemoData.CustomerEmail, DemoData.CustomerPassword, "Maria Demo", "+55 81 99999-0001", new DateOnly(1995, 5, 10), true, true, now);
        AddCustomer(DemoData.BasicCustomerId, DemoData.BasicCustomerEmail, DemoData.BasicCustomerPassword, "Joao Demo", null, null, false, false, now);
    }

    private void AddStaff(Guid id, string email, string password, UserRole role, Guid? unitId, string name, DateTimeOffset now) =>
        db.Users.Add(new User(email, passwordHasher.Hash(password), role, unitId, name, null, null, now, id));

    private void AddCustomer(
        Guid id,
        string email,
        string password,
        string name,
        string? phone,
        DateOnly? birthDate,
        bool loyalty,
        bool marketing,
        DateTimeOffset now)
    {
        var policyVersion = privacyOptions.Value.PolicyVersion;
        var customer = new User(email, passwordHasher.Hash(password), UserRole.Customer, null, name, phone, birthDate, now, id);
        customer.ApplyConsent(ConsentPurpose.LoyaltyProgram, loyalty);
        customer.ApplyConsent(ConsentPurpose.MarketingCampaigns, marketing);
        db.Users.Add(customer);
        db.Consents.Add(new Consent(id, ConsentPurpose.TermsOfService, true, policyVersion, null, now));
        db.Consents.Add(new Consent(id, ConsentPurpose.LoyaltyProgram, loyalty, policyVersion, null, now));
        db.Consents.Add(new Consent(id, ConsentPurpose.MarketingCampaigns, marketing, policyVersion, null, now));
        var account = new LoyaltyAccount(id, now);
        db.LoyaltyAccounts.Add(account);
        if (loyalty && account.GrantWelcomeBonus(now) is { } bonus)
        {
            db.LoyaltyTransactions.Add(bonus);
        }
    }

    private void AddCampaigns(DateTimeOffset now)
    {
        var start = new DateTimeOffset(now.Year, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var end = start.AddYears(2);
        db.Campaigns.Add(new Campaign(
            "Young Northeast",
            "12% off for customers aged 18 to 34 in Northeast units.",
            12m,
            start,
            end,
            18,
            34,
            null,
            null,
            Region.Northeast,
            now,
            DemoData.YoungNortheastCampaignId));
        db.Campaigns.Add(new Campaign(
            "Frequent Customers",
            "15% off for customers with at least 5 paid orders in the last 90 days.",
            15m,
            start,
            end,
            null,
            null,
            5,
            null,
            null,
            now,
            DemoData.FrequentCustomersCampaignId));
    }

    private void AddGoals(List<Unit> units, DateTimeOffset now)
    {
        foreach (var unit in units)
        {
            db.UnitGoals.Add(new UnitGoal(unit.Id, now.Year, now.Month, unit.KitchenType == KitchenType.Full ? 150_000m : 60_000m, unit.KitchenType == KitchenType.Full ? 6_000 : 2_500));
        }
    }
}
