using Lunaris.Api.Features.Auth;

namespace Lunaris.Api.Features.Admin;

internal static class AdminEndpoints
{
    public static void MapAdminEndpoints(this IEndpointRouteBuilder api)
    {
        var admin = api.MapGroup("/admin").RequireAuthorization(AuthSetup.AdminPolicy);
        admin.MapAdminOrders();
        admin.MapAdminCatalog();
    }

    public static IResult Conflict(string title) => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: title);
}
