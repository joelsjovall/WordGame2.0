using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using WordGame.Application.Sessions;

namespace WordGame.Infrastructure.Sessions;

// Issues opaque 256-bit credentials for guest and account sessions. Only SHA-256 hashes are stored (auth_sessions).
// Authenticated sessions and their revocation tokens are cached in process; RevalidateAsync (every few minutes)
// drops sessions revoked or expired elsewhere, which is the multi-instance plan (authentication.md §5).
public sealed class GuestSessionStore(IAuthSessionRepository repository, TimeProvider clock) : IGuestSessionStore, IDisposable
{
    public static readonly TimeSpan GuestIdleLifetime = TimeSpan.FromDays(90);
    public static readonly TimeSpan AccountLifetime = TimeSpan.FromHours(24);
    public static readonly TimeSpan RememberedIdleLifetime = TimeSpan.FromDays(7);
    public static readonly TimeSpan RememberedAbsoluteLifetime = TimeSpan.FromDays(30);
    // Sliding-expiry writes are throttled to one per session per interval.
    public static readonly TimeSpan TouchInterval = TimeSpan.FromHours(1);
    private const int SecretBytes = 32;

    private readonly ConcurrentDictionary<Guid, Entry> sessions = new();
    private readonly ConcurrentDictionary<string, Guid> byHash = new(StringComparer.Ordinal);
    private long revocations;

    public async Task<IssuedGuestSession> IssueAsync(Guid playerId, PlayerSessionKind kind, SessionIssueOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (playerId == Guid.Empty)
        {
            throw new ArgumentException("A session requires a nonempty player ID.", nameof(playerId));
        }
        options ??= new SessionIssueOptions();
        var persistent = kind == PlayerSessionKind.Guest || options.Persistent;
        var now = clock.GetUtcNow();
        DateTimeOffset? absolute = kind == PlayerSessionKind.Guest ? null
            : now + (persistent ? RememberedAbsoluteLifetime : AccountLifetime);
        var expiresAt = Idle(kind, persistent) is { } idle ? Min(now + idle, absolute) : absolute!.Value;
        var secret = RandomNumberGenerator.GetBytes(SecretBytes);
        var hash = SHA256.HashData(secret);
        var id = Guid.NewGuid();
        await repository.CreateAsync(new AuthSessionRecord(id, playerId, kind, persistent, hash, now, now, expiresAt, absolute,
            options.DeviceLabel), cancellationToken);
        var cancellation = new CancellationTokenSource();
        var session = new GuestSession(id, playerId, now, expiresAt, cancellation.Token, kind);
        var key = Convert.ToHexString(hash);
        sessions[id] = new Entry(session, cancellation, key, now, persistent, absolute);
        byHash[key] = id;
        return new IssuedGuestSession(session, Base64Url.EncodeToString(secret), persistent);
    }

    public async Task<GuestAuthentication?> AuthenticateAsync(string credential, CancellationToken cancellationToken = default)
    {
        if (Decode(credential) is not { } secret)
        {
            return null;
        }
        var hash = SHA256.HashData(secret);
        var entry = await CachedOrLoadAsync(hash, Convert.ToHexString(hash), cancellationToken);
        var now = clock.GetUtcNow();
        if (entry is null)
        {
            return null;
        }
        if (now >= entry.Session.ExpiresAt)
        {
            RemoveLocal(entry.Session.Id);
            return null;
        }
        if (Idle(entry.Session.Kind, entry.Persistent) is not { } idle || now - entry.LastPersistedUse < TouchInterval)
        {
            return new GuestAuthentication(entry.Session, false, entry.Persistent);
        }
        var expiresAt = Min(now + idle, entry.Absolute);
        await repository.TouchAsync(entry.Session.Id, now, expiresAt, cancellationToken);
        var extended = entry with { Session = entry.Session with { ExpiresAt = expiresAt }, LastPersistedUse = now };
        if (sessions.TryUpdate(entry.Session.Id, extended, entry))
        {
            return new GuestAuthentication(extended.Session, true, entry.Persistent);
        }
        return Get(entry.Session.Id) is { } current ? new GuestAuthentication(current, false, entry.Persistent) : null;
    }

    public GuestSession? Get(Guid sessionId)
    {
        if (!sessions.TryGetValue(sessionId, out var entry))
        {
            return null;
        }
        if (clock.GetUtcNow() >= entry.Session.ExpiresAt)
        {
            RemoveLocal(sessionId);
            return null;
        }
        return entry.Session;
    }

