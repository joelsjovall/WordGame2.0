-- Baseline: the tables the stores created at runtime before F068. IF NOT EXISTS keeps live data untouched.
CREATE TABLE IF NOT EXISTS player_accounts (
    id uuid PRIMARY KEY,
    player_id uuid NOT NULL UNIQUE,
    username_normalized text NOT NULL UNIQUE,
    version bigint NOT NULL,
    data jsonb NOT NULL
);

CREATE TABLE IF NOT EXISTS online_match_history (
    match_id uuid PRIMARY KEY,
    completed_at timestamptz NOT NULL,
    player_one uuid NOT NULL,
    player_two uuid NOT NULL,
    result jsonb NOT NULL
);

CREATE TABLE IF NOT EXISTS deleted_players (
    player_id uuid PRIMARY KEY
);
