namespace WordGame.Application.Sessions;

// Public player IDs are identifiers, never credentials. Only the protected browser cookie carries the secret credential.
// Id is an internal handle for revocation and in-process checks; it is not a secret.
// AuthenticatedAt is when the credential was issued (sign-in or step-up), used as auth_time.
public sealed record GuestSession(Guid Id, Guid PlayerId, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt, CancellationToken Revoked,
    PlayerSessionKind Kind = PlayerSessionKind.Guest)
{
    public DateTimeOffset AuthenticatedAt => IssuedAt;
}

public enum PlayerSessionKind { Guest, Account }

public enum SessionRevocationReason { Logout, Rotated, GuestReset, PasswordChanged, RecoveryCompleted, AccountDeleted, Revalidation }

// Persistent: guest credentials and "remember me" account sessions slide; other account sessions are browser sessions.
public sealed record SessionIssueOptions(bool Persistent = true, string? DeviceLabel = null);

public sealed record IssuedGuestSession(GuestSession Session, string Credential, bool Persistent);

// Extended is true when this request moved the sliding expiry, so the cookie should be reissued.
public sealed record GuestAuthentication(GuestSession Session, bool Extended, bool Persistent);

public sealed record SessionSummary(Guid Id, PlayerSessionKind Kind, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt,
    DateTimeOffset ExpiresAt, string? DeviceLabel);

// Server-side sessions for guests and accounts. Revocation ends the session's open realtime streams through GuestSession.Revoked.
public interface IGuestSessionStore
{
    Task<IssuedGuestSession> IssueAsync(Guid playerId, PlayerSessionKind kind, SessionIssueOptions? options = null,
        CancellationToken cancellationToken = default);
    Task<GuestAuthentication?> AuthenticateAsync(string credential, CancellationToken cancellationToken = default);
    // Sessions already authenticated in this process.
    GuestSession? Get(Guid sessionId);
    Task<IReadOnlyList<SessionSummary>> ListAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task RevokeAsync(Guid sessionId, SessionRevocationReason reason, CancellationToken cancellationToken = default);
    // RevokeGuestCredential(playerId) and logout-all: ends every session of the player.
    Task RevokeAllAsync(Guid playerId, SessionRevocationReason reason, CancellationToken cancellationToken = default);
    // Drops cached sessions that were revoked or expired in storage (for example by another instance).
    Task RevalidateAsync(CancellationToken cancellationToken = default);
    Task PurgeAsync(CancellationToken cancellationToken = default);
}

// Only the SHA-256 hash of the secret is stored.
public sealed record AuthSessionRecord(Guid Id, Guid PlayerId, PlayerSessionKind Kind, bool Persistent, byte[] SecretHash,
    DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt, DateTimeOffset ExpiresAt, DateTimeOffset? AbsoluteExpiresAt, string? DeviceLabel);

public interface IAuthSessionRepository
{
    Task CreateAsync(AuthSessionRecord session, CancellationToken cancellationToken = default);
    // Looks up by hash only; returns null for unknown, revoked or expired sessions.
    Task<AuthSessionRecord?> FindActiveAsync(byte[] secretHash, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuthSessionRecord>> ListActiveAsync(Guid playerId, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<Guid>> ActiveIdsAsync(IReadOnlyCollection<Guid> ids, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task TouchAsync(Guid id, DateTimeOffset lastSeenAt, DateTimeOffset expiresAt, CancellationToken cancellationToken = default);
    Task RevokeAsync(Guid id, DateTimeOffset now, SessionRevocationReason reason, CancellationToken cancellationToken = default);
    Task RevokeAllAsync(Guid playerId, DateTimeOffset now, SessionRevocationReason reason, CancellationToken cancellationToken = default);
    // privacy.md: guest credential hashes are deleted at expiry; account sessions 30 days after expiry or revocation.
    Task PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken = default);
}
