using System.Globalization;
using System.Net.Http.Json;
using Lunaris.Api.Features.Checkout;
using Lunaris.Api.Features.Orders;
using Lunaris.Api.Features.Payments;
using Lunaris.Domain;
using Lunaris.Domain.Ordering;
using Lunaris.Domain.Payments;
using Lunaris.Infrastructure.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Lunaris.IntegrationTests.Api;

// Places orders through the API and plays the part of the payment provider.
public abstract class OrderTestBase(SqlServerFixture sql) : ApiTestBase(sql)
{
    protected const long Price = 45_000;
    protected static readonly long PriceCents = Money.FromPesos(Price).Cents;

    protected async Task<(HttpClient Client, OrderResponse Order, Guid VariantId)> PlaceOrderAsync(int stock)
    {
        var variant = (await SeedProductAsync((Price, stock)))[0];
        var (client, _) = await NewCustomerAsync();
        var response = await CheckoutAsync(client, variant.Id);
        response.EnsureSuccessStatusCode();
        return (client, (await response.Content.ReadFromJsonAsync<OrderResponse>(Json))!, variant.Id);
    }

    protected static Task<HttpResponseMessage> CheckoutAsync(HttpClient client, Guid variantId)
    {
        var request = new CheckoutRequest(
            [new CheckoutLineRequest(variantId, 1)], PriceCents, new("Ana Pérez", "+57 300 123 4567", "Calle 1 # 2-3", "Sonsón", "Antioquia"));
        var message = new HttpRequestMessage(HttpMethod.Post, "/api/checkout") { Content = JsonContent.Create(request, options: Json) };
        message.Headers.Add("Idempotency-Key", "payment-test");
        return client.SendAsync(message);
    }

    protected static async Task<OrderResponse> GetOrderAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<OrderResponse>($"/api/orders/{id}", Json))!;

    protected async Task<List<Payment>> GetPaymentsAsync(Guid orderId)
    {
        await using var db = await NewDbAsync();
        return await db.Payments.AsNoTracking().Where(p => p.OrderId == orderId).ToListAsync();
    }

    // Moves the deadline to the past and runs the same sweep as the background worker.
    protected async Task ExpireAsync(Guid orderId)
    {
        await using var db = await NewDbAsync();
        var reservationId = await db.Orders.Where(o => o.Id == orderId).Select(o => o.ReservationId).SingleAsync();
        var past = DateTimeOffset.UtcNow.AddMinutes(-1);
        await db.Reservations.Where(r => r.Id == reservationId).ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpiresAt, past));
        await Factory.Services.GetRequiredService<InventoryService>().ExpireDueAsync();
    }

    protected Task<HttpResponseMessage> NotifyAsync(
        Guid orderId, string transactionId, long? amountCents = null, string status = "APPROVED",
        string secret = LunarisApiFactory.EventsSecret, string[]? signedFields = null)
    {
        const long timestamp = 1_767_268_800;
        var amount = amountCents ?? PriceCents;
        signedFields ??= ["transaction.id", "transaction.status", "transaction.amount_in_cents"];
        var values = signedFields.Select(p => p switch
        {
            "transaction.id" => transactionId,
            "transaction.status" => status,
            _ => amount.ToString(CultureInfo.InvariantCulture),
        });

        return NewClient().PostAsJsonAsync("/api/payments/wompi/events", new
        {
            @event = "transaction.updated",
            data = new
            {
                transaction = new
                {
                    id = transactionId,
                    status,
                    amount_in_cents = amount,
                    currency = "COP",
                    reference = Wompi.NewReference(orderId),
                },
            },
            signature = new
            {
                properties = signedFields,
                checksum = Wompi.Sha256(string.Concat(values) + timestamp.ToString(CultureInfo.InvariantCulture) + secret).ToUpperInvariant(),
            },
            timestamp,
        });
    }
}
