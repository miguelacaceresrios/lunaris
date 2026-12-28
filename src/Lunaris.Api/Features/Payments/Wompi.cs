using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Lunaris.Domain.Ordering;

namespace Lunaris.Api.Features.Payments;

internal sealed class WompiOptions
{
    public Uri CheckoutUrl { get; set; } = new("https://checkout.wompi.co/p/");

    // Where the customer comes back to after paying.
    public Uri? StorefrontUrl { get; set; }

    public string PublicKey { get; set; } = string.Empty;

    // Both secrets come from user-secrets / environment, never appsettings.
    public string IntegritySecret { get; set; } = string.Empty;

    public string EventsSecret { get; set; } = string.Empty;

    public bool IsConfigured =>
        StorefrontUrl is not null && PublicKey.Length > 0 && IntegritySecret.Length > 0 && EventsSecret.Length > 0;
}

internal sealed record WompiTransaction(string Id, string Status, long AmountCents, string Currency, string Reference);

internal static class Wompi
{
    public const string Currency = "COP";

    // Without these three inside the signature, whoever sends the event could choose them.
    private static readonly string[] MustBeSigned = ["transaction.id", "transaction.status", "transaction.amount_in_cents"];

    // Wompi wants a new reference per attempt, so a declined card can be retried.
    public static string NewReference(Guid orderId) => $"{orderId:N}-{RandomNumberGenerator.GetHexString(8, lowercase: true)}";

    public static bool TryReadReference(string reference, out Guid orderId)
    {
        orderId = Guid.Empty;
        return reference.Split('-') is [var id, _] && Guid.TryParseExact(id, "N", out orderId);
    }

    // The link stops working when the reservation expires.
    public static string CheckoutLink(WompiOptions options, Order order, string reference, DateTimeOffset expiresAt)
    {
        var amount = order.Total.Cents.ToString(CultureInfo.InvariantCulture);
        var expiration = expiresAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        var query = new Dictionary<string, string?>
        {
            ["public-key"] = options.PublicKey,
            ["currency"] = Currency,
            ["amount-in-cents"] = amount,
            ["reference"] = reference,
            ["signature:integrity"] = Sha256(reference + amount + Currency + expiration + options.IntegritySecret),
            ["expiration-time"] = expiration,
            ["redirect-url"] = new Uri(options.StorefrontUrl!, $"/?order={order.Id}").AbsoluteUri,
        };
        return options.CheckoutUrl.AbsoluteUri + QueryString.Create(query);
    }

    // Checksum = SHA-256(values of signature.properties + timestamp + secret).
    public static bool IsAuthentic(JsonElement root, string eventsSecret)
    {
        try
        {
            var signature = root.GetProperty("signature");
            var properties = signature.GetProperty("properties").EnumerateArray().Select(p => p.GetString() ?? "").ToList();
            if (!Array.TrueForAll(MustBeSigned, properties.Contains))
            {
                return false;
            }

            var signed = new StringBuilder();
            foreach (var path in properties)
            {
                var value = path.Split('.').Aggregate(root.GetProperty("data"), (element, name) => element.GetProperty(name));
                signed.Append(value.ToString());
            }

            signed.Append(root.GetProperty("timestamp").GetRawText()).Append(eventsSecret);
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(Sha256(signed.ToString())),
                Convert.FromHexString(signature.GetProperty("checksum").GetString() ?? ""));
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return false; // Not the shape of a Wompi event.
        }
    }

    public static WompiTransaction ReadTransaction(JsonElement root)
    {
        var t = root.GetProperty("data").GetProperty("transaction");
        return new WompiTransaction(
            t.GetProperty("id").GetString()!,
            t.GetProperty("status").GetString()!,
            t.GetProperty("amount_in_cents").GetInt64(),
            t.GetProperty("currency").GetString()!,
            t.GetProperty("reference").GetString()!);
    }

    public static string Sha256(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
