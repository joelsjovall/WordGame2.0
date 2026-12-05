using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using WordGame.Application.Statistics;

namespace WordGame.Infrastructure.Statistics;

// The match ID is the idempotency key; the database retains results across app restarts.
public sealed class PostgresOnlineStatisticsStore(NpgsqlDataSource dataSource) : IOnlineStatisticsStore
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task RecordAsync(OnlineMatchHistory match, CancellationToken cancellationToken = default)
    {
        if (match.Players.Count != 2) { throw new ArgumentException("Online history requires two players.", nameof(match)); }
        await gate.WaitAsync(cancellationToken);
        try
        {
            foreach (var player in match.Players)
            {
                await using var deleted = dataSource.CreateCommand("SELECT EXISTS (SELECT 1 FROM deleted_players WHERE player_id = $1)");
                deleted.Parameters.AddWithValue(player.PlayerId);
                if ((bool)(await deleted.ExecuteScalarAsync(cancellationToken) ?? false)) { match = match.AnonymizePlayer(player.PlayerId); }
            }
            await using var command = dataSource.CreateCommand("""
            INSERT INTO online_match_history (match_id, completed_at, player_one, player_two, result)
            VALUES ($1, $2, $3, $4, $5) ON CONFLICT (match_id) DO NOTHING
            """);
            command.Parameters.AddWithValue(match.MatchId);
            command.Parameters.AddWithValue(match.CompletedAt);
            command.Parameters.AddWithValue(match.Players[0].PlayerId);
            command.Parameters.AddWithValue(match.Players[1].PlayerId);
            command.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(match));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally { gate.Release(); }
    }

    public async Task<IReadOnlyList<OnlineMatchHistory>> GetHistoryAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            await using var command = dataSource.CreateCommand("""
            SELECT result::text FROM online_match_history
            WHERE player_one = $1 OR player_two = $1
            ORDER BY completed_at DESC, match_id
            """);
            command.Parameters.AddWithValue(playerId);
            var matches = new List<OnlineMatchHistory>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                matches.Add(JsonSerializer.Deserialize<OnlineMatchHistory>(reader.GetString(0))
                    ?? throw new InvalidDataException("A stored Online match is empty."));
            }
            return matches;
        }
        finally { gate.Release(); }
    }

    public async Task<IReadOnlyList<OnlineMatchHistory>> GetHistoryPageAsync(Guid playerId, OnlineHistoryCursor? before, int limit,
        CancellationToken cancellationToken = default)
    {
        // One keyset query per page (player-identity.md §5); the per-player completed_at indexes serve both branches.
        await gate.WaitAsync(cancellationToken);
        try
        {
            await using var command = dataSource.CreateCommand(before is null
                ? """
                  SELECT result::text FROM online_match_history
                  WHERE player_one = $1 OR player_two = $1
                  ORDER BY completed_at DESC, match_id DESC LIMIT $2
                  """
                : """
                  SELECT result::text FROM online_match_history
                  WHERE (player_one = $1 OR player_two = $1) AND (completed_at, match_id) < ($3, $4)
                  ORDER BY completed_at DESC, match_id DESC LIMIT $2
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
                    ?? throw new InvalidDataException("A stored Online match is empty."));
            }
            return matches;
        }
        finally { gate.Release(); }
    }

    public async Task AnonymizePlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await using (var tombstone = new NpgsqlCommand("INSERT INTO deleted_players (player_id) VALUES ($1) ON CONFLICT DO NOTHING", connection, transaction))
            {
                tombstone.Parameters.AddWithValue(playerId);
                await tombstone.ExecuteNonQueryAsync(cancellationToken);
            }
            var matches = new List<OnlineMatchHistory>();
            await using (var select = new NpgsqlCommand("SELECT result::text FROM online_match_history WHERE player_one = $1 OR player_two = $1 FOR UPDATE", connection, transaction))
            {
                select.Parameters.AddWithValue(playerId);
                await using var reader = await select.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    matches.Add(JsonSerializer.Deserialize<OnlineMatchHistory>(reader.GetString(0))
                        ?? throw new InvalidDataException("A stored Online match is empty."));
                }
            }
            foreach (var match in matches)
            {
                await using var update = new NpgsqlCommand("""
                    UPDATE online_match_history SET
                    player_one = CASE WHEN player_one = $1 THEN $2 ELSE player_one END,
                    player_two = CASE WHEN player_two = $1 THEN $2 ELSE player_two END,
                    result = $3 WHERE match_id = $4
                    """, connection, transaction);
                update.Parameters.AddWithValue(playerId);
                update.Parameters.AddWithValue(Guid.Empty);
                update.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(match.AnonymizePlayer(playerId)));
                update.Parameters.AddWithValue(match.MatchId);
                await update.ExecuteNonQueryAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
        }
        finally { gate.Release(); }
    }
}