    public async Task<IReadOnlyList<SessionSummary>> ListAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        (await repository.ListActiveAsync(playerId, clock.GetUtcNow(), cancellationToken))
            .Select(row => new SessionSummary(row.Id, row.Kind, row.CreatedAt, row.LastSeenAt, row.ExpiresAt, row.DeviceLabel))
            .ToArray();

    public async Task RevokeAsync(Guid sessionId, SessionRevocationReason reason, CancellationToken cancellationToken = default)
    {
        RemoveLocal(sessionId);
        // Revocation must not be abandoned halfway when the caller's request is aborted.
        await repository.RevokeAsync(sessionId, clock.GetUtcNow(), reason, CancellationToken.None);
        Interlocked.Increment(ref revocations);
        // Drops a copy a concurrent authentication may have loaded before the revocation was stored.
        RemoveLocal(sessionId);
    }

    public async Task RevokeAllAsync(Guid playerId, SessionRevocationReason reason, CancellationToken cancellationToken = default)
    {
        RemovePlayerLocal(playerId);
        await repository.RevokeAllAsync(playerId, clock.GetUtcNow(), reason, CancellationToken.None);
        Interlocked.Increment(ref revocations);
        RemovePlayerLocal(playerId);
    }

    public async Task RevalidateAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var cached = sessions.Keys.ToArray();
        if (cached.Length == 0)
        {
            return;
        }
        var active = await repository.ActiveIdsAsync(cached, now, cancellationToken);
        foreach (var id in cached.Where(id => !active.Contains(id)))
        {
            RemoveLocal(id);
        }
    }

    public Task PurgeAsync(CancellationToken cancellationToken = default) => repository.PurgeAsync(clock.GetUtcNow(), cancellationToken);

    public void Dispose()
    {
        foreach (var id in sessions.Keys)
        {
            RemoveLocal(id);
        }
    }

    private static TimeSpan? Idle(PlayerSessionKind kind, bool persistent) =>
        kind == PlayerSessionKind.Guest ? GuestIdleLifetime : persistent ? RememberedIdleLifetime : null;

    private static DateTimeOffset Min(DateTimeOffset value, DateTimeOffset? limit) => limit is { } max && max < value ? max : value;

    private async Task<Entry?> CachedOrLoadAsync(byte[] hash, string key, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (byHash.TryGetValue(key, out var cachedId) && sessions.TryGetValue(cachedId, out var cached))
            {
                return cached;
            }
            var observed = Interlocked.Read(ref revocations);
            var record = await repository.FindActiveAsync(hash, clock.GetUtcNow(), cancellationToken);
            if (record is null)
            {
                return null;
            }
            var cancellation = new CancellationTokenSource();
            var loaded = new Entry(new GuestSession(record.Id, record.PlayerId, record.CreatedAt, record.ExpiresAt, cancellation.Token,
                record.Kind), cancellation, key, record.LastSeenAt, record.Persistent, record.AbsoluteExpiresAt);
            if (sessions.TryAdd(record.Id, loaded))
            {
                byHash[key] = record.Id;
            }
            else
            {
                cancellation.Dispose();
            }
            if (Interlocked.Read(ref revocations) == observed)
            {
                return sessions.TryGetValue(record.Id, out var current) ? current : null;
            }
            // A revocation ran while the session was loading; drop it and read the stored state again.
            RemoveLocal(record.Id);
        }
        return null;
    }

    private void RemovePlayerLocal(Guid playerId)
    {
        foreach (var pair in sessions)
        {
            if (pair.Value.Session.PlayerId == playerId) { RemoveLocal(pair.Key); }
        }
    }

    private void RemoveLocal(Guid sessionId)
    {
        if (sessions.TryRemove(sessionId, out var entry))
        {
            byHash.TryRemove(new KeyValuePair<string, Guid>(entry.HashKey, sessionId));
            entry.Cancellation.Cancel();
            entry.Cancellation.Dispose();
        }
    }

    private static byte[]? Decode(string credential)
    {
        if (string.IsNullOrEmpty(credential) || credential.Length > 64)
        {
            return null;
        }
        try
        {
            var bytes = Base64Url.DecodeFromChars(credential);
            return bytes.Length == SecretBytes ? bytes : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private sealed record Entry(GuestSession Session, CancellationTokenSource Cancellation, string HashKey,
        DateTimeOffset LastPersistedUse, bool Persistent, DateTimeOffset? Absolute);
}
