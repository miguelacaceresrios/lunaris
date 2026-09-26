using System.Security.Claims;

namespace Lunaris.Api.Common;

internal static class UserExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue("sub") ?? throw new InvalidOperationException("Missing sub claim."));
}
