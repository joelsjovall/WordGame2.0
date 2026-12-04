-- Guest credentials (docs/accounts/player-identity.md §3): only the SHA-256 hash of the secret is stored.
CREATE TABLE guest_credentials (
    id uuid PRIMARY KEY,
    player_id uuid NOT NULL REFERENCES players (id),
    secret_hash bytea NOT NULL UNIQUE CHECK (octet_length(secret_hash) = 32),
    created_at timestamptz NOT NULL,
    last_used_at timestamptz NOT NULL,
    expires_at timestamptz NOT NULL,
    revoked_at timestamptz NULL
);

CREATE INDEX guest_credentials_player_id ON guest_credentials (player_id);
