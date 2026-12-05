# Free hosting setup (F053)

The initial no-cost setup uses one Render web service for the React frontend and ASP.NET Core API, plus one Neon PostgreSQL database for completed Online match records and optional player accounts. One origin keeps cookies and SSE simple; one backend instance keeps in-memory multiplayer state consistent. The frontend builds with `VITE_API_BASE_URL` empty, so browser requests use the same HTTPS origin. Production CORS permits no cross-origin browser calls. Render terminates HTTPS; the API checks browser write origins against `RENDER_EXTERNAL_URL` (or `Public__Origin` for a custom domain). The existing `/health` endpoint supplies a liveness check.

Render's [free web service](https://render.com/docs/free) sleeps after 15 idle minutes, may restart, has no persistent disk, and can take about a minute to wake. It is suitable for a demo, **not reliable production hosting**. Neon [offers a free PostgreSQL plan](https://neon.com/pricing) with usage limits. Do not select a paid plan or enter payment details unless you decide to later.

## First deployment

1. Create free Render and Neon accounts. In Neon, create a project near Render's Frankfurt region and copy its host, database, username, and password. Form a private Npgsql connection string: `Host=<Neon host>;Database=<database>;Username=<user>;Password=<password>;SSL Mode=VerifyFull`. The app enforces certificate and host verification. Keep the real string out of GitHub and PRs.
2. After this branch is merged, in Render choose **New → Blueprint**, connect this GitHub repository, and select `render.yaml`. The Blueprint defines one free Docker web service, one instance, manual deployments, and `/health` checks. It prompts for `ConnectionStrings__Statistics` and `ConnectionStrings__Migrations`; enter them as private environment variables (see [Database migrations](#database-migrations-f068)). No Render database or disk is needed.
3. Open the assigned `https://…onrender.com` URL. Render supplies TLS and redirects HTTP to HTTPS. Check `/health`, load a deep link directly, then use two separate browser profiles to create/join a Party lobby and finish a match. Repeat with Online matchmaking and finish an Online match. Verify SSE updates arrive without reloading.
4. In Neon, verify `online_match_history` contains the completed Online match. If an account was created, also verify `player_accounts` has its record. Restart the Render service and check that the records still exist. Guest sessions are lost on restart; an account holder can sign in again to recover the same history, while an unlinked guest cannot.

The tables are created and changed only by [versioned migrations](#database-migrations-f068); no copy of existing match rows is needed because account registration retains the guest player ID. If the connection string is absent on Render, startup fails instead of silently storing history or accounts on ephemeral disk. Never use the previously exposed V1 credential.

## Database migrations (F068)

Schema changes are versioned SQL files in `backend/WordGame.Infrastructure/Database/Migrations`, recorded in the `schema_migrations` table. At startup, if `ConnectionStrings__Migrations` is set, the app applies any pending migrations with that connection in one transaction under an advisory lock. It then checks with the runtime connection and **refuses to start while a migration is pending**. Development without a migration connection applies migrations with the runtime connection.

One-time setup before deploying F068 to an existing Neon database:

1. Create a Neon backup branch.
2. Keep the existing owner role as the migration role: put its connection string in `ConnectionStrings__Migrations`.
3. Create a least-privilege runtime role and put its connection string in `ConnectionStrings__Statistics`:

   ```sql
   CREATE ROLE wordgame_app LOGIN PASSWORD '<generated>';
   GRANT CONNECT ON DATABASE <database> TO wordgame_app;
   GRANT USAGE ON SCHEMA public TO wordgame_app;
   GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO wordgame_app;
   ALTER DEFAULT PRIVILEGES FOR ROLE <owner role> IN SCHEMA public
       GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO wordgame_app;
   ```

   The default privileges also cover the tables that later migrations create as the owner role.

The first migration recreates the existing tables only if they are missing, so live rows are kept. Later migrations add `players` (backfilled from accounts), history indexes and `data_protection_keys`. The Data Protection key ring is stored in that table, so sign-in cookies survive restarts and deploys. No at-rest key encryption is available on this platform, so anyone who can read the database can read the keys; keep both database credentials private.

**Known limitation:** the free Render plan has no separate migration step, so the migration credential is present in the web service's environment. You may remove `ConnectionStrings__Migrations` after a successful deploy; a later deploy that adds migrations will not start until it is set again.

## Browser security settings (F070)

- `Cors__AllowedOrigins__0` and so on: leave unset for the same-origin deployment (no CORS). Never use `*`.
- `ForwardedHeaders__KnownNetworks__0` (CIDR) or `ForwardedHeaders__KnownProxies__0` (IP): optional. Set only after confirming the address Render's proxy connects from; then `X-Forwarded-For` (last hop only) and `X-Forwarded-Proto` are trusted and IP rate limits partition per client. Unset, forwarded headers are ignored.
- The F070 deploy changes the cookie name to `__Host-wg.auth`, so every browser starts a new guest session once.

## Updates and recovery

`autoDeployTrigger: checksPass` deploys each commit on `main` automatically once its GitHub checks pass; a failing CI run is never deployed. Merging therefore starts a deploy, so merge during a quiet window when possible. Render **Manual Deploy → Deploy latest commit** still works for redeploys. Deploys and idle restarts drop lobbies, matchmaking, SSE connections, and active games. Guest and account sessions are stored in the database (F069/F070) and survive; streams reconnect. Completed Online records and accounts remain in Neon. Render rollback restores the prior image but does not restore interrupted games; if data needs recovery, use Neon's restore tools within the free plan's available window. Before restoring a database backup, reconcile all account deletions that occurred after its snapshot so deleted data is not reintroduced. Keep a separate backup before risky database changes, and protect it as private account data.

The architecture does not support multiple backend instances. Before increasing traffic, measure concurrent games, SSE connections, memory, and free-tier usage. Move active state and event distribution to shared infrastructure only when measured demand requires it. Guest identity persistence and a live end-to-end deployment check remain required before F053 can satisfy every acceptance criterion; optional accounts do not make unlinked guests recoverable.

## Credential safety

The public privacy contact shown on `/privacy` comes from the Render variable `VITE_PRIVACY_CONTACT`, which is baked into the frontend at build time, so redeploy after changing it. It is public, so never put a secret there. Keep the Neon connection strings only in Render's private `ConnectionStrings__Statistics` and `ConnectionStrings__Migrations` environment variables. Do not put it in `render.yaml`, a frontend `VITE_` variable, screenshots, logs, or tracked appsettings files. Local `.env` and private production settings are ignored by Git. If a credential is exposed, rotate it in the provider before redeploying. The old V1 repository contains a publicly committed database connection string; verify that its account is revoked or its password changed before public release. CI runs Gitleaks against repository history; also enable GitHub's native secret scanning and push protection in repository security settings if the account offers them. Production exception logs omit exception messages and values, retaining only the exception type and trace ID.

Before each public deployment, confirm that the V1 credential is invalid, GitHub secret scanning has no unresolved alerts, Render's database value is private, the frontend bundle contains no backend secrets, and the production logs contain no credentials or guest cookies. Rotate any exposed value before deploying.
