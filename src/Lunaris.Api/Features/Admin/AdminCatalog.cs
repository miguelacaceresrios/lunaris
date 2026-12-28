using System.ComponentModel.DataAnnotations;
using Lunaris.Domain;
using Lunaris.Domain.Catalog;
using Lunaris.Domain.Inventory;
using Lunaris.Infrastructure.Inventory;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Api.Features.Admin;

public sealed record AdminCategoryResponse(Guid Id, string Name, string Slug);

public sealed record AdminVariantResponse(
    Guid Id, string Sku, string Name, long PriceCents, int DiscountPercent, bool IsActive, int OnHand, int Reserved);

public sealed record AdminProductResponse(
    Guid Id, Guid CategoryId, string Name, string Slug, string Description, string? ImageUrl, bool IsActive,
    IReadOnlyList<AdminVariantResponse> Variants);

public sealed record AdminCatalogResponse(IReadOnlyList<AdminCategoryResponse> Categories, IReadOnlyList<AdminProductResponse> Products);

public sealed record SaveCategoryRequest([Required, MaxLength(100)] string Name);

// An image is a path of the shop itself or an https address.
public sealed record SaveProductRequest(
    Guid CategoryId,
    [Required, MaxLength(200)] string Name,
    [MaxLength(4000)] string? Description,
    [MaxLength(500), RegularExpression(@"(/(?!/)|https://)\S+")] string? ImageUrl,
    bool IsActive = true);

public sealed record NewVariantRequest(
    [Required, MaxLength(64), RegularExpression("[A-Za-z0-9._-]+")] string Sku,
    [Required, MaxLength(200)] string Name,
    [Range(100, 100_000_000_000)] long PriceCents,
    [Range(0, 100)] int DiscountPercent,
    [Range(0, 1_000_000)] int Stock);

public sealed record SaveVariantRequest(
    [Required, MaxLength(200)] string Name,
    [Range(100, 100_000_000_000)] long PriceCents,
    [Range(0, 100)] int DiscountPercent,
    bool IsActive);

public sealed record AdjustStockRequest([Range(-1_000_000, 1_000_000)] int Delta);

internal static class AdminCatalog
{
    public static void MapAdminCatalog(this IEndpointRouteBuilder admin)
    {
        admin.MapGet("/catalog", GetAsync);
        admin.MapPost("/categories", CreateCategoryAsync);
        admin.MapPost("/products", CreateProductAsync);
        admin.MapPut("/products/{id:guid}", EditProductAsync);
        admin.MapPost("/products/{id:guid}/variants", AddVariantAsync);
        admin.MapPut("/variants/{id:guid}", EditVariantAsync);
        admin.MapPost("/variants/{id:guid}/stock", AdjustStockAsync);
    }

