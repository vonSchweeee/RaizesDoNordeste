using RaizesDoNordeste.Api.ErrorHandling;
using RaizesDoNordeste.Api.Hosting;
using RaizesDoNordeste.Api.Security;
using RaizesDoNordeste.Application.Catalog;
using RaizesDoNordeste.Domain.Catalog;
using RaizesDoNordeste.Domain.Users;

namespace RaizesDoNordeste.Api.Endpoints;

public static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder routes)
    {
        var products = routes.MapGroup("/products").WithTags("Catalog");

        products.MapGet("/", async (string? category, string? search, bool? includeInactive, int? page, int? pageSize, CatalogService service, CancellationToken cancellationToken) =>
            {
                var query = new ProductQuery(QueryValues.ParseEnum<ProductCategory>(category, "category"), search, includeInactive, page, pageSize);
                return TypedResults.Ok(await service.ListProductsAsync(query, cancellationToken));
            })
            .RequireRoles(UserRole.Admin, UserRole.Manager)
            .WithName("ListProducts")
            .WithSummary("List the franchise catalog")
            .WithDescription("Paged list of products with the franchise price band that unit overrides must respect.");

        products.MapGet("/{productId:guid}", async (Guid productId, CatalogService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetProductAsync(productId, cancellationToken)))
            .RequireRoles(UserRole.Admin, UserRole.Manager)
            .WithName("GetProduct")
            .WithSummary("Get a product")
            .ProducesProblem(StatusCodes.Status404NotFound);

        products.MapPost("/", async (CreateProductRequest request, CatalogService service, CancellationToken cancellationToken) =>
            {
                var product = await service.CreateProductAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/products/{product.Id}", product);
            })
            .Validate<CreateProductRequest>()
            .RequireRoles(UserRole.Admin)
            .WithName("CreateProduct")
            .WithSummary("Create a product")
            .ProducesProblem(StatusCodes.Status409Conflict);

        products.MapPut("/{productId:guid}", async (Guid productId, UpdateProductRequest request, CatalogService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.UpdateProductAsync(productId, request, cancellationToken)))
            .Validate<UpdateProductRequest>()
            .RequireRoles(UserRole.Admin)
            .WithName("UpdateProduct")
            .WithSummary("Update a product")
            .WithDescription("Base price changes are audited. Unit price overrides outside the new franchise band are cleared and audited.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        var offerings = routes.MapGroup("/units/{unitId:guid}/offerings").WithTags("Catalog");

        offerings.MapGet("/", async (Guid unitId, CatalogService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.ListOfferingsAsync(unitId, cancellationToken)))
            .RequireRoles(UserRole.Admin, UserRole.Manager)
            .WithName("ListUnitOfferings")
            .WithSummary("List every offering of a unit, including unavailable ones")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        offerings.MapPut("/{productId:guid}", async (Guid unitId, Guid productId, UpsertOfferingRequest request, CatalogService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.UpsertOfferingAsync(unitId, productId, request, cancellationToken)))
            .Validate<UpsertOfferingRequest>()
            .RequireRoles(UserRole.Admin)
            .WithName("UpsertUnitOffering")
            .WithSummary("Offer a product in a unit")
            .WithDescription("Sets the unit price override (within the franchise band), regional notes, availability and minimum stock. Creates the inventory item when missing.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        offerings.MapPatch("/{productId:guid}/availability", async (Guid unitId, Guid productId, SetOfferingAvailabilityRequest request, CatalogService service, CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.SetAvailabilityAsync(unitId, productId, request, cancellationToken)))
            .Validate<SetOfferingAvailabilityRequest>()
            .RequireRoles(UserRole.Admin, UserRole.Manager)
            .WithName("SetOfferingAvailability")
            .WithSummary("Enable or disable a product in a unit")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return routes;
    }
}
