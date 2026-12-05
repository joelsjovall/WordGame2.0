# Security requirements and threat model

These requirements apply to every ticket. Each ticket implements and tests the parts it touches. F078 does a final review and does not introduce them for the first time.

## 1. CSRF
- Use ASP.NET Core **antiforgery** for every cookie-authenticated, state-changing request: register, login (to prevent login CSRF), logout, profile changes, password and email changes, guest linking, session revocation, export requests, deletion, and any other mutating endpoint, including existing gameplay HTTP endpoints that rely on cookies.
- SPA pattern: `GET /api/auth/antiforgery` issues the tokens. The client sends `X-XSRF-TOKEN`. The server validates it globally for unsafe methods (`AutoValidateAntiforgeryToken` or an endpoint filter). Exemptions must be documented and justified.
- SameSite cookies are an extra layer, not a replacement.
- **GET never changes state**, including email-verification and reset links ([authentication.md](authentication.md) §8–9).
- Realtime hubs: validate `Origin` on connect against the configured allow-list.

## 2. XSS
- React renders user content as text. **No `dangerouslySetInnerHTML`.** If HTML is ever needed, sanitize it with an established library (DOMPurify) in a dedicated, reviewed component.
- Validate display names and other user input on the server ([player-identity.md](player-identity.md) §2).
- Content-Security-Policy for production: `default-src 'self'; script-src 'self'; style-src 'self' https://fonts.googleapis.com; font-src https://fonts.gstatic.com; connect-src 'self' wss://<host>; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'`. Adapt it to the real hosting (or self-host the fonts and drop the Google entries). Start in report-only mode if needed, then enforce.
- No unnecessary third-party scripts. Auth, verification and reset pages load **no** third-party resources.
- HttpOnly cookies limit cookie theft but do not stop XSS from acting as the user. XSS prevention remains mandatory.

## 3. CORS
- Same origin is preferred, in which case CORS is disabled.
- Otherwise, allow only the explicitly configured origins (`Cors__AllowedOrigins`), with credentials only for those origins. **Never use a wildcard together with credentials.**
- Keep separate development and production configuration. CORS is not authentication, authorization or CSRF protection.

> **Implementation (F070):** antiforgery, CORS, forwarded headers, security headers and rate-limit policies are described in [authentication.md](authentication.md) §5 "Implementation (F070)". The enforced CSP is `default-src 'self'; script-src 'self'; style-src 'self'; font-src 'self'; connect-src 'self'; img-src 'self' data:; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'` (no third-party fonts or scripts). HSTS is `max-age=15552000`. HTTPS redirection is done by Render's edge, not by the app: without trusted forwarded headers an app-level redirect would loop. In Production the app treats requests as HTTPS when the public origin is HTTPS, because Render only serves it over TLS.

## 4. Rate limiting
Use ASP.NET Core's rate limiter (or the existing F041 mechanism; reuse it and don't duplicate). Partition by the trusted client IP **and** by account or normalized email where relevant. IP limits are never the only control.

| Policy | Applies to | Starting limits (tune with data) |
|---|---|---|
| `auth-login-ip` | login | 20 / 5 min per IP |
| `auth-login-account` | login, reauthenticate, change password, delete | 10 / 15 min per normalized email or user |
| `auth-register` | register | 5 / hour per IP |
| `auth-email` | resend verification, forgot password, change email | 3 / 15 min per account or email, and 20 / hour per IP |
| `auth-token` | verify email, reset password, verify email change | 10 / 15 min per IP |
| `auth-link` | link guest | 10 / hour per user |
| `profile-write` | PATCH profile | 20 / hour per user |
| `export` | data export | 2 / day per user |
| `general` | other API reads | generous, per session |

- Return `429` with `Retry-After` and write a `RateLimited` security event (sampled).
- Behind a reverse proxy, configure `ForwardedHeadersOptions` with the **known proxies or networks only**. Never trust `X-Forwarded-For` from arbitrary clients.
- Existing multiplayer endpoints keep the F041 protections.
- CAPTCHA only if real abuse appears, in a separate ticket.

## 5. Brute force and account enumeration
- Identity lockout: 5 failures lead to a 15-minute **temporary** lockout. No permanent automatic lockout (it can be abused to block legitimate players).
- Use generic messages for login, forgot password, resend and duplicate registration. The response never reveals whether an email exists, whether an account is active, or which credential was wrong.
- Equalize timing: hash a dummy password for unknown emails, and queue email work in the outbox for every request path.
- Display names are public, so a "name taken" response is acceptable. Email availability is never exposed.

## 6. Session security
See [authentication.md](authentication.md) §5. Requirements in short: HttpOnly, Secure and host-only cookies; server-side revocable sessions; rotation on privilege change; documented expiry; Data Protection keys persisted and shared; revocation reaches realtime connections.

## 7. Database security
- Use EF Core LINQ or parameterized SQL only. Never concatenate input into SQL (this includes `FromSqlRaw` with interpolation – use `FromSqlInterpolated` or parameters).
- Use primary keys, foreign keys, unique constraints and indexes as in [player-identity.md](player-identity.md) §1, controlled transactions, and validated data.
- The application's DB user has **least privilege**: data read and write only. Migrations run with a separate privileged identity in the deployment step, never as the runtime user.
- No admin or root DB user at runtime. The DB is not publicly reachable. Use TLS to the DB where the platform supports it.
- Credentials only in secrets ([operations.md](operations.md)), never in the frontend or the repo.
- Migrations preserve existing players, statistics and history. Destructive migrations need explicit owner approval and a written migration strategy.

