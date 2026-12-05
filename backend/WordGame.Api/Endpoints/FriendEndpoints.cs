using WordGame.Api.Authentication;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Friends;
using WordGame.Application.Accounts;
using WordGame.Application.Friends;

namespace WordGame.Api.Endpoints;

// F066: friends, requests, blocks and friend lobby invites. Accounts only; the caller always comes from the session,
// and every other player is addressed by an id the caller received in its own friends list.
internal static class FriendEndpoints
{
    internal static void MapFriendEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/friends").WithTags("Friends")
            .RequireAuthorization(PlayerAuthentication.AccountPolicy);
        group.MapGet("", ListAsync).RequireRateLimiting(LobbyRateLimiting.General)
            .WithName("GetFriends").Produces<FriendsResponse>().Produces(401).Produces(403).Produces(429);
        group.MapGet("/invites", InvitesAsync).RequireRateLimiting(LobbyRateLimiting.General)
            .WithName("GetFriendInvites").Produces<FriendInvitesResponse>().Produces(401).Produces(403).Produces(429);

        var write = group.MapGroup("").AddEndpointFilter<SameOriginWriteFilter>();
        write.MapPost("/requests", SendAsync).RequireRateLimiting(LobbyRateLimiting.FriendRequest)
            .WithName("SendFriendRequest").Produces<SendFriendRequestResponse>(202).Produces(400).Produces(401).Produces(403)
            .Produces(409).Produces(429);
        write.MapPost("/requests/{playerId:guid}/accept", AcceptAsync).RequireRateLimiting(LobbyRateLimiting.Account)
            .WithName("AcceptFriendRequest").Produces(204).Produces(401).Produces(403).Produces(404).Produces(429);
        write.MapDelete("/requests/{playerId:guid}", RemoveRequestAsync).RequireRateLimiting(LobbyRateLimiting.Account)
            .WithName("RemoveFriendRequest").Produces(204).Produces(401).Produces(403).Produces(404).Produces(429);
        write.MapDelete("/{playerId:guid}", UnfriendAsync).RequireRateLimiting(LobbyRateLimiting.Account)
            .WithName("RemoveFriend").Produces(204).Produces(401).Produces(403).Produces(404).Produces(429);
        write.MapPut("/blocks/{playerId:guid}", BlockAsync).RequireRateLimiting(LobbyRateLimiting.Account)
            .WithName("BlockPlayer").Produces(204).Produces(401).Produces(403).Produces(404).Produces(429);
        write.MapDelete("/blocks/{playerId:guid}", UnblockAsync).RequireRateLimiting(LobbyRateLimiting.Account)
            .WithName("UnblockPlayer").Produces(204).Produces(401).Produces(403).Produces(404).Produces(429);
        write.MapPost("/{playerId:guid}/invites", InviteAsync).RequireRateLimiting(LobbyRateLimiting.FriendInvite)
            .WithName("InviteFriendToLobby").Produces(202).Produces(400).Produces(401).Produces(403).Produces(404).Produces(409)
            .Produces(429);
        write.MapPost("/invites/{inviteId:guid}/accept", AcceptInviteAsync).RequireRateLimiting(LobbyRateLimiting.Account)
            .WithName("AcceptFriendInvite").Produces<AcceptedFriendInviteResponse>().Produces(401).Produces(403).Produces(404)
            .Produces(429);
        write.MapDelete("/invites/{inviteId:guid}", DeclineInviteAsync).RequireRateLimiting(LobbyRateLimiting.Account)
            .WithName("DeclineFriendInvite").Produces(204).Produces(401).Produces(403).Produces(404).Produces(429);
    }

    private static async Task<PlayerAccount?> CallerAsync(HttpContext context, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return await AccountAuthEndpoints.CurrentAsync(context,
            context.RequestServices.GetRequiredService<IPlayerAccountStore>(), cancellationToken);
    }

    private static IResult NotFound(HttpContext context, string message) => AccountSecurity.Error(context, 404, message);

    private static async Task<IResult> ListAsync(HttpContext context, FriendService friends, CancellationToken cancellationToken) =>
        await CallerAsync(context, cancellationToken) is { } me
            ? TypedResults.Ok(await friends.ListAsync(me.PlayerId, cancellationToken)) : TypedResults.Unauthorized();

    private static async Task<IResult> InvitesAsync(HttpContext context, FriendService friends, CancellationToken cancellationToken) =>
        await CallerAsync(context, cancellationToken) is { } me
            ? TypedResults.Ok(new FriendInvitesResponse(await friends.InvitesAsync(me.PlayerId, cancellationToken)))
            : TypedResults.Unauthorized();

    // Unknown names, players who blocked the sender and new requests all answer "pending" (no enumeration).
    private static async Task<IResult> SendAsync(SendFriendRequestRequest request, HttpContext context, FriendService friends,
        CancellationToken cancellationToken)
    {
        if (await CallerAsync(context, cancellationToken) is not { } me) { return TypedResults.Unauthorized(); }
        if (request.DisplayName is not { } name || !DisplayNames.IsValid(name))
        { return AccountSecurity.Error(context, 400, "Enter your friend's exact display name."); }
        if (me.DisplayName is not null && DisplayNames.Normalize(me.DisplayName) == DisplayNames.Normalize(name))
        { return AccountSecurity.Error(context, 400, "You can't add yourself."); }
        var outcome = await friends.SendAsync(me, DisplayNames.Normalize(name), cancellationToken);
        if (outcome == FriendRequestOutcome.YouBlocked)
        { return AccountSecurity.Error(context, 409, "You blocked this player. Unblock them first."); }
        var status = outcome is FriendRequestOutcome.Accepted or FriendRequestOutcome.AlreadyFriends ? "friends" : "pending";
        return TypedResults.Json(new SendFriendRequestResponse(status), statusCode: 202);
    }

    private static async Task<IResult> AcceptAsync(Guid playerId, HttpContext context, FriendService friends,
        CancellationToken cancellationToken)
    {
        if (await CallerAsync(context, cancellationToken) is not { } me) { return TypedResults.Unauthorized(); }
        return await friends.AcceptAsync(me.PlayerId, playerId, cancellationToken)
            ? TypedResults.NoContent() : NotFound(context, "This friend request is no longer available.");
    }

    private static async Task<IResult> RemoveRequestAsync(Guid playerId, HttpContext context, FriendService friends,
        CancellationToken cancellationToken)
    {
        if (await CallerAsync(context, cancellationToken) is not { } me) { return TypedResults.Unauthorized(); }
        return await friends.RemoveRequestAsync(me.PlayerId, playerId, cancellationToken)
            ? TypedResults.NoContent() : NotFound(context, "This friend request is no longer available.");
    }

    private static async Task<IResult> UnfriendAsync(Guid playerId, HttpContext context, FriendService friends,
        CancellationToken cancellationToken)
    {
        if (await CallerAsync(context, cancellationToken) is not { } me) { return TypedResults.Unauthorized(); }
        return await friends.UnfriendAsync(me.PlayerId, playerId, cancellationToken)
            ? TypedResults.NoContent() : NotFound(context, "This player is not on your friends list.");
    }

    private static async Task<IResult> BlockAsync(Guid playerId, HttpContext context, FriendService friends,
        CancellationToken cancellationToken)
    {
        if (await CallerAsync(context, cancellationToken) is not { } me) { return TypedResults.Unauthorized(); }
        return await friends.BlockAsync(me.PlayerId, playerId, cancellationToken)
            ? TypedResults.NoContent() : NotFound(context, "Player not found.");
    }

    private static async Task<IResult> UnblockAsync(Guid playerId, HttpContext context, FriendService friends,
        CancellationToken cancellationToken)
    {
        if (await CallerAsync(context, cancellationToken) is not { } me) { return TypedResults.Unauthorized(); }
        return await friends.UnblockAsync(me.PlayerId, playerId, cancellationToken)
            ? TypedResults.NoContent() : NotFound(context, "This player is not blocked.");
    }

    private static async Task<IResult> InviteAsync(Guid playerId, SendFriendInviteRequest request, HttpContext context,
        FriendService friends, CancellationToken cancellationToken)
    {
        if (await CallerAsync(context, cancellationToken) is not { } me) { return TypedResults.Unauthorized(); }
        if (request.LobbyId is not { } lobbyId) { return AccountSecurity.Error(context, 400, "Choose a lobby."); }
        return await friends.InviteAsync(me.PlayerId, playerId, lobbyId, cancellationToken) switch
        {
            FriendInviteOutcome.Sent => TypedResults.Accepted((string?)null),
            FriendInviteOutcome.NotFriends => NotFound(context, "This player is not on your friends list."),
            FriendInviteOutcome.NotInLobby => NotFound(context, "Lobby not found."),
            FriendInviteOutcome.NotAccepting => AccountSecurity.Error(context, 409, "This friend is not accepting invites."),
            FriendInviteOutcome.AlreadyInLobby => AccountSecurity.Error(context, 409, "This friend is already in the lobby."),
            FriendInviteOutcome.TooMany => AccountSecurity.Error(context, 409, "This friend has too many invites. Try again later."),
            _ => AccountSecurity.Error(context, 409, "This lobby can't take new players right now.")
        };
    }

    private static async Task<IResult> AcceptInviteAsync(Guid inviteId, HttpContext context, FriendService friends,
        CancellationToken cancellationToken)
    {
        if (await CallerAsync(context, cancellationToken) is not { } me) { return TypedResults.Unauthorized(); }
        return await friends.AcceptInviteAsync(me.PlayerId, inviteId, cancellationToken) is { } lobby
            ? TypedResults.Ok(new AcceptedFriendInviteResponse(lobby.LobbyId, lobby.Code))
            : NotFound(context, "This invite has expired.");
    }

    private static async Task<IResult> DeclineInviteAsync(Guid inviteId, HttpContext context, FriendService friends,
        CancellationToken cancellationToken)
    {
        if (await CallerAsync(context, cancellationToken) is not { } me) { return TypedResults.Unauthorized(); }
        return friends.DeclineInvite(me.PlayerId, inviteId) ? TypedResults.NoContent() : NotFound(context, "This invite has expired.");
    }
}
