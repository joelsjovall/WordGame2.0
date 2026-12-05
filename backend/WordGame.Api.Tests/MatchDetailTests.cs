using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Tests.Fixtures;
using WordGame.Application.Statistics;
using WordGame.Domain;

namespace WordGame.Api.Tests;

// F063: GET /api/v1/players/me/matches/{id}, participants only.
public sealed class MatchDetailTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [Fact]
    public async Task ParticipantsSeeRecordedRoundsAndEveryoneElseGetsNotFound()
    {
        using var factory = new WordGameApiFactory();
        using var alice = Client(factory);
        var aliceId = await Guest(alice);
        using var bob = Client(factory);
        await Guest(bob);
        var opponentId = Guid.NewGuid();
        var match = Match(aliceId, opponentId, rounds: true);
        await factory.Services.GetRequiredService<IOnlineStatisticsStore>().RecordAsync(match);

        using var response = await alice.GetAsync($"/api/v1/players/me/matches/{match.MatchId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var body = await response.Content.ReadAsStringAsync();
        // Opponents are shown by seat and public name only, never by PlayerId.
        Assert.DoesNotContain(opponentId.ToString(), body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(aliceId.ToString(), body, StringComparison.OrdinalIgnoreCase);
        var detail = JsonSerializer.Deserialize<PlayerMatchDetailResponse>(body, Json)!;
        Assert.Equal(("online", "win", match.StartedAt), (detail.Mode, detail.Result, detail.StartedAt));
        Assert.Equal([(0, "Alice", true), (1, "Opponent", false)], detail.Players.Select(player => (player.Seat, player.DisplayName, player.IsYou)));
        var round = Assert.Single(detail.Rounds!);
        Assert.Equal(("Capitals", 0, 1, 2, ApiChallengeOutcome.Succeeded), (round.CategoryName, round.BidderSeat, round.CallerSeat, round.Bid, round.Outcome));
        Assert.Equal([("Oslo", ApiSubmissionStatus.Accepted), ("Nope", ApiSubmissionStatus.Rejected), ("Oslo", ApiSubmissionStatus.Duplicate)],
            round.Words.Select(word => (word.Text, word.Status)));
        Assert.Equal([(0, 10)], round.Points.Select(points => (points.Seat, points.Points)));

        // A non-participant, an unknown id and a Party match id all look the same: not found.
        var party = Match(aliceId, Guid.NewGuid(), rounds: false);
        await factory.Services.GetRequiredService<IPartyHistoryStore>().RecordAsync(party);
        foreach (var (client, id) in new[] { (bob, match.MatchId), (alice, Guid.NewGuid()), (alice, party.MatchId) })
        {
            using var missing = await client.GetAsync($"/api/v1/players/me/matches/{id}");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }
        using var anonymous = Client(factory);
        using var denied = await anonymous.GetAsync($"/api/v1/players/me/matches/{match.MatchId}");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
    }

    [Fact]
    public async Task MatchesRecordedBeforeRoundDataShowOnlyASummary()
    {
        using var factory = new WordGameApiFactory();
        using var alice = Client(factory);
        var aliceId = await Guest(alice);
        var legacy = Match(aliceId, Guid.NewGuid(), rounds: false);
        await factory.Services.GetRequiredService<IOnlineStatisticsStore>().RecordAsync(legacy);

        var detail = (await alice.GetFromJsonAsync<PlayerMatchDetailResponse>($"/api/v1/players/me/matches/{legacy.MatchId}", Json))!;
        Assert.Null(detail.Rounds);
        Assert.Null(detail.StartedAt);
        Assert.Equal(2, detail.Players.Count);
    }

    [Fact]
    public async Task DeletedOpponentsAreShownAnonymized()
    {
        using var factory = new WordGameApiFactory();
        using var alice = Client(factory);
        var aliceId = await Guest(alice);
        var opponentId = Guid.NewGuid();
        var store = factory.Services.GetRequiredService<IOnlineStatisticsStore>();
        var match = Match(aliceId, opponentId, rounds: true);
        await store.RecordAsync(match);
        await store.AnonymizePlayerAsync(opponentId);

        using var response = await alice.GetAsync($"/api/v1/players/me/matches/{match.MatchId}");
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(opponentId.ToString(), body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"Opponent\"", body, StringComparison.Ordinal);
        var detail = JsonSerializer.Deserialize<PlayerMatchDetailResponse>(body, Json)!;
        Assert.Equal("Deleted player", detail.Players[1].DisplayName);
        // The deleted player's seat is still known, so recorded rounds stay readable.
        Assert.Equal(1, Assert.Single(detail.Rounds!).CallerSeat);
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task<Guid> Guest(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId;
    }

    private static OnlineMatchHistory Match(Guid playerId, Guid opponentId, bool rounds)
    {
        var completed = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), completed, MatchEndReason.Completed,
            [new OnlinePlayerResult(playerId, "Alice", 10, true, false, 0, 0),
             new OnlinePlayerResult(opponentId, "Opponent", 0, false, false, 0, 1)],
            rounds ? completed.AddMinutes(-5) : null,
            rounds ? [new RecordedRound(1, "Capitals", playerId, 2, false, opponentId, ChallengeOutcome.Succeeded, 1,
                [new RecordedWord("Oslo", WordSubmissionStatus.Accepted), new RecordedWord("Nope", WordSubmissionStatus.Rejected),
                 new RecordedWord("Oslo", WordSubmissionStatus.Duplicate)],
                [new RecordedRoundPoints(playerId, 10)])] : null);
    }
}
