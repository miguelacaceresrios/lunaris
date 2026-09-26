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

    // Photos live in the web app (/img) and are credited on its "Créditos" page.
    private static void SeedDemoCatalog(LunarisDbContext db)
    {
        var hats = new Category("Sombreros", "sombreros");
        var bags = new Category("Mochilas", "mochilas");
        var hammocks = new Category("Hamacas", "hamacas");
        var textiles = new Category("Textiles", "textiles");
        var coffee = new Category("Café", "cafe");
        db.Categories.AddRange(hats, bags, hammocks, textiles, coffee);

        var vueltiao = NewProduct(db, hats, "Sombrero vueltiao", "sombrero-vueltiao", "sombrero-vueltiao",
            "Tejido en caña flecha por artesanos zenúes de Córdoba y Sucre. Entre más vueltas, más fino el trenzado.");
        AddVariant(db, vueltiao, "SOM-VUE-15", "15 vueltas", 120_000, stock: 6).SetDiscount(10);
        AddVariant(db, vueltiao, "SOM-VUE-19", "19 vueltas", 180_000, stock: 4);
        AddVariant(db, vueltiao, "SOM-VUE-21", "21 vueltas", 260_000, stock: 0);

        var fine = NewProduct(db, hats, "Sombrero vueltiao fino", "sombrero-vueltiao-fino", "sombrero-vueltiao-2",
            "Pieza de 23 vueltas, trenzado apretado y flexible. Se puede doblar sin que pierda la forma.");
        AddVariant(db, fine, "SOM-FIN-23", "23 vueltas", 390_000, stock: 2);

        var palm = NewProduct(db, hats, "Sombrero de palma tejido", "sombrero-palma", "mochila-wayuu",
            "Ala ancha y liviano, para el sol de la costa o del potrero.");
        AddVariant(db, palm, "SOM-PAL-01", "Talla única", 85_000, stock: 10).SetDiscount(15);

        var arhuaca = NewProduct(db, bags, "Mochila arhuaca", "mochila-arhuaca", "mochila-arhuaca",
            "Tejida en lana de oveja con los colores naturales de la Sierra Nevada. Cada diseño cuenta algo.");
        AddVariant(db, arhuaca, "MOC-ARH-P", "Pequeña", 180_000, stock: 4);
        AddVariant(db, arhuaca, "MOC-ARH-M", "Mediana", 250_000, stock: 2);

        var chinchorro = NewProduct(db, hammocks, "Chinchorro wayuu", "chinchorro-wayuu", "chinchorro-wayuu",
            "Tejido a mano en La Guajira, con flecos y cabuyeras reforzadas. Para colgar y no querer levantarse.");
        AddVariant(db, chinchorro, "HAM-CHI-01", "Doble", 480_000, stock: 3);

        var hammock = NewProduct(db, hammocks, "Hamaca de algodón con flecos", "hamaca-algodon", "hamaca-algodon",
            "Algodón grueso y fresco, lavable. La de todos los corredores de finca.");
        AddVariant(db, hammock, "HAM-ALG-S", "Sencilla", 180_000, stock: 6);
        AddVariant(db, hammock, "HAM-ALG-D", "Doble", 240_000, stock: 4).SetDiscount(10);

        var mola = NewProduct(db, textiles, "Mola guna", "mola-guna", "mola-guna",
            "Capas de tela cosidas y recortadas a mano. Para enmarcar, cojín o frente de blusa.");
        AddVariant(db, mola, "TEX-MOL-01", "40 × 30 cm", 95_000, stock: 7);

        var shawl = NewProduct(db, textiles, "Chal bordado a mano", "chal-bordado", "chal-bordado",
            "Lana liviana con flores bordadas. Abriga en tierra fría sin pesar.");
        AddVariant(db, shawl, "TEX-CHA-01", "Talla única", 130_000, stock: 5);

        var sierra = NewProduct(db, coffee, "Café de la Sierra Nevada", "cafe-sierra-nevada", "cafe-sierra",
            "Café de altura, secado al sol. Notas a panela y cacao. Bolsa de 500 g.");
        AddVariant(db, sierra, "CAF-SIE-G", "En grano", 42_000, stock: 40);
        AddVariant(db, sierra, "CAF-SIE-M", "Molido", 42_000, stock: 30);

        var narino = NewProduct(db, coffee, "Café de Nariño, microlote", "cafe-narino", "cafe-cerezas",
            "Lote pequeño de una sola finca. Acidez brillante y dulce. Bolsa de 250 g. Queda muy poco.");
        AddVariant(db, narino, "CAF-NAR-01", "En grano", 28_000, stock: 1);
    }

    private static Product NewProduct(LunarisDbContext db, Category category, string name, string slug, string image, string description)
    {
        var product = new Product(category.Id, name, slug, description);
        product.SetImage($"/img/{image}.webp");
        db.Products.Add(product);
        return product;
    }

    private static ProductVariant AddVariant(LunarisDbContext db, Product product, string sku, string name, long pesos, int stock)
    {
        var variant = product.AddVariant(sku, name, Money.FromPesos(pesos));
        db.StockItems.Add(new StockItem(variant.Id, stock));
        return variant;
    }
}
