using System.Collections.Concurrent;
using System.Security.Cryptography;
using WordGame.Api.Endpoints;
using WordGame.Application.Accounts;
using WordGame.Application.Sessions;
using WordGame.Application.Statistics;

namespace WordGame.Api.Authentication;

// player-identity.md §4, adapted to the account → player reference (an account points at its player; there is no
// Players.UserId). Linking only changes which player the account uses; matches and statistics are never copied.
internal enum GuestLinkCase
{
    // A: registration takes over the guest player. B: the guest has no matches, so there is nothing to keep.
    // C: only the guest has matches, so it can be linked. D: both have matches, no merge. E: the guest belongs to an account.
    A, B, C, D, E
}

internal sealed record GuestLinkIntent(Guid AccountId, Guid PreviousPlayerId, Guid GuestPlayerId, Guid SessionId,
    DateTimeOffset ExpiresAt)
{
    internal bool Completed { get; set; }
}

internal sealed record GuestLinkResult(int Status, PlayerAccount? Account, string? Problem)
{
    internal static GuestLinkResult Rejected(string problem, int status = 409) => new(status, null, problem);
}

internal sealed class PlayerLinkService(IPlayerAccountStore accounts, IOnlineStatisticsStore statistics,
    IGuestSessionStore sessions, PlayerAvatarService avatars, Friends.FriendService friends, TimeProvider clock)
{
    // The offer is as long-lived as RecentAuth: confirming it later needs a fresh sign-in anyway.
    internal static readonly TimeSpan IntentLifetime = TimeSpan.FromMinutes(10);
    internal const string Unavailable = "This guest progress can no longer be linked.";
    private readonly ConcurrentDictionary<string, GuestLinkIntent> intents = new(StringComparer.Ordinal);

    // The case is decided on the server from fresh reads; nothing from the request body is used.
    internal async Task<GuestLinkCase> ClassifyAsync(Guid guestPlayerId, PlayerAccount account, CancellationToken cancellationToken)
    {
        if (await accounts.GetByPlayerIdAsync(guestPlayerId, cancellationToken) is not null) { return GuestLinkCase.E; }
        if (!await HasMatchesAsync(guestPlayerId, cancellationToken)) { return GuestLinkCase.B; }
        return await HasMatchesAsync(account.PlayerId, cancellationToken) ? GuestLinkCase.D : GuestLinkCase.C;
    }

    // Case A: the account is created on the verified guest player, then every copy of the guest credential is revoked.
    internal async Task<bool> RegisterAsync(PlayerAccount account, CancellationToken cancellationToken)
    {
        if (!await accounts.TryCreateAsync(account, cancellationToken)) { return false; }
        await sessions.RevokeAllAsync(account.PlayerId, SessionRevocationReason.Rotated, CancellationToken.None);
        return true;
    }

    // Case C offer, created during the login request that proved control of both the guest and the account.
    // The id is a single-use, 128-bit server secret bound to the account and the new session.
    internal string Offer(PlayerAccount account, Guid guestPlayerId, Guid sessionId)
    {
        var now = clock.GetUtcNow();
        foreach (var pair in intents)
        {
            if (pair.Value.ExpiresAt <= now) { intents.TryRemove(pair.Key, out _); }
        }
        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        intents[id] = new GuestLinkIntent(account.Id, account.PlayerId, guestPlayerId, sessionId, now + IntentLifetime);
        return id;
    }

    // Links the guest player to the caller's account (Case C). Idempotent: repeating a completed link returns it again.
    internal async Task<GuestLinkResult> LinkAsync(string? intentId, PlayerAccount caller, GuestSession session,
        CancellationToken cancellationToken)
    {
        if (intentId is null || !intents.TryGetValue(intentId, out var intent) || intent.AccountId != caller.Id ||
            intent.ExpiresAt <= clock.GetUtcNow())
        { return GuestLinkResult.Rejected("This link offer has expired. Log in again from the guest session.", 404); }
        if (intent.Completed || caller.PlayerId == intent.GuestPlayerId)
        { return caller.PlayerId == intent.GuestPlayerId ? new(200, caller, null) : GuestLinkResult.Rejected(Unavailable); }
        if (intent.SessionId != session.Id || caller.PlayerId != intent.PreviousPlayerId)
        { return GuestLinkResult.Rejected(Unavailable); }

        var linkCase = await ClassifyAsync(intent.GuestPlayerId, caller, cancellationToken);
        if (linkCase != GuestLinkCase.C) { return GuestLinkResult.Rejected(Unavailable); }

        // Any remaining copy of the guest credential must not keep working once the player belongs to an account.
        await sessions.RevokeAllAsync(intent.GuestPlayerId, SessionRevocationReason.Rotated, CancellationToken.None);
        var linked = caller with { PlayerId = intent.GuestPlayerId, PendingMoveFrom = caller.PlayerId, Version = caller.Version + 1 };
        if (!await accounts.TryMovePlayerAsync(linked, caller.PlayerId, caller.Version, cancellationToken))
        { return GuestLinkResult.Rejected(Unavailable); }
        intent.Completed = true;
        return new(200, await CompletePendingMoveAsync(linked), null);
    }

    // Moves the avatar and friend links of the previous player and ends its sessions. Every step is idempotent, so
    // after a crash mid-link the next sign-in or auth check simply finishes the job (security-review.md R-09).
    internal async Task<PlayerAccount> CompletePendingMoveAsync(PlayerAccount account)
    {
        if (account.PendingMoveFrom is not { } previous) { return account; }
        await avatars.MoveAsync(previous, account.PlayerId, CancellationToken.None);
        await friends.MovePlayerAsync(previous, account.PlayerId, CancellationToken.None);
        // Sessions of the previous (now unlinked, empty) player end everywhere; the caller gets a new session.
        await sessions.RevokeAllAsync(previous, SessionRevocationReason.Rotated, CancellationToken.None);
        var done = account with { PendingMoveFrom = null, Version = account.Version + 1 };
        if (await accounts.TryReplaceAsync(done, account.Version, CancellationToken.None)) { return done; }
        // A concurrent change won the write; the flag stays and the next check retries (the moves are no-ops by then).
        return await accounts.GetByPlayerIdAsync(account.PlayerId, CancellationToken.None) ?? account;
    }

    // A concurrent duplicate request from the session that completed the link receives the committed result.
    internal Guid? CompletedFor(string? intentId, Guid sessionId) =>
        intentId is not null && intents.TryGetValue(intentId, out var intent) && intent.Completed && intent.SessionId == sessionId
            ? intent.GuestPlayerId : null;

    private async Task<bool> HasMatchesAsync(Guid playerId, CancellationToken cancellationToken) =>
        (await statistics.GetHistoryAsync(playerId, cancellationToken)).Count > 0;
}
