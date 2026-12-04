using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using WordGame.Application.Sessions;

namespace WordGame.Infrastructure.Sessions;

// Issues opaque 256-bit credentials and keeps authenticated sessions (with their revocation tokens) in memory.
// Guest credentials are persisted as SHA-256 hashes with a sliding expiry; account sessions are memory-only until F070.
// The in-process cache assumes one instance (render.yaml numInstances: 1, audit V16).
public sealed class GuestSessionStore(IGuestCredentialRepository credentials, TimeProvider clock) : IGuestSessionStore, IDisposable
{
    public static readonly TimeSpan GuestLifetime = TimeSpan.FromDays(90);
    public static readonly TimeSpan AccountLifetime = TimeSpan.FromDays(1);
    // Sliding-expiry writes are throttled to one per credential per interval.
    public static readonly TimeSpan TouchInterval = TimeSpan.FromHours(1);
    private const int SecretBytes = 32;

    private readonly ConcurrentDictionary<Guid, Entry> sessions = new();
    private readonly ConcurrentDictionary<string, Guid> byHash = new(StringComparer.Ordinal);
    private long revocations;
    private long nextPurgeTicks;

    public async Task<IssuedGuestSession> IssueAsync(Guid playerId, PlayerSessionKind kind, CancellationToken cancellationToken = default)
    {
        if (playerId == Guid.Empty)
        {
            throw new ArgumentException("A guest requires a nonempty player ID.", nameof(playerId));
        }
        var now = clock.GetUtcNow();
        foreach (var pair in sessions)
        {
            if (now >= pair.Value.Session.ExpiresAt) { RemoveLocal(pair.Key); }
        }
        await PurgeIfDueAsync(now, cancellationToken);
        var secret = RandomNumberGenerator.GetBytes(SecretBytes);
        var hash = SHA256.HashData(secret);
        var id = Guid.NewGuid();
        var expiresAt = now + (kind == PlayerSessionKind.Guest ? GuestLifetime : AccountLifetime);
        if (kind == PlayerSessionKind.Guest)
        {
            await credentials.CreateAsync(new GuestCredentialRecord(id, playerId, hash, now, now, expiresAt), cancellationToken);
        }
        var cancellation = new CancellationTokenSource();
        var session = new GuestSession(id, playerId, now, expiresAt, cancellation.Token);
        var key = Convert.ToHexString(hash);
        sessions[id] = new Entry(session, cancellation, kind, key, now);
        byHash[key] = id;
        return new IssuedGuestSession(session, Base64Url.EncodeToString(secret));
    }

    public async Task<GuestAuthentication?> AuthenticateAsync(string credential, CancellationToken cancellationToken = default)
    {
        if (Decode(credential) is not { } secret)
        {
            return null;
        }
        var hash = SHA256.HashData(secret);
        var key = Convert.ToHexString(hash);
        var entry = await CachedOrLoadAsync(hash, key, cancellationToken);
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
        if (entry.Kind != PlayerSessionKind.Guest || now - entry.LastPersistedUse < TouchInterval)
        {
            return new GuestAuthentication(entry.Session, false);
        }
        var expiresAt = now + GuestLifetime;
        await credentials.TouchAsync(entry.Session.Id, now, expiresAt, cancellationToken);
        var extended = entry with { Session = entry.Session with { ExpiresAt = expiresAt }, LastPersistedUse = now };
        if (sessions.TryUpdate(entry.Session.Id, extended, entry))
        {
            return new GuestAuthentication(extended.Session, true);
        }
        return Get(entry.Session.Id) is { } current ? new GuestAuthentication(current, false) : null;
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

    public async Task RevokeAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        RemoveLocal(sessionId);
        // Revocation must not be abandoned halfway when the caller's request is aborted.
        await credentials.RevokeAsync(sessionId, clock.GetUtcNow(), CancellationToken.None);
        Interlocked.Increment(ref revocations);
        // Drops a copy a concurrent authentication may have loaded before the revocation was stored.
        RemoveLocal(sessionId);
    }

    public async Task RevokeAllAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        RemovePlayerLocal(playerId);
        await credentials.RevokeAllAsync(playerId, clock.GetUtcNow(), CancellationToken.None);
        Interlocked.Increment(ref revocations);
        RemovePlayerLocal(playerId);
    }

    public void Dispose()
    {
        foreach (var id in sessions.Keys)
        {
            RemoveLocal(id);
        }
    }

    private async Task<Entry?> CachedOrLoadAsync(byte[] hash, string key, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (byHash.TryGetValue(key, out var cachedId) && sessions.TryGetValue(cachedId, out var cached))
            {
                return cached;
            }
            var observed = Interlocked.Read(ref revocations);
            var record = await credentials.FindActiveAsync(hash, clock.GetUtcNow(), cancellationToken);
            if (record is null)
            {
                return null;
            }
            var cancellation = new CancellationTokenSource();
            var loaded = new Entry(new GuestSession(record.Id, record.PlayerId, record.CreatedAt, record.ExpiresAt, cancellation.Token),
                cancellation, PlayerSessionKind.Guest, key, record.LastUsedAt);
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
            // A revocation ran while the credential was loading; drop it and read the stored state again.
            RemoveLocal(record.Id);
        }
        return null;
    }

    private async Task PurgeIfDueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var due = Interlocked.Read(ref nextPurgeTicks);
        if (now.UtcTicks < due || Interlocked.CompareExchange(ref nextPurgeTicks, (now + TouchInterval).UtcTicks, due) != due)
        {
            return;
        }
        await credentials.PurgeAsync(now, cancellationToken);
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

    private sealed record Entry(GuestSession Session, CancellationTokenSource Cancellation, PlayerSessionKind Kind, string HashKey,
        DateTimeOffset LastPersistedUse);
}
