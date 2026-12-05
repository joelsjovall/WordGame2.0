using System.Collections.Concurrent;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Endpoints;
using WordGame.Application.Accounts;
using WordGame.Application.Friends;
using WordGame.Application.Sessions;
using WordGame.Domain;

namespace WordGame.Api.Friends;

// F066: coarse, in-memory activity of signed-in account players. A restart forgets it ("last seen" unknown).
internal sealed class PresenceTracker(TimeProvider clock)
{
    internal static readonly TimeSpan OnlineWindow = TimeSpan.FromMinutes(2);
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> seen = new();

    internal void Touch(Guid playerId) => seen[playerId] = clock.GetUtcNow();
    internal DateTimeOffset? LastSeen(Guid playerId) => seen.TryGetValue(playerId, out var at) ? at : null;
    internal void Forget(Guid playerId) => seen.TryRemove(playerId, out _);
}

internal sealed record FriendInvite(Guid Id, Guid FromPlayerId, Guid ToPlayerId, Guid LobbyId, DateTimeOffset ExpiresAt);

internal enum FriendInviteOutcome { Sent, NotFriends, NotAccepting, NotInLobby, LobbyUnavailable, AlreadyInLobby, TooMany }

internal sealed class FriendService(IFriendStore store, IPlayerAccountStore accounts, PlayerAvatarService avatars,
    IGameSessionStore games, ILobbySessionStore lobbies, PresenceTracker presence, TimeProvider clock)
{
    internal static readonly TimeSpan InviteLifetime = TimeSpan.FromMinutes(10);
    internal const int MaximumIncomingInvites = 20;
    private readonly ConcurrentDictionary<Guid, FriendInvite> invites = new();

    internal async Task<FriendsResponse> ListAsync(Guid me, CancellationToken cancellationToken)
    {
        var links = await store.GetAsync(me, cancellationToken);
        bool Blocked(Guid other) => links.Any(link => link.Kind == FriendLinkKind.Block && link.PlayerId == me && link.OtherPlayerId == other);
        var friends = links.Where(link => link.Kind == FriendLinkKind.Friend && link.PlayerId == me && !Blocked(link.OtherPlayerId)).ToArray();
        var incoming = links.Where(link => link.Kind == FriendLinkKind.Request && link.OtherPlayerId == me && !Blocked(link.PlayerId)).ToArray();
        var outgoing = links.Where(link => link.Kind == FriendLinkKind.Request && link.PlayerId == me).ToArray();
        var blocked = links.Where(link => link.Kind == FriendLinkKind.Block && link.PlayerId == me).ToArray();

        var ids = friends.Select(link => link.OtherPlayerId).Concat(incoming.Select(link => link.PlayerId))
            .Concat(outgoing.Select(link => link.OtherPlayerId)).Concat(blocked.Select(link => link.OtherPlayerId)).Distinct().ToArray();
        var names = new Dictionary<Guid, string>();
        foreach (var id in ids)
        {
            if (await accounts.GetByPlayerIdAsync(id, cancellationToken) is { DeletionPendingAt: null } account)
            { names[id] = account.DisplayName ?? "Player"; }
        }
        var faces = await avatars.GetManyAsync(names.Keys, cancellationToken);
        var playing = friends.Length == 0 ? [] : (await games.GetActiveAsync(cancellationToken))
            .SelectMany(game => game.Players.Where(player => !player.HasLeft).Select(player => player.PlayerId)).ToHashSet();
        var now = clock.GetUtcNow();

        return new FriendsResponse(
            friends.Where(link => names.ContainsKey(link.OtherPlayerId)).Select(link =>
            {
                var id = link.OtherPlayerId;
                var last = presence.LastSeen(id);
                var state = playing.Contains(id) ? "inMatch" : last >= now - PresenceTracker.OnlineWindow ? "online" : "offline";
                string? lastSeen = state != "offline" || last is not { } at ? null
                    : now - at < TimeSpan.FromDays(1) ? "today" : now - at < TimeSpan.FromDays(7) ? "thisWeek" : "earlier";
                return new FriendResponse(id, names[id], faces[id], state, lastSeen, link.CreatedAt);
            }).OrderBy(friend => friend.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray(),
            incoming.Where(link => names.ContainsKey(link.PlayerId)).OrderByDescending(link => link.CreatedAt)
                .Select(link => new FriendRequestResponse(link.PlayerId, names[link.PlayerId], faces[link.PlayerId], link.CreatedAt)).ToArray(),
            outgoing.Where(link => names.ContainsKey(link.OtherPlayerId)).OrderByDescending(link => link.CreatedAt)
                .Select(link => new FriendRequestResponse(link.OtherPlayerId, names[link.OtherPlayerId], faces[link.OtherPlayerId],
                    link.CreatedAt)).ToArray(),
            blocked.Where(link => names.ContainsKey(link.OtherPlayerId))
                .Select(link => new BlockedPlayerResponse(link.OtherPlayerId, names[link.OtherPlayerId])).ToArray());
    }

    // Returns null when the request was "accepted" without effect (unknown name), so callers answer identically.
    internal async Task<FriendRequestOutcome?> SendAsync(PlayerAccount sender, string normalizedDisplayName,
        CancellationToken cancellationToken)
    {
        var target = await accounts.GetByDisplayNameAsync(normalizedDisplayName, cancellationToken);
        if (target is not { DeletionPendingAt: null } || target.PlayerId == sender.PlayerId) { return null; }
        var links = await store.GetAsync(sender.PlayerId, cancellationToken);
        if (links.Count(link => link.Kind == FriendLinkKind.Request && link.PlayerId == sender.PlayerId) >= FriendRules.MaximumOutgoingRequests
            || links.Count(link => link.Kind == FriendLinkKind.Friend && link.PlayerId == sender.PlayerId) >= FriendRules.MaximumFriends)
        { return FriendRequestOutcome.AlreadyPending; }
        return await store.UpdatePairAsync(sender.PlayerId, target.PlayerId,
            pair => FriendRules.Send(pair, sender.PlayerId, target.PlayerId, clock.GetUtcNow()), cancellationToken);
    }

    internal Task<bool> AcceptAsync(Guid me, Guid sender, CancellationToken cancellationToken) =>
        store.UpdatePairAsync(me, sender, pair => FriendRules.Accept(pair, me, sender, clock.GetUtcNow()), cancellationToken);

    internal Task<bool> RemoveRequestAsync(Guid me, Guid other, CancellationToken cancellationToken) =>
        store.UpdatePairAsync(me, other, pair => FriendRules.RemoveRequest(pair, me, other), cancellationToken);

    internal async Task<bool> UnfriendAsync(Guid me, Guid other, CancellationToken cancellationToken)
    {
        var removed = await store.UpdatePairAsync(me, other, FriendRules.Unfriend, cancellationToken);
        DropInvites(me, other);
        return removed;
    }

    internal async Task<bool> BlockAsync(Guid me, Guid other, CancellationToken cancellationToken)
    {
        if (other == me || await accounts.GetByPlayerIdAsync(other, cancellationToken) is null) { return false; }
        await store.UpdatePairAsync(me, other, pair => FriendRules.Block(pair, me, other, clock.GetUtcNow()), cancellationToken);
        DropInvites(me, other);
        return true;
    }

    internal Task<bool> UnblockAsync(Guid me, Guid other, CancellationToken cancellationToken) =>
        store.UpdatePairAsync(me, other, pair => FriendRules.Unblock(pair, me, other), cancellationToken);

    private async Task<bool> AreFriendsAsync(Guid a, Guid b, CancellationToken cancellationToken) =>
        FriendRules.AreFriends((await store.GetAsync(a, cancellationToken))
            .Where(link => link.PlayerId == b || link.OtherPlayerId == b).ToArray(), a, b);

    // A friend invite only delivers the lobby's ordinary invitation; lobby permissions are unchanged.
    internal async Task<FriendInviteOutcome> InviteAsync(Guid me, Guid friend, Guid lobbyId, CancellationToken cancellationToken)
    {
        if (!await AreFriendsAsync(me, friend, cancellationToken)) { return FriendInviteOutcome.NotFriends; }
        if (await accounts.GetByPlayerIdAsync(friend, cancellationToken) is not { DeletionPendingAt: null } recipient)
        { return FriendInviteOutcome.NotFriends; }
        if (recipient.Preferences?.FriendInvites == false) { return FriendInviteOutcome.NotAccepting; }
        var lobby = await lobbies.GetAsync(lobbyId, cancellationToken);
        if (lobby is null || !lobby.Players.Any(player => player.Id == me)) { return FriendInviteOutcome.NotInLobby; }
        if (lobby.Status != LobbyStatus.Waiting || lobby.Players.Count >= Lobby.MaximumPlayers || lobby.ExpiresAt <= clock.GetUtcNow())
        { return FriendInviteOutcome.LobbyUnavailable; }
        if (lobby.Players.Any(player => player.Id == friend)) { return FriendInviteOutcome.AlreadyInLobby; }
        var now = clock.GetUtcNow();
        Prune(now);
        foreach (var existing in invites.Values.Where(invite => invite.FromPlayerId == me && invite.ToPlayerId == friend && invite.LobbyId == lobbyId))
        { invites.TryRemove(existing.Id, out _); }
        if (invites.Values.Count(invite => invite.ToPlayerId == friend) >= MaximumIncomingInvites) { return FriendInviteOutcome.TooMany; }
        var created = new FriendInvite(Guid.NewGuid(), me, friend, lobbyId, now + InviteLifetime);
        invites[created.Id] = created;
        return FriendInviteOutcome.Sent;
    }

    internal async Task<IReadOnlyList<FriendInviteResponse>> InvitesAsync(Guid me, CancellationToken cancellationToken)
    {
        Prune(clock.GetUtcNow());
        var result = new List<FriendInviteResponse>();
        foreach (var invite in invites.Values.Where(invite => invite.ToPlayerId == me).OrderByDescending(invite => invite.ExpiresAt))
        {
            // Unfriending or blocking after the invite was sent withdraws it.
            if (!await AreFriendsAsync(me, invite.FromPlayerId, cancellationToken)
                || await accounts.GetByPlayerIdAsync(invite.FromPlayerId, cancellationToken) is not { DeletionPendingAt: null } sender)
            { invites.TryRemove(invite.Id, out _); continue; }
            result.Add(new(invite.Id, sender.PlayerId, sender.DisplayName ?? "Player",
                await avatars.GetAsync(sender.PlayerId, cancellationToken), invite.ExpiresAt));
        }
        return result;
    }

    // Single use: the invite is consumed even when the lobby is no longer joinable.
    internal async Task<(Guid LobbyId, string Code)?> AcceptInviteAsync(Guid me, Guid inviteId, CancellationToken cancellationToken)
    {
        if (!invites.TryGetValue(inviteId, out var invite) || invite.ToPlayerId != me) { return null; }
        invites.TryRemove(inviteId, out _);
        if (invite.ExpiresAt <= clock.GetUtcNow() || !await AreFriendsAsync(me, invite.FromPlayerId, cancellationToken)) { return null; }
        var lobby = await lobbies.GetAsync(invite.LobbyId, cancellationToken);
        return lobby is { Status: LobbyStatus.Waiting } ? (lobby.Id, lobby.Code.Value) : null;
    }

    internal bool DeclineInvite(Guid me, Guid inviteId) =>
        invites.TryGetValue(inviteId, out var invite) && invite.ToPlayerId == me && invites.TryRemove(inviteId, out _);

    internal async Task<FriendsExportResponse> ExportAsync(Guid me, CancellationToken cancellationToken)
    {
        var list = await ListAsync(me, cancellationToken);
        return new(list.Friends.Select(friend => friend.DisplayName).ToArray(), list.Incoming.Select(request => request.DisplayName).ToArray(),
            list.Outgoing.Select(request => request.DisplayName).ToArray(), list.Blocked.Select(player => player.DisplayName).ToArray());
    }

    internal async Task MovePlayerAsync(Guid from, Guid to, CancellationToken cancellationToken)
    {
        await store.MovePlayerAsync(from, to, cancellationToken);
        DropInvites(from);
        presence.Forget(from);
    }

    internal async Task RemovePlayerAsync(Guid playerId, CancellationToken cancellationToken)
    {
        await store.RemovePlayerAsync(playerId, cancellationToken);
        DropInvites(playerId);
        presence.Forget(playerId);
    }

    private void DropInvites(Guid a, Guid? b = null)
    {
        foreach (var invite in invites.Values.Where(invite => b is null
            ? invite.FromPlayerId == a || invite.ToPlayerId == a
            : invite.FromPlayerId == a && invite.ToPlayerId == b || invite.FromPlayerId == b && invite.ToPlayerId == a))
        { invites.TryRemove(invite.Id, out _); }
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (var invite in invites.Values.Where(invite => invite.ExpiresAt <= now)) { invites.TryRemove(invite.Id, out _); }
    }
}
