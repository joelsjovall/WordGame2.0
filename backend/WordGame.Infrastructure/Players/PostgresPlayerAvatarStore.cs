using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using WordGame.Application.Accounts;

namespace WordGame.Infrastructure.Players;

// players.avatar (migration 0007): one row per player, guest or account.
public sealed class PostgresPlayerAvatarStore(NpgsqlDataSource dataSource) : IPlayerAvatarStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyDictionary<Guid, PlayerAvatar>> GetAsync(IReadOnlyCollection<Guid> playerIds,
        CancellationToken cancellationToken = default)
    {
        var avatars = new Dictionary<Guid, PlayerAvatar>();
        if (playerIds.Count == 0) { return avatars; }
        await using var command = dataSource.CreateCommand(
            "SELECT id, avatar::text FROM players WHERE id = ANY($1) AND avatar IS NOT NULL");
        command.Parameters.AddWithValue(playerIds.ToArray());
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            // A stored value that no longer passes the allow-list falls back to the player's default.
            var avatar = JsonSerializer.Deserialize<PlayerAvatar>(reader.GetString(1), Json);
            if (PlayerAvatarCatalog.IsValid(avatar)) { avatars[reader.GetGuid(0)] = avatar!; }
        }
        return avatars;
    }

    public async Task SetAsync(Guid playerId, PlayerAvatar avatar, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand("""
            INSERT INTO players (id, avatar) VALUES ($1, $2)
            ON CONFLICT (id) DO UPDATE SET avatar = EXCLUDED.avatar, version = players.version + 1
            """);
        command.Parameters.AddWithValue(playerId);
        command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Jsonb, Value = JsonSerializer.Serialize(avatar, Json) });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task RemoveAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand(
            "UPDATE players SET avatar = NULL, version = version + 1 WHERE id = $1 AND avatar IS NOT NULL");
        command.Parameters.AddWithValue(playerId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
