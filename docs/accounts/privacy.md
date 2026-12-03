# Privacy and GDPR

WordGame is developed and launched from Sweden, so the GDPR applies and the supervisory authority is IMY (Integritetsskyddsmyndigheten). Follow **privacy by design** and **data minimization**. This document is input to the public privacy policy; it is not legal advice. Have the final policy reviewed before launch.

## 1. Data inventory

| Data | Purpose | Legal basis (Art. 6) | Retention | Stored in / processor |
|---|---|---|---|---|
| Email address | Login, verification, recovery, security notices | Contract (b) | Until account deletion | DB; email provider (as recipient) |
| Password hash | Authentication | Contract (b) | Until deletion; replaced on change | DB |
| Display name, avatar | Show the player in games and on the profile | Contract (b) | Until deletion, then replaced with "Deleted player" | DB |
| Player id, guest credential hash | Guest play, linking | Legitimate interest (f) – playing without an account | The credential hash is deleted at expiry (90 days idle) | DB |
| Match records and statistics | Gameplay, history, statistics, ranking | Contract (b) / legitimate interest (f) of all participants | As long as the game keeps match records; deleted accounts are de-identified (§4) | DB |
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

**Soft delete is not deletion.** A `PendingDeletion` state is only allowed as a short, documented grace period (at most 7 days, with the account unusable during it), followed by the steps above.

## 5. Data export

A JSON file (UTF-8, documented schema) containing the account (email, created date, verification state), the player profile, the session list (device labels and timestamps), the full match history with own results, statistics, and the player's own security events. It **never** contains password hashes, security stamps, tokens, guest credentials, or other players' private data (opponents appear by display name only).

Generate it asynchronously, deliver it through an authenticated, short-lived download, and rate limit it (`export`).

## 6. Backups

Use rolling backups with **30-day** retention, encrypted at rest and access-restricted. Deleted data disappears from backups as they expire. After any restore, re-apply all deletion tombstones newer than the backup **before** the system goes live again. Test the restore procedure, including the tombstone step, at least once before launch.

## 7. Inactivity

Delete unverified accounts **with no completed matches** 30 days after registration. For other accounts, decide an inactivity policy before launch (suggested: notify after 24 months of inactivity, delete after 36 months), and document the final decision here.

## 8. Personal data incidents

Detect them through security events and alerts, then contain the problem (rotate secrets, revoke sessions), assess the risk, and **report to IMY within 72 hours** if required. Notify affected players when the risk is high. Keep an internal incident log.

## 9. Privacy policy page

The policy states: what is collected and why, the legal basis, retention periods, processors, cookies, how to access, correct, export and delete data, the contact address, and the right to complain to IMY. Link it from the sign-up page, the settings and the site footer. Keep it consistent with this document.
