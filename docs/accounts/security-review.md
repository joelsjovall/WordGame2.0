# Security review (F078)

Review of the account system delivered in F067–F077 against [security.md](security.md), [testing.md](testing.md) §3–4, [operations.md](operations.md) §6 and the [privacy.md](privacy.md) launch items. Date: 2026-12-05. Owner decisions in force: **D10** (no email), **D12** (username plus password; the username is private, the display name public), **D3** (custom account store with the ASP.NET Core `PasswordHasher`).

**Reviewer note:** the code review was done by the same agent that wrote most of F067–F077. The issue recommends an independent pass. Treat this document as the evidence base for that pass, not as a substitute.

**Result:**
- **Code:** no open high or critical findings. Seven gaps were found; all were small and are fixed in this ticket (§3).
- **Delta F062–F066:** no high, medium or open security findings. Two tests were added; of the two low items, R-08 is accepted and R-09 was fixed later (§5).
- **Release:** still blocked by the owner and production items in §4. The F078 acceptance criteria are not all met until they are done.

## 1. Threat model evidence

| # | Threat | Status | Mitigation in code | Tests |
|---|---|---|---|---|
| T1 | Credential stuffing / brute force | Verified | 5 failures lock the account for 15 min (`AccountSecurity`). Rate limits `auth-login-ip` and `auth-login-account`. Pwned Passwords check. Generic 401. | `LoginFailuresAreGenericAndFiveFailuresLockTheAccountTemporarily`, `AccountAttemptsAreLimitedPerUsername`, `PwnedPasswordsCheckSendsOnlyTheHashPrefixAndFailsOpen`, `PerPlayerRateLimitsReturn429WithRetryAfter` |
| T2 | Account enumeration | Verified (no email, D10) | Unknown, wrong, locked and deleted all return the same 401 after one hash check (a dummy hash for unknown usernames). Username conflicts on registration return a generic 409. Only public display names report "taken". There is no forgot or resend endpoint. | `LoginFailuresAreGeneric…`, `RegistrationIgnoresIdentityInTheBodyAndReportsOnlyPublicDisplayNameConflicts`, `ConcurrentAndRepeatedDeletionReachOneConsistentState` |
| T3 | Session hijacking | Verified | `__Host-` HttpOnly, Secure, SameSite=Lax cookie with an opaque credential. Server-side `auth_sessions` with only a SHA-256 hash stored. Revocation, expiry, HSTS and CSP. | `TheAccountCookieIsHostOnlySecureHttpOnlyAndLax`, `TheCredentialAloneIdentifiesThePlayer…`, `ServerExpiryRejects…`, `LogoutEndsOneDevice…`, `ResponsesCarrySecurityHeaders…` |
| T4 | Session fixation | Verified | The session rotates on login, registration, re-authentication and linking. | `LoginRotatesTheSession…`, `RegistrationRotatesTheSessionAndRevokesEveryCopyOfTheGuestCredential`, `CaseCKeepsTheGuestPlayerHistoryAndRevokesEveryOldCredential` |
| T5 | Guest identity hijacking | Verified | Guests authenticate only by the hashed credential (128-bit). Body or query PlayerIds are never trusted. | `TheCredentialAloneIdentifiesThePlayerAndAPlayerIdInTheTicketIsNeverTrusted`, `ResetRequiresSameOriginAndCannotRevokeAPlayerChosenInTheBody`, `LinkRequestsNeedTheServerIssuedIntent…` |
| T6 | Unauthorized merge / rating transfer | Verified | `PlayerLinkService` Cases A–E. The intent is server-issued, single-use and bound to the account and session. RecentAuth is required. Case E is rejected. Histories are never merged. | `GuestLinkingTests` (all 7) |
| T7 | CSRF | Verified | Global antiforgery middleware on every unsafe `/api` request, with no exemptions (`WebSecurity.UseAntiforgeryValidation`). `SameOriginWriteFilter` on account writes. SameSite=Lax. | `UnsafeRequestsRequireAnAntiforgeryTokenBoundToTheCaller`, `AuthEndpointsRequireAntiforgeryTokens`, `ResetRequiresSameOrigin…` |
| T8 | XSS | Verified | React renders text only; there is no `dangerouslySetInnerHTML` in `frontend/src`. `DisplayNames.IsValid` rejects markup. Enforced CSP without third-party sources. | `DisplayNamesTests` (`<script>`), `ResponsesCarrySecurityHeaders…` |
| T9 | IDOR/BOLA | Verified | Every `/players/me*` and `/accounts/me*` route resolves the player from the session; there are no id parameters. A foreign session id returns 404. Party matches are read through participant rows only. | `ProfileDataIsOnlyEverTheCallersOwn`, `AccountsCanReadAndChangeOnlyTheirOwnPrivateData`, `PlayersSeeAndRevokeOnlyTheirOwnSessions`, `PartyLifecycleTests` (outsider) |
| T10 | Privilege escalation | Verified | There are no roles. Strict JSON (`UnmappedMemberHandling.Disallow`) rejects extra members, and the DTOs are allow-lists. | `DisplayNameChangesFollowTheNamingPolicyUniquenessAndCooldown` (mass assignment), `AccountsCanReadAndChangeOnlyTheirOwnPrivateData` |
| T11 | Token leakage or replay | Verified for recovery (email tokens do not apply, D10) | Recovery codes are hashed and single-use; recovery grants are single-use and short-lived. Codes and grants travel in POST bodies only. | `RecoveryCodesAreVerifiedSingleUse…`, `ARecoveryGrantCanBeUsedOnlyOnce`, `ExpiredResetGrantDoesNotConsume…` |
| T12 | Email-scanner side effects | N/A (D10) | There is no email and no GET with side effects. | `CSRF-02` (`UnsafeRequests…`) |
| T13 | Host header injection | N/A (D10) | The app builds no links. The production origin comes from `RENDER_EXTERNAL_URL` or `Public__Origin`, never from `Host`. | `ProductionProxyAcceptsConfiguredHttpsOriginOnly` |
| T14 | Race conditions | Verified | Unique `player_accounts.player_id`, `username_normalized` and `players.normalized_display_name`. Version checks and transactions in `TryCreate`, `TryReplace` and `TryMovePlayer`. Idempotent match recording. | `LongPassphrasesAreAcceptedAndConcurrentDisplayNamesProduceOneAccount`, `ConcurrentConfirmationsLinkExactlyOnce`, `ConcurrentAndRepeatedDeletionReachOneConsistentState`, Postgres store tests |
| T15 | Statistic / result manipulation | Verified | The server engine records results on completion (Online and Party). Statistics routes are read-only. | `ProfileDataIsOnlyEverTheCallersOwn` (GAM-01, 405), `PartyLifecycleTests.AssertPartyHistory` (GAM-03), `ReopeningStorePreservesHistoryAndConcurrentDuplicateWritesCountOnce` |
| T16 | Realtime abuse | Verified | SSE streams check Origin and participation. Revocation cancels open streams (`GuestSession.Revoked`). | `RealtimeStreamsRejectForeignOrigins`, `ResetRevokesCopiedCredentialsEndsLobbyStream…`, `SameGuestInfrastructureAuthorizesBothFormatsAndResetEndsGameSubscriptions`, `OnlineSecurityTests` |
| T17 | SQL injection | Verified | Npgsql positional parameters only. String interpolation in SQL uses compile-time constants only (`Columns`, `ActiveFilter`, `LockKey`). | Code inspection, plus every Postgres store test |
| T18 | Open redirect | Verified | `safeReturnUrl` accepts same-origin paths only. | `returnUrl.test.ts` (added in F078) |
| T19 | Data Protection key loss | Verified in code; production check pending (§4) | `PostgresXmlRepository` persists the key ring in Postgres. Production fails fast without it. | `DataProtectionKeyRingSurvivesAnApplicationRestart` |
| T20 | Secret leakage | Verified in CI | Gitleaks plus dependency scanning in `ci.yml`. Secrets live only in Render. The only `VITE_*` values are public (`VITE_API_BASE_URL`, `VITE_PRIVACY_CONTACT`). | CI "Secret scanning" and "Dependency scanning" jobs |
| T21 | Personal data exposure | Verified | DTO allow-lists. The username is never in public responses. Opponents appear by display name only (export too). `no-store` on `/api`. Security events carry the player id only. | `AuthStateFollows…NeverExposesTheUsername`, `SecurityEventsAreLoggedWithoutPasswordsOrUsernames`, `MatchHistoryIsPagedAndTheExportContainsAllMatches` (PRV-05) |

