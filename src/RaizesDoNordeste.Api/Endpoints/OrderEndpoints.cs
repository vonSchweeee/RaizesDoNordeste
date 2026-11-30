using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using RaizesDoNordeste.Api.ErrorHandling;
using RaizesDoNordeste.Api.Hosting;
using RaizesDoNordeste.Api.Security;
using RaizesDoNordeste.Application.Orders;
using RaizesDoNordeste.Domain.Orders;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Api.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/orders").WithTags("Orders");

        group.MapPost("/", async Task<Results<Created<OrderResponse>, Ok<OrderResponse>>> (
                CreateOrderRequest request,
                [FromHeader(Name = IdempotencyHeaders.Key)] string? idempotencyKey,
                OrderService service,
                HttpResponse response,
                CancellationToken cancellationToken) =>
            {
                var result = await service.CreateAsync(request, idempotencyKey, cancellationToken);
                if (result.Replayed)
                {
                    IdempotencyHeaders.MarkReplayed(response);
                    return TypedResults.Ok(result.Order);
                }

                return TypedResults.Created($"/api/v1/orders/{result.Order.Id}", result.Order);
            })
            .Validate<CreateOrderRequest>()
            .RequireRoles(UserRole.Customer, UserRole.Kiosk, UserRole.Attendant, UserRole.Manager)
            .WithName("CreateOrder")
            .WithSummary("Create an order")
            .WithDescription("The channel field (APP, KIOSK, COUNTER, PICKUP, WEB) is mandatory. The Idempotency-Key header is required: repeating the request returns the original order with Idempotent-Replayed: true. Stock is reserved atomically; loyalty and campaign discounts need the customer's consent.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/", async (Guid? unitId, string? status, string? channel, DateTimeOffset? from, DateTimeOffset? to, int? page, int? pageSize, OrderService service, CancellationToken cancellationToken) =>
            {
                var query = new OrderQuery(
                    unitId,
                    QueryValues.ParseEnum<OrderStatus>(status, "status"),
                    QueryValues.ParseEnum<OrderChannel>(channel, "channel"),
                    from,
                    to,
                    page,
                    pageSize);
                return TypedResults.Ok(await service.ListAsync(query, cancellationToken));
            })
            .RequireAuthenticatedUser()
            .WithName("ListOrders")
            .WithSummary("List orders visible to the caller")
            .WithDescription("Customers see their own orders, kiosks the orders they created, unit staff the orders of their unit and administrators every order.")
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/{orderId:guid}", async (Guid orderId, OrderService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAsync(orderId, cancellationToken)))
            .RequireAuthenticatedUser()
            .WithName("GetOrder")
            .WithSummary("Get an order with items, payments and status history")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPatch("/{orderId:guid}/status", async (Guid orderId, ChangeOrderStatusRequest request, OrderService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ChangeStatusAsync(orderId, request, cancellationToken)))
            .Validate<ChangeOrderStatusRequest>()
            .RequireRoles(UserRole.Kitchen, UserRole.Attendant, UserRole.Manager, UserRole.Admin)
            .WithName("ChangeOrderStatus")
            .WithSummary("Move an order through the kitchen and delivery flow")
            .WithDescription("Allowed transitions: PAID -> IN_PREPARATION -> READY -> DELIVERED. Delivering requires the pickup code shown to the customer.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{orderId:guid}/cancel", async (Guid orderId, CancelOrderRequest request, OrderService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.CancelAsync(orderId, request, cancellationToken)))
            .Validate<CancelOrderRequest>()
            .RequireRoles(UserRole.Customer, UserRole.Attendant, UserRole.Manager, UserRole.Admin)
            .WithName("CancelOrder")
            .WithSummary("Cancel an order")
            .WithDescription("Releases the reserved stock, returns redeemed points, reverses earned points and refunds approved payments. The cancellation is audited.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{orderId:guid}/discounts", async (Guid orderId, ManualDiscountRequest request, OrderService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ApplyManualDiscountAsync(orderId, request, cancellationToken)))
            .Validate<ManualDiscountRequest>()
            .RequireRoles(UserRole.Manager, UserRole.Admin)
            .WithName("ApplyManualDiscount")
            .WithSummary("Apply a manual discount with a reason")
            .WithDescription("Only while the order awaits payment. The total discount can never exceed 50% of the subtotal. The discount is audited.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        routes.MapGet("/units/{unitId:guid}/kitchen-queue", async (Guid unitId, OrderService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetKitchenQueueAsync(unitId, cancellationToken)))
            .RequireRoles(UserRole.Kitchen, UserRole.Manager, UserRole.Admin)
            .WithTags("Orders")
            .WithName("GetKitchenQueue")
            .WithSummary("Paid and in-preparation orders of a unit, oldest payment first")
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return routes;
    }
}
