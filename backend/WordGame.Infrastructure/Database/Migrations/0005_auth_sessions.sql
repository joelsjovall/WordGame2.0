-- Server-side sessions for guests and accounts (authentication.md §5). Generalizes guest_credentials; rows are kept.
ALTER TABLE guest_credentials RENAME TO auth_sessions;
ALTER INDEX guest_credentials_player_id RENAME TO auth_sessions_player_id;
ALTER TABLE auth_sessions RENAME COLUMN last_used_at TO last_seen_at;

ALTER TABLE auth_sessions
    ADD COLUMN kind text NOT NULL DEFAULT 'guest' CONSTRAINT auth_sessions_kind CHECK (kind IN ('guest', 'account')),
    ADD COLUMN persistent boolean NOT NULL DEFAULT true,
    ADD COLUMN absolute_expires_at timestamptz NULL,
    ADD COLUMN revoked_reason text NULL,
    ADD COLUMN device_label text NULL CONSTRAINT auth_sessions_device_label_length CHECK (char_length(device_label) <= 64);

ALTER TABLE auth_sessions ALTER COLUMN kind DROP DEFAULT;
ALTER TABLE auth_sessions ALTER COLUMN persistent DROP DEFAULT;

CREATE INDEX auth_sessions_expires_at ON auth_sessions (expires_at);
