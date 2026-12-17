# Privacy and GDPR

WordGame is developed and launched from Sweden, so the GDPR applies and the supervisory authority is IMY (Integritetsskyddsmyndigheten). Follow **privacy by design** and **data minimization**. This document is input to the public privacy policy; it is not legal advice. Have the final policy reviewed before launch.

## 1. Data inventory

> **Implementation (F077, decision D10/D12):** there is no email. Ignore the email, verification and outbox rows below. The private username, public display name, recovery-code hashes and avatar are stored instead. The live policy at `/privacy` (`frontend/src/pages/PrivacyPage.tsx`) is the player-facing version of this section and must stay consistent with it.

| Data | Purpose | Legal basis (Art. 6) | Retention | Stored in / processor |
|---|---|---|---|---|
| Email address | Login, verification, recovery, security notices | Contract (b) | Until account deletion | DB; email provider (as recipient) |
| Password hash | Authentication | Contract (b) | Until deletion; replaced on change | DB |
| Display name, avatar | Show the player in games and on the profile | Contract (b) | Until deletion, then replaced with "Deleted player" | DB |
| Preferences: sound, vibration, low-time warning, match-found and lobby-invite notifications (F064), friend invites on or off (F066) | Apply the player's settings on every device | Contract (b) | Until deletion; included in the export. Guests: browser storage only | DB (account data); browser localStorage |
| Friends, friend requests and blocks (F066) | Play again with chosen players | Contract (b) | Until either account is deleted, unfriends or blocks; included in the export | DB (`friend_links`) |
| Friend presence (online / in a match / coarse last seen) and lobby invites (F066) | Show friends when they can play; deliver invites | Contract (b) | Memory only: lost on restart; invites expire after 10 minutes | App memory |
| Player id, guest credential hash | Guest play, linking | Legitimate interest (f) – playing without an account | The credential hash is deleted at expiry (90 days idle) | DB |
| Match records and statistics (Online records include round details and submitted words, F063) | Gameplay, history, statistics, ranking | Contract (b) / legitimate interest (f) of all participants | As long as the game keeps match records; deleted accounts are de-identified (§4) | DB |
| Sessions (device label, timestamps) | Keep players signed in, revocation | Contract (b) | Deleted 30 days after expiry or revocation | DB |
| Security events (masked) | Abuse prevention, incident handling | Legitimate interest (f) | 90 days | DB / logs |
| Application logs (may include IP addresses) | Operations, debugging | Legitimate interest (f) | 30 days | Hosting provider |
| Email outbox payloads | Delivering transactional email | Contract (b) | Payload removed after sending; row deleted after 30 days | DB |
| Data exports | Right of access and portability | Legal obligation (c) | The file is deleted after 7 days or after first download | DB / storage |

**Not collected:** personnummer, real names, addresses, phone numbers, date of birth, precise location, or marketing profiles. IP addresses, guest identifiers, session data and pseudonymous player ids **are** personal data and are treated as such.

**Cookies:** only strictly necessary ones (authentication, guest, antiforgery), so no consent banner is required. Adding analytics or any non-essential cookie requires a separate consent mechanism, and marketing consent is never bundled with account creation.

**Age:** set a minimum age in the terms (for example 13+) and do not collect birth dates. Revisit this before marketing to children.

## 2. Processors

Hosting platform, database host (if separate) and transactional email provider. Each needs a data processing agreement (DPA) and EU/EEA processing or valid transfer safeguards. List them in the privacy policy, and update the list when a provider changes.

## 3. Data subject rights

| Right | How |
|---|---|
| Access and portability | Account Settings → "Download my data" (JSON export, §5) |
| Rectification | Change display name, email and avatar in Account Settings |
| Erasure | Account Settings → "Delete account" (§4) |
| Objection and restriction | Contact address in the privacy policy, handled manually |
| Complaint | Information about IMY in the privacy policy |

Respond to manual requests within one month.

## 4. Account deletion

Deletion requires an authenticated session, `RecentAuth`, and explicit typed confirmation (for example typing the display name). It is **idempotent**: repeated or concurrent requests produce the same final state.

