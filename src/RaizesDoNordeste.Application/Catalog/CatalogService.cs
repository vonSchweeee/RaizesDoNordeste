using Microsoft.EntityFrameworkCore;
using RaizesDoNordeste.Application.Abstractions;
using RaizesDoNordeste.Application.Auditing;
using RaizesDoNordeste.Application.Common;
using RaizesDoNordeste.Application.Menu;
using RaizesDoNordeste.Application.Units;
using RaizesDoNordeste.Domain.Auditing;
using RaizesDoNordeste.Domain.Catalog;
using RaizesDoNordeste.Domain.Common;
using RaizesDoNordeste.Domain.Inventory;

namespace RaizesDoNordeste.Application.Catalog;

public sealed class CatalogService(
    IAppDbContext db,
    ICurrentUser currentUser,
    AuditTrail auditTrail,
    MenuCache menuCache,
    TimeProvider timeProvider)
{
    public async Task<PagedResponse<ProductResponse>> ListProductsAsync(ProductQuery query, CancellationToken cancellationToken)
    {
        var products = db.Products.AsNoTracking();
        if (query.IncludeInactive != true)
        {
            products = products.Where(product => product.IsActive);
        }

        if (query.Category.HasValue)
        {
            products = products.Where(product => product.Category == query.Category);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            products = products.Where(product => product.Name.ToLower().Contains(term) || product.Sku.ToLower().Contains(term));
        }

        var page = await products.OrderBy(product => product.Name).ToPagedResponseAsync(query.Paging, cancellationToken);
        return new PagedResponse<ProductResponse>(page.Items.Select(ToResponse).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<ProductResponse> GetProductAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == productId, cancellationToken)
            ?? throw ProductNotFound();
        return ToResponse(product);
    }

    public async Task<ProductResponse> CreateProductAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        var sku = request.Sku.Trim().ToUpperInvariant();
        if (await db.Products.AnyAsync(product => product.Sku == sku, cancellationToken))
        {
            throw SkuTaken(sku);
        }

        var product = new Product(
            sku,
            request.Name.Trim(),
            request.Description?.Trim() ?? string.Empty,
            request.Category!.Value,
            request.BasePrice!.Value,
            request.RequiresFullKitchen!.Value,
            request.SeasonStartMonth,
            request.SeasonEndMonth,
            timeProvider.GetUtcNow());
        db.Products.Add(product);
        auditTrail.Record(AuditAction.ProductCreated, nameof(Product), product.Id.ToString(), details: new { product.Sku, product.Name, product.BasePrice });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (db.IsUniqueViolation(exception))
        {
            throw SkuTaken(sku);
        }

        return ToResponse(product);
    }

    public async Task<ProductResponse> UpdateProductAsync(Guid productId, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        var product = await db.Products.FirstOrDefaultAsync(candidate => candidate.Id == productId, cancellationToken)
            ?? throw ProductNotFound();
        var previousPrice = product.BasePrice;
        product.Update(
            request.Name.Trim(),
            request.Description?.Trim() ?? string.Empty,
            request.Category!.Value,
            request.BasePrice!.Value,
            request.RequiresFullKitchen!.Value,
            request.SeasonStartMonth,
            request.SeasonEndMonth,
            request.IsActive!.Value,
            timeProvider.GetUtcNow());

        auditTrail.Record(
            AuditAction.ProductUpdated,
            nameof(Product),
            product.Id.ToString(),
            details: new { product.Name, product.Category, product.RequiresFullKitchen, product.SeasonStartMonth, product.SeasonEndMonth, product.IsActive });

        if (previousPrice != product.BasePrice)
        {
            var clearedOverrides = new List<Guid>();
            var offerings = await db.UnitProducts
                .Where(offering => offering.ProductId == productId && offering.PriceOverride != null)
                .ToListAsync(cancellationToken);
            foreach (var offering in offerings.Where(offering => !FranchisePricing.IsWithinBand(product.BasePrice, offering.PriceOverride!.Value)))
            {
                offering.Configure(product, null, offering.RegionalNotes, offering.IsAvailable);
                clearedOverrides.Add(offering.UnitId);
            }

            auditTrail.Record(
                AuditAction.PriceChanged,
                nameof(Product),
                product.Id.ToString(),
                details: new { previousPrice, newPrice = product.BasePrice, clearedOverridesForUnits = clearedOverrides });
        }

        await db.SaveChangesAsync(cancellationToken);
        await menuCache.InvalidateAllAsync(cancellationToken);
        return ToResponse(product);
    }

    public async Task<OfferingResponse> UpsertOfferingAsync(
        Guid unitId,
        Guid productId,
        UpsertOfferingRequest request,
        CancellationToken cancellationToken)
    {
        var unit = await db.Units.FirstOrDefaultAsync(candidate => candidate.Id == unitId, cancellationToken)
            ?? throw UnitService.UnitNotFound();
        var product = await db.Products.FirstOrDefaultAsync(candidate => candidate.Id == productId, cancellationToken)
            ?? throw ProductNotFound();
        var now = timeProvider.GetUtcNow();

        var offering = await db.UnitProducts.FirstOrDefaultAsync(
            candidate => candidate.UnitId == unitId && candidate.ProductId == productId,
            cancellationToken);
        var previousOverride = offering?.PriceOverride;
        var isNew = offering is null;
        if (offering is null)
        {
            offering = new UnitProduct(unitId, productId);
            db.UnitProducts.Add(offering);
        }

        offering.Configure(product, request.PriceOverride, request.RegionalNotes, request.IsAvailable ?? true);

        var inventory = await db.InventoryItems.FirstOrDefaultAsync(
            item => item.UnitId == unitId && item.ProductId == productId,
            cancellationToken);
        if (inventory is null)
        {
            inventory = new InventoryItem(unitId, productId, 0, request.MinimumStock ?? 0, now);
            db.InventoryItems.Add(inventory);
        }
        else if (request.MinimumStock.HasValue)
        {
            inventory.SetMinimumQuantity(request.MinimumStock.Value, now);
        }

        auditTrail.Record(
            AuditAction.OfferingChanged,
            nameof(UnitProduct),
            $"{unitId}:{productId}",
            unitId,
            details: new { isNew, offering.PriceOverride, offering.RegionalNotes, offering.IsAvailable, minimumStock = inventory.MinimumQuantity });

        if (previousOverride != offering.PriceOverride)
        {
            auditTrail.Record(
                AuditAction.PriceChanged,
                nameof(UnitProduct),
                $"{unitId}:{productId}",
                unitId,
                details: new { previousOverride, newOverride = offering.PriceOverride, product.BasePrice });
        }

        await db.SaveChangesAsync(cancellationToken);
        await menuCache.InvalidateUnitAsync(unitId, cancellationToken);
        return ToResponse(unit, product, offering, inventory, now);
    }

    public async Task<OfferingResponse> SetAvailabilityAsync(
        Guid unitId,
        Guid productId,
        SetOfferingAvailabilityRequest request,
        CancellationToken cancellationToken)
    {
        currentUser.EnsureUnitAccess(unitId);
        var unit = await db.Units.FirstOrDefaultAsync(candidate => candidate.Id == unitId, cancellationToken)
            ?? throw UnitService.UnitNotFound();
        var offering = await db.UnitProducts
            .Include(candidate => candidate.Product)
            .FirstOrDefaultAsync(candidate => candidate.UnitId == unitId && candidate.ProductId == productId, cancellationToken)
            ?? throw OfferingNotFound();
        var inventory = await db.InventoryItems.AsNoTracking().FirstOrDefaultAsync(
            item => item.UnitId == unitId && item.ProductId == productId,
            cancellationToken);

        var previous = offering.IsAvailable;
        offering.SetAvailability(request.IsAvailable!.Value);
        auditTrail.Record(
            AuditAction.OfferingAvailabilityChanged,
            nameof(UnitProduct),
            $"{unitId}:{productId}",
            unitId,
            details: new { previous, current = offering.IsAvailable });
        await db.SaveChangesAsync(cancellationToken);
        await menuCache.InvalidateUnitAsync(unitId, cancellationToken);
        return ToResponse(unit, offering.Product, offering, inventory, timeProvider.GetUtcNow());
    }

    public async Task<IReadOnlyList<OfferingResponse>> ListOfferingsAsync(Guid unitId, CancellationToken cancellationToken)
    {
        currentUser.EnsureUnitAccess(unitId);
        var unit = await db.Units.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == unitId, cancellationToken)
            ?? throw UnitService.UnitNotFound();
        var offerings = await db.UnitProducts
            .AsNoTracking()
            .Include(offering => offering.Product)
            .Where(offering => offering.UnitId == unitId)
            .ToListAsync(cancellationToken);
        var inventory = await db.InventoryItems
            .AsNoTracking()
            .Where(item => item.UnitId == unitId)
            .ToDictionaryAsync(item => item.ProductId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        return offerings
            .OrderBy(offering => offering.Product.Name)
            .Select(offering => ToResponse(unit, offering.Product, offering, inventory.GetValueOrDefault(offering.ProductId), now))
            .ToList();
    }

    public static DomainException ProductNotFound() => DomainException.NotFound(ErrorCodes.ProductNotFound, "Product not found.");

    private static DomainException OfferingNotFound() =>
        DomainException.NotFound(ErrorCodes.OfferingNotFound, "This product is not offered by the unit.");

    private static DomainException SkuTaken(string sku) =>
        DomainException.Conflict(ErrorCodes.SkuAlreadyExists, $"A product with SKU '{sku}' already exists.");

    private static ProductResponse ToResponse(Product product) => new(
        product.Id,
        product.Sku,
        product.Name,
        product.Description,
        product.Category,
        product.BasePrice,
        Money.Round(product.BasePrice * (1 - FranchisePricing.MaximumDeviation)),
        Money.Round(product.BasePrice * (1 + FranchisePricing.MaximumDeviation)),
        product.RequiresFullKitchen,
        product.SeasonStartMonth,
        product.SeasonEndMonth,
        product.IsActive,
        product.UpdatedAt);

    private static OfferingResponse ToResponse(
        Domain.Units.Unit unit,
        Product product,
        UnitProduct offering,
        InventoryItem? inventory,
        DateTimeOffset now) => new(
        offering.UnitId,
        product.Id,
        product.Sku,
        product.Name,
        product.Category,
        product.BasePrice,
        offering.PriceOverride,
        offering.EffectivePrice(product),
        offering.RegionalNotes,
        offering.IsAvailable,
        offering.IsOnMenu(unit, product, unit.ToLocalTime(now).Month),
        inventory?.Quantity ?? 0,
        inventory?.MinimumQuantity ?? 0);
}
