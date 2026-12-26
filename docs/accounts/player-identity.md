# Player identity, guests, linking, profiles and statistics

## 1. User vs Player (decision D5)

- **User** – an authentication account (ASP.NET Core Identity). It holds private data: email, password hash, security stamp, lockout state.
- **Player** – the in-game identity. It exists for guests **and** registered players. It holds public data: display name, avatar.
- A Player can exist without a User. A User owns **exactly one** Player.
- Match history and statistics always reference **`PlayerId`**, never `UserId`.

### Conceptual schema (adapt names to the existing schema found in F067)

```
AspNetUsers (Identity)                    Players
───────────────────────                   ──────────────────────────────
Id (PK, GUID, server-generated)    1 ─ 0..1  Id (PK, existing type)
Email, NormalizedEmail (unique)           UserId (FK → AspNetUsers.Id, NULL for guests, UNIQUE where not null)
EmailConfirmed                            DisplayName, NormalizedDisplayName (UNIQUE where UserId is not null)
PasswordHash, SecurityStamp,              Avatar (allow-listed values, F062)
ConcurrencyStamp                          CreatedAt, DisplayNameChangedAt
AccessFailedCount, LockoutEnd,            RowVersion (concurrency token)
LockoutEnabled, TwoFactorEnabled
CreatedAt, AccountStatus                  GuestCredentials (existing per F033, or added in F069)
(Active | Blocked | PendingDeletion)      ──────────────────────────────
                                          Id, PlayerId (FK), SecretHash, CreatedAt, LastUsedAt, ExpiresAt, RevokedAt
AuthSessions (authentication.md §5)
EmailOutbox (operations.md)               Matches (existing, F038)
SecurityEvents (security.md §9)           MatchId, GameMode, StartedAt, FinishedAt, MatchStatus, Winner…
DataProtectionKeys (operations.md)        MatchParticipants (existing, F038)
                                          MatchId, PlayerId (FK → Players), Score, Result, (RatingChange – F040)
                                          PlayerStatistics (ONLY if it already exists – see §5)
```

### Current schema (F067 audit)

Real tables after F070 (PostgreSQL, raw Npgsql, versioned migrations in `backend/WordGame.Infrastructure/Database/Migrations`; see [audit.md](audit.md) §12–§13):

```
players                                   player_accounts
───────────────────────                   ──────────────────────────────
id uuid PK                         1 ─ 0..1  id uuid PK (account id)
display_name text NULL                    player_id uuid NOT NULL UNIQUE (FK → players.id)
normalized_display_name text NULL         username_normalized text NOT NULL UNIQUE (private login name)
  (unique where not null)                 version bigint NOT NULL
display_name_changed_at timestamptz NULL  data jsonb NOT NULL (password hash, recovery code
created_at timestamptz NOT NULL             hashes, deletion state; a pre-F062 face
version bigint NOT NULL                     avatar may remain, unused)
avatar jsonb NULL (F062, migration 0007)
                                          online_match_history
deleted_players                           match_id uuid PK (idempotency key)
player_id uuid PK (deletion tombstone)    completed_at timestamptz NOT NULL
                                          player_one / player_two uuid NOT NULL (no FK;
data_protection_keys                        indexed with completed_at DESC)
friendly_name text PK, xml, created_at    result jsonb NOT NULL (OnlineMatchHistory)

auth_sessions (F069 guest_credentials, generalized in F070)
id uuid PK, player_id uuid NOT NULL (FK → players.id), kind 'guest'|'account', persistent bool,
secret_hash bytea NOT NULL UNIQUE (SHA-256, 32 bytes), created_at, last_seen_at, expires_at timestamptz NOT NULL,
absolute_expires_at, revoked_at timestamptz NULL, revoked_reason text NULL, device_label text NULL (≤ 64)

schema_migrations (version PK, name, applied_at)
```

