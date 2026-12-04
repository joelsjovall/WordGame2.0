namespace WordGame.Application.Sessions;

// Public player IDs are identifiers, never credentials. Only the protected browser cookie carries the secret credential.
// Id is an internal handle for revocation and in-process checks; it is not a secret.
public sealed record GuestSession(Guid Id, Guid PlayerId, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt, CancellationToken Revoked);

// Guest credentials are persisted (hashed) with a sliding expiry; account sessions stay in memory until F070.
public enum PlayerSessionKind { Guest, Account }

public sealed record IssuedGuestSession(GuestSession Session, string Credential);

// Extended is true when this request moved the sliding expiry, so the cookie should be reissued.
public sealed record GuestAuthentication(GuestSession Session, bool Extended);

public interface IGuestSessionStore
{
    Task<IssuedGuestSession> IssueAsync(Guid playerId, PlayerSessionKind kind, CancellationToken cancellationToken = default);
    Task<GuestAuthentication?> AuthenticateAsync(string credential, CancellationToken cancellationToken = default);
    // Sessions already authenticated in this process.
    GuestSession? Get(Guid sessionId);
    Task RevokeAsync(Guid sessionId, CancellationToken cancellationToken = default);
    // RevokeGuestCredential(playerId): ends every guest credential and session of the player.
    Task RevokeAllAsync(Guid playerId, CancellationToken cancellationToken = default);
}

// Persistence for guest credentials. Only the SHA-256 hash of the secret is stored.
public sealed record GuestCredentialRecord(Guid Id, Guid PlayerId, byte[] SecretHash, DateTimeOffset CreatedAt,
    DateTimeOffset LastUsedAt, DateTimeOffset ExpiresAt);

public interface IGuestCredentialRepository
{
    Task CreateAsync(GuestCredentialRecord credential, CancellationToken cancellationToken = default);
    // Looks up by hash only; returns null for unknown, revoked or expired credentials.
    Task<GuestCredentialRecord?> FindActiveAsync(byte[] secretHash, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task TouchAsync(Guid id, DateTimeOffset lastUsedAt, DateTimeOffset expiresAt, CancellationToken cancellationToken = default);
    Task RevokeAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task RevokeAllAsync(Guid playerId, DateTimeOffset now, CancellationToken cancellationToken = default);
    // Deletes expired and revoked credentials (privacy.md: the hash is deleted at expiry).
    Task PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken = default);
}
