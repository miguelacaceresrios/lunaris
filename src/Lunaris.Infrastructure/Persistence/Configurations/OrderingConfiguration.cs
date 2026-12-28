using Lunaris.Domain.Accounts;
using Lunaris.Domain.Catalog;
using Lunaris.Domain.Inventory;
using Lunaris.Domain.Ordering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lunaris.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(o => o.CheckoutKey).HasMaxLength(64).IsUnicode(false);
        builder.Property(o => o.RequestFingerprint).HasMaxLength(32).IsFixedLength();
        builder.Property(o => o.TrackingCode).HasMaxLength(80);
        builder.Property(o => o.CancellationReason).HasMaxLength(200);
        builder.Property(o => o.Subtotal).HasColumnName("SubtotalCents");
        builder.Property(o => o.Discount).HasColumnName("DiscountCents");
        builder.Property(o => o.Total).HasColumnName("TotalCents");
        builder.Property(o => o.RowVersion).IsRowVersion();

        builder.ComplexProperty(o => o.ShippingAddress, a =>
        {
            a.Property(x => x.RecipientName).HasMaxLength(120);
            a.Property(x => x.Phone).HasMaxLength(20).IsUnicode(false);
            a.Property(x => x.AddressLine).HasMaxLength(200);
            a.Property(x => x.City).HasMaxLength(80);
            a.Property(x => x.Department).HasMaxLength(80);
        });

        builder.HasIndex(o => new { o.CustomerId, o.CheckoutKey }).IsUnique();
        builder.HasIndex(o => o.ReservationId).IsUnique();

        builder.HasOne<User>().WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Reservation>().WithMany().HasForeignKey(o => o.ReservationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(o => o.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.ToTable(t => t.HasCheckConstraint("CK_Orders_Totals", "[TotalCents] >= 0 AND [TotalCents] + [DiscountCents] = [SubtotalCents]"));
    }
}

internal sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder)
    {
        builder.HasKey(l => new { l.OrderId, l.VariantId });
        builder.Property(l => l.Sku).HasMaxLength(64).IsUnicode(false);
        builder.Property(l => l.Name).HasMaxLength(400);
        builder.Property(l => l.UnitPrice).HasColumnName("UnitPriceCents");
        builder.Property(l => l.LineTotal).HasColumnName("LineTotalCents");
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(l => l.VariantId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("CK_OrderLines_Quantity", "[Quantity] > 0"));
    }
}
