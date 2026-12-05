# WordGame 2.0 – Architecture

## Overview

WordGame 2.0 is a browser-based multiplayer word-bidding and bluffing game built with React, TypeScript, and ASP.NET Core.

The application supports two game modes:

- **Party Mode:** Private matches for 2–4 players.
- **Online Mode:** Automatic matchmaking for 1v1 matches.

Both modes share the same server-authoritative gameplay engine.

This is the intended product architecture. The current implementation includes domain models/invariants, word validation and [timed challenge submissions](word-challenges.md), local JSON category storage, an in-memory session store, the shared Application [GameEngine lifecycle](game-engine.md), public category metadata endpoints, authenticated [state/SSE synchronization](game-synchronization.md), API contracts, a playable React Party frontend, tests, and CI. F023 adds [guest identity and private waiting-lobby creation](private-lobbies.md). F024 adds [lobby joining and invitations](lobby-joining.md), including a mobile-friendly join screen. F025 adds [host settings, lobby synchronization, and shared-engine startup](lobby-settings.md). F026 adds [lobby readiness, player management, reconnection and host migration](lobby-players.md). F027 adds [playable Party matches, countdowns, results and rematches](party-lifecycle.md). F028 adds [Party reconnection and disconnect handling](party-reconnection.md). The Online interface now supports matchmaking, full six-round matches, reconnect/forfeit outcomes, rematches, queue return, and persistent statistics/history. Both modes advance scored rounds through the shared gameplay worker after three seconds, using engine round/revision guards; Party lifecycle only coordinates lobby results. Further presentation polish remains planned. See [project context](project-context.md) for changing progress.

## Architecture

The application consists of four backend layers:

1. **Domain:** Gameplay entities, rules, state transitions, and scoring logic.
2. **Application:** Use cases, orchestration, game sessions, and multiplayer workflows.
3. **Infrastructure:** Category providers, in-memory storage, persistent repositories, and external integrations.
4. **API:** REST endpoints, SSE notifications, authentication, authorization, and application configuration.

The frontend uses React and TypeScript with feature-based organization.

## Gameplay

The shared game engine handles:

- Match lifecycle and round progression
- Player turns
- Category selection
- Bidding and bluff challenges
- Timed word submissions
- Word validation
- Scoring and win conditions

All gameplay actions are validated by the backend.

## Multiplayer

Party Mode and Online Mode share the same game session infrastructure.

Party Mode handles private lobbies, invitations, host permissions, and custom match settings.

Online Mode handles matchmaking, automatic match creation, and online-specific disconnect and forfeit rules.

The [authenticated FIFO queue](matchmaking-queue.md) creates shared-engine Online games, notifies players via SSE, and starts after both accept. Party and Online creation share an exclusive roster check; pending matches expire or can be declined.

Server-Sent Events notify connected clients about state changes. Clients can retrieve authoritative game state through the API, including after reconnection.

## Data Storage

Categories and accepted answers are initially loaded from local JSON datasets.

Active game sessions are initially stored in memory in a single backend instance. This introduces a known limitation: active matches are lost when the backend restarts.

Completed Online matches are persisted through `IOnlineStatisticsStore`; statistics are derived from those records. Each match ID is recorded once, before completion is published. Development uses immutable local JSON records. Free hosting uses PostgreSQL for durable records because the web container has no persistent disk. Active sessions remain in memory; a restart loses active matches and access to unlinked guest statistics, even though match records survive. Account holders can sign in again to recover their player ID and records. See [deployment](deployment.md).

Storage implementations must remain separate from gameplay rules.

Player XP and levels (F065) are also derived on read from the recorded Online matches (`PlayerProgression` holds the award rules, anti-farming limits and level thresholds). Nothing extra is stored, so a match can never award XP twice, no migration or backfill is needed, and linking keeps XP with the PlayerId. Party matches award no XP. Levels are progression only and never feed ranking (F040).

Friends (F066) are directed rows in `friend_links` (request, friend per direction, block), keyed by PlayerId and moved with the account on guest linking (Case C). Every change between two players runs under a per-pair advisory lock, so crossing requests, accepts and blocks cannot interleave. **Deviation from F066's "send by exact username":** the login username is private (decision D12), so requests use the exact public display name, which is unique. Unknown names and requests to a player who blocked the sender return the same "pending" response; requests from blocked players are stored but never shown to the blocker. Presence and lobby invites live in memory. An invite only delivers the lobby's ordinary code, and joining still goes through the normal lobby checks. "Friends can invite me" is a synced preference (default on).

