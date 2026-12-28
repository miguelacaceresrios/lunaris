namespace Lunaris.Domain.Accounts;

public enum UserRole
{
    Customer,
    Admin,
}

public sealed class User
{
    private User() { }

    public User(string email, UserRole role, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        Id = Guid.CreateVersion7();
        Email = NormalizeEmail(email);
        Role = role;
        CreatedAt = now;
    }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = null!;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public void ChangeRole(UserRole role) => Role = role;

    public void SetPasswordHash(string hash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hash);
        PasswordHash = hash;
    }
}

// One per login (device). The refresh token rotates on every use; only its hash is stored.
public sealed class UserSession
{
    private UserSession() { }

    // The id is chosen by the caller because it is embedded in the refresh token.
    public UserSession(Guid id, Guid userId, byte[] refreshTokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        Id = id;
        UserId = userId;
        RefreshTokenHash = refreshTokenHash;
        CreatedAt = now;
        ExpiresAt = now + lifetime;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public byte[] RefreshTokenHash { get; private set; } = [];
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    public void Rotate(byte[] newRefreshTokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        if (!IsActive(now))
        {
            throw new DomainException("Cannot refresh an inactive session.");
        }

        RefreshTokenHash = newRefreshTokenHash;
        ExpiresAt = now + lifetime;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}
