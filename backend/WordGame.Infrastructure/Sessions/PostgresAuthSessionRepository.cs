using Npgsql;
using WordGame.Application.Sessions;

namespace WordGame.Infrastructure.Sessions;

public sealed class PostgresAuthSessionRepository(NpgsqlDataSource dataSource) : IAuthSessionRepository
{
    private const string Columns = "id, player_id, kind, persistent, secret_hash, created_at, last_seen_at, expires_at, absolute_expires_at, device_label";
    private const string ActiveFilter = "revoked_at IS NULL AND expires_at > $2";

    public async Task CreateAsync(AuthSessionRecord session, CancellationToken cancellationToken = default)
    {
        // A guest's persistent player row is created with its first session; accounts already have one.
        await using var batch = dataSource.CreateBatch();
        batch.BatchCommands.Add(Command("INSERT INTO players (id, created_at) VALUES ($1, $2) ON CONFLICT (id) DO NOTHING",
            session.PlayerId, session.CreatedAt));
        batch.BatchCommands.Add(Command($"""
            INSERT INTO auth_sessions ({Columns}) VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10)
            """, session.Id, session.PlayerId, Kind(session.Kind), session.Persistent, session.SecretHash, session.CreatedAt,
            session.LastSeenAt, session.ExpiresAt, (object?)session.AbsoluteExpiresAt ?? DBNull.Value,
            (object?)session.DeviceLabel ?? DBNull.Value));
        await batch.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<AuthSessionRecord?> FindActiveAsync(byte[] secretHash, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        (await ReadAsync($"SELECT {Columns} FROM auth_sessions WHERE secret_hash = $1 AND {ActiveFilter}",
            cancellationToken, secretHash, now)).SingleOrDefault();

    public async Task<IReadOnlyList<AuthSessionRecord>> ListActiveAsync(Guid playerId, DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        await ReadAsync($"SELECT {Columns} FROM auth_sessions WHERE player_id = $1 AND {ActiveFilter} ORDER BY last_seen_at DESC",
            cancellationToken, playerId, now);

    public async Task<IReadOnlySet<Guid>> ActiveIdsAsync(IReadOnlyCollection<Guid> ids, DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand($"SELECT id FROM auth_sessions WHERE id = ANY($1) AND {ActiveFilter}");
        command.Parameters.AddWithValue(ids.ToArray());
        command.Parameters.AddWithValue(now);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var active = new HashSet<Guid>();
        while (await reader.ReadAsync(cancellationToken)) { active.Add(reader.GetGuid(0)); }
        return active;
    }

    public Task TouchAsync(Guid id, DateTimeOffset lastSeenAt, DateTimeOffset expiresAt, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE auth_sessions SET last_seen_at = $2, expires_at = $3 WHERE id = $1 AND revoked_at IS NULL",
            cancellationToken, id, lastSeenAt, expiresAt);

    public Task RevokeAsync(Guid id, DateTimeOffset now, SessionRevocationReason reason, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE auth_sessions SET revoked_at = $2, revoked_reason = $3 WHERE id = $1 AND revoked_at IS NULL",
            cancellationToken, id, now, reason.ToString());

    public Task RevokeAllAsync(Guid playerId, DateTimeOffset now, SessionRevocationReason reason, CancellationToken cancellationToken = default) =>
        ExecuteAsync("UPDATE auth_sessions SET revoked_at = $2, revoked_reason = $3 WHERE player_id = $1 AND revoked_at IS NULL",
            cancellationToken, playerId, now, reason.ToString());

    public Task PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken = default) =>
        ExecuteAsync("""
            DELETE FROM auth_sessions
            WHERE (kind = 'guest' AND (revoked_at IS NOT NULL OR expires_at <= $1))
               OR (kind = 'account' AND LEAST(COALESCE(revoked_at, expires_at), expires_at) <= $1 - interval '30 days')
            """, cancellationToken, now);

    private async Task<IReadOnlyList<AuthSessionRecord>> ReadAsync(string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = dataSource.CreateCommand(sql);
        foreach (var value in values) { command.Parameters.AddWithValue(value); }
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<AuthSessionRecord>();
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new AuthSessionRecord(reader.GetGuid(0), reader.GetGuid(1),
                reader.GetString(2) == "account" ? PlayerSessionKind.Account : PlayerSessionKind.Guest, reader.GetBoolean(3),
                reader.GetFieldValue<byte[]>(4), reader.GetFieldValue<DateTimeOffset>(5), reader.GetFieldValue<DateTimeOffset>(6),
                reader.GetFieldValue<DateTimeOffset>(7), reader.IsDBNull(8) ? null : reader.GetFieldValue<DateTimeOffset>(8),
                reader.IsDBNull(9) ? null : reader.GetString(9)));
        }
        return rows;
    }

    private async Task ExecuteAsync(string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = dataSource.CreateCommand(sql);
        foreach (var value in values) { command.Parameters.AddWithValue(value); }
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string Kind(PlayerSessionKind kind) => kind == PlayerSessionKind.Account ? "account" : "guest";

    private static NpgsqlBatchCommand Command(string sql, params object[] values)
    {
        var command = new NpgsqlBatchCommand(sql);
        foreach (var value in values) { command.Parameters.Add(new NpgsqlParameter { Value = value }); }
        return command;
    }
}
