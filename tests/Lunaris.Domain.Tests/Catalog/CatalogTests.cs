using Lunaris.Domain.Catalog;

namespace Lunaris.Domain.Tests.Catalog;

public sealed class CatalogTests
{
    [Fact]
    public void Money_cannot_be_negative() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Money(-1));

    [Fact]
    public void Sku_is_unique_within_a_product_ignoring_case()
    {
        var product = new Product(Guid.NewGuid(), "Camiseta", "camiseta", "");
        product.AddVariant("CAM-M", "M", Money.FromPesos(45_000));

        Assert.Throws<DomainException>(() => product.AddVariant("cam-m", "M", Money.FromPesos(45_000)));
    }
}
