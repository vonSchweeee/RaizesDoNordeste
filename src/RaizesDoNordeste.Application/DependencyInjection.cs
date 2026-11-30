using System.Text.Json;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Auth;
using RaizesDoNordeste.Application.Campaigns;
using RaizesDoNordeste.Application.Catalog;
using RaizesDoNordeste.Application.Customers;
using RaizesDoNordeste.Application.Inventory;
using RaizesDoNordeste.Application.Loyalty;
using RaizesDoNordeste.Application.Maintenance;
using RaizesDoNordeste.Application.Menu;
using RaizesDoNordeste.Application.Orders;
using RaizesDoNordeste.Application.Payments;
using RaizesDoNordeste.Application.Reports;
using RaizesDoNordeste.Application.Units;
using RaizesDoNordeste.Application.Users;

namespace RaizesDoNordeste.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ValidatorOptions.Global.LanguageManager.Enabled = false;
        ValidatorOptions.Global.DisplayNameResolver = (_, member, _) =>
            member is null ? null : JsonNamingPolicy.CamelCase.ConvertName(member.Name);
        services.AddHybridCache();
        services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>(ServiceLifetime.Singleton);

        services.AddScoped<AuditTrail>();
        services.AddScoped<AuditQueryService>();
        services.AddScoped<AuthService>();
        services.AddScoped<UnitService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<MenuCache>();
        services.AddScoped<MenuService>();
        services.AddScoped<StockLedger>();
        services.AddScoped<InventoryService>();
        services.AddScoped<LoyaltyLedger>();
        services.AddScoped<CustomerSegments>();
        services.AddScoped<LoyaltyService>();
        services.AddScoped<CampaignService>();
        services.AddScoped<OrderMapper>();
        services.AddScoped<OrderCancellation>();
        services.AddScoped<OrderService>();
        services.AddScoped<PaymentRefunds>();
        services.AddScoped<PaymentResultProcessor>();
        services.AddScoped<PaymentService>();
        services.AddScoped<CustomerService>();
        services.AddScoped<UserService>();
        services.AddScoped<ReportService>();
        services.AddScoped<PaymentReconciliationService>();
        services.AddScoped<OrderExpirationService>();
        return services;
    }
}
