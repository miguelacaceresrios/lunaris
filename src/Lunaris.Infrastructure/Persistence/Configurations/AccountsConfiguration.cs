using Lunaris.Domain.Accounts;
using Lunaris.Domain.Carts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lunaris.Infrastructure.Persistence.Configurations;

internal sealed class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.HasKey(c => c.CustomerId);
        builder.HasOne<User>().WithOne().HasForeignKey<Cart>(c => c.CustomerId).OnDelete(DeleteBehavior.Cascade);

        // Always read and written as a whole, so a JSON column beats a child table.
        builder.OwnsMany(c => c.Lines, l => l.ToJson());
        builder.Navigation(c => c.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Email).HasMaxLength(256);
        builder.Property(u => u.PasswordHash).HasMaxLength(256).IsUnicode(false);
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.HasIndex(u => u.Email).IsUnique();
    }
}

internal sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.RefreshTokenHash).HasMaxLength(32).IsFixedLength();
        builder.Property(s => s.RowVersion).IsRowVersion();
        builder.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