Steps, in one transaction where possible:
1. Revoke all sessions (`AuthSessions`), invalidate tokens (update the security stamp), and remove queued email outbox rows.
2. Delete the Identity user row: email, password hash and every private field.
3. De-identify the player: `UserId = NULL`, `DisplayName = "Deleted player"`, avatar reset to default, `NormalizedDisplayName = NULL`, and revoke any guest credentials.
4. **Keep the match participation rows** (scores and results), so that other players' histories and statistics stay intact. The deleted player's own statistics are no longer shown anywhere.
5. Remove the user id from security events, or delete those events.
6. Add a **deletion tombstone** (the user id and deletion time only) used to re-apply deletions after a backup restore (§6).
7. Send a confirmation email to the address **before** it is deleted (queue it first, with a payload that does not survive sending).

**Anonymization vs pseudonymization:** after step 3 the remaining participation rows are linked to a player id with no name, account or contact data. Because other participants may still remember who they played, this is treated as **pseudonymized** data, kept under legitimate interest (the integrity of other players' history) with minimal content. Do not call it "anonymous" in the policy unless further measures make re-identification impossible.

**Implementation (F068/F077):**
- `DELETE /api/v1/accounts/me` requires the current password and the typed confirmation `DELETE`.
- It stores `DeletionPendingAt`, revokes every session, anonymizes Online and Party history ("Deleted player", `deleted_players` tombstone), removes the account row and avatar, and clears the public display name.
- It writes the `AccountDeleted` (7109) security event.
- Repeated or concurrent requests reach one state: the first returns 204, the rest return 401.
- Steps 1 (outbox) and 7 (confirmation email) do not apply because there is no email (D10).

**Soft delete is not deletion.** A `PendingDeletion` state is only allowed as a short, documented grace period (at most 7 days, with the account unusable during it), followed by the steps above.

## 5. Data export

A JSON file (UTF-8, documented schema) containing the account (email, created date, verification state), the player profile, the session list (device labels and timestamps), the full match history with own results, statistics, and the player's own security events. It **never** contains password hashes, security stamps, tokens, guest credentials, or other players' private data (opponents appear by display name only).

Generate it asynchronously, deliver it through an authenticated, short-lived download, and rate limit it (`export`).

**Implementation (F077):**
- `POST /api/v1/accounts/me/export { password? }` requires the Account policy, antiforgery, and RecentAuth or the current password. It is limited to 2 per user per day and returns `no-store` JSON (schema version 1).
- Contents:
  - the account (username, created date, recovery state, display name);
  - avatar and `displayNameChangedAt`;
  - the active account sessions;
  - Online and Party statistics;
  - Online and Party matches, with opponents by display name and score only.
- Deviations:
  - The export is built synchronously in the request and never stored, so there is no file to expire (§1 "Data exports" does not apply).
  - Security events exist only as log entries with the host and are not included.
- It writes the `DataExported` (7110) security event.

## 6. Backups

Use rolling backups with **30-day** retention, encrypted at rest and access-restricted. Deleted data disappears from backups as they expire. After any restore, re-apply all deletion tombstones newer than the backup **before** the system goes live again. Test the restore procedure, including the tombstone step, at least once before launch.

## 7. Inactivity

Delete unverified accounts **with no completed matches** 30 days after registration. For other accounts, decide an inactivity policy before launch (suggested: notify after 24 months of inactivity, delete after 36 months), and document the final decision here.

**Status (F077): pending an owner decision.** There is no email, so there is no unverified state and no way to notify before deletion. No inactivity job runs, and accounts are kept until the player deletes them. Implemented retention:
- `AuthSessionMaintenanceWorker` purges guest credentials at expiry and account sessions 30 days after they end.
- Exports are never stored.
- Security events and application logs are kept by the host's log retention.

## 8. Personal data incidents

Detect them through security events and alerts, then contain the problem (rotate secrets, revoke sessions), assess the risk, and **report to IMY within 72 hours** if required. Notify affected players when the risk is high. Keep an internal incident log.

## 9. Privacy policy page

**Implementation (F077):**
- The policy is served at `/privacy`, linked from sign-up, account settings, the data-export panel and the home footer.
- The contact address comes from the build-time `VITE_PRIVACY_CONTACT` variable (Render environment). When it is unset, the page says a contact address will be published before launch.
- The policy has not been legally reviewed yet.

The policy states: what is collected and why, the legal basis, retention periods, processors, cookies, how to access, correct, export and delete data, the contact address, and the right to complain to IMY. Link it from the sign-up page, the settings and the site footer. Keep it consistent with this document.
