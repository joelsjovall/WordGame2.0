# Testing strategy

Security-sensitive behaviour is tested **in the same ticket that builds it**. F078 checks coverage; it is not where the tests get written for the first time.

## 1. Levels and tools (use the project's existing frameworks)

| Level | What | Typical tooling |
|---|---|---|
| Unit | Validators, password policy, display-name policy, linking-case decisions, token lifetimes, DTO mapping | xUnit/NUnit (existing) |
| Integration | Real HTTP pipeline (auth, antiforgery, rate limiting, policies) against the **real DB provider** | `WebApplicationFactory` + Testcontainers or the existing DB test setup |
| Frontend | Auth store state transitions, forms, 401/403 handling, profile states | Existing (for example Vitest + React Testing Library) |
| End-to-end | The critical flows in a browser | Playwright (part of the F055 suite) |

## 2. Rules for tests

- Inject `TimeProvider` (or the existing clock abstraction) so that expiry is tested without sleeping.
- Use a **fake email sender** (in-memory) and read tokens from it. Never send real email and never call real third parties. Fake or disable the Pwned Passwords client.
- Run concurrency tests with real parallel requests against the real DB, not mocks.
- Create test data per test through the API or builders. There are no hard-coded users in production code and no mock authentication outside test projects.
- Security assertions check **responses and logs**: there must be no hash, token, credential or full email in either.

## 3. Required test matrix

Each ticket lists the IDs it must cover. A ticket is not done until its IDs pass in CI.

### Registration (F071)
- REG-01 Register with valid data → 201, the account exists, the auth state is returned.
- REG-02 Invalid email → 400 with a field error.
- REG-03 Password shorter than 15 characters, or longer than 128, or on the blocklist → rejected. 64-character passphrases are accepted.
- REG-04 Duplicate email → the same response as REG-01; no second account; a notice email is queued to the existing address.
- REG-05 Concurrent registrations with the same email or display name → exactly one succeeds (unique constraints).
- REG-06 The stored password is not plaintext; two users with the same password get different hashes.
- REG-07 No response contains `PasswordHash`, `SecurityStamp` or tokens.
- REG-08 A guest with matches registers → same PlayerId, same history, same statistics.
- REG-09 A failed registration (forced DB error) → the guest player, credential and history are unchanged.

### Guest identity and linking (F069, F072)
- LNK-01 The correct guest is linked (Case A, B, C) and keeps its PlayerId.
- LNK-02 History and statistics are identical before and after linking.
- LNK-03 A request that names an arbitrary PlayerId without the guest credential is rejected.
- LNK-04 Another player's guest identity cannot be claimed.
- LNK-05 An already-linked player cannot be linked again (Case E → 409 and a security event).
- LNK-06 Concurrent link requests → exactly one link; retries are idempotent.
- LNK-07 After linking, the old guest credential no longer authenticates.
- LNK-08 Case D → no merge, explanation returned, nothing changed.
- GST-01 Guest credentials are stored hashed, have at least 128 bits of entropy, and never appear in URLs or logs.

### Login and sessions (F070, F071)
- SES-01 Correct credentials → authenticated. A wrong password → generic 401.
- SES-02 Lockout after 5 failures; it expires after 15 minutes; a locked account receives the same generic 401.
- SES-03 Rate limits return 429 with `Retry-After`.
- SES-04 The cookie has `HttpOnly`, `Secure`, `SameSite=Lax`, the `__Host-` prefix and no `Domain`.
- SES-05 Logout → the old cookie is rejected server-side, even when replayed.
- SES-06 Logout-all, password reset and deletion → every session of the user is rejected.
- SES-07 Expired (idle or absolute) sessions are rejected.
- SES-08 The session key changes on login, registration and linking (fixation).
- SES-09 A revoked session's realtime connection is closed and cannot rejoin.
- SES-10 App restart: existing sessions remain valid (Data Protection keys persisted).

