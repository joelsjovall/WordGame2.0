using Npgsql;
using WordGame.Application.Friends;

namespace WordGame.Infrastructure.Friends;

// friend_links (migration 0008). Changes between two players are serialized by a transaction-scoped advisory lock
// on the unordered pair, so crossing requests, accepts and blocks cannot interleave.
public sealed class PostgresFriendStore(NpgsqlDataSource dataSource) : IFriendStore
{
    private const string Columns = "player_id, other_player_id, kind, created_at";

    public async Task<IReadOnlyList<FriendLink>> GetAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand(
            $"SELECT {Columns} FROM friend_links WHERE player_id = $1 OR other_player_id = $1");
        command.Parameters.AddWithValue(playerId);
        return await ReadAsync(command, cancellationToken);
    }

    public async Task<T> UpdatePairAsync<T>(Guid a, Guid b, Func<IReadOnlyList<FriendLink>, (FriendChange Change, T Result)> update,
        CancellationToken cancellationToken = default)
    {
        var (low, high) = a.CompareTo(b) < 0 ? (a, b) : (b, a);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var command = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtextextended($1, 0))", connection, transaction))
        {
            command.Parameters.AddWithValue($"friend:{low}:{high}");
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        IReadOnlyList<FriendLink> current;
        await using (var command = new NpgsqlCommand($"""
            SELECT {Columns} FROM friend_links
            WHERE (player_id = $1 AND other_player_id = $2) OR (player_id = $2 AND other_player_id = $1)
            """, connection, transaction))
        {
            command.Parameters.AddWithValue(a);
            command.Parameters.AddWithValue(b);
            current = await ReadAsync(command, cancellationToken);
        }
        var (change, result) = update(current);
        foreach (var link in change.Remove)
        {
            await using var command = new NpgsqlCommand(
                "DELETE FROM friend_links WHERE player_id = $1 AND other_player_id = $2 AND kind = $3", connection, transaction);
            command.Parameters.AddWithValue(link.PlayerId);
            command.Parameters.AddWithValue(link.OtherPlayerId);
            command.Parameters.AddWithValue(Kind(link.Kind));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        foreach (var link in change.Add)
        {
            await using var command = new NpgsqlCommand(
                $"INSERT INTO friend_links ({Columns}) VALUES ($1, $2, $3, $4) ON CONFLICT DO NOTHING", connection, transaction);
            command.Parameters.AddWithValue(link.PlayerId);
            command.Parameters.AddWithValue(link.OtherPlayerId);
            command.Parameters.AddWithValue(Kind(link.Kind));
            command.Parameters.AddWithValue(link.CreatedAt);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task MovePlayerAsync(Guid fromPlayerId, Guid toPlayerId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        foreach (var column in new[] { "player_id", "other_player_id" })
        {
            await using var command = new NpgsqlCommand(
                $"UPDATE friend_links SET {column} = $2 WHERE {column} = $1", connection, transaction);
            command.Parameters.AddWithValue(fromPlayerId);
            command.Parameters.AddWithValue(toPlayerId);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RemovePlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand("DELETE FROM friend_links WHERE player_id = $1 OR other_player_id = $1");
        command.Parameters.AddWithValue(playerId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string Kind(FriendLinkKind kind) => kind switch
    {
        FriendLinkKind.Request => "request",
        FriendLinkKind.Friend => "friend",
        _ => "block"
    };

    private static async Task<IReadOnlyList<FriendLink>> ReadAsync(NpgsqlCommand command, CancellationToken cancellationToken)
    {
        var links = new List<FriendLink>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            links.Add(new(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2) switch
            {
                "request" => FriendLinkKind.Request,
                "friend" => FriendLinkKind.Friend,
                _ => FriendLinkKind.Block
            }, reader.GetFieldValue<DateTimeOffset>(3)));
        }
        return links;
    }
}