## 8. Transport
- HTTPS everywhere in production, and **WSS** for realtime. Use `UseHttpsRedirection` and HSTS (`max-age` ≥ 180 days; `includeSubDomains` only if every subdomain is HTTPS).
- If TLS ends at a proxy, use forwarded headers (§4) so the app knows the original scheme. Otherwise Secure cookies and redirects break.
- Headers: `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin` (with `no-referrer` on token pages), CSP as in §2, and `frame-ancestors 'none'`.

## 9. Logging and security events
- Use structured logging that follows the project standard. Write a `SecurityEvents` table (or log category) with: `AccountRegistered`, `LoginSucceeded`, `LoginFailed`, `LockedOut`, `PasswordChanged`, `PasswordResetRequested`, `PasswordReset`, `EmailChangeRequested`, `EmailChanged`, `EmailVerified`, `GuestLinked`, `GuestLinkRejected`, `AuthorizationFailed` (sampled), `RateLimited` (sampled), `SessionRevoked`, `AccountDeleted`, and `AdminAction`.
- Each event holds: time, type, user id or player id (if known), session id hash, coarse client info, and an outcome. **No secrets and no full email addresses** (mask them, for example `j***@d***.se`).
- **Never log:** passwords, password hashes, cookies, access or refresh tokens, reset or verification tokens, guest credentials, DB passwords, or API keys. Never log request bodies of auth endpoints. Configure redaction for query strings, `Authorization` and `Cookie` headers.
- Access to the logs is restricted to authorized people. Retention is in [privacy.md](privacy.md).
- Production errors are user-friendly ProblemDetails. Details stay in the protected logs.

## 10. Gameplay authority and realtime
- The server decides results, winners, scores, wins and losses, statistics, rating, rank, achievements and history. The client only sends **actions**.
- For every action, the server identifies the player from the session, checks that the player participates in the match, validates the action against the current state, updates the state, and broadcasts it.
- Joining a match group requires proof of participation. A match id alone is never enough. Reject manipulated player identifiers. Protect against replays (sequence numbers or the existing mechanism).
- Recording results and statistics is idempotent ([player-identity.md](player-identity.md) §5).
- Session revocation and account changes reach long-lived connections ([authentication.md](authentication.md) §5).
- Online and Party keep using the same authoritative engine.

## 11. Limits and caching
- Use request body size limits on auth endpoints (for example 16 KB) and the password maximum of 128 characters.
- Private responses send `Cache-Control: no-store`. Never let a shared cache or CDN cache personalized responses. Add caching only for an identified need.

## 12. Threat model

The F078 review results, with evidence for each threat, are in [security-review.md](security-review.md).

| # | Threat | Example | Mitigations | Ticket(s) | Tested in |
|---|---|---|---|---|---|
| T1 | Credential stuffing / brute force | Bots try leaked passwords | Lockout, rate limits per IP and account, breached-password check, generic errors | F071, F070 | testing.md §Login |
| T2 | Account enumeration | Compare register/forgot/login responses | Generic responses, equal timing, outbox for all paths | F071, F073, F074 | §Enumeration |
| T3 | Session hijacking | Stolen cookie reused | HttpOnly/Secure, server-side sessions, revocation, expiry, HTTPS, CSP | F070 | §Sessions |
| T4 | Session fixation | Attacker plants a session before login | Rotate the session on login, register and link | F070, F071, F072 | §Sessions |
| T5 | Guest identity hijacking | Send another player's PlayerId | Credential-based guest auth, hashed credentials, no id-based linking | F069, F072 | §Linking |
| T6 | Unauthorized merge / rating transfer | Link a popular guest to one's own account | Proof of both identities, no merge of histories, Case E reject, RecentAuth | F072 | §Linking |
| T7 | CSRF | A malicious site triggers delete or email change | Antiforgery, SameSite, Origin checks | F070 | §CSRF |
| T8 | XSS | Script in a display name | React text rendering, validation, CSP, no dangerouslySetInnerHTML | F071, F075 | §XSS |
| T9 | IDOR/BOLA | `GET /matches?playerId=other` | Identity from the session only, ownership checks, 404 on foreign resources | F075, F077 | §Authorization |
| T10 | Privilege escalation | PATCH `{ "role": "Admin" }` | DTO allow-lists, no role endpoints, server-assigned roles | F070, F077 | §Authorization |
| T11 | Token leakage or replay | A reset token in logs or referrers | Fragment links, POST, no-referrer, redaction, short lifespan, single use | F073, F074 | §Tokens |
| T12 | Email-scanner side effects | A scanner "clicks" verification | GET has no side effects; explicit button POST | F073 | §Email |
| T13 | Host header injection | A reset link points to the attacker's host | Links built from `App__PublicBaseUrl` only | F073, F074 | §Tokens |
| T14 | Race conditions | Double registration or double link | DB unique constraints, transactions, RowVersion, idempotency | F068, F071, F072 | §Concurrency |
| T15 | Statistic / result manipulation | Client sends "I won" | Server-authoritative engine, read-only stats APIs, idempotent recording | F075 (+existing) | §Gameplay |
| T16 | Realtime abuse | Join any match group, or a revoked session keeps playing | Group membership checks, revocation reaches hubs, Origin check | F070 | §Gameplay |
| T17 | SQL injection | Malicious input in queries | EF Core / parameters only | all | §Regression |
| T18 | Open redirect | `?returnUrl=https://evil` | Only local return URLs (`Url.IsLocalUrl`) | F071 | §Regression |
| T19 | Data Protection key loss | A deploy invalidates every session and link | Persisted, shared, protected key ring | F068 | operations.md |
| T20 | Secret leakage | Connection string in the repo or the bundle | Secrets management, CI secret scanning, nothing secret in `VITE_*` or `REACT_APP_*` | F068, F078 | §Regression |
| T21 | Personal data exposure | Email in a public API or logs | DTO allow-lists, masking, no-store, privacy review | all, F077 | §Privacy |
