# WordGame 2.0 – Accounts, Identity and Security

This folder is the **source of truth** for player accounts, authentication, player identity, profiles, statistics and match history, privacy, and account security.

Tickets (`docs/issues/F0xx.md`, mirrored as GitHub issues) describe *what to build in which order*. The documents below describe *the rules every ticket must follow*. Tickets refer to these documents instead of repeating them.

> Names of files, tables, classes and endpoints in these documents are **architectural examples**. Adapt them to the project's existing conventions. If the codebase differs from an assumption here, follow the procedure in [Deviations](#deviations-from-these-documents).

## Documents

| Document | Covers |
|---|---|
| [authentication.md](authentication.md) | Architecture decisions, password hashing and policy, registration, login, sessions and revocation, authorization, email verification, password recovery, account settings, API surface, frontend auth state |
| [player-identity.md](player-identity.md) | User vs Player model, database relationships, guest identity lifecycle, guest → account linking, profiles, statistics, match history, Party history, ranking |
| [security.md](security.md) | Mandatory security requirements: CSRF, XSS, CORS, rate limiting, enumeration, database, transport, Data Protection, realtime connections, logging. Includes the threat model. |
| [privacy.md](privacy.md) | GDPR, data inventory, legal basis, retention, data subject rights, export, deletion and anonymization, backups, incidents |
| [operations.md](operations.md) | Environment variables, secrets, deployment requirements, email provider, migrations, backups |
| [testing.md](testing.md) | Testing strategy and the required test matrix |
| [audit.md](audit.md) | F067 audit of the existing code, with the deviations list (V1–V18) awaiting owner review |
| [../../AGENTS.md](../../AGENTS.md#12-accounts-and-security) | Short, non-negotiable rules (section 12) |

## Goals

- Players can always play Party Mode and Online Mode as **guests**. An account is never required to play.
- Registered players can log in and out, keep their identity across devices, keep their guest statistics when registering, see their profile, statistics and history, see a real rank once one exists (otherwise **Unranked**), change their profile details and password, recover a forgotten password, verify their email address, manage their personal data, and delete their account.
- The architecture must not block future account-based features (friends, leaderboards, achievements, ranked matchmaking, cosmetics). **Do not build them in advance.**

## Fixed architecture decisions

These decisions are already made. Agents must not reopen them inside a ticket. A change needs a documented reason and the owner's approval (see Deviations).

| # | Decision |
|---|---|
| D1 | Frontend: React + TypeScript (strict). Backend: C# / ASP.NET Core with the existing relational database and EF Core where it already fits. |
| D2 | Accounts are part of the **existing backend**. There is no separate auth service, user server or user database. |
| D3 | *Amended 2026-12-03 (owner, audit V1):* keep the existing `PlayerAccount` store and use ASP.NET Core Identity's **`PasswordHasher`** for password hashing. The Identity user store is not adopted. Lockout/backoff and a security stamp (session revocation on credential change) must be added to the existing store, with tests. There is no custom cryptography. |
| D4 | **Cookie authentication** (Identity cookies + Data Protection) for the web client. No JWT unless a future native client requires it, in a separate ticket. |
| D5 | **User ≠ Player.** `Player.UserId` is a nullable, unique foreign key. Match history and statistics reference `PlayerId`, never `UserId`. |
| D6 | Registering as a guest **keeps the same PlayerId**. History is never copied to a new player. |
| D7 | **No automatic merging** of two existing player profiles in v1 (see player-identity.md §Linking policy). |
| D8 | Server-side session records via a DB-backed `ITicketStore`, so that logout, logout-all and deletion revoke sessions on the server (see authentication.md §Sessions). |
| D9 | Statistics, results, rating and rank are calculated **only on the server**. Show **Unranked** until the real ranking system (F040, #42) exists. |
| D10 | *Deferred 2026-12-03 (owner, audit V2/V14):* no email is collected, so there is no outbox. If email is added later, it goes through an abstraction plus an **outbox table** in the existing database. No message broker. |
| D11 | No Redis, Kubernetes, message brokers or microservices for accounts. |
| D12 | *Amended 2026-12-03 (owner, audit V2/V13):* login identifier: **username + password**, with recovery by one-time recovery codes. No email is stored; optional email is a later, separate decision. The username is **private** and is never shown as the public name. A separate public **display name** belongs to the player. |
| D13 | *Added 2026-12-03 (owner, audit V3):* schema changes use **versioned migrations**, run as a deployment step with a separate privileged connection. The runtime database user has data read/write only. Existing tables and data are preserved. |

## Implementation roadmap

Each phase is one GitHub issue (a sub-issue of F058, #114) with its own tests. Security is built and tested **in every phase**; Phase 12 is a final review, not the first time security is added.

| Phase | Ticket | Title | Depends on |
|---|---|---|---|
| 1 | F067 | Architecture audit: identity, guests, stats, deployment | – |
| 2 | F068 | Identity and database foundation (User/Player, migrations, Data Protection) | F067 |
| 3 | F069 | Guest identity security | F067 (F033 #35) |
| 4 | F070 | Authentication and session foundation (cookies, ticket store, policies, CSRF, CORS, realtime auth) | F068 |
| 5 | F071 | Registration, login, logout and auth state | F069, F070 |
| 6 | F072 | Guest account linking | F069, F071 |
| 7 | F073 | Email verification and transactional email | F071 |
| 8 | F074 | Password recovery | F070, F073 |
| 9 | F075 | Player profile: statistics, match history, Unranked | F070 (F038 #40) |
| 10 | F076 | Party history decision and persistence (conditional) | F067, F075 |
| 11 | F077 | Account settings, privacy, data export and deletion | F073, F075 |
| 12 | F078 | Security review and production readiness | F067–F077 |
| 13 | F079 | Leaderboard on top of the ranking system | F040 (#42), F075 |

Related UI and feature tickets outside F058: F059–F061 (pixel redesign), F062 (avatars), F063 (match details), F064 (gameplay settings), F065 (XP and levels), F066 (friends).

## Ticket format

Every ticket contains: Description (background and purpose), Existing Issues and Scope Boundaries, Scope, Technical Requirements, Security Requirements, Tasks, Database Changes, Deployment Changes, Test Cases, Acceptance Criteria, Dependencies, Future Improvements – Out of Scope, Definition of Done, and Implementation Notes.

## Definition of Done

This applies to **every** account ticket, in addition to the ticket's own criteria.

- [ ] All acceptance criteria and security requirements of the ticket are met. A ticket with an unmet security requirement is **not done**.
- [ ] Unit and integration tests for the ticket's behaviour and its security cases ([testing.md](testing.md)) are written and pass in CI.
- [ ] No secrets, tokens, passwords or guest credentials appear in code, logs, responses, analytics or the client bundle.
- [ ] Migrations are additive, preserve existing players, statistics and history, and are tested (or have explicit owner approval).
- [ ] Guest play in Party Mode and Online Mode still works (smoke test).
- [ ] API contracts are updated in the shared contracts (F009). DTOs only; no Identity entities are returned.
- [ ] The relevant documents in this folder are updated if behaviour or decisions changed.
- [ ] No unrelated refactors, and no unrelated local changes were overwritten.

## How agents should work (Claude Code and Codex)

1. Read `AGENTS.md`, this README, the ticket, and **only** the documents and code areas the ticket names. Do not re-read the whole codebase.
2. Reuse existing implementations: guest identity (F033), statistics and history (F038), shared contracts (F009), abuse protection (F041), secrets (F054).
3. Keep each change inside its ticket. Write the tests together with the code.
4. Never claim something exists without checking the code.

## Deviations from these documents

If the real codebase contradicts an assumption here (for example a different auth stack, or match history keyed by something other than a player id):

1. Stop and describe the deviation in the ticket or PR: what the documents assume, what exists, and the options.
2. Choose the option that keeps **every** security requirement. Never weaken a requirement to make the code fit.
3. Record the decision in the relevant document (and in `docs/architecture.md` if one exists). Do not make broad architecture changes silently.

## Security references

Microsoft docs: ASP.NET Core Identity, Authentication, Authorization, Data Protection, Antiforgery, Rate limiting. OWASP: Authentication, Password Storage, Session Management, Forgot Password, Authorization, CSRF Prevention, XSS Prevention and Logging cheat sheets; API Security Top 10; ASVS. NIST SP 800-63B (Digital Identity Guidelines). IMY (Integritetsskyddsmyndigheten) GDPR guidance.

Always check the documentation for the framework versions actually in use. Do not copy outdated examples.
