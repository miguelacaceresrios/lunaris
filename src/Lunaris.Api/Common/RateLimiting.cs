using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Lunaris.Api.Common;

internal sealed class RateLimitOptions
{
    public int LoginPerMinute { get; set; } = 5;
    public int RegisterPerMinute { get; set; } = 3;
    public int CheckoutPerMinute { get; set; } = 10;
}

internal static class RateLimiting
{
    public const string Login = "login";
    public const string Register = "register";
    public const string Checkout = "checkout";

    public static IServiceCollection AddLunarisRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitOptions>().BindConfiguration("RateLimits");

        return services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };

            o.AddPolicy(Login, ctx => PerMinute(ClientIp(ctx), Limits(ctx).LoginPerMinute));
            o.AddPolicy(Register, ctx => PerMinute(ClientIp(ctx), Limits(ctx).RegisterPerMinute));
            o.AddPolicy(Checkout, ctx => PerMinute(
                ctx.User.FindFirstValue("sub") ?? ClientIp(ctx),
                Limits(ctx).CheckoutPerMinute));
        });
    }

    private static RateLimitOptions Limits(HttpContext ctx) =>
        ctx.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

    // Behind a proxy this relies on UseForwardedHeaders, which only trusts known proxies.
    private static string ClientIp(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static RateLimitPartition<string> PerMinute(string key, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
}
