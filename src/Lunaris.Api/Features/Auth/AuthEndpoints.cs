using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Lunaris.Api.Common;
using Lunaris.Domain.Accounts;
using Lunaris.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Api.Features.Auth;

public sealed record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(10), MaxLength(128)] string Password);

public sealed record LoginRequest(
    [Required, MaxLength(256)] string Email,
    [Required, MaxLength(128)] string Password);

public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, UserResponse User);

public sealed record UserResponse(Guid Id, string Email, UserRole Role);

internal static class AuthEndpoints
{
    public const string RefreshCookie = "lunaris_refresh";

    // Verified when the email doesn't exist, so a failed login takes the same time either way.
    private static readonly string DummyHash = new PasswordHasher<User>().HashPassword(null!, "not-a-real-password");

    public static void MapAuthEndpoints(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/auth");
        group.MapPost("/register", RegisterAsync).RequireRateLimiting(RateLimiting.Register);
        group.MapPost("/login", LoginAsync).RequireRateLimiting(RateLimiting.Login);
        group.MapPost("/refresh", RefreshAsync);
        group.MapPost("/logout", LogoutAsync).RequireAuthorization();
        group.MapGet("/me", MeAsync).RequireAuthorization();
    }

    private static async Task<IResult> RegisterAsync(
        RegisterRequest request, LunarisDbContext db, IPasswordHasher<User> hasher,
        TokenService tokens, TimeProvider clock, HttpContext http, CancellationToken ct)
    {
        var email = User.NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            return EmailTaken();
        }

        var user = new User(email, UserRole.Customer, clock.GetUtcNow());
        user.SetPasswordHash(hasher.HashPassword(user, request.Password));
        db.Users.Add(user);

        var session = StartSession(user, db, tokens, clock);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return EmailTaken();
        }

        SetRefreshCookie(http, session.RefreshToken, session.RefreshExpiresAt);
        return Results.Created("/api/auth/me", session.Response);
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request, LunarisDbContext db, IPasswordHasher<User> hasher,
        TokenService tokens, TimeProvider clock, HttpContext http, CancellationToken ct)
    {
        var email = User.NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);
        if (user is null)
        {
            hasher.VerifyHashedPassword(null!, DummyHash, request.Password);
            return InvalidCredentials();
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
        {
            return InvalidCredentials();
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.SetPasswordHash(hasher.HashPassword(user, request.Password));
        }

        var session = StartSession(user, db, tokens, clock);
        await db.SaveChangesAsync(ct);

        SetRefreshCookie(http, session.RefreshToken, session.RefreshExpiresAt);
        return Results.Ok(session.Response);
    }

    private static async Task<IResult> RefreshAsync(
        LunarisDbContext db, TokenService tokens, TimeProvider clock, HttpContext http, CancellationToken ct)
    {
        if (!TokenService.TryReadRefreshToken(http.Request.Cookies[RefreshCookie], out var sessionId, out var hash))
        {
            return SessionExpired(http);
        }

        var now = clock.GetUtcNow();
        var session = await db.UserSessions.SingleOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null || !session.IsActive(now))
        {
            return SessionExpired(http);
        }

        if (!CryptographicOperations.FixedTimeEquals(session.RefreshTokenHash, hash))
        {
            // An already rotated token was presented: it may have been stolen, so end the session.
            session.Revoke(now);
            await db.SaveChangesAsync(ct);
            return SessionExpired(http);
        }

        var user = await db.Users.SingleAsync(u => u.Id == session.UserId, ct);
        var (refreshToken, newHash) = TokenService.CreateRefreshToken(session.Id);
        session.Rotate(newHash, now, tokens.RefreshTokenLifetime);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return SessionExpired(http);
        }

        SetRefreshCookie(http, refreshToken, session.ExpiresAt);
        var (accessToken, expiresAt) = tokens.CreateAccessToken(user, session.Id);
        return Results.Ok(new AuthResponse(accessToken, expiresAt, ToResponse(user)));
    }

    private static async Task<IResult> LogoutAsync(LunarisDbContext db, TimeProvider clock, HttpContext http, CancellationToken ct)
    {
        var sessionId = Guid.Parse(http.User.FindFirst("sid")!.Value);
        var session = await db.UserSessions.SingleAsync(s => s.Id == sessionId, ct);
        session.Revoke(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);

        DeleteRefreshCookie(http);
        return Results.NoContent();
    }

    private static async Task<IResult> MeAsync(LunarisDbContext db, HttpContext http, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId, ct);
        return Results.Ok(ToResponse(user));
    }

    // The cookie is written by the caller only after the session is saved.
    private static (AuthResponse Response, string RefreshToken, DateTimeOffset RefreshExpiresAt) StartSession(
        User user, LunarisDbContext db, TokenService tokens, TimeProvider clock)
    {
        var sessionId = Guid.CreateVersion7();
        var (refreshToken, hash) = TokenService.CreateRefreshToken(sessionId);
        var session = new UserSession(sessionId, user.Id, hash, clock.GetUtcNow(), tokens.RefreshTokenLifetime);
        db.UserSessions.Add(session);

        var (accessToken, expiresAt) = tokens.CreateAccessToken(user, sessionId);
        return (new AuthResponse(accessToken, expiresAt, ToResponse(user)), refreshToken, session.ExpiresAt);
    }

    // HttpOnly so a script injected into the frontend can't read it; scoped to the auth endpoints.
    private static void SetRefreshCookie(HttpContext http, string token, DateTimeOffset expiresAt) =>
        http.Response.Cookies.Append(RefreshCookie, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/api/auth",
            Expires = expiresAt,
        });

    private static void DeleteRefreshCookie(HttpContext http) =>
        http.Response.Cookies.Delete(RefreshCookie, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/api/auth",
        });

    private static UserResponse ToResponse(User user) => new(user.Id, user.Email, user.Role);

    private static IResult InvalidCredentials() =>
        Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password.");

    private static IResult EmailTaken() =>
        Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Email is already registered.");

    private static IResult SessionExpired(HttpContext http)
    {
        DeleteRefreshCookie(http);
        return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Session expired. Log in again.");
    }
}
