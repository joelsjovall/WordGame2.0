using WordGame.Api.Endpoints;
using WordGame.Application.Accounts;
using WordGame.Application.Sessions;
using WordGame.Application.Statistics;

namespace WordGame.Api.Sessions;

// Persist the pending state before calling this service. A retry is safe after either storage step fails.
internal sealed class AccountDeletionService(IPlayerAccountStore accounts, IOnlineStatisticsStore statistics,
    IPartyHistoryStore party, IGuestSessionStore sessions, PlayerAvatarService avatars, Friends.FriendService friends)
{
    internal async Task CompleteAsync(PlayerAccount pending, CancellationToken cancellationToken)
    {
        if (pending.DeletionPendingAt is null) { throw new ArgumentException("Account is not pending deletion.", nameof(pending)); }
        await sessions.RevokeAllAsync(pending.PlayerId, SessionRevocationReason.AccountDeleted, cancellationToken);
        await statistics.AnonymizePlayerAsync(pending.PlayerId, cancellationToken);
        await party.AnonymizePlayerAsync(pending.PlayerId, cancellationToken);
        await friends.RemovePlayerAsync(pending.PlayerId, cancellationToken);
        // An unfinished guest link (R-09) left data on the previous player; it has no match history (Case C).
        if (pending.PendingMoveFrom is { } previous)
        {
            await sessions.RevokeAllAsync(previous, SessionRevocationReason.AccountDeleted, cancellationToken);
            await friends.RemovePlayerAsync(previous, cancellationToken);
            await avatars.RemoveAsync(previous, cancellationToken);
        }
        if (await accounts.TryDeleteAsync(pending.Id, pending.Version, cancellationToken))
        { await avatars.RemoveAsync(pending.PlayerId, cancellationToken); return; }
        var current = await accounts.GetByPlayerIdAsync(pending.PlayerId, cancellationToken);
        if (current is not null) { throw new InvalidOperationException("Pending account deletion could not be finalized."); }
    }
}
