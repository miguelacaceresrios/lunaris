# 2. Server-side pricing and idempotent checkout

Date: 2026-09-26
Status: accepted

## Context

The PWA lets customers build a cart offline, sometimes for days. By the time they reconnect, prices or stock may have changed. On a flaky connection the checkout request can also time out after the server already created the order, and the app will send it again.

## Decision

- The client never sends prices. `CartPricer` is the only code that calculates line prices, discounts and totals, always from the database. The client can send `knownUnitPriceCents` per line, which is only compared to flag a `PriceChanged` issue.
- `POST /api/cart/quote` (anonymous) and `PUT /api/cart` return the priced cart plus a list of issues (`PriceChanged`, `OutOfStock`, `InsufficientStock`, `Unavailable`), so the app can show what changed before the customer pays.
- Checkout requires `expectedTotalCents`: the total the customer confirmed. If the server total differs, the response is `409 total_changed` with the new cart and nothing is reserved.
- Checkout requires an `Idempotency-Key` header. `(CustomerId, CheckoutKey)` is unique in `Orders`. A retry with the same key and the same request returns the existing order (`200`). The same key with a different request is rejected (`422`), which is detected by storing a SHA-256 fingerprint of the request.
- The reservation and the order are saved in the same transaction (`InventoryService.ReserveAsync` accepts a callback that adds the order). If two identical requests arrive at the same time, the unique index rejects the second one and its reservation is rolled back with it.
- The server cart is last-write-wins: the app sends the whole cart when it reconnects. Merging line by line across devices wasn't worth the complexity for this shop.
- Discounts are a percentage per variant, rounded down to the cent. `Total + Discount = Subtotal` is also a CHECK constraint on `Orders`.

## Alternatives

- Trusting the client total and validating it afterwards: one missed check and someone pays 1 peso.
- Idempotency keys in a separate table with the stored response (Stripe style): more general, but the order itself already is the stored result, so a unique index on it is enough.
- Server-generated checkout ids (create a draft first, then confirm): an extra round trip on slow connections.

## Consequences

- Any price change between the quote and the checkout makes the customer confirm again. That is intended.
- The catalog endpoint returns the whole active catalog in one response (compressed, with ETag and 304 support) so the app can cache it for offline use. That's fine for a small catalog; if it grows to thousands of products it will need paging or deltas.