## 2. Test coverage against testing.md §3–4

All listed tests run in CI ("Backend build and tests", "Frontend build and tests", "Browser smoke tests"). Postgres tests run in CI only.

| Area | IDs | Status |
|---|---|---|
| Registration | REG-01, 03, 05, 06, 07, 08, 09 | Covered (`AuthenticationFlowTests`, `PlayerAccountTests`, `SecurityReviewTests`) |
| | REG-02, REG-04 | N/A: there is no email field (D10/D12) |
| Linking | LNK-01–08, GST-01 | Covered (`GuestLinkingTests`, `GuestSessionTests`) |
| Sessions | SES-01–10 | Covered. SES-04: `TheAccountCookieIs…`. SES-06: `ChangingThePasswordSignsOutOtherDevices…`, logout-all, deletion. SES-10: `DataProtectionKeyRingSurvives…` |
| CSRF/CORS/XSS | CSRF-01, 02, CORS-01, XSS-01 | Covered (`WebSecurityTests`, `DisplayNamesTests`) |
| Email | EML-01–08 | N/A (D10) |
| Password recovery | PWR-01–05 | N/A as email flows (D10). The recovery-code equivalents are covered by `RecoveryCodes…`, `ARecoveryGrant…`, `AnUnverifiedRecoveryCode…` and `ExpiredResetGrant…` |
| Authorization | AUZ-01–05 | Covered. AUZ-04: `PendingDeletionAccountsCannotUseProtectedFeatures` (added) |
| Profile/gameplay | PRF-01–04, GAM-01–05 | Covered (`PlayerProfileTests`, `PartyLifecycleTests`, the gameplay suites and the e2e regression) |
| Privacy | PRV-01–05 | Covered (`PlayerAccountTests`) |
| E2E | E2E-01, 02, 06, 07 | Covered by `accounts.spec`, `online-matchmaking.spec` and the Party specs. E2E-01 is split: the guest plays Online in e2e, and registration keeping history is covered at API level |
| | E2E-05 | Covered at API level (`ChangingThePasswordSignsOutOtherDevices…`); e2e covers the same revocation through recovery |
| | E2E-03, E2E-04 | N/A (D10) |

