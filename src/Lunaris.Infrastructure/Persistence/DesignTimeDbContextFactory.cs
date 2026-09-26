using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Lunaris.Infrastructure.Persistence;

/// <summary>Used only by dotnet-ef to build migrations; it never opens a connection.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<LunarisDbContext>
{
    public LunarisDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<LunarisDbContext>()
            .UseSqlServer("Server=localhost;Database=Lunaris;Integrated Security=true;TrustServerCertificate=true")
            .Options);
}
