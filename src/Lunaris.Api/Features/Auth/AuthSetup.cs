using System.ComponentModel.DataAnnotations;
using System.Text;
using Lunaris.Domain.Accounts;
using Lunaris.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Lunaris.Api.Features.Auth;

internal sealed class AuthOptions
{
    [Required]
    public string Issuer { get; set; } = "lunaris";

    [Required]
    public string Audience { get; set; } = "lunaris";

    // HMAC-SHA256 key, at least 32 bytes. Comes from user-secrets / environment, never appsettings.
    [Required, MinLength(32)]
    public string SigningKey { get; set; } = string.Empty;

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(10);

    // Sliding: every refresh extends it. Long on purpose for customers who connect rarely.
    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(30);

    public SymmetricSecurityKey GetSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}

internal static class AuthSetup
{
    public const string AdminPolicy = "admin";

    public static IServiceCollection AddLunarisAuth(this IServiceCollection services)
    {
        services.AddOptions<AuthOptions>().BindConfiguration("Auth").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddSingleton<TokenService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthOptions>, TimeProvider>((o, auth, clock) =>
            {
                o.MapInboundClaims = false;
                o.TimeProvider = clock;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = auth.Value.Issuer,
                    ValidAudience = auth.Value.Audience,
                    IssuerSigningKey = auth.Value.GetSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = "sub",
                    RoleClaimType = "role",
                    ClockSkew = TimeSpan.FromSeconds(30),
                };

                // A valid signature is not enough: the session must not have been logged out.
                o.Events = new JwtBearerEvents { OnTokenValidated = EnsureSessionIsActiveAsync };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(AdminPolicy, p => p.RequireAuthenticatedUser().RequireRole(nameof(UserRole.Admin)));
        return services;
    }

    private static async Task EnsureSessionIsActiveAsync(TokenValidatedContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirst("sid")?.Value, out var sessionId))
        {
            context.Fail("Missing session.");
            return;
        }

        var services = context.HttpContext.RequestServices;
        var db = services.GetRequiredService<LunarisDbContext>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();

        var active = await db.UserSessions.AnyAsync(
            s => s.Id == sessionId && s.RevokedAt == null && s.ExpiresAt > now,
            context.HttpContext.RequestAborted);
        if (!active)
        {
            context.Fail("Session is no longer active.");
        }
    }
}
