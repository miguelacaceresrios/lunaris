# 4. Frontend and offline strategy

Date: 2026-09-26
Status: accepted

## Context

Many customers are in rural areas with 2G/3G or intermittent signal and prepaid data. The app has to install like an app, show the catalog without connection, keep the cart on the device and warn clearly when prices or stock changed before paying.

## Decision

- **Svelte 5 + Vite + TypeScript, as a single-page app.** The production build is about 37 KB of JS and 8 KB of CSS gzipped (the whole app), which matters more here than anything else. The only web font (Instrument Serif, latin subset, regular + italic, 43 KB) is cached forever after the first load; body text uses the system font. There's no SSR or meta-framework: the API already exists and there's nothing to render on the server.
- **vite-plugin-pwa (Workbox)** generates the service worker and the manifest:
  - The app shell is precached, so the app opens with no connection.
  - `/api/catalog` is `NetworkFirst` with a 4-second timeout. With a weak signal the last cached catalog is shown instead of a spinner. When the network works, the API's ETag makes the revalidation a 304 with no body.
  - Images are `CacheFirst` with a 30-day limit.
- **Cart in localStorage.** It holds only `{variantId, quantity, knownUnitPriceCents}`. The known price is the one the customer saw, used only to detect changes.
- **Sync:**
  - For logged-in customers, every change is sent (debounced) with `PUT /api/cart`, and the whole cart is re-sent when the `online` event fires.
  - On a new device with an empty cart, the server cart is loaded.
  - Otherwise the device's cart wins (last write wins, see ADR 0002).
- **Conflicts before paying.** The checkout page prices the cart on the server and shows:
  - price changes as "old → new". The customer must accept them before the confirm button is enabled.
  - stock problems, each with a one-tap fix ("take the 2 that are left", "remove").
  - If something changes between that screen and confirming, the API answers 409 with the new cart and the page shows it again.
- **Retries without duplicate orders.** The idempotency key is derived from cart + address + total and kept in localStorage until the order is confirmed. A timeout followed by a retry reuses the same key.
- **Refresh tokens are serialized between tabs** with the Web Locks API (see ADR 0003).
- Product photos are WebP at 900 px (about 20 KB each; 260 KB for the whole demo catalog), lazy-loaded and cached by the service worker. They come from StockSnap under CC0 and all get the same colour grade at build time, so the catalog reads as one brand. A product without a photo shows a plain tile with its name instead of a broken image.
- **Hash routing** (`#/p/slug`), so every route works from the cache without server rewrites.

## Alternatives

- Blazor WebAssembly: same language as the backend, but the first load is several MB, which is a bad fit for the target users.
- React / Next.js: bigger ecosystem, but a larger bundle and more setup for an app this size.
- IndexedDB for the cart: needed for large or binary data. A cart of at most 50 small lines fits in localStorage with a much simpler API.
- Background Sync API for the cart: not supported in Safari/iOS. Re-sending on `online` and on app start works everywhere.

## Consequences

- The catalog is cached as one response. That's fine for a small shop; a large catalog would need paging (ADR 0002).
- Checkout needs a connection, and the UI says so instead of queueing the order. Paying offline isn't possible anyway.
- In production the frontend and API should share a site (e.g. same domain with `/api`, or `shop.example` + `api.shop.example`) for the refresh cookie. In development Vite proxies `/api` to the API.
