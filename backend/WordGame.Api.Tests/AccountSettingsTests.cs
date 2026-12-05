using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Tests.Fixtures;
using WordGame.Application.Accounts;

namespace WordGame.Api.Tests;

// F077 settings: display name changes (player-identity.md §2) and the sessions list (authentication.md §10).
public sealed class AccountSettingsTests
{
    private const string Password = "lantern foxes guard the hollow bridge 2026";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [Fact]
    public async Task DisplayNameChangesFollowTheNamingPolicyUniquenessAndCooldown()
    {
        using var factory = new WordGameApiFactory();
        using var alice = Client(factory);
        using var bob = Client(factory);
        var aliceId = await Register(alice, "alice_login", "Alice");
        await Register(bob, "bob_login", "Bobby");

        // Free within 24 h of registration, including a case-only change of the caller's own name.
        Assert.Equal("Alicia", (await Rename(alice, "Alicia")).DisplayName);
        Assert.Equal("ALICIA", (await Rename(alice, "ALICIA")).DisplayName);
        Assert.Equal("ALICIA", (await alice.GetFromJsonAsync<PlayerProfileResponse>("/api/v1/players/me", Json))!.DisplayName);

        await AssertStatus(alice, new { displayName = "bobby" }, HttpStatusCode.Conflict);
        await AssertStatus(alice, new { displayName = "x" }, HttpStatusCode.BadRequest);
        await AssertStatus(alice, new { displayName = "admin" }, HttpStatusCode.BadRequest);
        // AUZ-03: mass assignment is rejected, never applied.
        await AssertStatus(alice, new { displayName = "Mallory", playerId = Guid.NewGuid(), rank = "gold" }, HttpStatusCode.BadRequest);

        // After the grace period one change starts the 30-day cooldown.
        var accounts = factory.Services.GetRequiredService<IPlayerAccountStore>();
        var account = (await accounts.GetByPlayerIdAsync(aliceId))!;
        Assert.True(await accounts.TryReplaceAsync(account with { CreatedAt = account.CreatedAt.AddDays(-40), Version = account.Version + 1 }, account.Version));
        Assert.Equal("Ally", (await Rename(alice, "Ally")).DisplayName);
        await AssertStatus(alice, new { displayName = "Allie" }, HttpStatusCode.Conflict);
        account = (await accounts.GetByPlayerIdAsync(aliceId))!;
        Assert.True(await accounts.TryReplaceAsync(account with
        {
            DisplayNameChangedAt = account.DisplayNameChangedAt!.Value.AddDays(-31),
            Version = account.Version + 1
        }, account.Version));
        Assert.Equal("Allie", (await Rename(alice, "Allie")).DisplayName);

        // The freed name can be taken by someone else; guests and anonymous callers cannot rename.
        Assert.Equal("Alicia", (await Rename(bob, "Alicia")).DisplayName);
        using var guest = Client(factory);
        await AssertStatus(guest, new { displayName = "Guesty" }, HttpStatusCode.Unauthorized);
        await Guest(guest);
        await AssertStatus(guest, new { displayName = "Guesty" }, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PlayersSeeAndRevokeOnlyTheirOwnSessions()
    {
        using var factory = new WordGameApiFactory();
        using var laptop = Client(factory);
        await Register(laptop, "session_owner", "Owner");
        using var phone = Client(factory);
        await Guest(phone);
        using (var login = await phone.PostAsJsonAsync("/api/v1/accounts/login", new LoginAccountRequest("session_owner", Password, false)))
        { login.EnsureSuccessStatusCode(); }
        using var other = Client(factory);
        await Register(other, "someone_else", "Someone");

        var sessions = (await laptop.GetFromJsonAsync<AccountSessionResponse[]>("/api/v1/accounts/me/sessions", Json))!;
        Assert.Equal(2, sessions.Length);
        var current = Assert.Single(sessions, session => session.Current);
        var phoneSession = Assert.Single(sessions, session => !session.Current);
        var otherSession = Assert.Single((await other.GetFromJsonAsync<AccountSessionResponse[]>("/api/v1/accounts/me/sessions", Json))!);

        // AUZ-02: another player's session id is not found and stays active.
        Assert.Equal(HttpStatusCode.NotFound, (await laptop.DeleteAsync($"/api/v1/accounts/me/sessions/{otherSession.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await other.GetAsync("/api/v1/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await laptop.DeleteAsync($"/api/v1/accounts/me/sessions/{current.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await laptop.DeleteAsync($"/api/v1/accounts/me/sessions/{phoneSession.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/v1/accounts/me")).StatusCode);
        Assert.Single((await laptop.GetFromJsonAsync<AccountSessionResponse[]>("/api/v1/accounts/me/sessions", Json))!);

        using var anonymous = Client(factory);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/accounts/me/sessions")).StatusCode);
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task Guest(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        response.EnsureSuccessStatusCode();
    }

    private static async Task<Guid> Register(HttpClient client, string username, string displayName)
    {
        await Guest(client);
        using var response = await client.PostAsJsonAsync("/api/v1/accounts/register",
            new RegisterAccountRequest(username, displayName, Password, true));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RegisteredAccountResponse>())!.PlayerId;
    }

    private static async Task<PlayerProfileResponse> Rename(HttpClient client, string displayName)
    {
        using var response = await client.PatchAsJsonAsync("/api/v1/players/me", new UpdatePlayerProfileRequest(displayName));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PlayerProfileResponse>(Json))!;
    }

    private static async Task AssertStatus(HttpClient client, object body, HttpStatusCode expected)
    {
        using var response = await client.PatchAsJsonAsync("/api/v1/players/me", body);
        Assert.Equal(expected, response.StatusCode);
    }
}
