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
        var pottery = new Category("Cerámica", "ceramica");
        var plants = new Category("Plantas", "plantas");
        var textiles = new Category("Textiles", "textiles");
        var bath = new Category("Baño", "bano");
        db.Categories.AddRange(pottery, plants, textiles, bath);

        var jug = NewProduct(db, pottery, "Jarra de cerámica", "jarra-ceramica", "jarra-ceramica",
            "Torneada a mano y esmaltada en blanco mate. Sirve para el agua de la mesa o para un ramo corto.");
        AddVariant(db, jug, "CER-JAR-1", "1 litro", 95_000, stock: 8);
        AddVariant(db, jug, "CER-JAR-2", "1,5 litros", 125_000, stock: 5);

        var bowls = NewProduct(db, pottery, "Bowls de cerámica", "bowls-ceramica", "bowls-ceramica",
            "Apilables, de borde grueso. Van del horno a la mesa sin cambiar de plato.");
        AddVariant(db, bowls, "CER-BOW-2", "Set de 2", 78_000, stock: 12);
        AddVariant(db, bowls, "CER-BOW-4", "Set de 4", 140_000, stock: 6).SetDiscount(10);

        var planter = NewProduct(db, pottery, "Maceta de gres", "maceta-gres", "maceta-gres",
            "Gres sin esmaltar, con agujero y plato. El barro respira, así que la tierra no se encharca.");
        AddVariant(db, planter, "CER-MAC-M", "Mediana", 68_000, stock: 9);
        AddVariant(db, planter, "CER-MAC-G", "Grande", 92_000, stock: 2);

        var potSet = NewProduct(db, plants, "Set de macetas pequeñas", "macetas-set", "macetas-set",
            "Tres materas de escritorio para suculentas o esquejes. Quedan bien juntas o repartidas por la casa.");
        AddVariant(db, potSet, "PLA-SET-3", "Set de 3", 54_000, stock: 15);

        var vase = NewProduct(db, plants, "Jarrón de vidrio", "jarron-vidrio", "jarron-vidrio",
            "Vidrio soplado de boca angosta. Aguanta un ramo grande o una sola rama sin verse vacío.");
        AddVariant(db, vase, "PLA-JAR-P", "Pequeño", 42_000, stock: 11);
        AddVariant(db, vase, "PLA-JAR-A", "Alto", 58_000, stock: 7);

        var dried = NewProduct(db, plants, "Ramo de flores secas", "flores-secas", "flores-secas",
            "Secadas al aire y armadas a mano. Duran años y no hay que acordarse de regarlas.");
        AddVariant(db, dried, "PLA-RAM-1", "Ramo", 48_000, stock: 3);

        var cushion = NewProduct(db, textiles, "Cojín de lino", "cojin-lino", "cojin-lino",
            "Lino lavado a la piedra, con relleno de pluma. Llega suave desde el primer día.");
        AddVariant(db, cushion, "TEX-COJ-45", "45 × 45 cm", 72_000, stock: 10);
        AddVariant(db, cushion, "TEX-COJ-50", "50 × 50 cm", 85_000, stock: 6).SetDiscount(15);

        var sheets = NewProduct(db, textiles, "Juego de sábanas de lino", "sabanas-lino", "sabanas-lino",
            "Sábana de abajo, sobresábana y dos fundas. Fresco en tierra caliente y abrigado en la fría.");
        AddVariant(db, sheets, "TEX-SAB-D", "Doble", 320_000, stock: 4);
        AddVariant(db, sheets, "TEX-SAB-Q", "Queen", 380_000, stock: 3);
        AddVariant(db, sheets, "TEX-SAB-K", "King", 420_000, stock: 0);

        var oliveSoap = NewProduct(db, bath, "Jabón de aceite de oliva", "jabon-oliva", "jabon-oliva",
            "Curado seis semanas. Espuma suave, sin perfume, para piel sensible.");
        AddVariant(db, oliveSoap, "BAN-OLI-1", "Barra de 120 g", 18_000, stock: 30);

        var oatSoap = NewProduct(db, bath, "Jabón de avena y miel", "jabon-avena", "jabon-avena",
            "Avena molida para exfoliar sin raspar, y miel para que no reseque.");
        AddVariant(db, oatSoap, "BAN-AVE-1", "Barra de 120 g", 18_000, stock: 24);
        AddVariant(db, oatSoap, "BAN-AVE-3", "Pack de 3", 48_000, stock: 9).SetDiscount(12);

        var charcoalSoap = NewProduct(db, bath, "Jabón de carbón activado", "jabon-carbon", "jabon-carbon",
            "Carbón vegetal y arcilla. El de la ducha después de un día largo.");
        AddVariant(db, charcoalSoap, "BAN-CAR-1", "Barra de 120 g", 19_000, stock: 2);

        var salts = NewProduct(db, bath, "Sales de baño", "sales-bano", "sales-bano",
            "Sal marina con lavanda y romero. Un puñado alcanza para toda la tina.");
        AddVariant(db, salts, "BAN-SAL-1", "Frasco de 400 g", 36_000, stock: 14);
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
