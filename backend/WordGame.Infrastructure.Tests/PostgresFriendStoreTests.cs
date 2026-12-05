using WordGame.Application.Accounts;
using WordGame.Application.Friends;
using WordGame.Infrastructure.Database;
using WordGame.Infrastructure.Friends;
using WordGame.Infrastructure.Players;

namespace WordGame.Infrastructure.Tests;

// F066: friend_links (migration 0008) against a real PostgreSQL database.
public sealed class PostgresFriendStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private static async Task<(PostgresDatabase Database, PostgresFriendStore Store, Guid[] Players)> CreateAsync(int players)
    {
        var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var avatars = new PostgresPlayerAvatarStore(database.DataSource);
        var ids = Enumerable.Range(0, players).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var id in ids) { await avatars.SetAsync(id, PlayerAvatarCatalog.ForNewPlayer(id)); }
        return (database, new PostgresFriendStore(database.DataSource), ids);
    }

    [PostgresFact]
    public async Task RequestsAcceptBlocksMovesAndRemovalArePersisted()
    {
        var (database, store, ids) = await CreateAsync(4);
        await using var _ = database;
        var (alice, bob, carol, linked) = (ids[0], ids[1], ids[2], ids[3]);

        Assert.Equal(FriendRequestOutcome.Sent, await store.UpdatePairAsync(alice, bob, pair => FriendRules.Send(pair, alice, bob, Now)));
        Assert.True(await store.UpdatePairAsync(bob, alice, pair => FriendRules.Accept(pair, bob, alice, Now)));
        Assert.Equal(2, (await store.GetAsync(alice)).Count(link => link.Kind == FriendLinkKind.Friend));
        Assert.True(await store.UpdatePairAsync(carol, alice, pair => FriendRules.Block(pair, carol, alice, Now)));

        await store.MovePlayerAsync(alice, linked);
        Assert.Empty(await store.GetAsync(alice));
        var moved = await store.GetAsync(linked);
        Assert.Equal(3, moved.Count);
        Assert.Contains(moved, link => link.Kind == FriendLinkKind.Block && link.PlayerId == carol && link.OtherPlayerId == linked);

        await store.RemovePlayerAsync(linked);
        Assert.Empty(await store.GetAsync(bob));
        Assert.Empty(await store.GetAsync(carol));
    }

    [PostgresFact]
    public async Task CrossingRequestsAtTheSameTimeEndAsOneFriendship()
    {
        var (database, store, ids) = await CreateAsync(2);
        await using var _ = database;
        var (alice, bob) = (ids[0], ids[1]);

        var outcomes = await Task.WhenAll(
            store.UpdatePairAsync(alice, bob, pair => FriendRules.Send(pair, alice, bob, Now)),
            store.UpdatePairAsync(bob, alice, pair => FriendRules.Send(pair, bob, alice, Now)));

        Assert.Equal([FriendRequestOutcome.Sent, FriendRequestOutcome.Accepted], outcomes.Order());
        var links = await store.GetAsync(alice);
        Assert.Equal(2, links.Count);
        Assert.All(links, link => Assert.Equal(FriendLinkKind.Friend, link.Kind));
    }
}
