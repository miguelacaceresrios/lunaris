using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Lunaris.Infrastructure.Persistence;

// Only used by dotnet-ef to generate migrations.
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<LunarisDbContext>
{
    public LunarisDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<LunarisDbContext>()
            .UseSqlServer("Server=localhost;Database=Lunaris;Integrated Security=true;TrustServerCertificate=true")
            .Options);
}
