# 7. Delivery and cancelling paid orders

Date: 2026-12-28
Status: accepted

## Context

An order ended at `Shipped`, so nobody could tell which ones had arrived. And when the shop couldn't fulfil an order that was already paid (a broken jar, a wrong count), there was no way out: the order stayed in "to ship" and the refund lived in somebody's memory.

## Decision

- **`Shipped` → `Delivered`**, recorded by the admin. Many deliveries go with a local driver, so there is no carrier to ask.
- **Only a paid order that hasn't been shipped can be cancelled by the shop.** After that it's a return, which starts with the customer and needs the goods back.
- Cancelling does three things in **one `SaveChanges`**: the order becomes `Cancelled`, its payment moves from `Applied` to `RefundPending` with the reason `CancelledByShop`, and the units go back to the shelf. There is no moment when the order is cancelled and the money is forgotten.
- **Putting the units back is a choice.** If the reason is that the item is broken or missing, returning it would sell it again to the next customer.
- **The reason is required and the customer reads it.** They paid; "cancelled" alone isn't an answer.
- Shipping and cancelling at the same time both change the order's `rowversion`, so only one happens. A test runs them against each other.

## Alternatives

- Letting the customer cancel a paid order: reasonable while nothing has been packed, but the shop can't mark an order as "packing" yet, so the customer could cancel a box that is already closed.
- Refunding automatically when cancelling: it moves real money and needs its own retries and reconciliation (ADR 0006).

## Consequences

- Returns after shipping are still handled outside the system.
- Cancelling is all or nothing: one missing line cancels the whole order.
