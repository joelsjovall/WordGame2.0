namespace WordGame.Application.Accounts;

public sealed record RecoveryCodeHash(string Hash, DateTimeOffset ExpiresAt);

// PlayerId is the verified guest identity at registration. Existing match records keep that ID.
// Username is the private login identifier; DisplayName is the public name (D12). FailedLogins and LockedUntil
// implement the temporary login lockout (authentication.md §4).
public sealed record PlayerAccount(Guid Id, Guid PlayerId, string Username, string NormalizedUsername,
    string PasswordHash, DateTimeOffset CreatedAt, IReadOnlyList<RecoveryCodeHash> RecoveryCodes,
    DateTimeOffset? RecoveryVerifiedAt, long Version, DateTimeOffset? DeletionPendingAt = null,
    string? DisplayName = null, int FailedLogins = 0, DateTimeOffset? LockedUntil = null,
    DateTimeOffset? DisplayNameChangedAt = null, PlayerPreferences? Preferences = null, Guid? PendingMoveFrom = null);
// PendingMoveFrom: guest linking (Case C) moved the account to a new player; the avatar and friend links of this
// previous player still have to follow. Set in the same write as the move, cleared once they have moved.

// F064: app preferences synced for registered players (guests keep them on the device). UpdatedAt is server time.
// F066: FriendInvites ("friends can invite me to lobbies") defaults to true, also for preferences saved before F066.
// InviteNotification (a browser notification for a friend's lobby invite) defaults to off.
public sealed record PlayerPreferences(bool SoundEffects, bool Vibration, bool LowTimeWarning, bool MatchFoundNotification,
    DateTimeOffset UpdatedAt, bool FriendInvites = true, bool InviteNotification = false);

public interface IPlayerAccountStore
{
    Task<PlayerAccount?> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task<PlayerAccount?> GetByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlayerAccount>> GetPendingDeletionAsync(CancellationToken cancellationToken = default);
    // Uniqueness among registered players; the store's create is the final guard under concurrency.
    Task<bool> DisplayNameTakenAsync(string normalizedDisplayName, CancellationToken cancellationToken = default);
    // F066: finds a registered player by public display name (friend requests); never by the private username.
    Task<PlayerAccount?> GetByDisplayNameAsync(string normalizedDisplayName, CancellationToken cancellationToken = default);
    Task<bool> TryCreateAsync(PlayerAccount account, CancellationToken cancellationToken = default);
    // Guest linking Case C: the account moves to the guest's player (with its display name) atomically.
    // account.PlayerId is the new player; previousPlayerId stays as an unlinked player row.
    Task<bool> TryMovePlayerAsync(PlayerAccount account, Guid previousPlayerId, long expectedVersion,
        CancellationToken cancellationToken = default);
    Task<bool> TryReplaceAsync(PlayerAccount account, long expectedVersion, CancellationToken cancellationToken = default);
    Task<bool> TryDeleteAsync(Guid accountId, long expectedVersion, CancellationToken cancellationToken = default);
}
