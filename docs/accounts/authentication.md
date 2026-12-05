# Authentication architecture

Rules for registration, login, sessions, authorization, email verification, password recovery and account settings. The identity model (User and Player) is described in [player-identity.md](player-identity.md), and the cross-cutting security rules in [security.md](security.md).

> **Owner decisions 2026-12-03 ([README.md](README.md#fixed-architecture-decisions) D3, D10, D12, D13; [audit.md](audit.md) §12):** login is **username + password**, not email; no email is stored, so the email verification, email recovery and email-change sections apply only if email is added later. The Identity user store, `UserManager` and `SignInManager` are not used. Where this document names them, use the existing `PlayerAccount` store with equivalent lockout, security-stamp and session behavior.

## 1. Overview

```
React (TS strict) ──HTTPS / WSS, same origin preferred──▶ ASP.NET Core backend (existing app)
   │  auth state from GET /api/auth/me                       ├─ ASP.NET Core Identity (UserManager, SignInManager)
   │  antiforgery header on state-changing requests          ├─ Cookie auth + DB-backed ITicketStore (AuthSessions)
   │  no tokens in localStorage / sessionStorage             ├─ Existing guest identity (F033) as its own scheme
   │                                                         ├─ Authorization policies (Account, VerifiedEmail, RecentAuth, Player)
   │                                                         ├─ Rate limiter, antiforgery, ProblemDetails
   │                                                         ├─ Email abstraction + outbox → background sender
   │                                                         └─ Existing gameplay engine, statistics and history (F038)
   └────────────────────────────────────────────────────────▶ Existing relational database (Identity tables, Players, Matches, AuthSessions, EmailOutbox, DataProtectionKeys)
```

- Same origin for the frontend and the API is preferred (for example the API under `/api`). If the hosting setup uses different origins, analyse it in F067 before F070 and document the cookie, SameSite and CORS consequences.
- The frontend never talks to the database. Everything goes through the API or the authenticated realtime hubs.

## 2. Password hashing

- Use **ASP.NET Core Identity's `PasswordHasher<TUser>`** (PBKDF2 with a per-password random salt and a configurable iteration count). Never use SHA-256, SHA-1 or MD5 directly. Never write a custom hasher.
- Configure `PasswordHasherOptions.IterationCount` explicitly to at least the current framework default. Check the value for the .NET version in use and record it in this document when F068 is implemented.
- Upgrades: Identity returns `SuccessRehashNeeded` after verifying an older hash; `SignInManager` then re-hashes on the next login. Keep that behaviour.
- Argon2id may replace PBKDF2 only with a documented need and a maintained library, through a custom `IPasswordHasher<TUser>` that can still verify existing hashes.
- Passwords are never decryptable, never returned, never logged, never sent to analytics and never stored in frontend storage. Recovery means **reset**, never "send the old password".

### Password policy (NIST SP 800-63B, password as the only factor)

| Rule | Value |
|---|---|
| Minimum length | **15 characters** |
| Maximum length | **128 characters** (passphrases of 64+ must work). Enforced before hashing to prevent resource abuse. |
| Composition rules | None. `RequireDigit`, `RequireLowercase`, `RequireUppercase` and `RequireNonAlphanumeric` are set to `false`. |
| Blocklist | Reject very common passwords and known breached passwords using the Pwned Passwords k-anonymity range API (only the first 5 hex characters of the SHA-1 hash leave the server). If the check fails, fail open, log it, and do not block registration. |
| Other checks | Reject a password equal to the email address or the display name. |
| Rotation | No periodic forced changes. A change is forced only after evidence of compromise. |
| UX | Allow paste, autofill and password managers. Provide show/hide. Show the requirement before the player types ("At least 15 characters – a passphrase works great"). |

Implement the length rule through `IdentityOptions.Password.RequiredLength` and the rest through a custom `IPasswordValidator<TUser>`. All parameters are documented here, so they can be changed later.

## 3. Registration

Endpoint: `POST /api/auth/register` (antiforgery, rate limit `auth-register`).

Request: `email`, `displayName`, `password`, optional `confirmPassword` (if the UX uses it), `acceptTerms`. The current guest identity is taken **from the guest session**, never from the request body.

Server flow:
1. Validate the DTO (format, lengths, terms accepted).
2. Normalize the email with Identity's normalizer, and the display name according to the naming policy in [player-identity.md](player-identity.md) §Display names.
3. Validate the password policy (§2).
4. Resolve the current guest from the authenticated guest session (F069), if there is one.
5. In **one database transaction**:
   - create the `User` with `UserManager.CreateAsync` (Identity hashes the password);
   - if a verified guest is present and its `Player.UserId` is null, set `Player.UserId = user.Id` and the display name (the PlayerId is kept); otherwise create a new `Player` for the user;
   - write an `EmailOutbox` row for the verification email (the token is generated now and stored only inside the outbox payload, which is encrypted with Data Protection);
   - write a `SecurityEvent` (`AccountRegistered`).
   Unique constraints on `NormalizedEmail`, the normalized display name and `Player.UserId` are the final guards against concurrent requests. Map constraint violations to the same responses as the application-level checks.
6. After commit: invalidate the guest credential (player-identity.md §Guest lifecycle), rotate the session, and sign in with the account (§5).
7. Respond `201` with the auth state DTO (`/me` shape).

Rules:
- **Duplicate email:** respond exactly as for a successful registration that is awaiting email verification, and queue an "Someone tried to register with your email" notice to the existing address. Display-name conflicts may be reported, because display names are public.
- **Registration failure** (validation, a constraint violation or a crash) rolls back completely. The guest player, guest session and history stay untouched.
- **Email delivery is separate from the transaction:** the outbox row is committed with the account, and a background service sends it with retries. An email outage never leaves a half-created account.

## 4. Login and logout

- `POST /api/auth/login` (antiforgery, rate limits `auth-login-ip` and `auth-login-account`): `email`, `password`, `rememberMe`.
- Use `SignInManager.PasswordSignInAsync(..., lockoutOnFailure: true)`.
- Lockout is **temporary**: 5 failures lead to a 15-minute lockout, with escalation handled by the rate limiter, not by longer lockouts. Never lock permanently.
- Every failure (unknown email, wrong password, locked out, deleted account) returns the same `401` ProblemDetails ("Email or password is incorrect.") with comparable timing (run the hasher on a dummy hash for unknown emails).
- Unverified accounts **can** log in (see §8 for what they cannot do).
- On success: rotate the session (§5), write `SecurityEvent` `LoginSucceeded`, and return the auth state.
- `POST /api/auth/logout`: delete the server-side session record, clear the cookie, and return to the guest state (the player gets a fresh guest identity on the next game action, following F033 behaviour).
- `POST /api/auth/logout-all` (requires `RecentAuth`): delete all session records of the user and update the security stamp.

### Implementation (F071)

Adapted to D10/D12 (username + password, no email):

- **Endpoints** (existing `/api/v1/accounts` routes are kept): `POST register` (201, `RegisteredAccountResponse` with the one-time recovery codes), `POST login` (`rememberMe`; returns the auth state), `POST logout`, `POST logout-all` (`Account`; RecentAuth or the current password), `POST reauthenticate` (`Account`; password → new session, so `auth_time` is now), and `GET /api/v1/auth/me` (anonymous; returns `{ state: anonymous | guest | authenticated, player: { id, displayName, avatar } }`). There is no `emailVerified` and no `VerifiedEmail` state.
- **Registration:** `username` (private login identifier), `displayName` (public, [player-identity.md](player-identity.md) §2, reserved names in `DisplayNames.cs`), `password`, `confirmLinkGuestHistory`. The guest comes from the session only (Case A: the PlayerId, history and statistics are kept; F072 extends linking). All validation and the breached-password check run before anything is written. The account row and the player's display name are written in one transaction; `players.normalized_display_name` is the final uniqueness guard. Display-name conflicts are reported (they are public); username conflicts get a generic 409, because there is no email to send a notice to. After commit the guest credential is revoked and the session rotates. No outbox (D10) and no terms checkbox until the terms and privacy pages exist (F077).
- **Password policy:** 15–128 characters, no composition rules, not equal to the username or display name, and the Pwned Passwords range check (`Passwords:BreachCheck:Enabled`, default on, 3 s timeout, fails open with a warning log). Applies to registration, password change and recovery. Existing shorter passwords keep working for login.
- **Login:** unknown, wrong, locked and pending-deletion accounts all return `401` "Username or password is incorrect." after one hash verification. Lockout: 5 failures → 15 minutes (`FailedLogins`/`LockedUntil` on the account); a correct password while locked still gets the generic 401. Every successful login rotates the session.
- **Security events:** log category `WordGame.SecurityEvents` (no table yet, audit V15): `AccountRegistered`, `LoginSucceeded`, `LoginFailed` (reason only; unknown accounts carry no identifier), `LockedOut`, `SessionRevoked`. Never usernames, passwords or IPs.

## 5. Sessions

### Cookie
| Setting | Value |
|---|---|
| Name | `__Host-wg.auth` (host-only, `Path=/`, no `Domain`) |
| HttpOnly | true |
| Secure | Always in production (`CookieSecurePolicy.Always`) |
| SameSite | `Lax` (same origin). `None` only if F067 proves cross-site hosting requires it, and then with documented compensations. |
| Protection | ASP.NET Core Data Protection with persisted keys ([operations.md](operations.md)) |
| Non-persistent login | Session cookie; the server-side absolute lifetime is **24 h** |
| "Remember me" | Persistent cookie; sliding idle expiry **7 days**, absolute maximum **30 days** |

### Server-side session store (decision D8)
- Configure `CookieAuthenticationOptions.SessionStore` with a DB-backed `ITicketStore`. The cookie then holds only an opaque key, and the ticket is stored in `AuthSessions`.
- `AuthSessions`: `Id` (random key), `UserId`, `TicketBlob` (protected by Data Protection), `CreatedAt`, `LastSeenAt`, `ExpiresAt`, `AbsoluteExpiresAt`, `RevokedAt`, `RevokedReason`, and a coarse `DeviceLabel` (browser family and OS only).
- Why: logout, logout-all, password reset, deletion and an administrative block must invalidate a stolen cookie **on the server**. Only deleting the cookie in the browser is not enough.
- Also set `SecurityStampValidatorOptions.ValidationInterval` to **5 minutes** as a second line of defence.
- Clean up expired or revoked rows with a background job. Retention is in [privacy.md](privacy.md).

### Session ends on
Logout · logout-all · password reset or change (other sessions) · email change · account deletion · administrative block · idle or absolute expiry · suspected takeover (manual revoke-all).

### Rotation (session fixation)
Issue a **new** session key, and delete the old one, on: guest → registered, login, guest linking, password change, and the recent-auth step-up. A guest credential never becomes an account credential.

### Realtime connections (SignalR or WebSockets)
- Hubs authenticate with the same cookie (account) or the guest scheme (F033). Check `Origin` on connect.
- Keep a map from session key to connection ids. On revocation, abort those connections.
- Long-lived connections re-validate the session at least every 5 minutes and disconnect when it is no longer valid.
- Joining a match group requires a server-side check that the player participates in that match. A match id alone is never enough.

### Implementation (F070)

Adapted to decisions D3, D10, D12 and the existing SSE transport ([audit.md](audit.md) §12–§13):

- **One cookie for guests and accounts:** `__Host-wg.auth` (`wg.auth` in local HTTP development), HttpOnly, Secure, `SameSite=Lax`, `Path=/`, no `Domain`. It holds a Data Protection-encrypted ticket whose only trusted claim is an opaque 256-bit credential. The server stores only its SHA-256 hash in `auth_sessions` and rebuilds the principal from that row on every request. This gives the same guarantee as an `ITicketStore` (the cookie is an opaque key; revocation is server-side), so no `TicketBlob` is stored.
- **Lifetimes:** registration and login issue a browser-session cookie with a 24 h absolute server lifetime; login with `rememberMe` issues a persistent cookie (7-day sliding, 30-day absolute). Guests: 90-day sliding.
- **Security stamp:** not used (no Identity user store). Every request validates the server-side session; password change, recovery, logout-all and deletion revoke all sessions of the player (`revoked_reason` is recorded). `AuthSessionMaintenanceWorker` revalidates cached sessions every 5 minutes and purges ended sessions (guests at expiry or revocation, accounts 30 days after, per [privacy.md](privacy.md)).
- **Realtime (SSE, no hubs):** streams require the cookie, reject foreign `Origin` headers, check participation server-side, end when the session is revoked (in process) and within 5 minutes when it is revoked or expires elsewhere. Multi-instance plan: revalidation from the database, no Redis (D11).
- **Policies:** `Player` (default for `RequireAuthorization()`), `Account` (account session, account exists and is not pending deletion) and `RecentAuth` (`Account` plus `auth_time` within 10 minutes; `auth_time` is the session's issue time, so a step-up issues a new session). `VerifiedEmail` is not registered because no email is collected (D10). A guest calling an `Account` endpoint gets `403`.
- **Antiforgery:** `GET /api/v1/antiforgery` returns `{ token }` (JSON, `no-store`) and sets the HttpOnly `__Host-wg.af` cookie (`SameSite=Strict`). Every POST, PUT, PATCH and DELETE under `/api` must send `X-XSRF-TOKEN`; there are no exemptions. Failures return `400` with the title "Invalid or missing antiforgery token." before the endpoint runs. The token is bound to the signed-in player, so the client fetches a new one after sign-in, sign-out or guest reset and retries a rejected request once.
- **Rate limits:** the [security.md](security.md) §4 policies are registered (`RateLimits:<policy>:PermitLimit|Window`). Per-player policies apply to profile writes, export, password change, logout-all and deletion. Since F071, registration uses `auth-register`, login uses `auth-login-ip` plus the per-username `auth-login-account` filter (10 per 15 minutes), and re-authentication uses `auth-login-account`. When the app runs on Render (`RENDER` is set) without configured forwarded headers, IP policies fall back to the shared backstop (`LobbyRateLimits:AccountPermitsPerMinute`, 300/min), because every client would otherwise share the proxy address.

## 6. Authorization

- Identity always comes from the authenticated principal: `User.Id` from the account cookie, or the guest player from the guest scheme. Request bodies, query strings and route values are never proof of identity.

| Policy | Requires |
|---|---|
| `Player` | An authenticated guest **or** an account, resolved to exactly one `Player`. Used by gameplay. |
| `Account` | An account session, with `AccountStatus = Active`. |
| `VerifiedEmail` | `Account` and `EmailConfirmed`. |
| `RecentAuth` | `Account` and re-authentication within the last **10 minutes** (an `auth_time` claim set by `POST /api/auth/reauthenticate`). |

- Ownership checks are resource-based: load the resource, compare it with the current user or player, and return `404` for resources the caller does not own. Do not reveal that they exist.
- No roles yet. Introduce `Moderator` and `Admin` only with a real need, assigned server-side and never through the API by the user themselves.
- Guest is **not** an Identity role. It is a separate authentication scheme.
- Apply the least-privilege principle everywhere, including the database user ([security.md](security.md)).

## 7. API surface

Follow the existing route conventions. If an equivalent endpoint already exists, reuse it. All endpoints validate DTOs and return ProblemDetails. Identity entities are never serialized.

| Endpoint | Policy | CSRF | Rate limit |
|---|---|---|---|
| `GET /api/auth/antiforgery` | none | – | – |
| `POST /api/auth/register` | anonymous or guest | yes | `auth-register` |
| `POST /api/auth/login` | anonymous or guest | yes | `auth-login-*` |
| `POST /api/auth/logout` | Account | yes | – |
| `POST /api/auth/logout-all` | RecentAuth | yes | – |
| `GET /api/auth/me` | none (returns the guest/anonymous/account state) | – | `general` |
| `POST /api/auth/reauthenticate` | Account | yes | `auth-login-account` |
| `POST /api/auth/verify-email` | none (token) | yes | `auth-token` |
| `POST /api/auth/resend-verification` | Account | yes | `auth-email` |
| `POST /api/auth/forgot-password` | none | yes | `auth-email` |
| `POST /api/auth/reset-password` | none (token) | yes | `auth-token` |
| `POST /api/auth/change-password` | RecentAuth (or current password in the body) | yes | `auth-login-account` |
| `POST /api/auth/link-guest` | Account + Player (guest) | yes | `auth-link` |
| `GET /api/players/me` | Player | – | `general` |
| `PATCH /api/players/me` | Account | yes | `profile-write` |
| `GET /api/players/me/stats` | Player | – | `general` |
| `GET /api/players/me/matches?cursor=` | Player | – | `general` |
| `GET /api/account/sessions` · `DELETE /api/account/sessions/{id}` | Account / RecentAuth | yes (DELETE) | – |
| `POST /api/account/change-email` | RecentAuth | yes | `auth-email` |
| `POST /api/account/verify-email-change` | none (token) | yes | `auth-token` |
| `POST /api/account/me/export` → `GET /api/account/me/export/{id}` | VerifiedEmail + RecentAuth | yes (POST) | `export` |
| `DELETE /api/account/me` | RecentAuth | yes | `auth-login-account` |

Responses must never contain `PasswordHash`, `SecurityStamp`, tokens, guest credentials, other users' emails or internal identifiers that are not needed. Production errors never include stack traces.

## 8. Email verification

- Use Identity's email confirmation token provider (purpose-bound, user-bound, Data Protection-protected) with `TokenLifespan` = **24 h**.
- The link is built from the configured `App__PublicBaseUrl`, never from the `Host` header: `https://<app>/verify-email#uid=…&token=…`. Using a fragment keeps the token out of server logs and referrers.
- **Scanner-safe:** the verification page loads with no state change and shows a "Verify my email" button that POSTs to `/api/auth/verify-email`. Email link scanners only perform GETs, so they cannot confirm anything.
- The page loads no third-party resources and sets `Referrer-Policy: no-referrer`.
- Once confirmed, repeated or old tokens return "already verified", or "invalid or expired" without detail.
- Resend: authenticated, 60-second cooldown, rate limit `auth-email`. Always returns `202`.

**What requires a verified email:** password recovery (reset emails are sent only to verified addresses), changing the email address, data export download, and future social or ranked features (friends, leaderboards). **What does not:** playing (guest or account), viewing one's own profile and statistics, changing the display name and avatar, logging out, and deleting the account.

## 9. Password recovery

- `POST /api/auth/forgot-password`: always `202` with "If an account exists with this email address, you will receive instructions to reset your password." Do the same amount of work for unknown emails (enqueue a no-op) so that the timing is the same.
- Send only to existing, **verified**, active accounts.
- Use a dedicated reset token provider with `TokenLifespan` = **30 minutes**. Tokens are bound to the security stamp, so they become invalid after a successful reset (single use). Several unused tokens may exist at the same time until one is used or they expire. Document this as accepted.
- The link uses a fragment as in §8. The reset page POSTs the token together with the new password.
- On success: hash the new password; update the security stamp; revoke **all** sessions; reset the lockout; queue a "Your password was changed" email; write the `PasswordReset` event; do **not** sign in automatically.
- No security questions. No admin path that reveals or sets a known password for a user.

## 10. Account settings

| Change | Rule |
|---|---|
| Display name | Naming policy and cooldown ([player-identity.md](player-identity.md)). Unique, safe under concurrent requests (DB constraint). |
| Avatar | Allow-listed values only (F062). |
| Password | Current password required. Revoke the other sessions, keep the current one, send a notification email. |
| Email | `RecentAuth`. Send a verification link to the **new** address. The old address stays active until the link is confirmed. Then notify the old address and revoke other sessions. |
| Verification status and resend | §8 |
| Logout and logout-all | §4 |
| Sessions list | `GET /api/account/sessions` (device label, created, last seen, current flag). |
| Data access and deletion | [privacy.md](privacy.md) |

### Implementation (F077, settings part)

- **Display name:** `PATCH /api/v1/players/me { displayName }` (Account policy, antiforgery, `profile-write` limit). The body is an allow-list of one field; strict JSON rejects any other member.
  - It enforces the naming policy, and conflicts return 409.
  - Changes within 24 h of registration are free; after that, one change starts a 30-day cooldown (`PlayerAccount.DisplayNameChangedAt`), and an early change returns 409 with the next allowed date.
  - `TryReplaceAsync` updates `players.display_name` in the same transaction, so the unique index stays the final guard.
  - It writes the `DisplayNameChanged` security event (7108).
- **Avatar:** unchanged at `PUT /api/v1/players/me/avatar` (F062 allow-list).
- **Password change:** `POST /api/v1/accounts/password` (F071). The new password must be 15 characters or more. It revokes every session and issues a new one for the current device.
- **Sessions:**
  - `GET /api/v1/accounts/me/sessions` returns `[{ id, deviceLabel, createdAt, lastSeenAt, current }]` for the caller's account sessions only.
  - `DELETE /api/v1/accounts/me/sessions/{id}` revokes another device immediately (`SessionRevoked`, scope `one`). An id from another player returns 404, and the current session returns 400 (use Log out instead).
- **Email rows:** email change and verification are not implemented, because the game has no email (decision D10).

## 11. Frontend authentication state

- On app load, call `GET /api/auth/me` once and keep the result in one auth store. Possible states: `loading` · `guest` · `authenticated` · `authenticatedUnverified` · `expired` (a 401 arrived after having been authenticated).
- Never treat a locally stored flag as proof of authentication.
- Fetch the antiforgery token with `GET /api/auth/antiforgery` (the server sets a readable request-token cookie, while the cookie token itself is HttpOnly). The API client sends the `X-XSRF-TOKEN` header on POST, PUT, PATCH and DELETE.
- On `401`, move to `expired` or `guest` once and do not retry automatically, so there are no loops. On `403`, show a generic "You don't have access to this" message.
- Route guards are for UX only. The backend enforces everything.
- Keep the code split: API client, auth store, form validation, UI components, profile, settings and routing are separate modules. Do not build one large auth component.
- Forms: correct `type` and `autocomplete` values (`email`, `new-password`, `current-password`, `username` for the email field on login), labels, inline errors, keyboard navigation, and visible focus.
- Implemented (F070, F071): `frontend/src/services/api/client.ts` (antiforgery header and single retry), `frontend/src/services/auth/authStore.ts` (the states above; `anonymous` is shown as `guest`), `services/auth/auth.ts` (the app store, loaded once by `App` on the first route other than the request-free home page), `services/auth/returnUrl.ts` (local paths only) and the Sign Up / Log In page (`AccountAccessPage`, `features/account/PasswordField.tsx`). The pixel restyle follows F059/F060.
- Visual design: `design/wordgame-pixel-design/` (`SignUp`, `SignUpDesktop`, `LogIn`, `MyProfile`, `Settings`).
