# 3. Authentication

Date: 2026-09-26
Status: accepted

## Context

Customers and admins log in from a PWA. Requirements: modern password hashing, short-lived tokens with refresh, a logout that actually ends the session, and rate limiting on login, registration and checkout. Customers in rural areas may go weeks without connecting, so they shouldn't need to log in every time.

## Decision

- Passwords are hashed with ASP.NET Core Identity's `PasswordHasher` (PBKDF2-HMAC-SHA512, 100k iterations, per-user salt). Hashes are upgraded on login when the parameters change. Only the hasher is used, not the full Identity stack.
- Access token: JWT signed with HS256, valid for 10 minutes, with `sub`, `role` and `sid` (session id) claims. The signing key comes from user-secrets locally and environment variables / Key Vault in Azure.
- Refresh token: 256 random bits, sent as an `HttpOnly; Secure; SameSite=Strict` cookie limited to `/api/auth`. Only its SHA-256 is stored, in `UserSessions`. It rotates on every refresh, and the session slides to 30 days.
- Reuse detection: if an already rotated token is presented, the whole session is revoked.
- Real logout: every authenticated request checks that its `sid` session is still active (one indexed lookup). Logging out revokes the session, and the access token stops working right away instead of 10 minutes later.
- Failed logins return the same response whether or not the email exists, and a dummy hash is verified for unknown emails so response times match.
- Fixed-window rate limits: login 5/min and register 3/min per IP, checkout 10/min per user. Behind a reverse proxy, the client IP comes from `UseForwardedHeaders`, which only trusts known proxies.

## Alternatives

- Argon2id: stronger against GPU attacks, but it needs a third-party package. PBKDF2 with these parameters is still acceptable (OWASP) and ships with the framework.
- Identity's `MapIdentityApi`: fast to set up, but its tokens are opaque and logout can't revoke them.
- Refresh token in localStorage: simpler for the client, but any XSS could steal it.
- No session lookup, relying on short expiry only: saves a query per request, but "logout" would leave a working token for up to 10 minutes.

## Consequences

- The frontend must serialize refreshes (for example with `navigator.locks`). Two tabs refreshing with the same token at the same time would look like reuse and end the session.
- The frontend and API must share a site (e.g. `shop.example` and `api.shop.example`) for the SameSite=Strict cookie to be sent.
- One extra query per authenticated request. Fine at this scale; it could be cached briefly if needed.