    private static async Task<IResult> GetAsync(LunarisDbContext db, CancellationToken ct)
    {
        var categories = await db.Categories.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new AdminCategoryResponse(c.Id, c.Name, c.Slug)).ToListAsync(ct);
        return Results.Ok(new AdminCatalogResponse(categories, await LoadProductsAsync(db, db.Products, ct)));
    }

    private static async Task<IResult> CreateCategoryAsync(SaveCategoryRequest request, LunarisDbContext db, CancellationToken ct)
    {
        var slug = Slug.From(request.Name);
        if (slug.Length == 0)
        {
            return InvalidName();
        }

        var category = new Category(request.Name, slug);
        db.Categories.Add(category);
        return await TrySaveAsync(db, ct)
            ? Results.Created("/api/admin/catalog", new AdminCategoryResponse(category.Id, category.Name, category.Slug))
            : AdminEndpoints.Conflict("There is already a category with that name.");
    }

    private static async Task<IResult> CreateProductAsync(SaveProductRequest request, LunarisDbContext db, CancellationToken ct)
    {
        var slug = Slug.From(request.Name);
        if (slug.Length == 0)
        {
            return InvalidName();
        }

        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId, ct))
        {
            return UnknownCategory();
        }

        var product = new Product(request.CategoryId, request.Name, slug, request.Description ?? string.Empty);
        Apply(product, request);
        db.Products.Add(product);
        return await TrySaveAsync(db, ct)
            ? Results.Created("/api/admin/catalog", await LoadProductAsync(db, product.Id, ct))
            : AdminEndpoints.Conflict("There is already a product with that name.");
    }

    private static async Task<IResult> EditProductAsync(Guid id, SaveProductRequest request, LunarisDbContext db, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
        {
            return Results.NotFound();
        }

        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId, ct))
        {
            return UnknownCategory();
        }

        product.Edit(request.CategoryId, request.Name, request.Description ?? string.Empty);
        Apply(product, request);
        await db.SaveChangesAsync(ct);
        return Results.Ok(await LoadProductAsync(db, id, ct));
    }

    private static async Task<IResult> AddVariantAsync(Guid id, NewVariantRequest request, LunarisDbContext db, CancellationToken ct)
    {
        var product = await db.Products.Include(p => p.Variants).SingleOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
        {
            return Results.NotFound();
        }

        // SKUs are unique in the whole shop, not only in this product.
        var sku = request.Sku.ToUpperInvariant();
        if (await db.ProductVariants.AnyAsync(v => v.Sku == sku, ct))
        {
            return SkuTaken();
        }

        var variant = product.AddVariant(sku, request.Name, new Money(request.PriceCents));
        variant.SetDiscount(request.DiscountPercent);
        db.StockItems.Add(new StockItem(variant.Id, request.Stock));
        return await TrySaveAsync(db, ct)
            ? Results.Created("/api/admin/catalog", await LoadProductAsync(db, id, ct))
            : SkuTaken();
    }

    private static async Task<IResult> EditVariantAsync(Guid id, SaveVariantRequest request, LunarisDbContext db, CancellationToken ct)
    {
        var variant = await db.ProductVariants.SingleOrDefaultAsync(v => v.Id == id, ct);
        if (variant is null)
        {
            return Results.NotFound();
        }

        variant.Rename(request.Name);
        variant.ChangePrice(new Money(request.PriceCents));
        variant.SetDiscount(request.DiscountPercent);
        if (request.IsActive)
        {
            variant.Activate();
        }
        else
        {
            variant.Deactivate();
        }

        await db.SaveChangesAsync(ct);
        return Results.Ok(await LoadProductAsync(db, variant.ProductId, ct));
    }

    // A difference, not a new total: a sale between reading the page and saving it isn't overwritten.
    private static async Task<IResult> AdjustStockAsync(
        Guid id, AdjustStockRequest request, LunarisDbContext db, InventoryService inventory, CancellationToken ct)
    {
        var productId = await db.ProductVariants.Where(v => v.Id == id).Select(v => (Guid?)v.ProductId).SingleOrDefaultAsync(ct);
        if (productId is null)
        {
            return Results.NotFound();
        }

        return await inventory.AdjustOnHandAsync(id, request.Delta, ct)
            ? Results.Ok(await LoadProductAsync(db, productId.Value, ct))
            : AdminEndpoints.Conflict("Those units are reserved by orders waiting for payment.");
    }

    private static void Apply(Product product, SaveProductRequest request)
    {
        product.SetImage(request.ImageUrl);
        if (request.IsActive)
        {
            product.Activate();
        }
        else
        {
            product.Deactivate();
        }
    }

    private static async Task<bool> TrySaveAsync(LunarisDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return false;
        }
    }

    private static async Task<AdminProductResponse> LoadProductAsync(LunarisDbContext db, Guid id, CancellationToken ct) =>
        (await LoadProductsAsync(db, db.Products.Where(p => p.Id == id), ct)).Single();

    private static async Task<List<AdminProductResponse>> LoadProductsAsync(LunarisDbContext db, IQueryable<Product> query, CancellationToken ct)
    {
        var products = await query.AsNoTracking().Include(p => p.Variants).OrderBy(p => p.Name).ToListAsync(ct);
        var ids = products.SelectMany(p => p.Variants).Select(v => v.Id).ToList();
        var stock = await db.StockItems.AsNoTracking().Where(s => ids.Contains(s.VariantId)).ToDictionaryAsync(s => s.VariantId, ct);

        return products.ConvertAll(p => new AdminProductResponse(
            p.Id, p.CategoryId, p.Name, p.Slug, p.Description, p.ImageUrl, p.IsActive,
            p.Variants.OrderBy(v => v.Price.Cents).ThenBy(v => v.Name, StringComparer.Ordinal)
                .Select(v => new AdminVariantResponse(
                    v.Id, v.Sku, v.Name, v.Price.Cents, v.DiscountPercent, v.IsActive, stock[v.Id].OnHand, stock[v.Id].Reserved))
                .ToList()));
    }

    private static IResult InvalidName() =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The name needs at least one letter or digit.");

    private static IResult UnknownCategory() =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "That category doesn't exist.");

    private static IResult SkuTaken() => AdminEndpoints.Conflict("That SKU is already in use.");
}
