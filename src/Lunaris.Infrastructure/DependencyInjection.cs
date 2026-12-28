using Lunaris.Infrastructure.Inventory;
using Lunaris.Infrastructure.Payments;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Lunaris.Infrastructure;

public static class DependencyInjection
{
    // The connection string is resolved when the first DbContext is created, so hosts and tests
    // can provide it through configuration that is only complete after the container is built.
    public static IServiceCollection AddLunarisInfrastructure(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionString)
    {
        ArgumentNullException.ThrowIfNull(connectionString);

        services.AddDbContextFactory<LunarisDbContext>((sp, o) =>
            o.UseSqlServer(connectionString(sp), sql => sql.EnableRetryOnFailure()));

        services.AddOptions<InventoryOptions>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<InventoryService>();
        services.AddSingleton<PaymentService>();
        services.AddHostedService<ReservationExpiryWorker>();

        return services;
    }
}
