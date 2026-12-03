# F067 – Architecture audit (accounts phase 1)

Status: audit of `main` at `073812f` (after #115 and #116). Facts only; every claim points to code. Paths are relative to `backend/` unless they start with `frontend/`, `docs/` or a root file.

**Headline:** a working account system already exists (F058, #115), but it does not use the stack these documents assume. There is no ASP.NET Core Identity user store, no EF Core, no email, no `Players` table and no database-backed sessions. Accounts use a **username**, a password hashed with Identity's `PasswordHasher`, and hashed recovery codes. They are stored as JSON documents in hand-written PostgreSQL tables, and sessions live in process memory. The deviations list (§12) must be reviewed by the owner before F068 (#118) starts.

## 1. Player identity

| Fact | Evidence |
|---|---|
| There is no `Player` entity or table. A player is a bare `Guid PlayerId` that exists only inside sessions, lobbies, games, accounts and match records. | `WordGame.Application/Sessions/GuestSession.cs:4`; no `players` DDL anywhere in `WordGame.Infrastructure/` |
| `WordGame.Domain/Player.cs` is the in-game roster entry (PlayerId + per-match display name, max 32 chars, no control characters). It is not persisted on its own. | `WordGame.Domain/Player.cs:5-17` |
| Guest creation: `POST /api/v1/guests` mints `PlayerId = Guid.NewGuid()` if the request has no valid cookie, issues a session and signs in. A caller that is already signed in keeps its PlayerId. | `WordGame.Api/Endpoints/GuestEndpoints.cs:22-37` |
| Key type: `uuid` / `Guid` everywhere. | `GuestSession.cs:4`, Postgres DDL (§5) |
| Display names are **per lobby / per matchmaking search**, supplied by the client in `CreateLobbyRequest`, `JoinLobbyRequest` and `JoinMatchmakingRequest`. They are not tied to the player or the account. The account `Username` is separate. | `WordGame.Api/Contracts/V1/LobbyContracts.cs:5-6`, `MatchmakingContracts.cs:3` |
| Avatars: accounts store `PlayerAvatar` in the account document. Guests use the in-memory `GuestAvatarStore`, which expires entries. Values are allow-listed on write. | `WordGame.Application/Accounts/PlayerAccount.cs:101-106`, `WordGame.Api/Endpoints/PlayerAvatarEndpoints.cs:8-23, 53-60` |

## 2. Guest credential and authentication

| Fact | Evidence |
|---|---|
| One authentication scheme: ASP.NET Core **cookie authentication**, cookie `wordgame.player`, `HttpOnly`, `SameSite=Lax`, `Secure=Always` outside Development, 1-day **absolute** expiry (no sliding). 401/403 instead of redirects. | `WordGame.Api/Authentication/PlayerAuthentication.cs:17-44` |
| The cookie is a Data Protection-encrypted auth ticket holding two claims: `NameIdentifier = PlayerId` and `wordgame.session = SessionId`. | `GuestEndpoints.cs:28-33`, `PlayerAuthentication.cs:9` |
| Every request re-validates the ticket: the session must exist in the store and its `PlayerId` must match the claim, otherwise the principal is rejected. | `PlayerAuthentication.cs:25-34` |
| Session store: `InMemoryGuestSessionStore`. Session ID = `Guid.NewGuid()`, 1-day expiry, revocation via `CancellationTokenSource` (which also ends open SSE streams). **Nothing is hashed or persisted; a restart logs everyone out.** | `WordGame.Infrastructure/Sessions/InMemoryGuestSessionStore.cs:10-77`, `Program.cs:61` |
| The same session type serves guests and account holders. "Logged in" means "a session whose PlayerId has a `PlayerAccount`". | `WordGame.Api/Authentication/AccountSecurity.cs:73-90`, `AccountProfileEndpoints.cs` |
| Login issues a new session and revokes the current one (rotation). **Registration does not rotate**: the guest session simply becomes the account session. | `AccountSecurity.cs:73-82`, `AccountAuthEndpoints.cs:41-67` |
| Data Protection: **default configuration**; the key ring is not persisted, and there is no `SetApplicationName`. In the container the keys live on the ephemeral file system, so cookies become unreadable after a redeploy. Today that is masked by the in-memory sessions. | `Program.cs:51-57` (only a test override) |
| Middleware order: exception handler → static files → status-code pages → CORS (Development only) → authentication → authorization → rate limiter. Endpoint routing is implicit (minimal APIs). | `Program.cs:150-189` |
| CSRF: no antiforgery tokens. `SameOriginWriteFilter` rejects a write whose `Origin` header is present and foreign; **requests without an `Origin` header pass**. JSON-only bodies (strict `UnmappedMemberHandling.Disallow`) plus `SameSite=Lax` are the remaining layers. | `WordGame.Api/Authentication/SameOriginWriteFilter.cs:8-29`, `Program.cs:36-43` |
| Password hashing: `PasswordHasher<PlayerAccount>` from ASP.NET Core Identity (PBKDF2), with a dummy verification for unknown usernames to equalize timing. Username `^[A-Za-z0-9_]{3,24}$`, password 12–128 characters. | `AccountSecurity.cs:16-36` |
| Recovery: 8 recovery codes of 160 random bits each, stored as SHA-256 hashes and compared in constant time; reset grants are held in memory. | `AccountSecurity.cs:38-58`, `WordGame.Api/Authentication/RecoveryGrantStore.cs` |
| One global `SemaphoreSlim` serializes register, login, recovery, password and deletion operations, which assumes a **single instance**. | `AccountSecurity.cs:18` |

### Where the client supplies identity

| Input | Trusted? | Evidence |
|---|---|---|
| Acting PlayerId | **Never** taken from the body. Always `ClaimTypes.NameIdentifier` from the validated cookie. | `WordGame.Api/Endpoints/LobbyRequests.cs:11`, `OnlineStatisticsEndpoints.cs:18,29` |
| `RemoveLobbyPlayerRequest.PlayerId` | A *target*, not an identity. The domain checks the actor's host permission. | `Contracts/V1/LobbyContracts.cs:15`, `WordGame.Application/Lobbies/LobbyPlayerService.cs:21-22` |
| `GET /api/v1/players/{playerId}/avatar` | Any authenticated caller can read any player's avatar (public, allow-listed data only). | `PlayerAvatarEndpoints.cs:38-50` |
| Display names | Client text, validated for length and control characters; never used for authorization. | `WordGame.Domain/Player.cs:15-19` |

Credentials in URLs or logs: the session cookie never appears in a URL. Lobby invite codes and spectator codes do appear in URL paths (`SpectatorEndpoints.cs:15`), but they are lobby capabilities, not player credentials. Logs record endpoint names and operation types only, never usernames or IDs (`LobbyRateLimiting.cs:53-57`, `AccountAttemptLimitFilter.cs:54`). In production, exceptions are logged by type only (`WordGame.Api/Errors/SafeErrorLogging.cs`).

## 3. Multiplayer identification and reconnection (F033)

- Every gameplay, lobby and matchmaking endpoint requires the cookie; the actor comes from the claim (`LobbyRequests.cs:11`, `GameActionEndpoints.cs:13`).
- Realtime transport is **SSE**, not SignalR or WebSockets. Each stream is linked to `session.Revoked`, so revoking a session closes its streams (`WordGame.Api/Synchronization/GameEventStream.cs:16-18`, `LobbyEventStream.cs:14-17`, `MatchmakingEventStream.cs:16`, `GameSynchronizationEndpoints.cs:57-59`).
- Reconnection: the same cookie means the same PlayerId, so a player can reopen the stream. A Party lobby tracks connection IDs and `DisconnectedAt` per member (`WordGame.Domain/LobbyRoster.cs:5, 63, 78`). The grace periods are configured in `Program.cs:73-77, 107-110`.
- All of this state is in memory: `InMemoryLobbySessionStore`, `InMemoryGameSessionStore`, `InMemoryMatchmakingQueueStore` (`Program.cs:61-111`).

## 4. Match recording

- Only **Online** matches are recorded. `OnlineMatchHistory.From` returns null unless the game is completed and `Format == Online` (`WordGame.Application/Statistics/OnlineMatchHistory.cs:18-30`).
- Recording happens inside the session store's commit: the result is persisted **before** the new version is published, and a failure leaves the update retryable (`WordGame.Infrastructure/Sessions/InMemoryGameSessionStore.cs:103-110, 202-207`).
- Idempotent by match ID: Postgres uses `ON CONFLICT (match_id) DO NOTHING` (`PostgresOnlineStatisticsStore.cs:30`); the JSON store skips an existing file (`JsonOnlineStatisticsStore.cs:21`).
- Tables: one `online_match_history` row per match. There is **no** `Matches` / `MatchParticipants` split and no aggregate table (§5 of this file).

## 5. Statistics and history (F038)

- Endpoints: `GET /api/v1/players/me/statistics` and `GET /api/v1/players/me/history?offset&limit` (limit 1–50) (`OnlineStatisticsEndpoints.cs:10-37`). The account profile reads the same store (`AccountProfileEndpoints.cs:58-62`).
- **No stored aggregates.** Statistics are computed on every request from the player's full history (`OnlineMatchHistory.cs:35`, `OnlineStatisticsEndpoints.cs:21`).
- **History loads every row and pages in memory** (offset pagination, `Skip/Take`) (`OnlineStatisticsEndpoints.cs:33-41`). The query `WHERE player_one = $1 OR player_two = $1` has **no index** on those columns (`PostgresOnlineStatisticsStore.cs:42-55, 117-123`).
- Deletion anonymizes the player in stored results and writes a `deleted_players` tombstone (`PostgresOnlineStatisticsStore.cs:74-90`, `JsonOnlineStatisticsStore.cs:62`).

## 6. Party Mode history

**Party matches are not persisted.** Lobbies and Party games exist only in memory, and `OnlineMatchHistory.From` rejects non-Online formats (`OnlineMatchHistory.cs:20`). `docs/architecture.md` (Optional player accounts) also says there is no Party history store. This is the input for F076 (#126): it starts from zero.

## 7. Database

- Provider: PostgreSQL via **raw Npgsql** with parameterized SQL. There is no EF Core and no `DbContext` (`Program.cs:84-93`, `WordGame.Infrastructure/*/Postgres*.cs`).
- Connection: `ConnectionStrings:Statistics` (env `ConnectionStrings__Statistics`), forced to `SslMode=VerifyFull`. It is required in production on Render (`Program.cs:78-91`, `render.yaml`).
- Without a connection string, file-based JSON stores are used (dev and tests) (`Program.cs:94-100`).
- **There is no migration tooling.** Each store runs `CREATE TABLE IF NOT EXISTS` at first use **with the runtime connection**, so the runtime DB user needs DDL rights (`PostgresPlayerAccountStore.cs:94-111`, `PostgresOnlineStatisticsStore.cs:109-130`). The runtime user's actual privileges are not visible in the repository.

## 8. Hosting

- Render web service, Docker, free plan, `numInstances: 1`, region Frankfurt, health check `/health` (`render.yaml`).
- **Same origin:** the Dockerfile builds the frontend into `wwwroot` and the API serves it; `VITE_API_BASE_URL` is empty in production (`Dockerfile`, `Program.cs:151-152, 194`, `frontend/src/services/api/config.ts:2`). No cross-site cookie analysis is needed for F070.
- Development is cross-origin but same-site (`localhost:5173` → API), using credentialed CORS for the configured origins only (`appsettings.Development.json`, `Program.cs:137-143`).
- TLS terminates at Render's proxy. There is **no `UseForwardedHeaders`**: `Request.Scheme` is `http`, and `RemoteIpAddress` is the proxy. The same-origin check uses `RENDER_EXTERNAL_URL` or `Public:Origin` instead (`SameOriginWriteFilter.cs:17-19`).
- The file system is ephemeral (container), which affects Data Protection keys (§2).

## 9. Rate limiting, errors, logging (F041)

- Fixed-window limiters per remote IP for guest, lobby, matchmaking, gameplay, account and recovery policies. Behind Render every client shares the proxy IP, so these are proxy-wide backstops (`WordGame.Api/Authentication/LobbyRateLimiting.cs:48-92`).
- Per-username account limiter: 10 login attempts or 5 recovery attempts per minute, in memory (`AccountAttemptLimitFilter.cs:18-32`). There is no Identity lockout.
- Errors: RFC 7807 ProblemDetails through `ApiProblems` and `GlobalExceptionHandler`; unknown `/api` routes return problem JSON (`Program.cs:35, 49, 150-162`).
- Logging: console and debug providers only; no structured security-event store (`Program.cs:31-33`).

## 10. Tests

- Backend: xUnit with `Microsoft.AspNetCore.Mvc.Testing` (`WordGameApiFactory`). The integration tests use the **JSON stores in a temporary directory**; **no test exercises the Postgres stores** (`WordGame.Api.Tests/Fixtures/WordGameApiFactory.cs:18-19`).
- Frontend: Vitest (unit, component, API client) and Playwright end-to-end tests (`frontend/package.json`, `frontend/tests/`, `tests/e2e/`).

**Regression suite for guest play and match recording** (must stay green in every account ticket):
`WordGame.Api.Tests/GuestSessionTests.cs`, `PlayerAccountTests.cs`, `OnlineStatisticsTests.cs`, `OnlineSecurityTests.cs`, `OnlineDisconnectionTests.cs`, `PartyReconnectionTests.cs`, `LobbySecurityTests.cs`, `CoreGameplayFlowTests.cs`; `WordGame.Infrastructure.Tests/GuestSessionStoreTests.cs`, `PlayerAccountStoreTests.cs`, `OnlineStatisticsTests.cs`, `GameSessionStoreTests.cs`; `frontend/tests/guest-session.test.ts`.

## 11. Earlier issues

| Issue | Status in code |
|---|---|
| F009 (#11) API contracts | Implemented: versioned `/api/v1`, strict JSON, ProblemDetails (`Contracts/V1/`, `Program.cs:36-43`). |
| F031 (#33) Private lobbies | Implemented: host permissions enforced in the domain (`LobbyPlayerService.cs:21`). |
| F033 (#35) Guest identities | Implemented, but sessions are in memory with a 1-day absolute expiry. There is no hashed, persistent guest credential (§2). |
| F038 (#40) Statistics/history | Implemented for Online only; computed on read with offset pagination (§5). |
| F040 (#42) Ranking | Deliberately postponed (`docs/architecture.md`, Optional ranking decision); the profile shows Unranked. |
| F041 (#43) Abuse protection | Partially: IP and per-username rate limits and same-origin checks. No antiforgery tokens, no forwarded-header handling (§2, §9). |
| F054 (#56) Production secrets | **Open.** The connection string comes from the Render environment; there is no Data Protection key persistence. |

## 12. Deviations from `docs/accounts/` and recommended resolutions

Each resolution keeps every security requirement. **None is applied in this ticket**; the owner decides before F068.

| # | Docs assume | Reality | Recommended resolution |
|---|---|---|---|
| V1 | D3: ASP.NET Core Identity users (`AspNetUsers`, `UserManager`, lockout, security stamp) | Custom `PlayerAccount` document with Identity's `PasswordHasher` only | **Decide:** either migrate to Identity in F068 (largest change, matches docs) or formally keep the custom store and amend D3. If kept: add lockout/backoff, a security stamp (an account `Version` bump that revokes sessions) and tests for each. Either path is secure; migrating later costs more. |
| V2 | D12: email + password login, email verification (F073), email recovery (F074) | **Username** + password; **no email stored**; recovery via saved one-time codes | Amend D12 to "username + password; email optional and not yet collected". Re-scope F073 to "optional verified email" and F074 to "email recovery in addition to recovery codes". Collecting email adds GDPR scope (privacy.md); do it only with a clear need. |
| V3 | D1/operations §4: EF Core + EF migrations, run by a privileged migration user | Raw Npgsql, `CREATE TABLE IF NOT EXISTS` at runtime with the runtime user | Introduce EF Core migrations (or another versioned migration tool) **in F068** before any new tables. Run them as a deployment step with a separate migration connection, then revoke DDL from the runtime user. Keep the existing tables and data (additive migration). |
| V4 | D5: `Players` table, `Players.UserId` nullable FK | No `Players` table; the account document holds `PlayerId` (unique) | Add a `players` table in F068, backfilled from `player_accounts.player_id` plus the distinct player IDs in `online_match_history`. Keep `player_accounts.player_id` unique; this is already 1:1. |
| V5 | D8: server-side sessions in a DB-backed `ITicketStore`, revocable | Server-side, revocable sessions, **but in memory**: lost on restart, single instance only | Move `IGuestSessionStore` to PostgreSQL (store only a hash of the session ID) in F070. Revocation semantics already exist. |
| V6 | §3: guest credential is a CSPRNG token stored only as a **hash**, sliding ~90-day expiry | The guest credential is the session cookie (encrypted ticket); 1-day absolute expiry; nothing persisted | Same fix as V5 (F069/F070). Decide the guest lifetime explicitly; 90 days raises privacy scope (privacy.md retention). |
| V7 | §3.6 / auth §5: rotate the session when a guest becomes authenticated | Login rotates; **registration does not** | Rotate the session after a successful registration (F069/F071) and add a session-fixation test. |
| V8 | operations §2: persisted Data Protection key ring with a fixed application name | Default, ephemeral keys; no application name | Persist keys to the database (or the platform key store) and set `SetApplicationName("WordGame")` in F070, before sessions become persistent. Otherwise every redeploy invalidates all cookies. Belongs to F054 (#56) as well. |
| V9 | security §1: antiforgery tokens (`X-XSRF-TOKEN`) on every cookie-authenticated write | Origin-header check that **allows requests without `Origin`**; JSON-only bodies; `SameSite=Lax` | Add ASP.NET Core antiforgery (F070), or, at minimum, reject unsafe-method requests that lack both `Origin` and `Sec-Fetch-Site: same-origin`. Keep the Origin check as defense in depth. |
| V10 | security §4: `ForwardedHeaders` with known proxies only | No forwarded-header handling; all clients share the proxy IP for IP rate limits | Configure `ForwardedHeaders` with Render's documented proxy networks only, if Render publishes stable ranges. Otherwise keep the per-username limiter as the primary control and document that IP limits are global backstops. |
| V11 | Table names `Matches`, `MatchParticipants`, optional `PlayerStatistics` | One `online_match_history` row per match (`player_one`, `player_two`, JSON `result`) | Keep the current table and reuse it (docs: "reuse F038"). Add indexes on `(player_one, completed_at DESC)` and `(player_two, completed_at DESC)` in the first migration. Normalize into participants only when ranking (F040) needs it. |
| V12 | §5: cursor pagination, page size 20; never load the full history | Offset pagination; loads the entire history; statistics computed by reading every row | Introduce keyset pagination in SQL `(completed_at DESC, match_id DESC)` in F075. Compute statistics with SQL aggregates or an idempotent aggregate table. |
| V13 | Display name on `Players`, unique for registered players | Per-match display name typed by the client; account has a separate unique `Username` | Decide in F068 whether the `Username` doubles as the public display name. If it does, document that it is a login identifier (contradicts §2 "never a login identifier") and accept the enumeration trade-off, or introduce a separate display name. |
| V14 | D10: email outbox table | No email at all | Defer until V2 is decided; no outbox needed without email. |
| V15 | security §9: `SecurityEvents` table | Console logs only | Add a minimal security-event table with the first migration (F068/F070). Log no secrets and no raw IPs beyond what privacy.md allows. |
| V16 | Global gate is fine | `AuthMutationGate` is one process-wide semaphore | Acceptable while `numInstances: 1`. Replace with database constraints and row versions when sessions move to the database (V5). |
| V17 | Integration tests reach the database | No Postgres tests at all | Add Postgres integration tests (for example Testcontainers, or a CI Postgres service) in F068, before any migration ships. |
| V18 | `GET /api/players/me`, `/api/auth/*` routes | Existing routes: `/api/v1/account/*`, `/api/v1/players/me/*`, `/api/v1/guests` | Keep the existing `/api/v1` routes (authentication.md §7: "follow the existing route conventions"). Map each doc route to the existing one in the ticket that touches it. |

## 13. Owner decisions (2026-12-03)

The owner reviewed the deviations and accepted the recommended resolutions. The fixed decisions are updated in [README.md](README.md#fixed-architecture-decisions).

| # | Decision |
|---|---|
| V1 | **Keep the custom `PlayerAccount` store** with Identity's `PasswordHasher`. Add lockout/backoff and a security stamp, with tests (D3). |
| V2 | **Username + password, no email for now.** F073 and F074 are re-scoped: no email verification or email recovery unless email is added later (D10, D12). |
| V3 | **Versioned migrations** run as a deployment step with a separate privileged connection. The runtime user loses DDL rights. Existing data is preserved (D13). |
| V13 | **Username and display name stay separate.** The username is private; the player gets a public display name (D12). |
| Others | The recommended resolutions in §12 are the default plan for the ticket each one names. |
