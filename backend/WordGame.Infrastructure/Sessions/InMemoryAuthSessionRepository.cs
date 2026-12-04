using System.Collections.Concurrent;
using WordGame.Application.Sessions;

namespace WordGame.Infrastructure.Sessions;

// Used when no database is configured (local development and tests); sessions end with the process.
public sealed class InMemoryAuthSessionRepository : IAuthSessionRepository
{
    private static readonly TimeSpan AccountRetention = TimeSpan.FromDays(30);
    private readonly ConcurrentDictionary<Guid, Row> rows = new();

    // Stored rows, active or not.
    public int Count => rows.Count;

    public Task CreateAsync(AuthSessionRecord session, CancellationToken cancellationToken = default)
    {
        if (!rows.TryAdd(session.Id, new Row(session, null)))
        {
            throw new InvalidOperationException("Session already exists.");
        }
        return Task.CompletedTask;
    }

    public Task<AuthSessionRecord?> FindActiveAsync(byte[] secretHash, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult(rows.Values.FirstOrDefault(row => Active(row, now) && row.Session.SecretHash.AsSpan().SequenceEqual(secretHash))?.Session);

    public Task<IReadOnlyList<AuthSessionRecord>> ListActiveAsync(Guid playerId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AuthSessionRecord>>(rows.Values
            .Where(row => row.Session.PlayerId == playerId && Active(row, now))
            .Select(row => row.Session).OrderByDescending(session => session.LastSeenAt).ToArray());

    public Task<IReadOnlySet<Guid>> ActiveIdsAsync(IReadOnlyCollection<Guid> ids, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlySet<Guid>>(ids.Where(id => rows.TryGetValue(id, out var row) && Active(row, now)).ToHashSet());

    public Task TouchAsync(Guid id, DateTimeOffset lastSeenAt, DateTimeOffset expiresAt, CancellationToken cancellationToken = default)
    {
        Update(id, row => row.RevokedAt is null
            ? row with { Session = row.Session with { LastSeenAt = lastSeenAt, ExpiresAt = expiresAt } } : row);
        return Task.CompletedTask;
    }

    public Task RevokeAsync(Guid id, DateTimeOffset now, SessionRevocationReason reason, CancellationToken cancellationToken = default)
    {
        Update(id, row => row with { RevokedAt = row.RevokedAt ?? now });
        return Task.CompletedTask;
    }

    public Task RevokeAllAsync(Guid playerId, DateTimeOffset now, SessionRevocationReason reason, CancellationToken cancellationToken = default)
    {
        foreach (var row in rows.Values.Where(row => row.Session.PlayerId == playerId))
        {
            Update(row.Session.Id, current => current with { RevokedAt = current.RevokedAt ?? now });
        }
        return Task.CompletedTask;
    }

    public Task PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        foreach (var row in rows.Values)
        {
            var ended = row.RevokedAt is { } revoked && revoked < row.Session.ExpiresAt ? revoked : row.Session.ExpiresAt;
            var keepUntil = row.Session.Kind == PlayerSessionKind.Guest ? ended : ended + AccountRetention;
            if ((row.Session.Kind == PlayerSessionKind.Guest && row.RevokedAt is not null) || keepUntil <= now)
            {
                rows.TryRemove(row.Session.Id, out _);
            }
        }
        return Task.CompletedTask;
    }

    private static bool Active(Row row, DateTimeOffset now) => row.RevokedAt is null && row.Session.ExpiresAt > now;

    private void Update(Guid id, Func<Row, Row> change)
    {
        while (rows.TryGetValue(id, out var row) && !rows.TryUpdate(id, change(row), row)) { }
    }

    private sealed record Row(AuthSessionRecord Session, DateTimeOffset? RevokedAt);
}
