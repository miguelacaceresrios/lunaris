using Lunaris.Domain.Accounts;
using Lunaris.Domain.Ordering;
using Lunaris.Domain.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lunaris.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.ProviderTransactionId).HasMaxLength(64).IsUnicode(false);
        builder.Property(p => p.Amount).HasColumnName("AmountCents");
        // Concurrency token: two admins can't both record the same refund.
        builder.Property(p => p.Outcome).HasConversion<string>().HasMaxLength(20).IsUnicode(false).IsConcurrencyToken();
        builder.Property(p => p.RefundReason).HasConversion<string>().HasMaxLength(20).IsUnicode(false);

        builder.HasIndex(p => p.ProviderTransactionId).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(p => p.RefundedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Order>().WithMany().HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