**Round details (F063).** Online records in `online_match_history.result` also keep `StartedAt` and `Rounds`: category, bidder, bid, risk, caller, outcome, the submitted words with their status, and points per player. This is additive JSON, so there is no migration. Older records have `Rounds = null` and the detail view shows a summary only. Anonymization replaces the deleted player's id in rounds as well. `GET /api/v1/players/me/matches/{id}` reads only the caller's own history (404 otherwise) and names players by seat and public display name, never by PlayerId. Party records do not store rounds.

**Avatar (F062).** `players.avatar` holds `{ skin, hair, shirt, hairStyle, hat }`. The server accepts only the exact values in `shared/avatar-options.json`, the file the client imports too. A player without a stored avatar gets a stable one derived from its PlayerId, so guests and accounts read it from one place and registration (Case A) needs no copy. In Case C, the account's stored avatar and its friend links move to the linked player after the display name. The account move records `PendingMoveFrom`, so if the process stops in between, the next sign-in or `/auth/me` finishes these idempotent moves. Migration 0007 is additive: it copies the closest pixel avatar for accounts that had a face avatar and leaves `player_accounts.data` unchanged. Lobby and game player payloads include the avatar.

Since F069, `players` also holds a row for every guest created after that deploy. Match players have no FK because guests created before F069 have no row. Deleting an account keeps its `players` row and clears the public name. Planned later: account sessions (F070) and security events (F070). There is no `AspNetUsers` or outbox table (decisions D3, D10).

### Constraints and delete rules
- Unique: `AspNetUsers.NormalizedEmail`; `Players.UserId` (filtered: not null); `Players.NormalizedDisplayName` for registered players (filtered: `UserId` not null); `MatchParticipants (MatchId, PlayerId)`.
- `Players.UserId` → `AspNetUsers.Id`: **`ON DELETE SET NULL`**. Never cascade-delete players or matches when a user is deleted; deletion is handled explicitly ([privacy.md](privacy.md)).
- `MatchParticipants.PlayerId` → `Players.Id`: **restrict**. A player who has participated in a match is anonymized, never deleted.
- Add indexes for `MatchParticipants (PlayerId, MatchId)`, for `Matches (FinishedAt, MatchId)` to support history pagination, and for `AuthSessions (UserId)`.
- An "at most one active player per user" rule follows from the unique `Players.UserId`.

## 2. Display names

| Rule | Value |
|---|---|
| Length | 3–20 characters after trimming |
| Allowed | Letters (Unicode letters allowed), digits, `_`, `-`, `.`, and single spaces. No leading or trailing punctuation. |
| Normalization | NFKC, then upper-invariant, for `NormalizedDisplayName` |
| Uniqueness | Case-insensitive, among **registered** players, enforced by the DB constraint (safe under concurrent requests) |
| Reserved | `admin`, `moderator`, `mod`, `system`, `support`, `wordgame`, `guest` and variants. The list lives in one config file. |
| Guests | Server-generated names such as `Guest_4821`; not unique and not reserved for them |
| Changes | Registered players may change the name at most once every 30 days. Allow a free change within 24 h of registration. |
| Rendering | Always rendered as text (React escapes it). Never used in HTML or URLs without encoding. |
| Not | The display name is never an email, never a login identifier, and never shown together with the email in public. |

## 3. Guest identity lifecycle

