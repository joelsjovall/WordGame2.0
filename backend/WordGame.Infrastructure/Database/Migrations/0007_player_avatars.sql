-- F062: the pixel avatar is stored on the player, one source for guests and accounts (player-identity.md §1).
-- Additive: player_accounts.data keeps its old face avatar; the closest pixel avatar is copied to the player.
ALTER TABLE players ADD COLUMN avatar jsonb NULL;

UPDATE players p SET avatar = jsonb_build_object(
    'skin', '#F2B48C',
    'hair', '#5B3A29',
    'shirt', CASE a.data->'Avatar'->>'Color'
        WHEN 'mint' THEN '#3EE6C1' WHEN 'peach' THEN '#FF9F43' WHEN 'lavender' THEN '#8E7CFF'
        WHEN 'sky' THEN '#4D9DFF' WHEN 'sunny' THEN '#FFD23F' ELSE '#FF5D8F' END,
    'hairStyle', CASE a.data->'Avatar'->>'Hair'
        WHEN 'wave' THEN 'long' WHEN 'bun' THEN 'long' WHEN 'spiky' THEN 'mohawk' ELSE 'short' END,
    'hat', 'none')
FROM player_accounts a
WHERE a.player_id = p.id AND jsonb_typeof(a.data->'Avatar') = 'object';
