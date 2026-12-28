# 5. Payments

Date: 2026-12-28
Status: accepted

## Context

An order holds stock for 15 minutes while the customer pays. The payment happens on the provider's page, and the result arrives as an HTTP event: maybe seconds later, maybe hours later, maybe twice. Meanwhile the customer can cancel, the reservation can expire, or someone else can buy the last unit. Money that arrives must always end up as a paid order or as a refund somebody can see.

Before this, nothing moved an order out of `PendingPayment` except cancelling it.

## Decision

- **Wompi Web Checkout**, by redirect. Card data never touches this server. The link is signed with the integrity secret and expires with the reservation.
- **Only the signed event marks an order as paid.** The redirect back to the shop is just navigation; the order page polls while the event arrives.
- The event checksum covers the fields listed in the event itself, so we also require that list to include the transaction id, status and amount.
- `PaymentService.ConfirmAsync` records the payment, marks the order as paid and takes the stock in **one `SaveChanges`**, retried from scratch on a `rowversion` conflict (ADR 0001). A cancel or a second payment racing it changes the order's `rowversion`, so the loser decides again with fresh data.
- `ProviderTransactionId` is unique: a repeated event returns the first result.
- An approved payment that can't be used is stored as `RefundPending` with its reason:

| Situation | Result |
|---|---|
| Pending order | Paid |
| Expired order, stock still there | Paid |
| Expired order, stock sold | Refund: `StockUnavailable` |
| Cancelled order | Refund: `OrderCancelled` |
| Already paid with another transaction | Refund: `AlreadyPaid` |
| Amount differs from the total | Refund: `AmountMismatch`, the order stays as it was |

- Expiring a reservation now expires its order in the same transaction.
- Authentic events always get a 200, even when we can't use them: Wompi retries anything else, and a retry wouldn't change the answer.

## Alternatives

- Marking the order as paid when the customer returns: the return URL can be typed by hand, and many people close the tab.
- Asking Wompi's API for the transaction after each event: it would also confirm the reference, which the checksum usually doesn't cover. It adds a call that can fail inside the webhook. Worth adding before handling real money.
- A queue between the webhook and the processing: useful if processing were slow. Here it's one transaction, and the provider already retries.

## Consequences

- Refunds are recorded and logged as warnings, but issued by hand in Wompi's dashboard and then marked as done in the admin pages (ADR 0006).
- If the API is down for more than a day, Wompi stops retrying and the payment has to be reconciled by hand.
- Without the `Wompi` settings the payment endpoints answer 503 and the rest of the shop works.
