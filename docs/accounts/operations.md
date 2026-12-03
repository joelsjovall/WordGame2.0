# Operations: configuration, secrets and deployment

## 1. Environment variables

ASP.NET Core reads nested configuration from environment variables written with `__`. Values come from user-secrets (development), CI secrets (test) or the hosting platform's secret store (production). **Never** put them in `appsettings.*.json` committed to Git, in the frontend bundle, in the ZIP, or in logs. Placeholders are in [`.env.accounts.example`](../../.env.accounts.example).

| Variable | Required | Secret | Description |
|---|---|---|---|
| `ConnectionStrings__Default` | yes | yes | Runtime DB connection (least-privilege user, TLS where supported). Use the existing name if there is one. |
| `ConnectionStrings__Migrations` | prod | yes | Privileged connection used **only** by the migration step |
| `App__PublicBaseUrl` | yes | no | The trusted public URL used for email links, e.g. `https://wordgame.example` |
| `Cors__AllowedOrigins` | if cross-origin | no | Comma-separated exact origins. Leave empty for same origin. |
| `ForwardedHeaders__KnownProxies` / `__KnownNetworks` | behind a proxy | no | Trusted proxy IPs or CIDRs |
| `DataProtection__ApplicationName` | yes | no | A fixed name so all instances share the key ring |
| `DataProtection__KeyProtection` | prod | depends | How keys are protected at rest (certificate thumbprint or platform KMS key id) |
| `Email__Provider` | yes | no | `Smtp`, `Resend`, `Brevo`, … or `Dev` |
| `Email__From` / `Email__FromName` | yes | no | The sender address on the verified domain |
| `Email__ApiKey` | if API provider | yes | Provider API key |
| `Email__Smtp__Host` / `__Port` / `__User` / `__Password` | if SMTP | password: yes | SMTP settings |
| `Auth__PwnedPasswordsEnabled` | no | no | `true` by default; set to `false` in offline tests |
| `Auth__Cookie__SecurePolicy` | no | no | `Always` in production (default) |

Use separate credentials for development, test and production. Production data is never copied to development unless it has been anonymized through a documented process. Every secret must be rotatable. Document the rotation steps when a provider is chosen.

## 2. Data Protection (decision D8, threat T19)

- Persist the key ring in the existing database (`PersistKeysToDbContext`, a `DataProtectionKeys` table) or in the platform's key storage. Never use the container file system on ephemeral hosting.
- Protect the keys at rest where the platform allows it (a certificate or KMS). If it does not, restrict access to the DB table and document the risk.
- Set `SetApplicationName` so that every backend instance shares the keys.
- Never commit the keys to Git.
- A normal deployment must **not** invalidate existing sessions, email links or reset links. Add a test for this (restart the app, then check that the old cookie still works).

## 3. Transactional email

- Use an `IEmailSender`-style abstraction with one implementation per provider. Authentication code never calls a provider directly.
- Pick the provider in F073 after comparing cost, free tier, EU data processing, deliverability and DPA (candidates: Resend, Brevo, the host's SMTP). Do not choose a paid service without that comparison.
- **Outbox:** auth flows write an `EmailOutbox` row (`Id`, `Template`, `RecipientUserId` or encrypted address, encrypted `Payload`, `CreatedAt`, `Attempts`, `NextAttemptAt`, `SentAt`, `FailedAt`) in the same transaction as the account change. A hosted `BackgroundService` sends the email with exponential backoff (at most 8 attempts) and clears the payload after sending. There is no message broker.
- **Development:** a local catcher (Mailpit or smtp4dev) or the `Dev` provider that writes to a local file. **Automated tests never send real email**; they use an in-memory fake that can be read in assertions.
- **Production DNS:** SPF, DKIM and DMARC (start with `p=none`, then tighten to `quarantine`) for the sending domain, configured before launch.
- Templates are plain and transactional: no tracking pixels and no third-party images. Each includes a "If this wasn't you" line with a link to Account Settings.

## 4. Migrations

- Use EF Core migrations. They are **additive** (expand, migrate, contract). Use nullable columns and filtered unique indexes so that existing rows stay valid.
- Run them as a separate deployment step (a migration bundle or `dotnet ef database update`) with `ConnectionStrings__Migrations`, **not** at app startup with the runtime user.
- Take a backup before every production migration. Test each migration and its rollback on a copy of realistic, anonymized data.
- Destructive changes (dropping or rewriting player or match data) require explicit owner approval and a written plan.

## 5. Backups and restore

Daily automated backups with 30-day retention, encrypted and stored separately from the database with restricted access. Run a documented restore drill before launch, which also re-applies the deletion tombstones ([privacy.md](privacy.md) §6).

## 6. Deployment requirements checklist

- [ ] HTTPS with valid TLS. HSTS is enabled. WSS is used for realtime connections.
- [ ] Forwarded headers are configured for the actual proxy.
- [ ] The frontend and API are on the same origin, or the CORS, SameSite and CSRF analysis is documented.
- [ ] Data Protection keys are persisted, shared and protected.
- [ ] The runtime DB user has least privilege, the DB is not public, and the DB connection uses TLS where supported.
- [ ] All secrets are in the platform's secret store, and secret scanning runs in CI.
- [ ] The email provider is configured, the sending domain has SPF, DKIM and DMARC, and the outbox sender is running.
- [ ] Backups run and the restore drill has been done.
- [ ] Security headers and CSP are enforced.
- [ ] Log retention and access restrictions are configured.
- [ ] No development endpoints, test users or mock authentication are present in production builds.
