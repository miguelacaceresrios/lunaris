# 1. Inventory concurrency

Date: 2026-09-26
Status: accepted

## Context

Several customers can try to buy the last unit at the same time, and a payment can take minutes to confirm (longer on a bad connection). Stock has to be held while the customer pays and go back to the shelf if the payment never arrives. Overselling is not acceptable.

## Decision

- Stock lives in its own table (`StockItems`, one row per variant) with `OnHand` and `Reserved`. Available = OnHand - Reserved. Keeping it off `ProductVariants` means editing a price doesn't conflict with checkouts.
- Starting a checkout creates a `Reservation` (all lines or nothing) that expires after 15 minutes by default. States: Active → Committed / Released / Expired.
- Optimistic concurrency with `rowversion` on `StockItems` and `Reservations`. Each operation reads, applies the domain rules and saves in one `SaveChanges`. On `DbUpdateConcurrencyException` the whole operation is retried with fresh data (max 10 attempts, small random delay).
- A background service expires due reservations in batches, one transaction per reservation.
- If a payment is confirmed after the reservation expired, we try to take the stock again. If it was sold in the meantime the result is `StockUnavailable` and the payments phase handles the refund.
- CHECK constraints (`OnHand >= 0`, `0 <= Reserved <= OnHand`) so the database rejects an oversold state even if some code path skips the domain.

## Alternatives

- Pessimistic locking (`UPDLOCK`): works, but holds locks while reading and doesn't play well with EF's retrying execution strategy. With the low contention of a small shop, optimistic is enough.
- Conditional update (`UPDATE ... SET Reserved = Reserved + @q WHERE OnHand - Reserved >= @q`): faster for a single hot item, but splits the rules between SQL and C# and gets awkward with multi-line reservations. Good fallback if one product ever causes too many retries.
- Decrement stock only when the payment is approved: no expiry needed, but two people can pay for the same unit and one of them gets refunded.
- SQL Agent job / Azure Function for expiry: extra infrastructure for no real gain right now. With several API instances the hosted service is still correct (rowversion prevents double releases), it just does duplicate work.

## Consequences

- Under heavy contention on one SKU retries go up; if they run out the API returns 409 and the client retries.
- Reservation/stock rules are plain C# tested with property-based tests; the real concurrency is tested against SQL Server in Testcontainers (50 buyers, 1 unit, exactly one wins).
- Abandoned checkouts keep stock unavailable until the TTL passes. The TTL is configurable.
