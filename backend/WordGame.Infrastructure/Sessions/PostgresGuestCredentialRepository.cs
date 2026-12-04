using Npgsql;
using WordGame.Application.Sessions;

namespace WordGame.Infrastructure.Sessions;

public sealed class PostgresGuestCredentialRepository(NpgsqlDataSource dataSource) : IGuestCredentialRepository
{
    public async Task CreateAsync(GuestCredentialRecord credential, CancellationToken cancellationToken = default)
    {
        // The guest's persistent player row and its credential are created together.
        await using var batch = dataSource.CreateBatch();
        batch.BatchCommands.Add(Command("INSERT INTO players (id, created_at) VALUES ($1, $2) ON CONFLICT (id) DO NOTHING",
            credential.PlayerId, credential.CreatedAt));
        batch.BatchCommands.Add(Command("""
            INSERT INTO guest_credentials (id, player_id, secret_hash, created_at, last_used_at, expires_at)
            VALUES ($1, $2, $3, $4, $5, $6)
            """, credential.Id, credential.PlayerId, credential.SecretHash, credential.CreatedAt, credential.LastUsedAt,
            credential.ExpiresAt));
        await batch.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<GuestCredentialRecord?> FindActiveAsync(byte[] secretHash, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand("""
            SELECT id, player_id, created_at, last_used_at, expires_at FROM guest_credentials
            WHERE secret_hash = $1 AND revoked_at IS NULL AND expires_at > $2
            """);
        command.Parameters.AddWithValue(secretHash);
        command.Parameters.AddWithValue(now);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }
        return new GuestCredentialRecord(reader.GetGuid(0), reader.GetGuid(1), secretHash,
            reader.GetFieldValue<DateTimeOffset>(2), reader.GetFieldValue<DateTimeOffset>(3), reader.GetFieldValue<DateTimeOffset>(4));
    }

    public Task TouchAsync(Guid id, DateTimeOffset lastUsedAt, DateTimeOffset expiresAt, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE guest_credentials SET last_used_at = $2, expires_at = $3 WHERE id = $1 AND revoked_at IS NULL",
            cancellationToken, id, lastUsedAt, expiresAt);

    public Task RevokeAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE guest_credentials SET revoked_at = $2 WHERE id = $1 AND revoked_at IS NULL", cancellationToken, id, now);

    public Task RevokeAllAsync(Guid playerId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE guest_credentials SET revoked_at = $2 WHERE player_id = $1 AND revoked_at IS NULL",
            cancellationToken, playerId, now);

    public Task PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken = default) =>
        ExecuteAsync("DELETE FROM guest_credentials WHERE revoked_at IS NOT NULL OR expires_at <= $1", cancellationToken, now);

    private async Task ExecuteAsync(string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = dataSource.CreateCommand(sql);
        foreach (var value in values) { command.Parameters.AddWithValue(value); }
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static NpgsqlBatchCommand Command(string sql, params object[] values)
    {
        var command = new NpgsqlBatchCommand(sql);
        foreach (var value in values) { command.Parameters.Add(new NpgsqlParameter { Value = value }); }
        return command;
    }
}
