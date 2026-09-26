using System.Security.Claims;
using System.Security.Cryptography;
using Lunaris.Domain.Accounts;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Lunaris.Api.Features.Auth;

internal sealed class TokenService(IOptions<AuthOptions> options, TimeProvider clock)
{
    private readonly AuthOptions _options = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    public TimeSpan RefreshTokenLifetime => _options.RefreshTokenLifetime;

    public (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(User user, Guid sessionId)
    {
        var now = clock.GetUtcNow();
        var expiresAt = now + _options.AccessTokenLifetime;

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", user.Id.ToString()),
                new Claim("sid", sessionId.ToString()),
                new Claim("role", user.Role.ToString()),
            ]),
            SigningCredentials = new SigningCredentials(_options.GetSigningKey(), SecurityAlgorithms.HmacSha256),
        });

        return (token, expiresAt);
    }

    // Format: "{sessionId}.{secret}". The session id lets us find the row; only SHA-256(secret) is stored.
    public static (string Token, byte[] Hash) CreateRefreshToken(Guid sessionId)
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        return ($"{sessionId:N}.{Base64UrlEncoder.Encode(secret)}", SHA256.HashData(secret));
    }

    public static bool TryReadRefreshToken(string? token, out Guid sessionId, out byte[] hash)
    {
        sessionId = Guid.Empty;
        hash = [];

        var parts = token?.Split('.');
        if (parts is not [var id, var secret] || !Guid.TryParseExact(id, "N", out sessionId))
        {
            return false;
        }

        try
        {
            hash = SHA256.HashData(Base64UrlEncoder.DecodeBytes(secret));
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
