using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Lunaris.Api.Common;
using Lunaris.Api.Features.Cart;
using Lunaris.Api.Features.Orders;
using CartEntity = Lunaris.Domain.Carts.Cart;

namespace Lunaris.Api.Features.Checkout;

public sealed record CheckoutLineRequest(Guid VariantId, [Range(1, CartEntity.MaxQuantityPerLine)] int Quantity);

public sealed record ShippingAddressRequest(
    [Required, MaxLength(120)] string RecipientName,
    [Required, RegularExpression(@"^\+?[0-9 ]{7,20}$")] string Phone,
    [Required, MaxLength(200)] string AddressLine,
    [Required, MaxLength(80)] string City,
    [Required, MaxLength(80)] string Department);

public sealed record CheckoutRequest(
    [Required, MinLength(1), MaxLength(CartEntity.MaxLines)] IReadOnlyList<CheckoutLineRequest> Lines,
    [Range(0, long.MaxValue)] long ExpectedTotalCents,
    [Required] ShippingAddressRequest ShippingAddress);

internal static partial class CheckoutEndpoints
{
    public static void MapCheckoutEndpoints(this IEndpointRouteBuilder api) =>
        api.MapPost("/checkout", PlaceOrderAsync)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimiting.Checkout);

    private static async Task<IResult> PlaceOrderAsync(
        CheckoutRequest request, CheckoutService checkout, HttpContext http, CancellationToken ct)
    {
        var key = http.Request.Headers["Idempotency-Key"].ToString();
        if (!IdempotencyKeyFormat().IsMatch(key))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Header Idempotency-Key is required (8-64 characters: letters, digits, '-' or '_').");
        }

        var result = await checkout.PlaceOrderAsync(http.User.GetUserId(), key, request, ct);
        return result switch
        {
            CheckoutResult.Placed placed => Results.Created($"/api/orders/{placed.Order.Id}", OrderEndpoints.ToResponse(placed.Order)),
            CheckoutResult.Replayed replayed => Results.Ok(OrderEndpoints.ToResponse(replayed.Order)),
            CheckoutResult.KeyReused => Results.Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "This Idempotency-Key was already used for a different checkout."),
            CheckoutResult.Rejected rejected => Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The cart changed. Review it before paying.",
                extensions: new Dictionary<string, object?>
                {
                    ["reason"] = rejected.Reason,
                    ["cart"] = CartEndpoints.ToResponse(rejected.Cart),
                }),
            _ => throw new InvalidOperationException($"Unhandled checkout result {result}."),
        };
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{8,64}$")]
    private static partial Regex IdempotencyKeyFormat();
}