### CSRF, CORS, XSS (F070, F071, F075)
- CSRF-01 A state-changing request without or with a wrong antiforgery token → 400/403, for every mutating endpoint in authentication.md §7.
- CSRF-02 No GET endpoint changes state.
- CORS-01 An unknown origin gets no CORS credentials headers. A hub connect from an unknown Origin is rejected.
- XSS-01 A display name with `<script>` or HTML is rejected or rendered as text. The CSP header is present.

### Email verification (F073)
- EML-01 A valid token verifies the address.
- EML-02 An expired token is rejected.
- EML-03 A token for user A does not work for user B.
- EML-04 A verification token does not work as a reset token, and vice versa.
- EML-05 Resend works, respects the cooldown, and returns 429 when abused.
- EML-06 Unverified users cannot use features that require verification (authentication.md §8).
- EML-07 GET on the verification page has no side effect.
- EML-08 Links use `App__PublicBaseUrl` even when a forged `Host` header is sent.

### Password recovery (F074)
- PWR-01 Forgot password for verified, unverified and unknown emails returns identical responses.
- PWR-02 A valid token resets the password; the old password stops working.
- PWR-03 An expired token is rejected; a token for another account is rejected.
- PWR-04 A used token cannot be reused.
- PWR-05 All sessions are revoked after a reset, and a notification email is queued.

### Authorization (F070, F075, F077)
- AUZ-01 Unauthenticated → 401 on protected endpoints.
- AUZ-02 A user cannot read or change another user's account, profile, sessions or history (IDOR/BOLA: manipulated UserId or PlayerId in the route, query or body).
- AUZ-03 Mass assignment such as `role`, `userId` or `emailConfirmed` in PATCH bodies is ignored or rejected.
- AUZ-04 Deleted, blocked or pending-deletion accounts cannot use protected features.
- AUZ-05 RecentAuth-protected actions fail more than 10 minutes after authentication.

### Profile, statistics, gameplay (F075, F076)
- PRF-01 The profile shows backend statistics equal to the F038 calculation.
- PRF-02 Pagination: no duplicates or gaps, the page size is capped, and an empty history shows the empty state.
- PRF-03 Unranked is shown when no ranking data exists.
- PRF-04 Party history is shown only when persistent records exist.
- GAM-01 A client cannot submit results, scores, statistics, rating or rank.
- GAM-02 A player cannot join a match group they do not participate in.
- GAM-03 The same match recorded twice → counted once.
- GAM-04 Guests can still play Party Mode and Online Mode end-to-end.
- GAM-05 Online and Party still use the same engine (regression suite passes).

### Privacy and deletion (F077)
- PRV-01 Deletion requires RecentAuth and confirmation; another user's account cannot be deleted.
- PRV-02 After deletion, every session and token is invalid and login fails generically.
- PRV-03 After deletion, the personal data is gone and the player is shown as "Deleted player"; opponents' histories and statistics are unchanged.
- PRV-04 Repeated or concurrent deletion → consistent state.
- PRV-05 The export contains the user's own data only, and no hashes, tokens, credentials or other players' private data.

### Security regression (F078 verifies; owners add the tests)
SQL injection probes on all inputs · XSS payloads in display names · CSRF on all mutating endpoints · account enumeration on register, login, forgot and resend · session fixation · guest hijacking · IDOR/BOLA · brute force · privilege escalation · token replay · race conditions (registration, linking, deletion) · open redirects (`returnUrl`) · manipulated realtime messages · secrets and personal data in responses and logs.

## 4. End-to-end flows (Playwright)

E2E-01 Guest plays Online → registers → history is kept. E2E-02 Log in on a second browser context → the same profile. E2E-03 Forgot → reset → log in. E2E-04 Verify email. E2E-05 Change password → the other context is logged out. E2E-06 Delete the account → logged out everywhere. E2E-07 A guest plays Party Mode without any account prompt blocking play.
