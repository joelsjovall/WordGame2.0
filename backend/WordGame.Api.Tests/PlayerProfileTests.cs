using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Endpoints;
using WordGame.Api.Tests.Fixtures;
using WordGame.Application.Statistics;
using WordGame.Domain;

namespace WordGame.Api.Tests;

// F075: the caller's own profile and history (player-identity.md §5–§6, testing.md PRF/AUZ/GAM).
public sealed class PlayerProfileTests
{
    private const string Password = "violet otters orbit the quiet moon 2026";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [Fact]
    public async Task GuestsAndAccountsSeeTheirOwnProfileAsUnranked()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        var playerId = await Guest(client);
        var guest = (await client.GetFromJsonAsync<PlayerProfileResponse>("/api/v1/players/me"))!;
        // PRF-03: Unranked until the ranking system exists; no fabricated level or rating.
        Assert.Equal((playerId, "guest", null, null, "unranked"),
            (guest.Id, guest.Kind, guest.DisplayName, guest.MemberSince, guest.Rank.Status));

        using var register = await client.PostAsJsonAsync("/api/v1/accounts/register",
            new RegisterAccountRequest("ProfileLogin", "Profile Name", Password, true));
        register.EnsureSuccessStatusCode();
        using var response = await client.GetAsync("/api/v1/players/me");
        var body = await response.Content.ReadAsStringAsync();
        var account = (await response.Content.ReadFromJsonAsync<PlayerProfileResponse>())!;
        Assert.Equal((playerId, "account", "Profile Name", "unranked"), (account.Id, account.Kind, account.DisplayName, account.Rank.Status));
        Assert.NotNull(account.MemberSince);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.DoesNotContain("ProfileLogin", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MatchesArePagedWithoutGapsOrDuplicatesAndShowOnlyPublicOpponentData()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        var playerId = await Guest(client);
        var store = factory.Services.GetRequiredService<IOnlineStatisticsStore>();
        var start = DateTimeOffset.UtcNow.AddDays(-1);
        var opponent = Guid.NewGuid();
        // 45 matches; several share a timestamp so the match id must break ties.
        var recorded = new List<Guid>();
        for (var index = 0; index < 45; index++)
        {
            var match = Match(playerId, opponent, start.AddMinutes(index / 3), won: index % 3 == 0, draw: index % 3 == 1);
            recorded.Add(match.MatchId);
            await store.RecordAsync(match);
        }

        // PRF-02: default page size 20, no duplicates or gaps across pages, newest first.
        var seen = new List<PlayerMatchResponse>();
        string? cursor = null;
        var pages = 0;
        do
        {
            var page = (await client.GetFromJsonAsync<PlayerMatchesResponse>(
                "/api/v1/players/me/matches" + (cursor is null ? "" : "?cursor=" + cursor), Json))!;
            Assert.True(page.Items.Count <= PlayerProfileEndpoints.DefaultPageSize);
            seen.AddRange(page.Items);
            cursor = page.NextCursor;
            pages++;
        } while (cursor is not null);
        Assert.Equal(3, pages);
        Assert.Equal(recorded.Order(), seen.Select(item => item.MatchId).Order());
        Assert.Equal(seen.OrderByDescending(item => item.FinishedAt).Select(item => item.FinishedAt), seen.Select(item => item.FinishedAt));
        var first = seen.Single(item => item.MatchId == recorded[0]);
        Assert.Equal(("online", "win", 10), (first.Mode, first.Result, first.Score));
        Assert.Equal(("Opponent", 0), (first.Opponents.Single().DisplayName, first.Opponents.Single().Score));
        Assert.Contains(seen, item => item.Result == "draw");
        Assert.Contains(seen, item => item.Result == "loss");

        // PRF-01: the profile statistics endpoint stays the F038 calculation over the same matches.
        var statistics = (await client.GetFromJsonAsync<OnlineStatisticsResponse>("/api/v1/players/me/statistics"))!;
        Assert.Equal((45, 15, 15, 15), (statistics.MatchesPlayed, statistics.Wins, statistics.Draws, statistics.Losses));

        // The page size is capped, and malformed cursors are rejected.
        foreach (var query in new[] { "?limit=51", "?limit=0", "?cursor=not-a-cursor", "?cursor=" + new string('A', 31) })
        {
            using var invalid = await client.GetAsync("/api/v1/players/me/matches" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
        var capped = (await client.GetFromJsonAsync<PlayerMatchesResponse>("/api/v1/players/me/matches?limit=50", Json))!;
        Assert.Equal(45, capped.Items.Count);
        Assert.Null(capped.NextCursor);
    }

    [Fact]
    public async Task AnEmptyHistoryHasNoItemsAndNoNextPage()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        await Guest(client);
        var page = (await client.GetFromJsonAsync<PlayerMatchesResponse>("/api/v1/players/me/matches", Json))!;
        Assert.Empty(page.Items);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task ProfileDataIsOnlyEverTheCallersOwn()
    {
        using var factory = new WordGameApiFactory();
        using var anonymous = Client(factory);
        // AUZ-01
        foreach (var path in new[] { "/api/v1/players/me", "/api/v1/players/me/matches" })
        {
            using var response = await anonymous.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        using var alice = Client(factory);
        var aliceId = await Guest(alice);
        using var bob = Client(factory);
        var bobId = await Guest(bob);
        await factory.Services.GetRequiredService<IOnlineStatisticsStore>()
            .RecordAsync(Match(aliceId, Guid.NewGuid(), DateTimeOffset.UtcNow, won: true, draw: false));

        // AUZ-02: player ids in the query are not parameters; Bob only ever sees Bob.
        var page = (await bob.GetFromJsonAsync<PlayerMatchesResponse>($"/api/v1/players/me/matches?playerId={aliceId}", Json))!;
        Assert.Empty(page.Items);
        Assert.Equal(bobId, (await bob.GetFromJsonAsync<PlayerProfileResponse>($"/api/v1/players/me?playerId={aliceId}"))!.Id);
        // A cursor from Alice's history only positions Bob's own history.
        var aliceCursor = PlayerProfileEndpoints.Encode(new OnlineHistoryCursor(DateTimeOffset.UtcNow.AddDays(1), Guid.NewGuid()));
        Assert.Empty((await bob.GetFromJsonAsync<PlayerMatchesResponse>("/api/v1/players/me/matches?cursor=" + aliceCursor, Json))!.Items);

        // AUZ-02 (Party): only participant rows grant access, and unknown modes are rejected.
        await factory.Services.GetRequiredService<IPartyHistoryStore>().RecordAsync(Match(aliceId, Guid.NewGuid(), DateTimeOffset.UtcNow, won: true, draw: false));
        Assert.Single((await alice.GetFromJsonAsync<PlayerMatchesResponse>("/api/v1/players/me/matches?mode=party", Json))!.Items);
        Assert.Empty((await bob.GetFromJsonAsync<PlayerMatchesResponse>($"/api/v1/players/me/matches?mode=party&playerId={aliceId}", Json))!.Items);
        foreach (var path in new[] { "/api/v1/players/me/matches?mode=all", "/api/v1/players/me/statistics?mode=ranked" })
        {
            using var invalid = await bob.GetAsync(path);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        // GAM-01: there is no write route for statistics, history or rank.
        foreach (var path in new[] { "/api/v1/players/me/statistics", "/api/v1/players/me/matches", "/api/v1/players/me" })
        {
            using var write = await bob.PostAsJsonAsync(path, new { wins = 100, rank = "gold" });
            Assert.Equal(HttpStatusCode.MethodNotAllowed, write.StatusCode);
        }
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task<Guid> Guest(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId;
    }

    private static OnlineMatchHistory Match(Guid playerId, Guid opponentId, DateTimeOffset completedAt, bool won, bool draw) =>
        new(Guid.NewGuid(), completedAt, MatchEndReason.Completed,
        [new OnlinePlayerResult(playerId, "Me", 10, won, draw, 1, 0),
         new OnlinePlayerResult(opponentId, "Opponent", 0, !won && !draw, draw, 0, 1)]);
}
