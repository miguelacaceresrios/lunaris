using Lunaris.Api.Common;
using Lunaris.Domain.Pricing;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Api.Features.Catalog;

public sealed record CatalogResponse(IReadOnlyList<CategoryResponse> Categories, IReadOnlyList<ProductResponse> Products);

public sealed record CategoryResponse(Guid Id, string Name, string Slug);

public sealed record ProductResponse(
    Guid Id, Guid CategoryId, string Name, string Slug, string Description, string? ImageUrl,
    IReadOnlyList<VariantResponse> Variants);

public sealed record VariantResponse(
    Guid Id, string Sku, string Name, long PriceCents, long UnitPriceCents, int DiscountPercent, bool InStock, bool LowStock);

internal static class CatalogEndpoints
{
    private const int LowStockThreshold = 3;

    public static void MapCatalogEndpoints(this IEndpointRouteBuilder api) =>
        api.MapGet("/catalog", GetCatalogAsync);

    // The whole active catalog in one response: the PWA caches it for offline browsing, and a
    // small shop's catalog fits comfortably in one compressed payload. Stock is only exposed as
    // two flags (in stock, only a few left) so the ETag doesn't change on every sale.
    private static async Task<IResult> GetCatalogAsync(LunarisDbContext db, HttpContext http, CancellationToken ct)
    {
        var categories = await db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryResponse(c.Id, c.Name, c.Slug))
            .ToListAsync(ct);

        var products = await db.Products.AsNoTracking()
            .Where(p => p.IsActive && p.Variants.Any(v => v.IsActive))
            .OrderBy(p => p.Name)
            .Select(p => new
            {
                p.Id, p.CategoryId, p.Name, p.Slug, p.Description, p.ImageUrl,
                Variants = p.Variants
                    .Where(v => v.IsActive)
                    .OrderBy(v => v.Price).ThenBy(v => v.Name)
                    .Select(v => new
                    {
                        v.Id, v.Sku, v.Name, v.Price, v.DiscountPercent,
                        Available = db.StockItems.Where(s => s.VariantId == v.Id).Select(s => s.OnHand - s.Reserved).FirstOrDefault(),
                    })
                    .ToList(),
            })
            .ToListAsync(ct);

        var response = new CatalogResponse(
            categories,
            products.ConvertAll(p => new ProductResponse(
                p.Id, p.CategoryId, p.Name, p.Slug, p.Description, p.ImageUrl,
                p.Variants.ConvertAll(v => new VariantResponse(
                    v.Id, v.Sku, v.Name, v.Price.Cents,
                    PriceCalculator.ApplyDiscount(v.Price, v.DiscountPercent).Cents,
                    v.DiscountPercent, InStock: v.Available > 0, LowStock: v.Available is > 0 and <= LowStockThreshold)))));

        return ETagResult.Json(http, response, maxAge: TimeSpan.FromMinutes(1));
    }
}
