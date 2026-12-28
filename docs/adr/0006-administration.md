# 6. Administration

Date: 2026-12-28
Status: accepted

## Context

The catalog could only be loaded from code, paid orders had no next step, and refunds were visible only in the logs. The person running the shop needs to do that work without a developer.

## Decision

- **Same API and same web app**, under `/api/admin` and `#/admin`. One authorization policy covers the whole group, so a new endpoint is protected by default. The admin pages are a separate chunk that customers never download or precache.
- **The role is granted from the server** with `make-admin <email>`, on an account that already exists. Changing the role ends that user's sessions, because the role travels in the access token.
- **Shipping** is one more order status, `Paid` → `Shipped`, with an optional tracking code (many rural deliveries have none). A second payment for a shipped order is still a refund, `AlreadyPaid`.
- **Refunds are recorded, not executed.** The money goes back in Wompi's dashboard; here an admin marks it as done, and we store who and when. `Outcome` is a concurrency token, so only one request can record it.
- **Stock changes by difference** (`+10`, `-2`), never by typing the new total: a sale between opening the page and saving would be overwritten. It can't go below what is reserved.
- **Products and variants are hidden, not deleted**, because past orders point to them. The slug doesn't change when a product is renamed, so shared links keep working.

## Alternatives

- A list of admin emails in the settings: registration doesn't verify emails, so whoever registers a listed address first would become admin.
- A separate admin app: cleaner isolation, but a second deployment and login for one or two people.
- Refunding through Wompi's API: worth doing later, but it moves real money and needs its own retries and reconciliation.

## Consequences

- Two admins editing the same product at once: the last one wins.
- Photos are addresses, not uploads. Uploading needs storage that this project doesn't have yet.
- Delivery and cancelling paid orders are covered in [ADR 0007](0007-delivery-and-cancellation.md).
