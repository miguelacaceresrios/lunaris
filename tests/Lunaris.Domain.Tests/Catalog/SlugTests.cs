using Lunaris.Domain.Catalog;

namespace Lunaris.Domain.Tests.Catalog;

public sealed class SlugTests
{
    [Theory]
    [InlineData("Jabón de avena & miel", "jabon-de-avena-miel")]
    [InlineData("  Cojín 45 × 45 cm ", "cojin-45-45-cm")]
    [InlineData("Muñeca", "muneca")]
    [InlineData("¡¿?!", "")]
    public void Names_become_url_friendly(string name, string expected) => Assert.Equal(expected, Slug.From(name));
}
