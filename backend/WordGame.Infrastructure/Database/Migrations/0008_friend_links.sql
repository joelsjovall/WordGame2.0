-- F066: friendships, friend requests and blocks between account players (additive; no existing data changes).
-- A friendship is stored once per direction. Rows are removed explicitly when an account is deleted.
CREATE TABLE friend_links (
    player_id uuid NOT NULL REFERENCES players (id),
    other_player_id uuid NOT NULL REFERENCES players (id),
    kind text NOT NULL CHECK (kind IN ('request', 'friend', 'block')),
    created_at timestamptz NOT NULL,
    PRIMARY KEY (player_id, other_player_id, kind),
    CONSTRAINT friend_links_not_self CHECK (player_id <> other_player_id)
);

CREATE INDEX friend_links_other_player ON friend_links (other_player_id);
