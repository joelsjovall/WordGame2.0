-- Persistent player identities (docs/accounts/player-identity.md §1). Guests stay transient until F069.
-- The public display name is separate from the private login username (decision D12).
CREATE TABLE players (
    id uuid PRIMARY KEY,
    display_name text NULL,
    normalized_display_name text NULL,
    display_name_changed_at timestamptz NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    version bigint NOT NULL DEFAULT 0,
    CONSTRAINT players_display_name_pair CHECK ((display_name IS NULL) = (normalized_display_name IS NULL))
);

CREATE UNIQUE INDEX players_normalized_display_name_unique
    ON players (normalized_display_name) WHERE normalized_display_name IS NOT NULL;

INSERT INTO players (id, created_at)
SELECT player_id, COALESCE((data->>'CreatedAt')::timestamptz, now()) FROM player_accounts
ON CONFLICT (id) DO NOTHING;

-- player_accounts.player_id is already UNIQUE, so a player belongs to at most one account and vice versa.
ALTER TABLE player_accounts
    ADD CONSTRAINT player_accounts_player_id_fkey FOREIGN KEY (player_id) REFERENCES players (id);

CREATE INDEX online_match_history_player_one_completed
    ON online_match_history (player_one, completed_at DESC);
CREATE INDEX online_match_history_player_two_completed
    ON online_match_history (player_two, completed_at DESC);
