using Lunaris.Domain.Catalog;
using Lunaris.Domain.Inventory;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Infrastructure.Persistence;

public sealed class LunarisDbContext(DbContextOptions<LunarisDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<StockItem> StockItems => Set<StockItem>();
    public DbSet<Reservation> Reservations => Set<Reservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LunarisDbContext).Assembly);
}
