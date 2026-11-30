using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace RaizesDoNordeste.PaymentGatewayMock;

public static class GatewayEndpoints
{
    private const string ApiKeyHeader = "X-Api-Key";
    private const string IdempotencyKeyHeader = "Idempotency-Key";

    public static IEndpointRouteBuilder MapGatewayEndpoints(this IEndpointRouteBuilder routes)
    {
        var payments = routes.MapGroup("/v1/payments").AddEndpointFilter(SimulateAsync);
        payments.AddEndpointFilter(RequireApiKeyAsync);

        payments.MapPost("/", (HttpRequest request, CreatePaymentBody body, PaymentStore store, WebhookDispatcher webhooks, IOptions<GatewayOptions> options) =>
        {
            var idempotencyKey = request.Headers[IdempotencyKeyHeader].ToString();
            if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 100)
            {
                return Error(StatusCodes.Status400BadRequest, "idempotency_key_required", "The Idempotency-Key header is required.");
            }

            if (body.Reference is not { } reference || reference == Guid.Empty || body.Amount is not { } amount || amount <= 0 || body.Method is not { } method)
            {
                return Error(StatusCodes.Status400BadRequest, "invalid_request", "reference, a positive amount and method are required.");
            }

            if (method != GatewayMethod.Pix && string.IsNullOrWhiteSpace(body.CardToken))
            {
                return Error(StatusCodes.Status400BadRequest, "card_token_required", "Card payments require card_token.");
            }

            var outcome = store.Create(reference, amount, method, body.CardToken, idempotencyKey);
            switch (outcome.Result)
            {
                case CreateResult.IdempotencyMismatch:
                    return Error(StatusCodes.Status422UnprocessableEntity, "idempotency_mismatch", "The Idempotency-Key was used with different parameters.");
                case CreateResult.Replayed:
                    return Results.Ok(outcome.Payment);
            }

            if (outcome.Payment.Status == GatewayStatus.Pending)
            {
                webhooks.SchedulePixConfirmation(outcome.Payment);
            }
            else if (options.Value.SendWebhooksForCardPayments)
            {
                webhooks.PaymentFinished(outcome.Payment);
            }

            return Results.Created($"/v1/payments/{outcome.Payment.Id}", outcome.Payment);
        });

        payments.MapGet("/", (Guid? reference, PaymentStore store) =>
            reference is { } value && store.FindByReference(value) is { } payment
                ? Results.Ok(payment)
                : Error(StatusCodes.Status404NotFound, "payment_not_found", "No payment for this reference."));

        payments.MapPost("/{paymentId}/refunds", (string paymentId, HttpRequest request, PaymentStore store, WebhookDispatcher webhooks) =>
        {
            var idempotencyKey = request.Headers[IdempotencyKeyHeader].ToString();
            if (string.IsNullOrWhiteSpace(idempotencyKey))
            {
                return Error(StatusCodes.Status400BadRequest, "idempotency_key_required", "The Idempotency-Key header is required.");
            }

            var outcome = store.Refund(paymentId, idempotencyKey);
            switch (outcome.Result)
            {
                case RefundResult.NotFound:
                    return Error(StatusCodes.Status404NotFound, "payment_not_found", "Payment not found.");
                case RefundResult.NotRefundable:
                    return Error(StatusCodes.Status409Conflict, "not_refundable", "Only approved payments can be refunded.");
                case RefundResult.Refunded:
                    webhooks.PaymentFinished(outcome.Payment!);
                    break;
            }

            return Results.Ok(outcome.Payment);
        });

        var admin = routes.MapGroup("/admin/simulation").AddEndpointFilter(RequireApiKeyAsync);
        admin.MapGet("/", (SimulationState simulation) => Results.Ok(simulation.Current));
        admin.MapPut("/", (SimulationBody body, SimulationState simulation) =>
            body.Mode is { } mode
                ? Results.Ok(simulation.Update(mode, body.LatencyMilliseconds ?? 0))
                : Error(StatusCodes.Status400BadRequest, "invalid_request", "mode is required: normal, unavailable, slow or drop_webhooks."));

        routes.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
        return routes;
    }

    private static async ValueTask<object?> RequireApiKeyAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var expected = context.HttpContext.RequestServices.GetRequiredService<IOptions<GatewayOptions>>().Value.ApiKey;
        var provided = context.HttpContext.Request.Headers[ApiKeyHeader].ToString();
        if (string.IsNullOrEmpty(expected) || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(provided)))
        {
            return Error(StatusCodes.Status401Unauthorized, "invalid_api_key", "A valid X-Api-Key header is required.");
        }

        return await next(context);
    }

    private static async ValueTask<object?> SimulateAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var state = context.HttpContext.RequestServices.GetRequiredService<SimulationState>().Current;
        switch (state.Mode)
        {
            case SimulationMode.Unavailable:
                return Error(StatusCodes.Status503ServiceUnavailable, "service_unavailable", "The provider is temporarily unavailable.");
            case SimulationMode.Slow when state.LatencyMilliseconds > 0:
                await Task.Delay(state.LatencyMilliseconds, context.HttpContext.RequestAborted);
                break;
        }

        return await next(context);
    }

    private static IResult Error(int status, string code, string message) =>
        Results.Json(new GatewayErrorBody(code, message), GatewayJson.Options, statusCode: status);
}
