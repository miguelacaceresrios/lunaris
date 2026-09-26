using Lunaris.Domain;
using Lunaris.Domain.Catalog;
using Lunaris.Domain.Inventory;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Api.Common;

internal static class DatabaseSetup
{
    // Both flags are meant for local development; production applies migrations from the pipeline.
    public static async Task PrepareDatabaseAsync(this WebApplication app)
    {
        var migrate = app.Configuration.GetValue<bool>("Database:MigrateOnStartup");
        var seed = app.Configuration.GetValue<bool>("Database:SeedDemoData");
        if (!migrate && !seed)
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LunarisDbContext>();

        if (migrate)
        {
            await db.Database.MigrateAsync();
        }

        if (seed && !await db.Products.AnyAsync())
        {
            SeedDemoCatalog(db);
            await db.SaveChangesAsync();
        }
    }

    private static void SeedDemoCatalog(LunarisDbContext db)
    {
        var clothes = new Category("Ropa", "ropa");
        var crafts = new Category("Artesanías", "artesanias");
        db.Categories.AddRange(clothes, crafts);

        var shirt = new Product(clothes.Id, "Camiseta de algodón", "camiseta-algodon", "Camiseta básica 100% algodón.");
        AddVariant(db, shirt, "CAM-ALG-S", "Talla S", 45_000, stock: 12);
        AddVariant(db, shirt, "CAM-ALG-M", "Talla M", 45_000, stock: 8);
        AddVariant(db, shirt, "CAM-ALG-L", "Talla L", 45_000, stock: 1);

        var hat = new Product(crafts.Id, "Sombrero vueltiao", "sombrero-vueltiao", "Tejido a mano en caña flecha.");
        AddVariant(db, hat, "SOM-VUE-15", "15 vueltas", 120_000, stock: 5).SetDiscount(10);
        AddVariant(db, hat, "SOM-VUE-19", "19 vueltas", 180_000, stock: 0);

        var bag = new Product(crafts.Id, "Mochila wayuu", "mochila-wayuu", "Mochila tejida, diseño único.");
        AddVariant(db, bag, "MOC-WAY-01", "Mediana", 150_000, stock: 3);

        db.Products.AddRange(shirt, hat, bag);
    }

    private static ProductVariant AddVariant(LunarisDbContext db, Product product, string sku, string name, long pesos, int stock)
    {
        var variant = product.AddVariant(sku, name, Money.FromPesos(pesos));
        db.StockItems.Add(new StockItem(variant.Id, stock));
        return variant;
    }
}
