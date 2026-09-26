using Lunaris.Domain.Catalog;
using Lunaris.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lunaris.Infrastructure.Persistence.Configurations;

internal sealed class StockItemConfiguration : IEntityTypeConfiguration<StockItem>
{
    public void Configure(EntityTypeBuilder<StockItem> builder)
    {
        builder.HasKey(s => s.VariantId);
        builder.Ignore(s => s.Available);
        builder.Property(s => s.RowVersion).IsRowVersion();

        builder.HasOne<ProductVariant>().WithOne().HasForeignKey<StockItem>(s => s.VariantId).OnDelete(DeleteBehavior.Cascade);

        // Last line of defense: even a buggy code path cannot persist oversold stock.
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_StockItems_OnHand", "[OnHand] >= 0");
            t.HasCheckConstraint("CK_StockItems_Reserved", "[Reserved] >= 0 AND [Reserved] <= [OnHand]");
        });
    }
}

internal sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
        builder.Property(r => r.RowVersion).IsRowVersion();

        // Supports the expiry sweep: only active rows are scanned.
        builder.HasIndex(r => r.ExpiresAt).HasFilter("[Status] = 'Active'");

        builder.HasMany(r => r.Lines).WithOne().HasForeignKey(l => l.ReservationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ReservationLineConfiguration : IEntityTypeConfiguration<ReservationLine>
{
    public void Configure(EntityTypeBuilder<ReservationLine> builder)
    {
        builder.HasKey(l => new { l.ReservationId, l.VariantId });
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(l => l.VariantId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("CK_ReservationLines_Quantity", "[Quantity] > 0"));
    }
}
