using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace RaizesDoNordeste.PaymentGatewayMock;

public sealed class WebhookDispatcher(
    IHttpClientFactory httpClientFactory,
    IOptions<GatewayOptions> options,
    SimulationState simulation,
    PaymentStore store,
    IHostApplicationLifetime lifetime,
    TimeProvider timeProvider,
    ILogger<WebhookDispatcher> logger)
{
    public const string HttpClientName = "webhooks";
    public const string SignatureHeader = "X-Webhook-Signature";

    private readonly SemaphoreSlim _concurrency = new(16);

    public void PaymentFinished(PaymentBody payment)
    {
        var type = payment.Status switch
        {
            GatewayStatus.Approved => "payment.approved",
            GatewayStatus.Declined => "payment.declined",
            GatewayStatus.Refunded => "payment.refunded",
            _ => "payment.pending"
        };
        Schedule(payment, type, TimeSpan.Zero);
    }

    public void SchedulePixConfirmation(PaymentBody payment)
    {
        var delay = TimeSpan.FromSeconds(Math.Max(0, options.Value.PixConfirmationDelaySeconds));
        _ = RunAsync(async token =>
        {
            await Task.Delay(delay, timeProvider, token);
            var confirmed = store.ConfirmPix(payment.Id);
            if (confirmed is not null)
            {
                logger.LogInformation("PIX payment {PaymentId} for reference {Reference} confirmed.", confirmed.Id, confirmed.Reference);
                await DeliverAsync(confirmed, "payment.approved", token);
            }
        });
    }

    private void Schedule(PaymentBody payment, string type, TimeSpan delay) =>
        _ = RunAsync(async token =>
        {
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, timeProvider, token);
            }

            await DeliverAsync(payment, type, token);
        });

    private async Task RunAsync(Func<CancellationToken, Task> work)
    {
        var token = lifetime.ApplicationStopping;
        try
        {
            await Task.Yield();
            await work(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            logger.LogInformation("Webhook work cancelled because the service is stopping.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Webhook work failed.");
        }
    }

    private async Task DeliverAsync(PaymentBody payment, string type, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.WebhookUrl))
        {
            return;
        }

        if (simulation.Current.Mode == SimulationMode.DropWebhooks)
        {
            logger.LogWarning("Simulation mode drops webhook {Type} for payment {PaymentId}.", type, payment.Id);
            return;
        }

        var body = JsonSerializer.Serialize(
            new WebhookBody(
                "evt_" + Guid.CreateVersion7().ToString("N"),
                type,
                payment.Id,
                payment.Reference,
                payment.Amount,
                payment.DeclineReason,
                timeProvider.GetUtcNow()),
            GatewayJson.Options);

        await _concurrency.WaitAsync(cancellationToken);
        try
        {
            for (var attempt = 1; attempt <= Math.Max(1, settings.WebhookMaxAttempts); attempt++)
            {
                var result = await TrySendAsync(settings, body, cancellationToken);
                if (result == DeliveryResult.Delivered)
                {
                    logger.LogInformation("Webhook {Type} for payment {PaymentId} delivered on attempt {Attempt}.", type, payment.Id, attempt);
                    return;
                }

                if (result == DeliveryResult.Rejected)
                {
                    logger.LogError("Webhook {Type} for payment {PaymentId} was rejected by the merchant.", type, payment.Id);
                    return;
                }

                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)), timeProvider, cancellationToken);
            }

            logger.LogError("Webhook {Type} for payment {PaymentId} was not delivered; the merchant must reconcile.", type, payment.Id);
        }
        finally
        {
            _concurrency.Release();
        }
    }

    private async Task<DeliveryResult> TrySendAsync(GatewayOptions settings, string body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, settings.WebhookUrl)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.Add(SignatureHeader, Sign(settings.WebhookSecret, timeProvider.GetUtcNow(), body));
        try
        {
            using var response = await httpClientFactory.CreateClient(HttpClientName).SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return DeliveryResult.Delivered;
            }

            var status = (int)response.StatusCode;
            logger.LogWarning("Webhook endpoint answered {StatusCode}.", status);
            return status is >= 400 and < 500 and not 408 and not 409 and not 429 ? DeliveryResult.Rejected : DeliveryResult.Retry;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Webhook endpoint unreachable.");
            return DeliveryResult.Retry;
        }
    }

    public static string Sign(string secret, DateTimeOffset instant, string body)
    {
        var timestamp = instant.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{body}"));
        return $"t={timestamp},v1={Convert.ToHexStringLower(hash)}";
    }
}

public enum DeliveryResult
{
    Delivered,
    Retry,
    Rejected
}
