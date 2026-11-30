using System.Globalization;
using Microsoft.Extensions.Options;

namespace RaizesDoNordeste.PaymentGatewayMock;

public sealed class Program
{
    public static async Task Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);
        builder.Services.AddOptions<GatewayOptions>()
            .Bind(builder.Configuration.GetSection(GatewayOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.ApiKey), "Gateway:ApiKey is required.")
            .Validate(options => options.WebhookSecret.Length >= 16, "Gateway:WebhookSecret must have at least 16 characters.")
            .ValidateOnStart();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<SimulationState>();
        builder.Services.AddSingleton<PaymentStore>();
        builder.Services.AddSingleton<WebhookDispatcher>();
        builder.Services.AddHttpClient(WebhookDispatcher.HttpClientName, (provider, client) =>
            client.Timeout = TimeSpan.FromSeconds(Math.Max(1, provider.GetRequiredService<IOptions<GatewayOptions>>().Value.WebhookTimeoutSeconds)));
        builder.Services.ConfigureHttpJsonOptions(options => GatewayJson.Configure(options.SerializerOptions));

        var app = builder.Build();
        app.MapGatewayEndpoints();
        await app.RunAsync();
    }
}