## 3. Findings fixed in F078

| ID | Severity | Finding | Fix |
|---|---|---|---|
| R-01 | Medium | Changing the password had no behavioural test (SES-06, E2E-05). | `ChangingThePasswordSignsOutOtherDevicesAndKeepsThisOne` |
| R-02 | Low | Auth and account endpoints had no request body limit (security.md §11). | `UseAuthBodyLimit`: 16 KB for `/api/v1/accounts`, `/auth` and `/players/me` (413), plus a test |
| R-03 | Low | No `AuthorizationFailed` security event. | `AuditingAuthorizationResultHandler` logs 403s (7112), plus a test |
| R-04 | Low | `RateLimited` was logged outside the `WordGame.SecurityEvents` category. | Moved to `SecurityEvents.RateLimited` (7111), plus a test |
| R-05 | Low | No test for pending-deletion access (AUZ-04), salting (REG-06), secrets in the registration response (REG-07), or the `__Host-` prefix and missing Domain (SES-04). | `SecurityReviewTests` |
| R-06 | Low | `safeReturnUrl` (T18) had no tests. | `returnUrl.test.ts` |
| R-07 | Info | A guest-linking concurrency test was flaky (403 race), fixed in #151. The behaviour was always safe. | Fixed |

## 4. Open items for the owner and production (blocking release)

These need production access or owner decisions and cannot be done from the repository.

