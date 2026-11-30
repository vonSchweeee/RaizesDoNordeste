using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using Polly.Timeout;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Domain.Payments;

namespace RaizesDoNordeste.Infrastructure.Payments;

public sealed class PaymentGatewayClient(HttpClient httpClient, ILogger<PaymentGatewayClient> logger) : IPaymentGateway
{
    public async Task<GatewayPaymentResult> CreatePaymentAsync(GatewayPaymentRequest request, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "v1/payments")
        {
            Content = JsonContent.Create(
                new GatewayCreatePaymentBody(request.Reference, request.Amount, request.Method, request.CardToken),
                options: JsonDefaults.Gateway)
        };
        message.Headers.Add("Idempotency-Key", request.IdempotencyKey);
        return await SendAsync(message, false, cancellationToken)
            ?? throw new PaymentGatewayUnavailableException("The payment provider returned an empty response.");
    }

    public async Task<GatewayPaymentResult?> FindPaymentAsync(Guid reference, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, $"v1/payments?reference={reference}");
        return await SendAsync(message, true, cancellationToken);
    }

    public async Task<GatewayPaymentResult> RefundAsync(string gatewayPaymentId, string idempotencyKey, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, $"v1/payments/{Uri.EscapeDataString(gatewayPaymentId)}/refunds");
        message.Headers.Add("Idempotency-Key", idempotencyKey);
        return await SendAsync(message, false, cancellationToken)
            ?? throw new PaymentGatewayUnavailableException("The payment provider returned an empty response.");
    }

    private async Task<GatewayPaymentResult?> SendAsync(HttpRequestMessage message, bool notFoundMeansAbsent, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(message, cancellationToken);
        }
        catch (Exception exception) when (IsTransient(exception, cancellationToken))
        {
            logger.LogWarning(exception, "Payment provider call {Method} {Path} failed.", message.Method, message.RequestUri);
            throw new PaymentGatewayUnavailableException("The payment provider is unavailable.", exception);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound && notFoundMeansAbsent)
            {
                return null;
            }

            if (IsRejection(response.StatusCode))
            {
                var status = (int)response.StatusCode;
                logger.LogError("Payment provider rejected {Method} {Path} with {StatusCode}.", message.Method, message.RequestUri, status);
                throw new PaymentGatewayRejectedException(status, $"The payment provider rejected the request with {status}.");
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Payment provider answered {StatusCode} for {Method} {Path}.", (int)response.StatusCode, message.Method, message.RequestUri);
                throw new PaymentGatewayUnavailableException($"The payment provider answered {(int)response.StatusCode}.");
            }

            try
            {
                var body = await response.Content.ReadFromJsonAsync<GatewayPaymentBody>(JsonDefaults.Gateway, cancellationToken);
                return body is null ? null : new GatewayPaymentResult(body.Id, body.Status, body.DeclineReason, body.Amount);
            }
            catch (JsonException exception)
            {
                throw new PaymentGatewayUnavailableException("The payment provider returned an invalid response.", exception);
            }
        }
    }

    private static bool IsRejection(HttpStatusCode status) =>
        (int)status is >= 400 and < 500 && status is not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests);

    private static bool IsTransient(Exception exception, CancellationToken cancellationToken) => exception switch
    {
        HttpRequestException => true,
        TimeoutRejectedException => true,
        BrokenCircuitException => true,
        OperationCanceledException => !cancellationToken.IsCancellationRequested,
        _ => false
    };

    private sealed record GatewayCreatePaymentBody(Guid Reference, decimal Amount, PaymentMethod Method, string? CardToken);

    private sealed record GatewayPaymentBody(string Id, Guid Reference, GatewayPaymentStatus Status, decimal Amount, string? DeclineReason);
}
