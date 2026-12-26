using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Sessions;
using WordGame.Api.Tests.Fixtures;
using WordGame.Application.Accounts;
using WordGame.Application.Friends;
using WordGame.Application.Statistics;
using WordGame.Domain;

namespace WordGame.Api.Tests;

// F066: friends, requests, blocks and friend lobby invites (accounts only, private by default).
public sealed class FriendsTests
{
    private const string Password = "violet otters orbit the quiet moon 2026";

    [Fact]
    public async Task PlayersAddAcceptSeePresenceAndRemoveFriendsByDisplayName()
    {
        using var factory = new WordGameApiFactory();
        var (aliceId, alice) = await Account(factory, "AliceLogin", "Alice Pixel");
        var (bobId, bob) = await Account(factory, "BobLogin", "Bob Pixel");

        Assert.Equal("pending", await Send(alice, "bob pixel"));
        var aliceView = await Friends(alice);
        Assert.Equal(bobId, Assert.Single(aliceView.Outgoing).PlayerId);
        var incoming = Assert.Single((await Friends(bob)).Incoming);
        Assert.Equal((aliceId, "Alice Pixel"), (incoming.PlayerId, incoming.DisplayName));

        using (var accept = await bob.PostAsync($"/api/v1/friends/requests/{aliceId}/accept", null))
        { Assert.Equal(HttpStatusCode.NoContent, accept.StatusCode); }
        var friend = Assert.Single((await Friends(alice)).Friends);
        // Both players made requests just now, so they are online; "last seen" is only for offline friends.
        Assert.Equal((bobId, "Bob Pixel", "online", (string?)null), (friend.PlayerId, friend.DisplayName, friend.Presence, friend.LastSeen));
        Assert.Empty((await Friends(bob)).Incoming);
        Assert.Equal("friends", await Send(bob, "Alice Pixel"));

        using (var removed = await bob.DeleteAsync($"/api/v1/friends/{aliceId}"))
        { Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode); }
        Assert.Empty((await Friends(alice)).Friends);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/v1/friends/{aliceId}")).StatusCode);
    }

    [Fact]
    public async Task RequestsCanBeDeclinedCancelledAndCrossingRequestsBecomeFriends()
    {
        using var factory = new WordGameApiFactory();
        var (aliceId, alice) = await Account(factory, "DeclineA", "Decline A");
        var (bobId, bob) = await Account(factory, "DeclineB", "Decline B");

        await Send(alice, "Decline B");
        Assert.Equal(HttpStatusCode.NoContent, (await bob.DeleteAsync($"/api/v1/friends/requests/{aliceId}")).StatusCode);
        Assert.Empty((await Friends(alice)).Outgoing);
        await Send(alice, "Decline B");
        Assert.Equal(HttpStatusCode.NoContent, (await alice.DeleteAsync($"/api/v1/friends/requests/{bobId}")).StatusCode);
        Assert.Empty((await Friends(bob)).Incoming);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PostAsync($"/api/v1/friends/requests/{aliceId}/accept", null)).StatusCode);

        await Send(alice, "Decline B");
        Assert.Equal("friends", await Send(bob, "Decline A"));
        Assert.Single((await Friends(alice)).Friends);
    }

    [Fact]
    public async Task UnknownNamesAndPrivateUsernamesAreIndistinguishableFromRealRequests()
    {
        using var factory = new WordGameApiFactory();
        var (_, alice) = await Account(factory, "EnumAlice", "Enum Alice");
        var (_, bob) = await Account(factory, "SecretLogin", "Public Bob");

        using var unknown = await alice.PostAsJsonAsync("/api/v1/friends/requests", new SendFriendRequestRequest("Nobody Here"));
        using var username = await alice.PostAsJsonAsync("/api/v1/friends/requests", new SendFriendRequestRequest("SecretLogin"));
        using var real = await alice.PostAsJsonAsync("/api/v1/friends/requests", new SendFriendRequestRequest("Public Bob"));
        Assert.Equal((HttpStatusCode.Accepted, HttpStatusCode.Accepted, HttpStatusCode.Accepted),
            (unknown.StatusCode, username.StatusCode, real.StatusCode));
        var bodies = new[] { await unknown.Content.ReadAsStringAsync(), await username.Content.ReadAsStringAsync(),
            await real.Content.ReadAsStringAsync() };
        Assert.Single(bodies.Distinct());
        // The private login username never finds a player.
        Assert.Equal("Enum Alice", Assert.Single((await Friends(bob)).Incoming).DisplayName);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await alice.PostAsJsonAsync("/api/v1/friends/requests", new SendFriendRequestRequest("Enum Alice"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await alice.PostAsJsonAsync("/api/v1/friends/requests", new SendFriendRequestRequest(null))).StatusCode);
    }

    [Fact]
    public async Task BlockedPlayersCannotRequestOrInviteAndCannotTell()
    {
        using var factory = new WordGameApiFactory();
        var (aliceId, alice) = await Account(factory, "BlockerA", "Blocker A");
        var (bobId, bob) = await Account(factory, "BlockedB", "Blocked B");
        await Befriend(alice, aliceId, bob, "Blocker A");
        var lobby = await Lobby(bob);
        Assert.Equal(HttpStatusCode.NoContent, (await Invite(bob, aliceId, lobby)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await alice.PutAsync($"/api/v1/friends/blocks/{bobId}", null)).StatusCode);
        // Blocking ends the friendship and withdraws the pending invite.
        Assert.Empty((await Friends(alice)).Friends);
        Assert.Empty((await Invites(alice)).Items);
        Assert.Equal(bobId, Assert.Single((await Friends(alice)).Blocked).PlayerId);
        Assert.Empty((await Friends(bob)).Blocked);

        // The blocked player gets the same answer as for any request, but the blocker never sees it.
        Assert.Equal("pending", await Send(bob, "Blocker A"));
        Assert.Single((await Friends(bob)).Outgoing);
        Assert.Empty((await Friends(alice)).Incoming);
        Assert.Equal(HttpStatusCode.NotFound, (await Invite(bob, aliceId, lobby)).StatusCode);
        // The blocker must unblock before adding the player again.
        using (var own = await alice.PostAsJsonAsync("/api/v1/friends/requests", new SendFriendRequestRequest("Blocked B")))
        { Assert.Equal(HttpStatusCode.Conflict, own.StatusCode); }

        Assert.Equal(HttpStatusCode.NoContent, (await alice.DeleteAsync($"/api/v1/friends/blocks/{bobId}")).StatusCode);
        Assert.Empty((await Friends(alice)).Blocked);
        Assert.Single((await Friends(alice)).Incoming);
    }

    [Fact]
    public async Task FriendsInviteEachOtherToAPartyLobbyThroughTheNormalJoin()
    {
        using var factory = new WordGameApiFactory();
        var (aliceId, alice) = await Account(factory, "InviteHost", "Invite Host");
        var (bobId, bob) = await Account(factory, "InviteGuest", "Invite Guest");
        var (_, carol) = await Account(factory, "Stranger", "Stranger C");
        await Befriend(alice, aliceId, bob, "Invite Host");
        var lobby = await Lobby(alice);

        Assert.Equal(HttpStatusCode.NotFound, (await Invite(carol, bobId, lobby)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Invite(bob, aliceId, lobby)).StatusCode); // Bob is not in the lobby.
        Assert.Equal(HttpStatusCode.NoContent, (await Invite(alice, bobId, lobby)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Invite(alice, bobId, lobby)).StatusCode); // Repeats replace.
        var invite = Assert.Single((await Invites(bob)).Items);
        Assert.Equal((aliceId, "Invite Host"), (invite.FromPlayerId, invite.FromDisplayName));
        Assert.Empty((await Invites(carol)).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await carol.PostAsync($"/api/v1/friends/invites/{invite.Id}/accept", null)).StatusCode);

        using var accepted = await bob.PostAsync($"/api/v1/friends/invites/{invite.Id}/accept", null);
        var target = (await accepted.Content.ReadFromJsonAsync<AcceptedFriendInviteResponse>())!;
        Assert.Equal(lobby.Id, target.LobbyId);
        using var join = await bob.PostAsJsonAsync("/api/v1/lobbies/join", new JoinLobbyRequest(target.LobbyCode, "Invite Guest", target.LobbyId));
        Assert.Equal(HttpStatusCode.OK, join.StatusCode);
        Assert.Empty((await Invites(bob)).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PostAsync($"/api/v1/friends/invites/{invite.Id}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Invite(alice, bobId, lobby)).StatusCode); // Already in the lobby.
    }

    [Fact]
    public async Task InvitesRespectTheRecipientsPreferenceAndCanBeDeclined()
    {
        using var factory = new WordGameApiFactory();
        var (aliceId, alice) = await Account(factory, "PrefHost", "Pref Host");
        var (bobId, bob) = await Account(factory, "PrefGuest", "Pref Guest");
        await Befriend(alice, aliceId, bob, "Pref Host");
        var lobby = await Lobby(alice);

        using (var off = await bob.PutAsJsonAsync("/api/v1/accounts/me/preferences",
            new UpdatePreferencesRequest(false, false, true, false, false)))
        { Assert.False((await off.Content.ReadFromJsonAsync<AccountPreferencesResponse>())!.Preferences!.FriendInvites); }
        Assert.Equal(HttpStatusCode.Conflict, (await Invite(alice, bobId, lobby)).StatusCode);
        // Older clients that omit the field keep the stored choice.
        using (var keep = await bob.PutAsJsonAsync("/api/v1/accounts/me/preferences", new UpdatePreferencesRequest(true, false, true, false)))
        { Assert.False((await keep.Content.ReadFromJsonAsync<AccountPreferencesResponse>())!.Preferences!.FriendInvites); }

        await bob.PutAsJsonAsync("/api/v1/accounts/me/preferences", new UpdatePreferencesRequest(false, false, true, false, true));
        Assert.Equal(HttpStatusCode.NoContent, (await Invite(alice, bobId, lobby)).StatusCode);
        var invite = Assert.Single((await Invites(bob)).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await alice.DeleteAsync($"/api/v1/friends/invites/{invite.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bob.DeleteAsync($"/api/v1/friends/invites/{invite.Id}")).StatusCode);
        Assert.Empty((await Invites(bob)).Items);
    }

    [Fact]
    public async Task GuestsAnonymousAndCrossOriginCallersAreRejected()
    {
        using var factory = new WordGameApiFactory();
        using var anonymous = Client(factory);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/friends")).StatusCode);
        using var guest = Client(factory);
        await Guest(guest);
        Assert.Equal(HttpStatusCode.Forbidden, (await guest.GetAsync("/api/v1/friends")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await guest.GetAsync("/api/v1/friends/invites")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await guest.PostAsJsonAsync("/api/v1/friends/requests", new SendFriendRequestRequest("Anyone Here"))).StatusCode);

        var (_, account) = await Account(factory, "OriginFriend", "Origin Friend");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/friends/requests")
        { Content = JsonContent.Create(new SendFriendRequestRequest("Anyone Here")) };
        request.Headers.Add("Origin", "https://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await account.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task FriendRequestsAreRateLimited()
    {
        using var factory = new WordGameApiFactory();
        var (_, alice) = await Account(factory, "SpamAlice", "Spam Alice");
        var statuses = new List<HttpStatusCode>();
        for (var index = 0; index < 21; index++)
        {
            using var response = await alice.PostAsJsonAsync("/api/v1/friends/requests", new SendFriendRequestRequest($"Nobody {index}"));
            statuses.Add(response.StatusCode);
        }
        Assert.Equal(20, statuses.Count(status => status == HttpStatusCode.Accepted));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[^1]);
    }

    [Fact]
    public async Task ExportIncludesFriendsAndDeletionRemovesEveryLink()
    {
        using var factory = new WordGameApiFactory();
        var (aliceId, alice) = await Account(factory, "ExportAlice", "Export Alice");
        var (bobId, bob) = await Account(factory, "ExportBob", "Export Bob");
        var (_, carol) = await Account(factory, "ExportCarol", "Export Carol");
        await Befriend(alice, aliceId, bob, "Export Alice");
        await Send(carol, "Export Alice");

        using (var export = await alice.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest()))
        {
            var friends = (await export.Content.ReadFromJsonAsync<AccountExportResponse>())!.Friends!;
            Assert.Equal(["Export Bob"], friends.Friends);
            Assert.Equal(["Export Carol"], friends.IncomingRequests);
        }

        using var deleted = await alice.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/v1/accounts/me")
        { Content = JsonContent.Create(new DeleteAccountRequest(Password, "DELETE")) });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty((await Friends(bob)).Friends);
        Assert.Empty((await Friends(carol)).Outgoing);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PutAsync($"/api/v1/friends/blocks/{aliceId}", null)).StatusCode);
        Assert.NotEqual(Guid.Empty, bobId);
    }

    [Fact]
    public async Task LinkingAGuestKeepsTheAccountsFriends()
    {
        using var factory = new WordGameApiFactory();
        var (_, alice) = await Account(factory, "LinkFriendA", "Link Friend A");
        var (bobId, bob) = await Account(factory, "LinkFriendB", "Link Friend B");
        await Send(alice, "Link Friend B");
        var aliceOld = Assert.Single((await Friends(bob)).Incoming).PlayerId;
        Assert.Equal(HttpStatusCode.NoContent, (await bob.PostAsync($"/api/v1/friends/requests/{aliceOld}/accept", null)).StatusCode);

        // Case C: a guest with matches logs in to Alice's account (which has none) and links.
        using var guest = Client(factory);
        var guestId = await Guest(guest);
        await factory.Services.GetRequiredService<IOnlineStatisticsStore>().RecordAsync(new OnlineMatchHistory(Guid.NewGuid(),
            DateTimeOffset.UtcNow, MatchEndReason.Completed,
            [new OnlinePlayerResult(guestId, "Guest", 3, true, false, 0, 0), new OnlinePlayerResult(Guid.NewGuid(), "Other", 1, false, false, 0, 0)]));
        using var login = await guest.PostAsJsonAsync("/api/v1/accounts/login", new LoginAccountRequest("LinkFriendA", Password, true));
        var offer = (await login.Content.ReadFromJsonAsync<AuthStateResponse>())!.Link!;
        using var link = await guest.PostAsJsonAsync("/api/v1/accounts/link-guest", new LinkGuestRequest(offer.IntentId!, true));
        Assert.Equal(HttpStatusCode.OK, link.StatusCode);

        var friend = Assert.Single((await Friends(bob)).Friends);
        Assert.Equal((guestId, "Link Friend A"), (friend.PlayerId, friend.DisplayName));
        Assert.Equal(bobId, Assert.Single((await Friends(guest)).Friends).PlayerId);
    }

    [Fact]
    public async Task AnInterruptedGuestLinkIsFinishedAtTheNextSignIn()
    {
        // R-09: the account moved to the guest player, then the process stopped before the avatar and friends followed.
        using var factory = new WordGameApiFactory();
        var (previous, alice, avatar, bob) = await InterruptedLink(factory, "MoveAlice");
        var guest = Guid.NewGuid();
        var accounts = factory.Services.GetRequiredService<IPlayerAccountStore>();
        var account = (await accounts.GetByPlayerIdAsync(previous))!;
        Assert.True(await accounts.TryMovePlayerAsync(
            account with { PlayerId = guest, PendingMoveFrom = previous, Version = account.Version + 1 }, previous, account.Version));

        using var device = Client(factory);
        await Guest(device);
        using var login = await device.PostAsJsonAsync("/api/v1/accounts/login", new LoginAccountRequest("MoveAlice", Password, false));
        login.EnsureSuccessStatusCode();
        var player = (await login.Content.ReadFromJsonAsync<AuthStateResponse>())!.Player!;
        Assert.Equal((guest, avatar), (player.Id, player.Avatar));
        Assert.Null((await accounts.GetByPlayerIdAsync(guest))!.PendingMoveFrom);
        Assert.Equal(guest, Assert.Single((await Friends(bob)).Friends).PlayerId);
        // The previous player's sessions end, and a repeated check changes nothing.
        using var old = await alice.GetAsync("/api/v1/friends");
        Assert.Contains(old.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden });
        Assert.Equal(player, (await device.GetFromJsonAsync<AuthStateResponse>("/api/v1/auth/me"))!.Player);
    }

    [Fact]
    public async Task DeletingAnAccountWithAnInterruptedLinkRemovesThePreviousPlayersData()
    {
        using var factory = new WordGameApiFactory();
        var (previous, _, avatar, _) = await InterruptedLink(factory, "GoneAlice");
        var accounts = factory.Services.GetRequiredService<IPlayerAccountStore>();
        var account = (await accounts.GetByPlayerIdAsync(previous))!;
        var guest = Guid.NewGuid();
        var moved = account with { PlayerId = guest, PendingMoveFrom = previous, Version = account.Version + 1 };
        Assert.True(await accounts.TryMovePlayerAsync(moved, previous, account.Version));
        var pending = moved with { DeletionPendingAt = DateTimeOffset.UtcNow, Version = moved.Version + 1 };
        Assert.True(await accounts.TryReplaceAsync(pending, moved.Version));

        await factory.Services.GetRequiredService<AccountDeletionService>().CompleteAsync(pending, CancellationToken.None);
        Assert.Empty(await factory.Services.GetRequiredService<IFriendStore>().GetAsync(previous));
        using var viewer = Client(factory);
        await Guest(viewer);
        Assert.NotEqual(avatar, await viewer.GetFromJsonAsync<PlayerAvatar>($"/api/v1/players/{previous}/avatar"));
    }

    // An account with a custom avatar and one friend, ready for a simulated interrupted Case C link.
    private static async Task<(Guid PlayerId, HttpClient Client, PlayerAvatar Avatar, HttpClient Friend)> InterruptedLink(
        WebApplicationFactory<Program> factory, string username)
    {
        var (playerId, client) = await Account(factory, username, $"{username} Name");
        var (bobId, bob) = await Account(factory, $"{username}Bob", $"{username} Bob");
        await Befriend(bob, bobId, client, $"{username} Bob");
        var avatar = new PlayerAvatar("#5C3A1E", "#F4F1FF", "#2B2B2B", "long", "cap");
        (await client.PutAsJsonAsync("/api/v1/players/me/avatar", avatar)).EnsureSuccessStatusCode();
        return (playerId, client, avatar, bob);
    }

    private static async Task Befriend(HttpClient sender, Guid senderId, HttpClient recipient, string senderName)
    {
        var recipientName = (await recipient.GetFromJsonAsync<AuthStateResponse>("/api/v1/auth/me"))!.Player!.DisplayName!;
        await Send(sender, recipientName);
        using var accept = await recipient.PostAsync($"/api/v1/friends/requests/{senderId}/accept", null);
        Assert.Equal(HttpStatusCode.NoContent, accept.StatusCode);
        Assert.NotEmpty(senderName);
    }

    private static async Task<string> Send(HttpClient client, string displayName)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/friends/requests", new SendFriendRequestRequest(displayName));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SendFriendRequestResponse>())!.Status;
    }

    private static async Task<FriendsResponse> Friends(HttpClient client) =>
        (await client.GetFromJsonAsync<FriendsResponse>("/api/v1/friends"))!;

    private static async Task<FriendInvitesResponse> Invites(HttpClient client) =>
        (await client.GetFromJsonAsync<FriendInvitesResponse>("/api/v1/friends/invites"))!;

    private static Task<HttpResponseMessage> Invite(HttpClient client, Guid friend, LobbyResponse lobby) =>
        client.PostAsJsonAsync($"/api/v1/friends/{friend}/invites", new SendFriendInviteRequest(lobby.Id));

    private static async Task<LobbyResponse> Lobby(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/lobbies", new CreateLobbyRequest(Guid.NewGuid(), "Host"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LobbyResponse>(new System.Text.Json.JsonSerializerOptions(
            System.Text.Json.JsonSerializerDefaults.Web)
        { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } }))!;
    }

    private static async Task<(Guid PlayerId, HttpClient Client)> Account(WebApplicationFactory<Program> factory, string username,
        string displayName)
    {
        var client = Client(factory);
        var playerId = await Guest(client);
        using var register = await client.PostAsJsonAsync("/api/v1/accounts/register",
            new RegisterAccountRequest(username, displayName, Password, true));
        register.EnsureSuccessStatusCode();
        return (playerId, client);
    }

    private static async Task<Guid> Guest(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId;
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