The existing guest system (F033, #35) is reused. F069 verifies and, if needed, completes these rules:

1. **Creation:** the first visit gets a Player (`UserId = null`) and a **guest credential**: at least 128 bits from a CSPRNG, opaque.
2. **Transport:** an HttpOnly, Secure, SameSite cookie (for example `__Host-wg.guest`), or the existing secure mechanism. Never in URLs, never in `localStorage` if that can be avoided, and never logged.
3. **Storage:** the server stores **only a hash** (SHA-256 is appropriate for high-entropy random tokens) together with `PlayerId`, `ExpiresAt` and `RevokedAt`.
4. **Authentication:** the server finds the player **by the credential**, never by a PlayerId sent by the client. A PlayerId is an identifier, not proof of ownership.
5. **Expiry:** sliding idle expiry (for example 90 days). Expired credentials are revoked, and the player record remains for other players' history.
6. **Upgrade:** when the guest is linked to an account, the guest credential is **revoked**, the guest cookie is cleared, and the session is rotated to the account session.
7. **Loss:** if the guest credential is lost (cleared cookies, another device), the guest history **cannot be recovered or claimed**. This is documented in the UI ("Create an account to keep your progress across devices").

### Implementation (F069)

- The browser holds one cookie, `__Host-wg.auth` since F070 (`wg.auth` in local HTTP development; HttpOnly, `Secure` outside Development, `SameSite=Lax`), containing a Data Protection-encrypted ticket. The only claim trusted from it is the credential: 32 bytes from `RandomNumberGenerator`, base64url. The player and session are resolved from the credential on every request (`PlayerAuthentication.OnValidatePrincipal`); any other claim in the ticket is replaced.
- `auth_sessions` stores only the SHA-256 hash; lookup is by hash. Guest expiry is a 90-day sliding window, written at most once an hour; the cookie is reissued when the window moves. Expired and revoked guest rows are purged hourly by `AuthSessionMaintenanceWorker`.
- `IGuestSessionStore.RevokeAllAsync(playerId)` is the `RevokeGuestCredential(playerId)` operation. Revocation also ends the player's open SSE streams.
- Registration revokes every session of the player (including copies of the guest cookie) and issues a new account session (stored in `auth_sessions` since F070, see [authentication.md](authentication.md) §5).
- Authenticated sessions are cached in process and revalidated against the database every 5 minutes (F070).
- Existing guests: before F069 guest sessions lived only in memory and ended at every restart, so no stored credential exists to migrate. A guest whose cookie predates the F069 deploy gets a new guest identity, as after any earlier restart; recorded match history is kept.

## 4. Guest → account linking (decision D6, D7)

Linking only **sets `Players.UserId`**. Matches and statistics are never copied, moved or re-counted.

### Proof of control (always both)
- **Guest:** a valid, unrevoked guest credential in the current request (§3).
- **Account:** a freshly authenticated account session (registration in the same transaction, or a login within `RecentAuth`).
- Never link based only on a PlayerId, email address or anything else taken from the request body.

### Linking policy

| Case | Situation | Result |
|---|---|---|
| A | A guest registers a new account | The guest player becomes the account's player (same PlayerId), in the registration transaction. |
| B | A guest logs into an existing account; the guest player has **no completed matches** | Switch to the account's player. The guest player stays unlinked; its credential is revoked. |
| C | A guest logs into an existing account; the guest **has completed matches** and the account's player has **none** | Offer "Keep your guest progress?". After explicit confirmation and `RecentAuth`, the guest player becomes the account's player, and the empty old player is detached (UserId set to null; it is retained only if it is referenced). |
| D | Same as C, but **both** have completed matches | **No merge in v1.** Keep the account's player; the guest history stays with the guest identity. Show an explanation. Merging two histories is a separate future ticket with its own requirements and tests. |
| E | The guest player is already linked to another account | Reject (`409`, generic message). Write a security event. |

Rationale for D: merging two histories risks double counting, identity hijacking, and rating manipulation once ranked play exists. A link must also never transfer earned rating between identities. Since rating belongs to the player, Case C is allowed only because the account's player has nothing to lose.

### Technical requirements
- One `PlayerLinkService` is used by registration (Case A) and by `POST /api/auth/link-guest` (Cases B–E).
- Each link runs in **one transaction**: re-read both players, check the case, set `UserId`, revoke the guest credential, write a `SecurityEvent` (`GuestLinked`), and commit.
- Concurrency: the unique `Players.UserId` constraint plus the `RowVersion` check. A losing concurrent request receives the committed result.
- Idempotency: repeating the same link returns the same result without changes.
- Failure rolls everything back. The guest player, its credential and its history are untouched.
- After commit: rotate the session ([authentication.md](authentication.md) §5).

### Implementation (F072)

The schema has no `Players.UserId`: an account points at its player (`player_accounts.player_id`, unique). Linking therefore moves the account's `player_id` to the guest player; matches and statistics stay keyed by PlayerId and are never copied.

- `PlayerLinkService` (`backend/WordGame.Api/Authentication`) decides the case from fresh reads (account lookups and Online history), never from request fields. Registration uses it for Case A.
- **Login** from a guest session classifies the guest. Case B: silent. Case C: the login succeeds and returns `link: { outcome: "offer", intentId }`. Case D: the login needs `confirmDiscardGuestHistory` and returns `link: { outcome: "kept-separate" }`. Case E: `409` with a generic message and `GuestLinkRejected`.
- **Case C intent:** the login request proves control of both the guest (its credential) and the account (the password). It creates a single-use, 128-bit intent held in memory, bound to the account and to the new session, valid for 10 minutes. `POST /api/v1/accounts/link-guest { intentId, confirm: true }` requires `RecentAuth`, antiforgery and `auth-link`. It re-checks the case and revokes every remaining guest credential. Then `TryMovePlayerAsync` moves the account and its display name to the guest player in one transaction, guarded by the version and the unique `player_id`. After that, all sessions of the previous (now unlinked, empty) player are revoked, a new session is issued, and `GuestLinked` is written. Repeating a completed link returns the same result; a concurrent duplicate from the same session receives the committed result.
- **Failure** before the move changes nothing. The guest's current credential was already rotated by the login.
- **Limitations:**
  - Intents live in process memory, so a restart or deploy drops open offers. The player can log out, return as the guest and log in again, as long as the guest credential still exists on the device.
  - When the player declines a Case C offer, or after a Case D login, this browser no longer holds the guest credential. The guest's games stay with that guest identity and cannot be added later. The UI says so before and after login.
  - Linking logs out the account's other devices, because their sessions belong to the previous player.

## 5. Statistics and match history

- **Single source of truth:** match records (`Matches` + `MatchParticipants`) produced by the server-authoritative engine. F038 (#40) already provides Online statistics and history on the backend. **Reuse its services and queries.**
- If F038 stores aggregates (for example `PlayerStatistics`), they must be updated in the same transaction as the match result, idempotently (a match id is counted once, enforced by a unique key). There must be a documented re-computation job that rebuilds the aggregates from match records.
- Never add a second, competing statistics store. Never calculate authoritative numbers in the frontend.
- Match recording is **idempotent**: retries or duplicate events for the same match id never create a second record or a second increment.
- Party and other unranked matches never affect rating (F040).
- History API: cursor pagination ordered by `(FinishedAt DESC, MatchId DESC)`, page size 20 (maximum 50). Never load the full history to calculate totals.

## 6. Player profile

| Section | Content | Source |
|---|---|---|
| Header | Avatar, display name, "Member since" (accounts), verification badge (private view only) | Players / Users |
| Statistics | Games played, wins, losses, draws (if the game supports them), win rate, total score (if relevant), successful and failed bluff challenges (if recorded) | F038 |
| Rank | The real rank or rating from F040, otherwise **Unranked**. Win rate is not rank. | F040 |
| Recent matches and history | Mode, opponents, date, result (W/L/D), score, rating change (only with F040) – paginated | F038 |
| Party | Only if persistent Party records exist (F076); otherwise an "unavailable" state | F076 |
| Settings | Link to Account Settings | – |

- `GET /api/players/me` returns the **private** view (owner only). Public profiles do not exist in v1. If they are introduced, their fields must be defined explicitly and must never include the email address.
- States to handle: loading, empty (no matches), error, very long names, guests (with the "create an account" prompt), unverified accounts, and deleted opponents (shown as "Deleted player" – [privacy.md](privacy.md)).
- Visual reference: `design/wordgame-pixel-design/reference/MyProfile.dc.html`. Show Unranked until F040 exists; the level and XP bar come from F065 and are not a rank, and hide the Friends tab until F066 exists.

### Implementation (F075)

- `GET /api/v1/players/me` returns `{ id, kind: guest | account, displayName, avatar, memberSince, rank: { status: "unranked" } }`. `GET /api/v1/players/me/statistics` is the F038 calculation, unchanged. `GET /api/v1/players/me/matches?cursor=&limit=` returns `{ items: [{ matchId, mode, finishedAt, result, score, reason, opponents: [{ displayName, score }] }], nextCursor }`. The page size is 20 by default and at most 50. The opaque cursor encodes `(FinishedAt, MatchId)`, and `IOnlineStatisticsStore.GetHistoryPageAsync` reads one keyset page per request.
- All three use the `Player` policy and the `general` rate limit. They are `no-store` and resolve the player from the session only; there are no player id parameters. Opponents appear only by display name ("Deleted player" after deletion), never by PlayerId. There is no write route, so clients cannot submit statistics, results or rank.
- The profile page works for guests and accounts. It shows the display name (never the private username), Unranked, the statistics and incremental history; Party history was added in F076 (§7). Guests get a dismissible account prompt; without a session, the page invites the player to play or sign in. There is no unverified-email banner (D10).
- The older offset-based `/players/me/history` stays for the data export and compatibility.

## 7. Party history (Phase 10, F076)

Party history is shown **only** if Party matches are actually stored on the backend. Never infer or fabricate Party matches.

**Decision (F076, approved by the owner 2026-12-05): store finished Party matches, minimally.**

- **Stored:** match id, finish time, end reason, and for each participant the PlayerId, display name at play time, score, result and bluff-call counts. Lobby codes, invite links, settings, chat and other free text are never stored.
- **Visibility:** only the players who took part. Every read resolves the player from the session and goes through that player's participant row. There is no public or shared Party history.
- **Retention:** the same as Online history. Records are kept until the player deletes their account.
- **Deleted accounts:** the player's participant row is removed and their entry in other players' matches becomes "Deleted player". Other players' results are unchanged. A tombstone covers matches recorded later.
- **Statistics:** Party results are calculated and shown separately from Online (`mode=party`). They never change Online statistics, rating or rank.

### Implementation (F076)

- Party matches are recorded by `InMemoryGameSessionStore` on the same authoritative completion path as Online, before completion is published, and idempotently by match id. `OnlineMatchHistory.From(session, MatchFormat.Party)` builds the record.
- Storage uses `IPartyHistoryStore`. Postgres (`0006_party_match_history.sql`, additive) has `party_match_history` with one JSON result per match, plus `party_match_participants (match_id, player_id, completed_at)` for participant-only keyset reads. `online_match_history` keeps its fixed two-player columns, so Party gets its own tables. In development, the JSON store uses a separate directory (`Statistics:PartyDirectory`).
- `GET /players/me/matches?mode=online|party` and `GET /players/me/statistics?mode=online|party` default to `online`; any other value returns 400. The account export includes `partyHistory`, and account deletion anonymizes both histories.
- The profile has Online and Party tabs, each with its own statistics and incremental history.

## 8. Ranking

- Until the ranking system (F040, #42) exists, every player is shown as **Unranked**. No hard-coded, placeholder or frontend-calculated rank or rating.
- When F040 exists, the backend owns rating calculation, thresholds, placements, eligibility, rating changes, ranked matchmaking, leaderboards (F079) and season resets. Clients can never change them. Anti-cheat, boosting and duplicate-result protection are F040 requirements.
