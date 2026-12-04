using System.Collections.Concurrent;
using WordGame.Application.Sessions;

namespace WordGame.Infrastructure.Sessions;

// Used when no database is configured (local development and tests); credentials end with the process.
public sealed class InMemoryGuestCredentialRepository : IGuestCredentialRepository
{
    private readonly ConcurrentDictionary<Guid, Row> rows = new();

    public Task CreateAsync(GuestCredentialRecord credential, CancellationToken cancellationToken = default)
    {
        if (!rows.TryAdd(credential.Id, new Row(credential, null)))
        {
            throw new InvalidOperationException("Guest credential already exists.");
        }
        return Task.CompletedTask;
    }

    public Task<GuestCredentialRecord?> FindActiveAsync(byte[] secretHash, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult(rows.Values.FirstOrDefault(row => row.RevokedAt is null && row.Credential.ExpiresAt > now
            && row.Credential.SecretHash.AsSpan().SequenceEqual(secretHash))?.Credential);

    public Task TouchAsync(Guid id, DateTimeOffset lastUsedAt, DateTimeOffset expiresAt, CancellationToken cancellationToken = default)
    {
        Update(id, row => row with { Credential = row.Credential with { LastUsedAt = lastUsedAt, ExpiresAt = expiresAt } });
        return Task.CompletedTask;
    }

    public Task RevokeAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        Update(id, row => row with { RevokedAt = row.RevokedAt ?? now });
        return Task.CompletedTask;
    }

    public Task RevokeAllAsync(Guid playerId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        foreach (var row in rows.Values.Where(row => row.Credential.PlayerId == playerId))
        {
            Update(row.Credential.Id, current => current with { RevokedAt = current.RevokedAt ?? now });
        }
        return Task.CompletedTask;
    }

    public Task PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        foreach (var row in rows.Values.Where(row => row.RevokedAt is not null || row.Credential.ExpiresAt <= now))
        {
            rows.TryRemove(row.Credential.Id, out _);
        }
        return Task.CompletedTask;
    }

    private void Update(Guid id, Func<Row, Row> change)
    {
        while (rows.TryGetValue(id, out var row) && !rows.TryUpdate(id, change(row), row)) { }
    }

    private sealed record Row(GuestCredentialRecord Credential, DateTimeOffset? RevokedAt);
}
