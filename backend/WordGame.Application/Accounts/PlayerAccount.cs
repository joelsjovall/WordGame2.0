namespace WordGame.Application.Accounts;

public sealed record RecoveryCodeHash(string Hash, DateTimeOffset ExpiresAt);

// PlayerId is the verified guest identity at registration. Existing match records keep that ID.
public sealed record PlayerAccount(Guid Id, Guid PlayerId, string Username, string NormalizedUsername,
    string PasswordHash, DateTimeOffset CreatedAt, IReadOnlyList<RecoveryCodeHash> RecoveryCodes,
    DateTimeOffset? RecoveryVerifiedAt, long Version, DateTimeOffset? DeletionPendingAt = null,
    PlayerAvatar? Avatar = null);

public sealed record PlayerAvatar(string Color, string Eyes, string Hair, string Mouth);

public interface IPlayerAccountStore
{
    Task<PlayerAccount?> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task<PlayerAccount?> GetByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlayerAccount>> GetPendingDeletionAsync(CancellationToken cancellationToken = default);
    Task<bool> TryCreateAsync(PlayerAccount account, CancellationToken cancellationToken = default);
    Task<bool> TryReplaceAsync(PlayerAccount account, long expectedVersion, CancellationToken cancellationToken = default);
    Task<bool> TryDeleteAsync(Guid accountId, long expectedVersion, CancellationToken cancellationToken = default);
}