1. **operations.md §6 on production:** confirm each item against the live Render service.
   - TLS and HSTS: check the headers on the real host.
   - Forwarded headers: Render.
   - Same origin.
   - Data Protection persistence across a real deploy: sessions survive a redeploy.
   - A least-privilege runtime DB user, distinct from the `Migrations` identity; verify the grants in Neon.
   - Secrets only in Render.
   - CSP enforced.
   - Log retention and access.
   - No development endpoints: OpenAPI is mapped only in Development.
   - Email, SPF, DKIM and DMARC: N/A (D10).
2. **Restore drill:**
   1. Restore a Neon branch from a backup.
   2. Re-apply the `deleted_players` tombstones and the account deletions made after the snapshot (privacy.md §6, deployment.md).
   3. Record the date and the result here.
3. **Log redaction on production:** after a full e2e run against a production-like deploy, search the Render logs for `__Host-wg.auth`, `Cookie`, password strings, recovery codes and usernames. Expected: none.
4. **Privacy launch items:**
   - the inactivity policy (privacy.md §7);
   - the `VITE_PRIVACY_CONTACT` address;
   - the Neon region, stated on `/privacy`;
   - DPAs with Render and Neon;
   - a legal review of the policy.
5. **Owner sign-off** on this document, and a link to it from F057 (#59).

## 5. Delta review: F062–F066 (2026-12-16)

Covers the features merged after the first review: avatars, match detail, preferences, XP and levels (F065), and friends, presence and lobby invites (F066). Same reviewer caveat as above.

| Area | Evidence |
|---|---|
| Identity (T1, T5) | Every write takes the player from the session. No route accepts a `PlayerId` for the caller: `PUT /players/me/avatar`, `PUT /accounts/me/preferences`, all `/friends` writes. |
| Ownership (T6) | Match detail answers 404 to non-participants (`MatchDetailTests`). Invite accept and decline check the recipient; requests, blocks and unfriending act only on the caller's own links (`FriendsTests`). |
| CSRF (T9) | Every new write has the global antiforgery check plus `SameOriginWriteFilter`. Cross-origin tests: preferences, friends, and avatar (added in this pass). |
| Pending deletion (AUZ-04) | Preferences, friends, invites and avatar writes are refused (added to `PendingDeletionAccountsCannotUseProtectedFeatures`). |
| Abuse (T12) | `friend-request` is limited to 20 per hour per user and `friend-invite` to 60. A player can have at most 200 friends and 50 outgoing requests. Invites live in memory for 10 minutes, at most 20 per recipient. Blocking hides requests and invites from the blocked player. Players can turn off friend invites in Settings. |
| Statistics (T14) | XP and level are derived on the server from recorded Online history. No client input affects them. The anti-farming caps are tested in `PlayerProgressionTests`. Rank still shows **Unranked**. |
| Privacy (T16) | Only friends see presence. Friend lookup uses the public display name, never the private username (architecture deviation recorded). Friends responses are `no-store`. Avatar `GET` returns a preset for any id, so it does not reveal whether an account exists. Friend links are included in the export and removed on deletion (privacy.md). No new logging of names or ids. |
| Validation (T13) | Avatars accept allow-listed values only. Preferences reject invalid bodies. Display names are capped by the existing profile rules. |

**Low items:**

| ID | Severity | Item | Decision |
|---|---|---|---|
| R-08 | Low | `PUT /friends/blocks/{id}` answers 404 for an id without an account and 204 for an account. A caller who already knows a player id, for example from a lobby, can tell guests from accounts. | Ids are random GUIDs that only appear to players in the same lobby. Account status is not sensitive, and the call needs a signed-in account and is rate limited. |
| R-09 | Low | **Fixed after the review.** Guest linking Case C moved the account first, then the avatar and the friend links, with no shared transaction; a crash in between left those on the old player id. | The account move now also records `PendingMoveFrom`. The next sign-in or `/auth/me` finishes the idempotent avatar, friend and session moves and clears it. Deleting the account removes the previous player's data too. Tests: `AnInterruptedGuestLinkIsFinishedAtTheNextSignIn`, `DeletingAnAccountWithAnInterruptedLinkRemovesThePreviousPlayersData`. |
