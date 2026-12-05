namespace WordGame.Application.Friends;

// F066: directed links between two account players.
// Request: PlayerId asked OtherPlayerId. Friend: stored once per direction. Block: PlayerId blocked OtherPlayerId.
public enum FriendLinkKind { Request, Friend, Block }

public sealed record FriendLink(Guid PlayerId, Guid OtherPlayerId, FriendLinkKind Kind, DateTimeOffset CreatedAt);

public sealed record FriendChange(IReadOnlyList<FriendLink> Remove, IReadOnlyList<FriendLink> Add)
{
    public static readonly FriendChange None = new([], []);
}

public interface IFriendStore
{
    // Every link in which the player is either side.
    Task<IReadOnlyList<FriendLink>> GetAsync(Guid playerId, CancellationToken cancellationToken = default);

    // Reads the links between a and b and applies the change atomically, serialized per pair.
    Task<T> UpdatePairAsync<T>(Guid a, Guid b, Func<IReadOnlyList<FriendLink>, (FriendChange Change, T Result)> update,
        CancellationToken cancellationToken = default);

    // Guest linking Case C: the account's links follow it to its new player.
    Task MovePlayerAsync(Guid fromPlayerId, Guid toPlayerId, CancellationToken cancellationToken = default);

    // Account deletion: friendships, requests and blocks on either side are removed.
    Task RemovePlayerAsync(Guid playerId, CancellationToken cancellationToken = default);
}

public enum FriendRequestOutcome { Sent, Accepted, AlreadyFriends, AlreadyPending, YouBlocked }

// The rules are pure functions of the links between two players, applied under the store's pair lock.
public static class FriendRules
{
    public const int MaximumFriends = 200;
    public const int MaximumOutgoingRequests = 50;

    private static bool Has(IReadOnlyList<FriendLink> links, Guid from, Guid to, FriendLinkKind kind) =>
        links.Any(link => link.PlayerId == from && link.OtherPlayerId == to && link.Kind == kind);

    private static FriendLink[] Find(IReadOnlyList<FriendLink> links, Func<FriendLink, bool> match) => links.Where(match).ToArray();

    private static FriendChange Befriend(IReadOnlyList<FriendLink> links, Guid a, Guid b, DateTimeOffset now) =>
        new(Find(links, link => link.Kind == FriendLinkKind.Request),
            [new(a, b, FriendLinkKind.Friend, now), new(b, a, FriendLinkKind.Friend, now)]);

    // A request to a player who blocked the sender is stored but never shown to the recipient, so the sender
    // cannot tell a block from a request that is simply not answered. A crossing request accepts both.
    public static (FriendChange, FriendRequestOutcome) Send(IReadOnlyList<FriendLink> links, Guid from, Guid to, DateTimeOffset now)
    {
        if (Has(links, from, to, FriendLinkKind.Block)) { return (FriendChange.None, FriendRequestOutcome.YouBlocked); }
        if (Has(links, from, to, FriendLinkKind.Friend)) { return (FriendChange.None, FriendRequestOutcome.AlreadyFriends); }
        if (Has(links, from, to, FriendLinkKind.Request)) { return (FriendChange.None, FriendRequestOutcome.AlreadyPending); }
        if (Has(links, to, from, FriendLinkKind.Request) && !Has(links, to, from, FriendLinkKind.Block))
        { return (Befriend(links, from, to, now), FriendRequestOutcome.Accepted); }
        return (new([], [new(from, to, FriendLinkKind.Request, now)]), FriendRequestOutcome.Sent);
    }

    // Only a visible request (not from a player the recipient blocked) can be accepted.
    public static (FriendChange, bool) Accept(IReadOnlyList<FriendLink> links, Guid recipient, Guid sender, DateTimeOffset now) =>
        Has(links, sender, recipient, FriendLinkKind.Request) && !Has(links, recipient, sender, FriendLinkKind.Block)
            ? (Befriend(links, recipient, sender, now), true) : (FriendChange.None, false);

    // Declines an incoming request or cancels an outgoing one.
    public static (FriendChange, bool) RemoveRequest(IReadOnlyList<FriendLink> links, Guid actor, Guid other)
    {
        var requests = Find(links, link => link.Kind == FriendLinkKind.Request
            && (link.PlayerId == actor && link.OtherPlayerId == other
                || link.PlayerId == other && link.OtherPlayerId == actor && !Has(links, actor, other, FriendLinkKind.Block)));
        return (new(requests, []), requests.Length > 0);
    }

    public static (FriendChange, bool) Unfriend(IReadOnlyList<FriendLink> links)
    {
        var friends = Find(links, link => link.Kind == FriendLinkKind.Friend);
        return (new(friends, []), friends.Length > 0);
    }

    // Blocking ends the friendship and every request between the two players.
    public static (FriendChange, bool) Block(IReadOnlyList<FriendLink> links, Guid blocker, Guid blocked, DateTimeOffset now)
    {
        if (Has(links, blocker, blocked, FriendLinkKind.Block)) { return (FriendChange.None, false); }
        return (new(Find(links, link => link.Kind != FriendLinkKind.Block),
            [new(blocker, blocked, FriendLinkKind.Block, now)]), true);
    }

    public static (FriendChange, bool) Unblock(IReadOnlyList<FriendLink> links, Guid blocker, Guid blocked)
    {
        var block = Find(links, link => link.Kind == FriendLinkKind.Block && link.PlayerId == blocker && link.OtherPlayerId == blocked);
        return (new(block, []), block.Length > 0);
    }

    public static bool AreFriends(IReadOnlyList<FriendLink> links, Guid a, Guid b) =>
        Has(links, a, b, FriendLinkKind.Friend) && !Has(links, a, b, FriendLinkKind.Block) && !Has(links, b, a, FriendLinkKind.Block);
}
