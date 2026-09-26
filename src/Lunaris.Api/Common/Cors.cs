using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;

namespace Lunaris.Api.Common;

internal static class Cors
{
    // Only the configured frontend origins; credentials are needed for the refresh cookie.
    public static IServiceCollection AddLunarisCors(this IServiceCollection services)
    {
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IConfiguration>((o, config) =>
        {
            var origins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
            o.AddDefaultPolicy(p => p
                .WithOrigins(origins)
                .WithMethods("GET", "POST", "PUT", "DELETE")
                .WithHeaders("Content-Type", "Authorization", "Idempotency-Key", "If-None-Match")
                .WithExposedHeaders("ETag", "Retry-After")
                .AllowCredentials());
        });

        return services;
    }
}
