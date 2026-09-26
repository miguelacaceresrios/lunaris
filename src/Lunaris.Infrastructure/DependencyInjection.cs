using Lunaris.Infrastructure.Inventory;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Lunaris.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddLunarisInfrastructure(
        this IServiceCollection services,
        string connectionString,
        Action<InventoryOptions>? configureInventory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContextFactory<LunarisDbContext>(o =>
            o.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

        services.AddOptions<InventoryOptions>().Configure(o => configureInventory?.Invoke(o));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<InventoryService>();
        services.AddHostedService<ReservationExpiryWorker>();

        return services;
    }
}
