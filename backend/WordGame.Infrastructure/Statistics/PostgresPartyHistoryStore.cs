using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using WordGame.Application.Statistics;

namespace WordGame.Infrastructure.Statistics;

// Party history (player-identity.md §7). The match id is the idempotency key; a recorded result is never replaced.
// Participant rows define who may read a match; a deleted player's row is removed and their name anonymized.
public sealed class PostgresPartyHistoryStore(NpgsqlDataSource dataSource) : IPartyHistoryStore
{
    public async Task RecordAsync(OnlineMatchHistory match, CancellationToken cancellationToken = default)
    {
        if (match.Players.Count is < 2 or > 4) { throw new ArgumentException("Party history requires two to four players.", nameof(match)); }
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        foreach (var player in match.Players)
        {
            await using var deleted = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM deleted_players WHERE player_id = $1)", connection, transaction);
            deleted.Parameters.AddWithValue(player.PlayerId);
            if ((bool)(await deleted.ExecuteScalarAsync(cancellationToken) ?? false)) { match = match.AnonymizePlayer(player.PlayerId); }
        }
        await using (var insert = new NpgsqlCommand("""
            INSERT INTO party_match_history (match_id, completed_at, result) VALUES ($1, $2, $3) ON CONFLICT (match_id) DO NOTHING
            """, connection, transaction))
        {
            insert.Parameters.AddWithValue(match.MatchId);
            insert.Parameters.AddWithValue(match.CompletedAt);
            insert.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(match));
            if (await insert.ExecuteNonQueryAsync(cancellationToken) == 0)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return;
            }
        }
        foreach (var player in match.Players.Where(player => player.PlayerId != Guid.Empty))
        {
            await using var participant = new NpgsqlCommand("""
                INSERT INTO party_match_participants (match_id, player_id, completed_at) VALUES ($1, $2, $3) ON CONFLICT DO NOTHING
                """, connection, transaction);
            participant.Parameters.AddWithValue(match.MatchId);
            participant.Parameters.AddWithValue(player.PlayerId);
            participant.Parameters.AddWithValue(match.CompletedAt);
            await participant.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    public Task<IReadOnlyList<OnlineMatchHistory>> GetHistoryAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        GetHistoryPageAsync(playerId, null, int.MaxValue, cancellationToken);

    public async Task<IReadOnlyList<OnlineMatchHistory>> GetHistoryPageAsync(Guid playerId, OnlineHistoryCursor? before, int limit,
        CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand(before is null
            ? """
              SELECT h.result::text FROM party_match_participants p JOIN party_match_history h ON h.match_id = p.match_id
              WHERE p.player_id = $1
              ORDER BY p.completed_at DESC, p.match_id DESC LIMIT $2
              """
            : """
              SELECT h.result::text FROM party_match_participants p JOIN party_match_history h ON h.match_id = p.match_id
              WHERE p.player_id = $1 AND (p.completed_at, p.match_id) < ($3, $4)
              ORDER BY p.completed_at DESC, p.match_id DESC LIMIT $2
              """);
        command.Parameters.AddWithValue(playerId);
        command.Parameters.AddWithValue(limit);
        if (before is { } cursor)
        {
            command.Parameters.AddWithValue(cursor.CompletedAt);
            command.Parameters.AddWithValue(cursor.MatchId);
        }
        var matches = new List<OnlineMatchHistory>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            matches.Add(JsonSerializer.Deserialize<OnlineMatchHistory>(reader.GetString(0))
                ?? throw new InvalidDataException("A stored Party match is empty."));
        }
        return matches;
    }

    public async Task AnonymizePlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var tombstone = new NpgsqlCommand("INSERT INTO deleted_players (player_id) VALUES ($1) ON CONFLICT DO NOTHING", connection, transaction))
        {
            tombstone.Parameters.AddWithValue(playerId);
            await tombstone.ExecuteNonQueryAsync(cancellationToken);
        }
        var matches = new List<OnlineMatchHistory>();
        await using (var select = new NpgsqlCommand("""
            SELECT h.result::text FROM party_match_history h JOIN party_match_participants p ON p.match_id = h.match_id
            WHERE p.player_id = $1 FOR UPDATE OF h
            """, connection, transaction))
        {
            select.Parameters.AddWithValue(playerId);
            await using var reader = await select.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                matches.Add(JsonSerializer.Deserialize<OnlineMatchHistory>(reader.GetString(0))
                    ?? throw new InvalidDataException("A stored Party match is empty."));
            }
        }
        foreach (var match in matches)
        {
            await using var update = new NpgsqlCommand("UPDATE party_match_history SET result = $1 WHERE match_id = $2", connection, transaction);
            update.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(match.AnonymizePlayer(playerId)));
            update.Parameters.AddWithValue(match.MatchId);
            await update.ExecuteNonQueryAsync(cancellationToken);
        }
        await using (var remove = new NpgsqlCommand("DELETE FROM party_match_participants WHERE player_id = $1", connection, transaction))
        {
            remove.Parameters.AddWithValue(playerId);
            await remove.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }
}
