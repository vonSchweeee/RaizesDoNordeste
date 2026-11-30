using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using RaizesDoNordeste.Api.ErrorHandling;
using RaizesDoNordeste.Api.Security;
using RaizesDoNordeste.Application.Payments;
using RaizesDoNordeste.Domain.Payments;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Api.Endpoints;

public static class PaymentEndpoints
{
    public const string SignatureHeader = "X-Webhook-Signature";

    public static IEndpointRouteBuilder MapPaymentEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/orders/{orderId:guid}/payments").WithTags("Payments");

        group.MapPost("/", async Task<Results<Created<PaymentResponse>, Accepted<PaymentResponse>, Ok<PaymentResponse>>> (
                Guid orderId,
                RequestPaymentRequest request,
                [FromHeader(Name = IdempotencyHeaders.Key)] string? idempotencyKey,
                PaymentService service,
                HttpResponse response,
                CancellationToken cancellationToken) =>
            {
                var result = await service.RequestAsync(orderId, request, idempotencyKey, cancellationToken);
                var location = $"/api/v1/orders/{orderId}/payments";
                if (result.Replayed)
                {
                    IdempotencyHeaders.MarkReplayed(response);
                    return TypedResults.Ok(result.Payment);
                }

                return result.Payment.Status == PaymentStatus.Approved
                    ? TypedResults.Created(location, result.Payment)
                    : TypedResults.Accepted(location, result.Payment);
            })
            .Validate<RequestPaymentRequest>()
            .RequireRoles(UserRole.Customer, UserRole.Kiosk, UserRole.Attendant, UserRole.Manager)
            .WithName("RequestPayment")
            .WithSummary("Pay an order through the external payment provider")
            .WithDescription("201 when the card payment is approved, 202 when the provider answers asynchronously (PIX) and a webhook will confirm it, 402 when declined, 502 when the provider rejects the request (the attempt is declined; use a new key), 503 when the provider is unavailable. The Idempotency-Key header is required; a failed attempt can be retried with the same key.")
            .ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        group.MapGet("/", async (Guid orderId, PaymentService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ListAsync(orderId, cancellationToken)))
            .RequireAuthenticatedUser()
            .WithName("ListOrderPayments")
            .WithSummary("List the payment attempts of an order")
            .ProducesProblem(StatusCodes.Status404NotFound);

        routes.MapPost("/webhooks/payments", async (HttpRequest request, PaymentService service, CancellationToken cancellationToken) =>
            {
                using var reader = new StreamReader(request.Body, Encoding.UTF8);
                var body = await reader.ReadToEndAsync(cancellationToken);
                var signature = request.Headers[SignatureHeader].ToString();
                return TypedResults.Ok(await service.HandleWebhookAsync(signature, body, cancellationToken));
            })
            .AllowAnonymous()
            .DisableRateLimiting()
            .WithTags("Payments")
            .WithName("ReceivePaymentWebhook")
            .WithSummary("Receive payment events from the provider")
            .WithDescription("Authenticated by the HMAC-SHA256 signature header X-Webhook-Signature: t=<unix seconds>,v1=<hex HMAC of \"t.body\">. Events are deduplicated by event_id.")
            .Accepts<PaymentWebhookPayload>("application/json")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return routes;
    }
}
