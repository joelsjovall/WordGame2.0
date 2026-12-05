using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Tests.Fixtures;
using WordGame.Application.Statistics;
using WordGame.Domain;

namespace WordGame.Api.Tests;

// F065: XP and level come only from recorded Online matches; each match counts once.
public sealed class ProgressionTests
{
    private const string Password = "violet otters orbit the quiet moon 2026";

    [Fact]
    public async Task ProfileAndAuthStateShowXpFromRecordedMatchesOnly()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        var playerId = await Guest(client);
        var fresh = await Profile(client);
        Assert.Equal(new PlayerProgressionResponse(1, 0, 0, 100), fresh.Progression);
        Assert.Equal("unranked", fresh.Rank.Status);

        var store = factory.Services.GetRequiredService<IOnlineStatisticsStore>();
        for (var index = 0; index < 3; index++) { await store.RecordAsync(Win(playerId)); }
        // Party matches never award XP.
        await factory.Services.GetRequiredService<IPartyHistoryStore>().RecordAsync(Win(playerId));

        Assert.Equal(new PlayerProgressionResponse(2, 105, 100, 225), (await Profile(client)).Progression);
        Assert.Equal(2, (await client.GetFromJsonAsync<AuthStateResponse>("/api/v1/auth/me"))!.Player!.Level);
    }

    [Fact]
    public async Task RetriedAndConcurrentRecordingOfTheSameMatchAwardsXpOnce()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        var playerId = await Guest(client);
        var store = factory.Services.GetRequiredService<IOnlineStatisticsStore>();
        var match = Win(playerId);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => store.RecordAsync(match)));
        await store.RecordAsync(match);
        Assert.Equal(35, (await Profile(client)).Progression.Xp);
    }

    [Fact]
    public async Task RegisteringKeepsTheGuestXp()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        var playerId = await Guest(client);
        await factory.Services.GetRequiredService<IOnlineStatisticsStore>().RecordAsync(Win(playerId));
        var before = (await Profile(client)).Progression;

        using var register = await client.PostAsJsonAsync("/api/v1/accounts/register",
            new RegisterAccountRequest("XpLogin", "Xp Name", Password, true));
        register.EnsureSuccessStatusCode();
        var after = await Profile(client);
        Assert.Equal(("account", before), (after.Kind, after.Progression));
        Assert.Equal(35, before.Xp);
    }

    private static OnlineMatchHistory Win(Guid playerId) =>
        new(Guid.NewGuid(), DateTimeOffset.UtcNow, MatchEndReason.Completed,
        [new OnlinePlayerResult(playerId, "Guest", 10, true, false, 0, 0),
         new OnlinePlayerResult(Guid.NewGuid(), "Opponent", 0, false, false, 0, 0)]);

    private static async Task<PlayerProfileResponse> Profile(HttpClient client) =>
        (await client.GetFromJsonAsync<PlayerProfileResponse>("/api/v1/players/me"))!;

    private static async Task<Guid> Guest(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId;
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
