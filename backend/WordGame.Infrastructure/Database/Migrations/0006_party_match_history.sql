-- Party match history (player-identity.md §7, F076). Additive: online_match_history keeps its fixed two-player columns,
-- so Party matches (2-4 players) get their own table plus one participant row per player for keyset reads.
-- Only the result is stored: no lobby codes, invite links or free text.
CREATE TABLE party_match_history (
    match_id uuid PRIMARY KEY,
    completed_at timestamptz NOT NULL,
    result jsonb NOT NULL
);

CREATE TABLE party_match_participants (
    match_id uuid NOT NULL REFERENCES party_match_history (match_id) ON DELETE CASCADE,
    player_id uuid NOT NULL,
    completed_at timestamptz NOT NULL,
    PRIMARY KEY (match_id, player_id)
);

CREATE INDEX party_match_participants_player_completed
    ON party_match_participants (player_id, completed_at DESC, match_id DESC);
