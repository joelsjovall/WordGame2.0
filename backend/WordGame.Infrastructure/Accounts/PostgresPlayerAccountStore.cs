using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using WordGame.Application.Accounts;

namespace WordGame.Infrastructure.Accounts;

public sealed class PostgresPlayerAccountStore(NpgsqlDataSource dataSource) : IPlayerAccountStore
{
    public async Task<PlayerAccount?> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand("SELECT data::text FROM player_accounts WHERE player_id = $1");
        command.Parameters.AddWithValue(playerId);
        return await ReadAsync(command, cancellationToken);
    }

    public async Task<PlayerAccount?> GetByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand("SELECT data::text FROM player_accounts WHERE username_normalized = $1");
        command.Parameters.AddWithValue(normalizedUsername);
        return await ReadAsync(command, cancellationToken);
    }

    public async Task<IReadOnlyList<PlayerAccount>> GetPendingDeletionAsync(CancellationToken cancellationToken = default)
    {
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

    public async Task<PlayerAccount?> GetByDisplayNameAsync(string normalizedDisplayName, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand(
            "SELECT a.data::text FROM player_accounts a JOIN players p ON p.id = a.player_id WHERE p.normalized_display_name = $1");
        command.Parameters.AddWithValue(normalizedDisplayName);
        return await ReadAsync(command, cancellationToken);
    }

    public async Task<bool> DisplayNameTakenAsync(string normalizedDisplayName, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand("SELECT EXISTS (SELECT 1 FROM players WHERE normalized_display_name = $1)");
        command.Parameters.AddWithValue(normalizedDisplayName);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken) ?? false);
    }

    public async Task<bool> TryCreateAsync(PlayerAccount account, CancellationToken cancellationToken = default)
    {
        // The account, its persistent player row and its public display name are created together or not at all.
        // players.normalized_display_name is unique, so a concurrent registration with the same name fails here.
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var player = new NpgsqlCommand(
            "INSERT INTO players (id, created_at) VALUES ($1, $2) ON CONFLICT (id) DO NOTHING", connection, transaction))
        {
            player.Parameters.AddWithValue(account.PlayerId);
            player.Parameters.AddWithValue(account.CreatedAt);
            await player.ExecuteNonQueryAsync(cancellationToken);
        }
        if (account.DisplayName is not null)
        {
            await using var name = new NpgsqlCommand("""
                UPDATE players SET display_name = $2, normalized_display_name = $3, display_name_changed_at = $4,
                    version = version + 1
                WHERE id = $1
                """, connection, transaction);
            name.Parameters.AddWithValue(account.PlayerId);
            name.Parameters.AddWithValue(account.DisplayName);
            name.Parameters.AddWithValue(DisplayNames.Normalize(account.DisplayName));
            name.Parameters.AddWithValue(account.CreatedAt);
            try { await name.ExecuteNonQueryAsync(cancellationToken); }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return false;
            }
        }
        await using var command = new NpgsqlCommand("""
            INSERT INTO player_accounts (id, player_id, username_normalized, version, data)
            VALUES ($1, $2, $3, $4, $5) ON CONFLICT DO NOTHING
            """, connection, transaction);
        command.Parameters.AddWithValue(account.Id);
        command.Parameters.AddWithValue(account.PlayerId);
        command.Parameters.AddWithValue(account.NormalizedUsername);
        command.Parameters.AddWithValue(account.Version);
        command.Parameters.AddWithValue(NpgsqlDbType.Jsonb, JsonSerializer.Serialize(account));
        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> TryReplaceAsync(PlayerAccount account, long expectedVersion, CancellationToken cancellationToken = default)
    {
        if (account.Version != expectedVersion + 1) { return false; }
        // The account and its public display name change together; players.normalized_display_name stays the final guard.
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            var replaced = await ExecuteAsync(connection, transaction, cancellationToken, """
                UPDATE player_accounts SET username_normalized = $1, version = $2, data = $3
                WHERE id = $4 AND version = $5 AND data->>'DeletionPendingAt' IS NULL
                """, account.NormalizedUsername, account.Version,
                new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Jsonb, Value = JsonSerializer.Serialize(account) },
                account.Id, expectedVersion);
            if (replaced != 1)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return false;
            }
            if (account.DisplayName is not null)
            {
                await ExecuteAsync(connection, transaction, cancellationToken, """
                    UPDATE players SET display_name = $2, normalized_display_name = $3,
                        display_name_changed_at = COALESCE($4, display_name_changed_at), version = version + 1
                    WHERE id = $1 AND display_name IS DISTINCT FROM $2
                    """, account.PlayerId, account.DisplayName, DisplayNames.Normalize(account.DisplayName),
                    new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = (object?)account.DisplayNameChangedAt ?? DBNull.Value });
            }
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return false;
        }
    }

    public async Task<bool> TryMovePlayerAsync(PlayerAccount account, Guid previousPlayerId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        // One transaction: the display name leaves the previous player, the guest player takes it, and the account
        // points at the guest player. The version check and unique player_id reject concurrent or repeated moves.
        if (account.Version != expectedVersion + 1) { return false; }
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await ExecuteAsync(connection, transaction, cancellationToken,
                "INSERT INTO players (id, created_at) VALUES ($1, $2) ON CONFLICT (id) DO NOTHING",
                account.PlayerId, account.CreatedAt);
            await ExecuteAsync(connection, transaction, cancellationToken, """
                UPDATE players SET display_name = NULL, normalized_display_name = NULL, display_name_changed_at = NULL,
                    version = version + 1
                WHERE id = $1
                """, previousPlayerId);
            if (account.DisplayName is not null)
            {
                await ExecuteAsync(connection, transaction, cancellationToken, """
                    UPDATE players SET display_name = $2, normalized_display_name = $3, version = version + 1 WHERE id = $1
                    """, account.PlayerId, account.DisplayName, DisplayNames.Normalize(account.DisplayName));
            }
            var moved = await ExecuteAsync(connection, transaction, cancellationToken, """
                UPDATE player_accounts SET player_id = $1, version = $2, data = $3
                WHERE id = $4 AND version = $5 AND player_id = $6 AND data->>'DeletionPendingAt' IS NULL
                """, account.PlayerId, account.Version, new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Jsonb, Value = JsonSerializer.Serialize(account) },
                account.Id, expectedVersion, previousPlayerId);
            if (moved != 1)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                return false;
            }
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return false;
        }
    }

    private static async Task<int> ExecuteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        CancellationToken cancellationToken, string sql, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var value in values)
        { command.Parameters.Add(value as NpgsqlParameter ?? new NpgsqlParameter { Value = value }); }
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<bool> TryDeleteAsync(Guid accountId, long expectedVersion, CancellationToken cancellationToken = default)
    {
        // The player row stays for retained match references; its public name is removed with the account.
        await using var command = dataSource.CreateCommand("""
            WITH deleted AS (
                DELETE FROM player_accounts WHERE id = $1 AND version = $2 AND data->>'DeletionPendingAt' IS NOT NULL
                RETURNING player_id
            ), cleared AS (
                UPDATE players SET display_name = NULL, normalized_display_name = NULL,
                    display_name_changed_at = NULL, version = version + 1
                WHERE id IN (SELECT player_id FROM deleted)
            )
            SELECT count(*) FROM deleted
            """);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(expectedVersion);
        return (long)(await command.ExecuteScalarAsync(cancellationToken) ?? 0L) == 1;
    }

    private static async Task<PlayerAccount?> ReadAsync(NpgsqlCommand command, CancellationToken cancellationToken)
    {
        var json = await command.ExecuteScalarAsync(cancellationToken) as string;
        return json is null ? null : JsonSerializer.Deserialize<PlayerAccount>(json)
            ?? throw new InvalidDataException("A stored player account is empty.");
    }
}
