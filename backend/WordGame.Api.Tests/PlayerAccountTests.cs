using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Tests.Fixtures;
using WordGame.Application.Accounts;
using WordGame.Application.Statistics;
using WordGame.Domain;

namespace WordGame.Api.Tests;

public sealed class PlayerAccountTests
{
    private const string Password = "A-long-test-password-2026";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    [Fact]
    public async Task GuestAvatarLinksToAccountAndOnlyOwnerCanEditIt()
    {
        using var factory = new WordGameApiFactory();
        using var owner = Client(factory);
        using var other = Client(factory);
        var playerId = await Guest(owner);
        var otherId = await Guest(other);
        var otherDefault = await other.GetFromJsonAsync<PlayerAvatar>($"/api/v1/players/{otherId}/avatar");
        var avatar = new PlayerAvatar("#8D5524", "#E8B53A", "#4D9DFF", "mohawk", "crown");
        using var saved = await owner.PutAsJsonAsync("/api/v1/players/me/avatar", avatar);
        saved.EnsureSuccessStatusCode();
        Assert.Equal(avatar, await other.GetFromJsonAsync<PlayerAvatar>($"/api/v1/players/{playerId}/avatar"));
        // The writer is always the session's own player: the other player's avatar is unchanged and cannot be addressed.
        Assert.Equal(otherDefault, await owner.GetFromJsonAsync<PlayerAvatar>($"/api/v1/players/{otherId}/avatar"));
        using var foreign = await owner.PutAsJsonAsync($"/api/v1/players/{otherId}/avatar", avatar);
        Assert.Contains(foreign.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.Equal(otherDefault, await owner.GetFromJsonAsync<PlayerAvatar>($"/api/v1/players/{otherId}/avatar"));

        // Registration keeps the guest's player, so the avatar needs no copy (Case A).
        await Register(owner, "AvatarPlayer");
        Assert.Equal(avatar, await other.GetFromJsonAsync<PlayerAvatar>($"/api/v1/players/{playerId}/avatar"));
        Assert.Equal(avatar, (await owner.GetFromJsonAsync<AuthStateResponse>("/api/v1/auth/me"))!.Player!.Avatar);
        using var invalid = await owner.PutAsJsonAsync("/api/v1/players/me/avatar", avatar with { Skin = "#000000" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(avatar, await other.GetFromJsonAsync<PlayerAvatar>($"/api/v1/players/{playerId}/avatar"));
    }

    [Theory]
    [InlineData("""{"skin":"#F2B48C","hair":"#5B3A29","shirt":"#FF5D8F","hairStyle":"short","hat":"none","extra":"x"}""")]
    [InlineData("""{"skin":"#f2b48c","hair":"#5B3A29","shirt":"#FF5D8F","hairStyle":"short","hat":"none"}""")]
    [InlineData("""{"skin":"<svg onload=alert(1)>","hair":"#5B3A29","shirt":"#FF5D8F","hairStyle":"short","hat":"none"}""")]
    [InlineData("""{"skin":"#F2B48C","hair":"#5B3A29","shirt":"#FF5D8F","hairStyle":"bun","hat":"none"}""")]
    [InlineData("""{"skin":"#F2B48C","hair":"#5B3A29","shirt":"#FF5D8F","hairStyle":"short","hat":"tiara"}""")]
    [InlineData("""{"skin":"#F2B48C","hair":"#5B3A29","shirt":"#FF5D8F","hairStyle":"short"}""")]
    [InlineData("""{"color":"mint","eyes":"round","hair":"short","mouth":"smile"}""")]
    public async Task OnlyAllowListedAvatarValuesAreStored(string body)
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        var playerId = await Guest(client);
        var before = await client.GetFromJsonAsync<PlayerAvatar>($"/api/v1/players/{playerId}/avatar");
        using var response = await client.PutAsync("/api/v1/players/me/avatar",
            new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(before, await client.GetFromJsonAsync<PlayerAvatar>($"/api/v1/players/{playerId}/avatar"));
    }

    [Fact]
    public async Task AvatarChangesReachLobbyAndAnonymousWritesAreRejected()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        using var anonymous = Client(factory);
        var playerId = await Guest(client);
        var avatar = new PlayerAvatar("#5C3A1E", "#F4F1FF", "#2B2B2B", "long", "cap");
        using var denied = await anonymous.PutAsJsonAsync("/api/v1/players/me/avatar", avatar);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        // F078: a cross-site write is refused even with the player's own cookies.
        using var crossSite = new HttpRequestMessage(HttpMethod.Put, "/api/v1/players/me/avatar") { Content = JsonContent.Create(avatar) };
        crossSite.Headers.Add("Origin", "https://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(crossSite)).StatusCode);
        Assert.NotEqual(avatar, await client.GetFromJsonAsync<PlayerAvatar>($"/api/v1/players/{playerId}/avatar"));
        (await client.PutAsJsonAsync("/api/v1/players/me/avatar", avatar)).EnsureSuccessStatusCode();
        using var created = await client.PostAsJsonAsync("/api/v1/lobbies", new CreateLobbyRequest(Guid.NewGuid(), "Alice"));
        created.EnsureSuccessStatusCode();
        var lobby = (await created.Content.ReadFromJsonAsync<LobbyResponse>(Json))!;
        Assert.Equal(avatar, Assert.Single(lobby.Players, player => player.Id == playerId).Avatar);
    }

    [Fact]
    public async Task RegistrationPreservesGuestHistoryAndLoginRestoresItOnAnotherDevice()
    {
        using var factory = new WordGameApiFactory();
        using var first = Client(factory);
        using var second = Client(factory);
        var playerId = await Guest(first);
        await factory.Services.GetRequiredService<IOnlineStatisticsStore>().RecordAsync(
            Match(playerId, Guid.NewGuid(), "Alice"));

        var registered = await Register(first, "AliceAccount");
        Assert.Equal(playerId, registered.PlayerId);
        Assert.Equal(8, registered.RecoveryCodes.Count);
        Assert.False(registered.RecoveryVerified);
        Assert.Equal(1, (await first.GetFromJsonAsync<OnlineStatisticsResponse>("/api/v1/players/me/statistics"))!.Wins);

        using var login = await second.PostAsJsonAsync("/api/v1/accounts/login",
            new LoginAccountRequest("aliceaccount", Password));
        login.EnsureSuccessStatusCode();
        Assert.Equal(playerId, (await login.Content.ReadFromJsonAsync<AuthStateResponse>())!.Player!.Id);
        Assert.Equal(playerId, (await second.GetFromJsonAsync<AccountResponse>("/api/v1/accounts/me"))!.PlayerId);
        var history = await second.GetFromJsonAsync<OnlineHistoryResponse>("/api/v1/players/me/history", Json);
        Assert.Single(history!.Items);
        Assert.Equal(1, (await second.GetFromJsonAsync<OnlineStatisticsResponse>("/api/v1/players/me/statistics"))!.Wins);

        using var logout = await second.PostAsJsonAsync("/api/v1/accounts/logout-all", new LogoutAllRequest(Password));
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.GetAsync("/api/v1/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/v1/accounts/me")).StatusCode);
    }

    [Fact]
    public async Task RecoveryCodesAreVerifiedSingleUseAndRevokeExistingSessions()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        await Guest(client);
        var registered = await Register(client, "RecoveryPlayer");
        using var verify = await client.PostAsJsonAsync("/api/v1/accounts/recovery/verify",
            new VerifyRecoveryRequest(registered.RecoveryCodes[0]));
        verify.EnsureSuccessStatusCode();
        Assert.True((await verify.Content.ReadFromJsonAsync<AccountResponse>())!.RecoveryVerified);

        const string replacement = "A-new-long-password-2026";
        using var recover = await Recover(client, "RecoveryPlayer", registered.RecoveryCodes[1], replacement);
        Assert.Equal(HttpStatusCode.NoContent, recover.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, "RecoveryPlayer", Password)).StatusCode);
        using var newLogin = await Login(client, "RecoveryPlayer", replacement);
        newLogin.EnsureSuccessStatusCode();

        using var reused = await Recover(client, "RecoveryPlayer", registered.RecoveryCodes[1], Password);
        Assert.Equal(HttpStatusCode.NoContent, reused.StatusCode);
        using var stillCurrent = await Login(client, "RecoveryPlayer", replacement);
        stillCurrent.EnsureSuccessStatusCode();
        using var unknown = await Recover(client, "NobodyHere", registered.RecoveryCodes[2], replacement);
        Assert.Equal(HttpStatusCode.NoContent, unknown.StatusCode);
    }

    [Fact]
    public async Task LinkingRequiresConfirmationAndConcurrentRetriesDoNotDuplicateHistory()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        var playerId = await Guest(client);
        var store = factory.Services.GetRequiredService<IOnlineStatisticsStore>();
        await store.RecordAsync(Match(playerId, Guid.NewGuid(), "Alice"));

        using var unconfirmed = await client.PostAsJsonAsync("/api/v1/accounts/register",
            new RegisterAccountRequest("LinkedPlayer", "Linked Player", Password, false));
        Assert.Equal(HttpStatusCode.BadRequest, unconfirmed.StatusCode);

        var requests = await Task.WhenAll(
            client.PostAsJsonAsync("/api/v1/accounts/register", new RegisterAccountRequest("LinkedPlayer", "Linked Player", Password, true)),
            client.PostAsJsonAsync("/api/v1/accounts/register", new RegisterAccountRequest("LinkedPlayer", "Linked Player", Password, true)));
        try
        {
            Assert.Contains(requests, response => response.IsSuccessStatusCode);
            // Registration rotates the session, so the losing retry is rejected as a conflict or as a revoked guest session.
            Assert.Contains(requests, response => response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.Unauthorized);
        }
        finally { foreach (var response in requests) { response.Dispose(); } }
        Assert.Single(await store.GetHistoryAsync(playerId));
        Assert.Equal(1, (await client.GetFromJsonAsync<OnlineStatisticsResponse>("/api/v1/players/me/statistics"))!.MatchesPlayed);
    }

    [Fact]
    public async Task AnUnverifiedRecoveryCodeCannotResetThePassword()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        await Guest(client);
        var registered = await Register(client, "NeedsVerification");
        using var recovery = await Recover(client, "NeedsVerification", registered.RecoveryCodes[0], "A-new-long-password-2026");
        Assert.Equal(HttpStatusCode.NoContent, recovery.StatusCode);
        using var oldLogin = await Login(client, "NeedsVerification", Password);
        oldLogin.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Login(client, "NeedsVerification", "A-new-long-password-2026")).StatusCode);
    }

    [Fact]
    public async Task ARecoveryGrantCanBeUsedOnlyOnce()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        await Guest(client);
        var account = await Register(client, "GrantPlayer");
        using var verify = await client.PostAsJsonAsync("/api/v1/accounts/recovery/verify",
            new VerifyRecoveryRequest(account.RecoveryCodes[0]));
        verify.EnsureSuccessStatusCode();
        using var start = await client.PostAsJsonAsync("/api/v1/accounts/recovery/start",
            new BeginRecoveryRequest("GrantPlayer", account.RecoveryCodes[1]));
        start.EnsureSuccessStatusCode();
        var grant = (await start.Content.ReadFromJsonAsync<BeginRecoveryResponse>())!;
        using var first = await client.PostAsJsonAsync("/api/v1/accounts/recover",
            new RecoverAccountRequest(grant.RecoveryToken, "A-new-long-password-2026"));
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        using var replay = await client.PostAsJsonAsync("/api/v1/accounts/recover",
            new RecoverAccountRequest(grant.RecoveryToken, Password));
        Assert.Equal(HttpStatusCode.NoContent, replay.StatusCode);
        using var login = await Login(client, "GrantPlayer", "A-new-long-password-2026");
        login.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task ExpiredResetGrantDoesNotConsumeTheSavedRecoveryCode()
    {
        using var root = new WordGameApiFactory();
        var clock = new ControlledGameplayClock();
        using var factory = root.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var client = Client(factory);
        await Guest(client);
        var account = await Register(client, "PatientPlayer");
        using var verify = await client.PostAsJsonAsync("/api/v1/accounts/recovery/verify",
            new VerifyRecoveryRequest(account.RecoveryCodes[0]));
        verify.EnsureSuccessStatusCode();
        using var start = await client.PostAsJsonAsync("/api/v1/accounts/recovery/start",
            new BeginRecoveryRequest("PatientPlayer", account.RecoveryCodes[1]));
        start.EnsureSuccessStatusCode();
        var grant = (await start.Content.ReadFromJsonAsync<BeginRecoveryResponse>())!;
        clock.Advance(TimeSpan.FromMinutes(11));
        using var expired = await client.PostAsJsonAsync("/api/v1/accounts/recover",
            new RecoverAccountRequest(grant.RecoveryToken, "A-new-long-password-2026"));
        Assert.Equal(HttpStatusCode.NoContent, expired.StatusCode);
        using var unchanged = await Login(client, "PatientPlayer", Password);
        unchanged.EnsureSuccessStatusCode();
        using var retry = await Recover(client, "PatientPlayer", account.RecoveryCodes[1], "A-new-long-password-2026");
        Assert.Equal(HttpStatusCode.NoContent, retry.StatusCode);
        using var recovered = await Login(client, "PatientPlayer", "A-new-long-password-2026");
        recovered.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task AccountAttemptsAreLimitedPerUsername()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        for (var index = 0; index < 10; index++)
        {
            using var attempt = await Login(client, "MissingPlayer", Password);
            Assert.Equal(HttpStatusCode.Unauthorized, attempt.StatusCode);
        }
        using var limited = await Login(client, "MissingPlayer", Password);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        using var separate = await Login(client, "AnotherPlayer", Password);
        Assert.Equal(HttpStatusCode.Unauthorized, separate.StatusCode);

        for (var index = 0; index < 5; index++)
        {
            using var attempt = await client.PostAsJsonAsync("/api/v1/accounts/recovery/start",
                new BeginRecoveryRequest("MissingPlayer", "invalid"));
            Assert.Equal(HttpStatusCode.OK, attempt.StatusCode);
        }
        using var recoveryLimited = await client.PostAsJsonAsync("/api/v1/accounts/recovery/start",
            new BeginRecoveryRequest("MissingPlayer", "invalid"));
        Assert.Equal(HttpStatusCode.TooManyRequests, recoveryLimited.StatusCode);
    }

    [Fact]
    public async Task SwitchingAwayFromGuestHistoryRequiresExplicitConfirmation()
    {
        using var factory = new WordGameApiFactory();
        using var accountClient = Client(factory);
        using var guestClient = Client(factory);
        var accountId = await Guest(accountClient);
        await Register(accountClient, "ExistingPlayer");
        // Both players have matches (Case D), so the guest history cannot be linked and needs confirmation.
        await factory.Services.GetRequiredService<IOnlineStatisticsStore>().RecordAsync(
            Match(accountId, Guid.NewGuid(), "Account"));
        var guestId = await Guest(guestClient);
        await factory.Services.GetRequiredService<IOnlineStatisticsStore>().RecordAsync(
            Match(guestId, Guid.NewGuid(), "Guest"));

        using var denied = await Login(guestClient, "ExistingPlayer", Password);
        Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
        Assert.Equal(guestId, await Guest(guestClient));
        using var confirmed = await guestClient.PostAsJsonAsync("/api/v1/accounts/login",
            new LoginAccountRequest("ExistingPlayer", Password, true));
        confirmed.EnsureSuccessStatusCode();
        Assert.Equal(accountId, (await confirmed.Content.ReadFromJsonAsync<AuthStateResponse>())!.Player!.Id);
        Assert.Single((await guestClient.GetFromJsonAsync<OnlineHistoryResponse>("/api/v1/players/me/history", Json))!.Items);
        Assert.Single(await factory.Services.GetRequiredService<IOnlineStatisticsStore>().GetHistoryAsync(guestId));
    }

    [Fact]
    public async Task DeletingAccountAnonymizesOpponentHistoryAndInvalidatesSessions()
    {
        using var factory = new WordGameApiFactory();
        using var alice = Client(factory);
        using var bob = Client(factory);
        var aliceId = await Guest(alice);
        var bobId = await Guest(bob);
        await Register(alice, "DeletePlayer");
        await factory.Services.GetRequiredService<IOnlineStatisticsStore>().RecordAsync(
            Match(aliceId, bobId, "Alice"));
        await factory.Services.GetRequiredService<IPartyHistoryStore>().RecordAsync(Match(aliceId, bobId, "Alice"));
        Assert.Single((await Export(alice)).PartyMatches);

        using var deleted = await alice.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/v1/accounts/me")
        { Content = JsonContent.Create(new DeleteAccountRequest(Password, "DELETE")) });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await alice.GetAsync("/api/v1/accounts/me")).StatusCode);
        var opponentHistory = await bob.GetFromJsonAsync<OnlineHistoryResponse>("/api/v1/players/me/history", Json);
        var match = Assert.Single(opponentHistory!.Items);
        Assert.Contains(match.Players, player => player.DisplayName == "Deleted player" && player.PlayerId == Guid.Empty);
        Assert.DoesNotContain(match.Players, player => player.PlayerId == aliceId || player.DisplayName == "Alice");
        Assert.Empty(await factory.Services.GetRequiredService<IOnlineStatisticsStore>().GetHistoryAsync(aliceId));
        var party = Assert.Single((await bob.GetFromJsonAsync<PlayerMatchesResponse>("/api/v1/players/me/matches?mode=party", Json))!.Items);
        Assert.Equal("Deleted player", Assert.Single(party.Opponents).DisplayName);
        Assert.Empty(await factory.Services.GetRequiredService<IPartyHistoryStore>().GetHistoryAsync(aliceId));
    }

    [Fact]
    public async Task MatchHistoryIsPagedAndTheExportContainsAllMatches()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        var playerId = await Guest(client);
        var store = factory.Services.GetRequiredService<IOnlineStatisticsStore>();
        for (var index = 0; index < 21; index++)
        {
            await store.RecordAsync(Match(playerId, Guid.NewGuid(), "Pager", DateTimeOffset.UtcNow.AddMinutes(index)));
        }
        await Register(client, "PagingPlayer");

        var first = await client.GetFromJsonAsync<OnlineHistoryResponse>("/api/v1/players/me/history?offset=0&limit=20", Json);
        Assert.Equal(20, first!.Items.Count);
        Assert.Equal(20, first.NextOffset);
        var last = await client.GetFromJsonAsync<OnlineHistoryResponse>("/api/v1/players/me/history?offset=20&limit=20", Json);
        Assert.Single(last!.Items);
        Assert.Null(last.NextOffset);
        var export = await Export(client);
        Assert.Equal(21, export.OnlineMatches.Count);
        Assert.Equal(21, export.OnlineStatistics.MatchesPlayed);
        // PRV-05: own data only. Opponents appear by display name, never by id, and no secrets are included.
        Assert.All(export.OnlineMatches, match => Assert.Equal("Opponent", Assert.Single(match.Opponents).DisplayName));
        Assert.Equal(1, export.SchemaVersion);
        Assert.Single(export.Sessions, session => session.Current);
        var raw = await (await client.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest())).Content.ReadAsStringAsync();
        foreach (var secret in new[] { "PasswordHash", "passwordHash", "RecoveryCodes\"", "recoveryCodes\"", "secretHash", "credential", Password })
        { Assert.DoesNotContain(secret, raw, StringComparison.Ordinal); }
    }

    [Fact]
    public async Task AccountsCanReadAndChangeOnlyTheirOwnPrivateData()
    {
        using var factory = new WordGameApiFactory();
        using var alice = Client(factory);
        using var bob = Client(factory);
        var aliceId = await Guest(alice);
        var bobId = await Guest(bob);
        await factory.Services.GetRequiredService<IOnlineStatisticsStore>().RecordAsync(
            Match(aliceId, Guid.NewGuid(), "Alice"));
        await Register(alice, "AlicePrivate");
        await Register(bob, "BobPrivate");

        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/v1/accounts/{aliceId}")).StatusCode);
        var bobExport = await Export(bob);
        Assert.Equal(bobId, bobExport.Account.PlayerId);
        Assert.Empty(bobExport.OnlineMatches);
        Assert.Equal(0, bobExport.OnlineStatistics.MatchesPlayed);
        Assert.DoesNotContain(aliceId.ToString(), JsonSerializer.Serialize(bobExport), StringComparison.OrdinalIgnoreCase);

        using var rename = await bob.SendAsync(new HttpRequestMessage(HttpMethod.Patch, "/api/v1/accounts/me")
        { Content = JsonContent.Create(new { username = "BobUpdated", currentPassword = Password, playerId = aliceId }) });
        Assert.Equal(HttpStatusCode.BadRequest, rename.StatusCode);
        using var ownRename = await bob.SendAsync(new HttpRequestMessage(HttpMethod.Patch, "/api/v1/accounts/me")
        { Content = JsonContent.Create(new UpdateAccountRequest("BobUpdated", Password)) });
        ownRename.EnsureSuccessStatusCode();
        Assert.Equal("BobUpdated", (await bob.GetFromJsonAsync<AccountResponse>("/api/v1/accounts/me"))!.Username);
        Assert.Equal("AlicePrivate", (await alice.GetFromJsonAsync<AccountResponse>("/api/v1/accounts/me"))!.Username);
        Assert.Single((await alice.GetFromJsonAsync<OnlineHistoryResponse>("/api/v1/players/me/history", Json))!.Items);
    }

    [Fact]
    public async Task ConcurrentAndRepeatedDeletionReachOneConsistentState()
    {
        // PRV-01/02/04
        using var factory = new WordGameApiFactory();
        using var alice = Client(factory);
        using var bob = Client(factory);
        var aliceId = await Guest(alice);
        await Guest(bob);
        await Register(alice, "TwiceDeleted");
        await Register(bob, "Bystander");
        // The route has no account id: another player's delete only ever removes their own account.
        using var bystander = await bob.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/v1/accounts/me")
        { Content = JsonContent.Create(new DeleteAccountRequest(Password, "DELETE")) });
        Assert.Equal(HttpStatusCode.NoContent, bystander.StatusCode);
        Assert.NotNull(await factory.Services.GetRequiredService<IPlayerAccountStore>().GetByPlayerIdAsync(aliceId));

        var attempts = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => alice.SendAsync(
            new HttpRequestMessage(HttpMethod.Delete, "/api/v1/accounts/me")
            { Content = JsonContent.Create(new DeleteAccountRequest(Password, "DELETE")) })));
        Assert.Single(attempts, response => response.StatusCode == HttpStatusCode.NoContent);
        // A losing request is refused either by the Account policy while the account is pending deletion (403)
        // or after its session was revoked (401); which one depends on timing, and both are safe.
        Assert.All(attempts.Where(response => response.StatusCode != HttpStatusCode.NoContent),
            response => Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden }));
        foreach (var response in attempts) { response.Dispose(); }
        Assert.Null(await factory.Services.GetRequiredService<IPlayerAccountStore>().GetByPlayerIdAsync(aliceId));
        using var login = Client(factory);
        await Guest(login);
        using var denied = await login.PostAsJsonAsync("/api/v1/accounts/login", new LoginAccountRequest("TwiceDeleted", Password, false));
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
    }

    private static async Task<AccountExportResponse> Export(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AccountExportResponse>(Json))!;
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

    private static async Task<Guid> Guest(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId;
    }

    private static async Task<RegisteredAccountResponse> Register(HttpClient client, string username)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/accounts/register",
            new RegisterAccountRequest(username, username[..Math.Min(username.Length, 16)] + "_dn", Password, true));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RegisteredAccountResponse>())!;
    }

    private static Task<HttpResponseMessage> Login(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync("/api/v1/accounts/login", new LoginAccountRequest(username, password));

    private static async Task<HttpResponseMessage> Recover(HttpClient client, string username, string code, string password)
    {
        using var start = await client.PostAsJsonAsync("/api/v1/accounts/recovery/start", new BeginRecoveryRequest(username, code));
        start.EnsureSuccessStatusCode();
        var grant = (await start.Content.ReadFromJsonAsync<BeginRecoveryResponse>())!;
        return await client.PostAsJsonAsync("/api/v1/accounts/recover", new RecoverAccountRequest(grant.RecoveryToken, password));
    }

    private static OnlineMatchHistory Match(Guid playerId, Guid opponentId, string name, DateTimeOffset? completedAt = null) =>
        new(Guid.NewGuid(), completedAt ?? DateTimeOffset.UtcNow, MatchEndReason.Completed,
        [new OnlinePlayerResult(playerId, name, 10, true, false, 1, 0),
         new OnlinePlayerResult(opponentId, "Opponent", 0, false, false, 0, 1)]);
}
