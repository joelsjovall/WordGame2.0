using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using WordGame.Application.Accounts;

namespace WordGame.Infrastructure.Accounts;

public sealed class PostgresPlayerAccountStore(NpgsqlDataSource dataSource) : IPlayerAccountStore
{
    private readonly SemaphoreSlim initialization = new(1, 1);
    private volatile bool initialized;

    public async Task<PlayerAccount?> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await EnsureCreatedAsync(cancellationToken);
        await using var command = dataSource.CreateCommand("SELECT data::text FROM player_accounts WHERE player_id = $1");
        command.Parameters.AddWithValue(playerId);
        return await ReadAsync(command, cancellationToken);
    }

    public async Task<PlayerAccount?> GetByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken = default)
    {
        await EnsureCreatedAsync(cancellationToken);
        await using var command = dataSource.CreateCommand("SELECT data::text FROM player_accounts WHERE username_normalized = $1");
        command.Parameters.AddWithValue(normalizedUsername);
        return await ReadAsync(command, cancellationToken);
    }

    public async Task<IReadOnlyList<PlayerAccount>> GetPendingDeletionAsync(CancellationToken cancellationToken = default)
    {
        await EnsureCreatedAsync(cancellationToken);
        await using var command = dataSource.CreateCommand(
            "SELECT data::text FROM player_accounts WHERE data->>'DeletionPendingAt' IS NOT NULL");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var accounts = new List<PlayerAccount>();
        while (await reader.ReadAsync(cancellationToken))
        {
            accounts.Add(JsonSerializer.Deserialize<PlayerAccount>(reader.GetString(0))
                ?? throw new InvalidDataException("A stored player account is empty."));
        }
        return accounts;
    }

    public async Task<bool> TryCreateAsync(PlayerAccount account, CancellationToken cancellationToken = default)
    {
        await EnsureCreatedAsync(cancellationToken);
        await using var command = dataSource.CreateCommand("""
            INSERT INTO player_accounts (id, player_id, username_normalized, version, data)
            VALUES ($1, $2, $3, $4, $5) ON CONFLICT DO NOTHING
            """);
        command.Parameters.AddWithValue(account.Id);
        command.Parameters.AddWithValue(account.PlayerId);
        command.Parameters.AddWithValue(account.NormalizedUsername);
        command.Parameters.AddWithValue(account.Version);
        command.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(account));
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    public async Task<bool> TryReplaceAsync(PlayerAccount account, long expectedVersion, CancellationToken cancellationToken = default)
    {
        if (account.Version != expectedVersion + 1) { return false; }
        await EnsureCreatedAsync(cancellationToken);
        await using var command = dataSource.CreateCommand("""
            UPDATE player_accounts SET username_normalized = $1, version = $2, data = $3
            WHERE id = $4 AND version = $5 AND data->>'DeletionPendingAt' IS NULL
            """);
        command.Parameters.AddWithValue(account.NormalizedUsername);
        command.Parameters.AddWithValue(account.Version);
        command.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(account));
        command.Parameters.AddWithValue(account.Id);
        command.Parameters.AddWithValue(expectedVersion);
        try { return await command.ExecuteNonQueryAsync(cancellationToken) == 1; }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation) { return false; }
    }

    public async Task<bool> TryDeleteAsync(Guid accountId, long expectedVersion, CancellationToken cancellationToken = default)
    {
        await EnsureCreatedAsync(cancellationToken);
        await using var command = dataSource.CreateCommand("""
            DELETE FROM player_accounts WHERE id = $1 AND version = $2 AND data->>'DeletionPendingAt' IS NOT NULL
            """);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(expectedVersion);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    private static async Task<PlayerAccount?> ReadAsync(NpgsqlCommand command, CancellationToken cancellationToken)
    {
        var json = await command.ExecuteScalarAsync(cancellationToken) as string;
        return json is null ? null : JsonSerializer.Deserialize<PlayerAccount>(json)
            ?? throw new InvalidDataException("A stored player account is empty.");
    }

    private async Task EnsureCreatedAsync(CancellationToken cancellationToken)
    {
        if (initialized) { return; }
        await initialization.WaitAsync(cancellationToken);
        try
        {
            if (initialized) { return; }
            await using var command = dataSource.CreateCommand("""
                CREATE TABLE IF NOT EXISTS player_accounts (
                    id uuid PRIMARY KEY,
                    player_id uuid NOT NULL UNIQUE,
                    username_normalized text NOT NULL UNIQUE,
                    version bigint NOT NULL,
                    data jsonb NOT NULL
                )
                """);
            await command.ExecuteNonQueryAsync(cancellationToken);
            initialized = true;
        }
        finally { initialization.Release(); }
    }
}