## Optional player accounts (F058)

An account is a recoverable identity layered on the existing guest session system. Registration requires a verified guest cookie and stores a separate server-generated account ID linked to that guest's `PlayerId`. Completed Online matches already refer to the player ID, so linking does not copy, recalculate, or duplicate history. Signing in on another device issues a new one-day session for the same player ID; sessions remain in memory and require login again after a backend restart. Party and casual Online play remain available without an account. There is no Party history store or ranking calculation; the profile displays **Unranked**.

`IPlayerAccountStore` stores accounts as a local JSON snapshot in development or in the existing PostgreSQL database for deployment. Versioned migrations (F068; [deployment](deployment.md#database-migrations-f068)) create `player_accounts` with unique account ID, player ID, and normalized username, a `players` row per account (one-to-one through a unique foreign key), and the Data Protection key table; `online_match_history` remains keyed by its existing match ID. The runtime stores never change the schema. Usernames are case-insensitively unique, use 3–24 ASCII letters, digits, or underscores, and are separate from match display names. Accounts store a password hash and hashes of one-time recovery codes, without email or public account lookup. Password verification uses ASP.NET Core Identity's password hasher. Mutating account routes retain the same-origin cookie protection and use rate limits; see [API contracts](api-contracts.md).

Login attempts are limited per normalized username and recovery starts per normalized username after JSON binding. Larger proxy-wide limits remain a backstop, so Render's shared proxy address does not impose a five-attempt limit on every player combined. Neither limit trusts an unverified forwarded-IP header.

Accounts and their recovery information remain until deletion. Verified saved recovery codes do not expire, but each is single-use; password-reset grants expire after ten minutes and are single-use. Online match history currently has no automatic expiry, including records from guests who lose their cookie. Account deletion revokes sessions, removes account credentials, and anonymizes that player's identity in retained opponents' match records; a deletion marker prevents late match writes from restoring it. The opponent's match result remains. A deletion interrupted after it is marked pending is retried by the backend. The app does not create its own backups; any database restore must be checked against deletions made after the backup and reconciled before the service is reopened. Provider-managed backup expiry follows the hosting provider's policy. These retention and restore limits should be reviewed before claiming full privacy-law compliance.

The planned account, security, and privacy specification for follow-up work is in [docs/accounts/README.md](accounts/README.md). The F067 [audit](accounts/audit.md) compares it with this implementation. The owner decided (2026-12-03) to keep the username-based `PlayerAccount` store without email, keep the private username separate from a public display name, and introduce versioned migrations with a separate privileged migration connection.

## Optional ranking decision (F040)

**Decision: postpone ranked mode beyond the initial public release.** Keep one casual FIFO queue. Current guest identities cannot recover progression after expiry, reset, cookie loss, or restart; persistent match records alone do not solve that. We also have no population measurements demonstrating that separate queues can sustain acceptable waits. Ranking would add integrity, balancing, and operational work before the complete Online release flow is validated.

Revisit after the Online review/release tests pass, persistent identities support recovery and revocation across restarts, and measured concurrent players, queue waits, and match completion rates justify a competitive queue. Set measurable queue-wait/population targets from that evidence before enabling it; do not assume launch traffic. Require protection against identity resets, repeated-opponent boosting, and deliberately abandoned matches.

Future implementation requirements, not enabled behavior:

- **Identity:** a durable server-owned player ID linked to a recoverable identity, independent of display name and transient guest-session ID. Casual guests remain supported; ranked participation requires the recoverable identity. Never transfer ratings by matching names.
- **Rating choice:** prefer simple Elo for a first implementation: update = K × (actual score − expected score), with actual score 1 for a win, 0 for a loss, and 0.5 for a draw. Both updates use pre-match ratings. Glicko-2 additionally models rating uncertainty and volatility, useful for newcomers/inactivity but requiring more state and calibration. Start with Elo unless observed results justify that complexity. References: [FIDE rating calculation](https://handbook.fide.com/chapter/B022024), [Glickman's Glicko-2 specification](https://www.glicko.net/glicko/glicko2.pdf); chess-specific parameters are not adopted automatically.
- **Initial/provisional policy:** proposed baseline 1000, K = 32, first 10 rated matches marked provisional. Calibrate these values and the expected-score formula/rounding with simulations before activation; store a policy version. Show rating plus a provisional indicator and rated-match count on profiles; defer cosmetic rank tiers.
- **Outcomes:** an authoritative forfeit or expired reconnection window is a rated loss/win, without extra penalties. An unstarted/cancelled/no-winner abandoned match changes neither rating. Draw updates use 0.5, so they can raise or lower ratings depending on the opponent. Define and test any future abuse policy separately.
- **Casual separation/matching:** explicitly tag future results casual/ranked; treat all existing history and rematches as casual, with no retroactive rating updates. Keep the shared gameplay engine. A future `IMatchmakingPolicy` implementation can consider rating and widen acceptable differences with waiting time; enable a separate ranked queue only after population targets are met. Preserve casual FIFO behavior.
- **Durability/security:** use an Application rating-storage interface with a transactional Infrastructure implementation (SQLite is a suitable single-instance candidate). Store player ID, rating, provisional/rated-match count, policy version, and update time; retain an audit ledger containing match ID, both pre/post ratings, and outcome. Atomically update both players and ledger; unique (match ID, player ID) keys prevent retries/replays from applying a second update. Only verified server outcomes may write ratings; clients receive read-only profile data. Add backup/recovery and authorization checks.
- **Verification gate:** before launch of ranked play, test expected-score calculations, wins/losses/draws, provisional boundaries, forfeits, rating persistence/restarts, duplicate/concurrent completion, transaction rollback, authorization, and unchanged casual flows. No ranking calculations, persistence schema, UI, or tests are introduced by this deferral.

## Security

- Players use securely issued guest identities.
- Both modes share [server-validated guest sessions](guest-sessions.md), with absolute expiry, revocation, and reset; the initial session registry is in memory alongside active games.
- Protected actions require verified player identity.
- Host permissions are checked on the server.
- Lobby codes are not authentication credentials.
- Sensitive configuration is kept outside version control.
- Gameplay results cannot be modified directly by clients.
- Lobby creation, joining, and guest identity endpoints have per-connection-IP rate limits. See [lobby security](lobby-security.md) for configuration, invitation handling, authorization verification, and deployment limits.

## Frontend

The frontend is organized by features, including gameplay, party lobbies, and matchmaking.

Reusable UI components and API communication are kept separate from feature-specific presentation.

The application follows a mobile-first approach and should remain suitable for future mobile app packaging.

## Foundation decisions

| Decision                                                       | Reason and consequences                                                                                                                                                                                               |
| -------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| One shared authoritative engine for both modes                 | Prevents rule drift and client-controlled outcomes. Mode-specific lobby/matchmaking workflows must call shared gameplay use cases rather than introduce a second rules engine.                                        |
| Separate Domain, Application, Infrastructure, and API          | Keeps gameplay testable without HTTP or storage. Provider/store interfaces let implementations change without moving business rules into adapters. See [backend boundaries](../backend/README.md#project-boundaries). |
| Local JSON categories behind a provider contract               | Supports validation without database setup or network calls. Datasets are validated and cached at startup; external providers can implement the same boundary later. See [category datasets](category-datasets.md).   |
| In-memory sessions on one backend instance                     | Avoids persistence/distributed coordination before it is needed. Restarts lose matches, and horizontal scaling requires a new storage/coordination design. See [session management](session-management.md).           |
| REST state plus SSE notifications; actions planned             | Server-to-client notifications fit the chosen transport while commands remain HTTP operations. Reconnection retrieves authoritative state; bidirectional WebSockets are not introduced without a new requirement.     |
| Separate versioned transport DTOs and generated frontend types | Avoids exposing mutable domain state or category answers and reduces contract drift. See [API contracts](api-contracts.md) for implemented endpoints and future specifications.                                       |

Record significant changes with their context, rationale, tradeoffs, and consequences as described in [CONTRIBUTING](../CONTRIBUTING.md#configuration-security-and-decisions). Keep this overview and focused documents consistent with implementation.

## Quality Standards

- Use strict TypeScript checking.
- Follow established C# coding conventions.
- Write unit tests for gameplay rules.
- Write integration tests for critical backend workflows.
- Use Playwright for essential multiplayer user journeys.
- Run builds, linting, and tests through GitHub Actions.
- Avoid duplicated logic, unused dependencies, and oversized components.

## Guiding Principles

1. One shared gameplay engine.
2. Server-authoritative game state.
3. Clear separation of concerns.
4. Minimal infrastructure until needed.
5. Reuse verified V1 functionality selectively.
6. Keep the codebase understandable and testable.
7. Prioritize correctness and maintainability over premature optimization.
