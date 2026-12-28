using Lunaris.Domain.Accounts;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Api.Features.Admin;

// `dotnet run --project src/Lunaris.Api -- make-admin ana@example.com` (or remove-admin).
// Only someone with access to the server can hand out the role. An "admin emails" setting would be
// unsafe: registration doesn't verify emails, so anyone could claim a listed one first.
internal static class AdminCommand
{
    public static bool Matches(string[] args) => args is ["make-admin" or "remove-admin", ..];

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        if (args is not [var command, var email])
        {
            await Console.Error.WriteLineAsync("Usage: make-admin <email> | remove-admin <email>");
            return 2;
        }

        var role = command == "make-admin" ? UserRole.Admin : UserRole.Customer;
        if (!await SetRoleAsync(services, email, role))
        {
            await Console.Error.WriteLineAsync($"No account with email {email}. Register it in the shop first.");
            return 1;
        }

        Console.WriteLine($"{email} is now {role}. Log in again to use the new role.");
        return 0;
    }

    public static async Task<bool> SetRoleAsync(IServiceProvider services, string email, UserRole role)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LunarisDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();

        var normalized = User.NormalizeEmail(email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == normalized);
        if (user is null)
        {
            return false;
        }

        user.ChangeRole(role);

        // The role travels in the access token, so open sessions would keep the old one.
        foreach (var session in await db.UserSessions.Where(s => s.UserId == user.Id && s.RevokedAt == null).ToListAsync())
        {
            session.Revoke(now);
        }

        await db.SaveChangesAsync();
        return true;
    }
}
