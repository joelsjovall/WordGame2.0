using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WordGame.Api.Authentication;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Tests.Fixtures;
using WordGame.Application.Accounts;
using WordGame.Application.Sessions;
using WordGame.Application.Statistics;
using WordGame.Domain;

namespace WordGame.Api.Tests;

// F072: guest → account linking, player-identity.md §4 (Cases A–E) and testing.md LNK-01 to LNK-08.
public sealed class GuestLinkingTests
{
    private const string Password = "violet otters orbit the quiet moon 2026";
    [Fact]
    public async Task CaseBLoginFromAGuestWithoutMatchesIsSilent()
    {
        using var factory = new WordGameApiFactory();
        var (accountPlayer, _) = await Account(factory, "SilentLogin");
        using var guest = Client(factory);
        await Guest(guest);
        using var login = await Login(guest, "SilentLogin");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var state = (await login.Content.ReadFromJsonAsync<AuthStateResponse>())!;
        Assert.Null(state.Link);
        Assert.Equal(accountPlayer, state.Player!.Id);
    }

    [Fact]
    public async Task CaseCKeepsTheGuestPlayerHistoryAndRevokesEveryOldCredential()
    {
        using var factory = new WordGameApiFactory();
        var (previousPlayer, otherDevice) = await Account(factory, "LinkLogin", "Link Name");
        using var guest = Client(factory);
        var (guestPlayer, guestCookie) = await GuestWithCookie(guest);
        await Statistics(factory).RecordAsync(Match(guestPlayer));
        var historyBefore = await History(guest);
        var statisticsBefore = await guest.GetStringAsync("/api/v1/players/me/statistics");
        var progressionBefore = (await guest.GetFromJsonAsync<PlayerProfileResponse>("/api/v1/players/me"))!.Progression;
        using var guestCopy = Copy(factory, guestCookie);
        var accountAvatar = new PlayerAvatar("#C68642", "#3EE6C1", "#FFD23F", "long", "cap");
        (await otherDevice.PutAsJsonAsync("/api/v1/players/me/avatar", accountAvatar)).EnsureSuccessStatusCode();

        using var login = await Login(guest, "LinkLogin");
        var offer = (await login.Content.ReadFromJsonAsync<AuthStateResponse>())!;
        Assert.Equal(("offer", previousPlayer), (offer.Link!.Outcome, offer.Player!.Id));

        using var linked = await Link(guest, offer.Link.IntentId!);
        Assert.Equal(HttpStatusCode.OK, linked.StatusCode);
        var state = (await linked.Content.ReadFromJsonAsync<AuthStateResponse>())!;
        // LNK-01/LNK-02: the guest PlayerId is kept and history and statistics are identical (nothing copied or recounted).
        Assert.Equal(("authenticated", guestPlayer, "Link Name"), (state.State, state.Player!.Id, state.Player.DisplayName));
        // Like the display name, the account's chosen avatar moves with the account to the linked player.
        Assert.Equal(accountAvatar, state.Player.Avatar);
        Assert.Equal(historyBefore, await History(guest));
        Assert.Equal(statisticsBefore, await guest.GetStringAsync("/api/v1/players/me/statistics"));
        // F065: XP belongs to the kept PlayerId, so linking neither loses nor recounts it.
        Assert.Equal(progressionBefore, (await guest.GetFromJsonAsync<PlayerProfileResponse>("/api/v1/players/me"))!.Progression);
        Assert.Equal(progressionBefore.Level, state.Player.Level);
        Assert.Single(await Statistics(factory).GetHistoryAsync(guestPlayer));
        var accounts = factory.Services.GetRequiredService<IPlayerAccountStore>();
        Assert.Equal(guestPlayer, (await accounts.GetByUsernameAsync("LINKLOGIN"))!.PlayerId);
        Assert.Null(await accounts.GetByPlayerIdAsync(previousPlayer));

        // LNK-07/SES-08: copies of the guest credential and sessions of the previous player no longer authenticate.
        Assert.Equal("anonymous", (await State(guestCopy)).State);
        Assert.Equal("anonymous", (await State(otherDevice)).State);
        // Idempotent: repeating the confirmed link returns the same result without changes.
        using var again = await Link(guest, offer.Link.IntentId!);
        Assert.Equal(guestPlayer, (await again.Content.ReadFromJsonAsync<AuthStateResponse>())!.Player!.Id);
        // The same login offers nothing more once linked.
        using var relogin = await Login(Client(factory), "LinkLogin");
        Assert.Null((await relogin.Content.ReadFromJsonAsync<AuthStateResponse>())!.Link);
    }

    [Fact]
    public async Task CaseDNeverMergesAndExplainsWhyAfterConfirmation()
    {
        using var factory = new WordGameApiFactory();
        var (accountPlayer, _) = await Account(factory, "BusyLogin");
        await Statistics(factory).RecordAsync(Match(accountPlayer));
        using var guest = Client(factory);
        var guestPlayer = await Guest(guest);
        await Statistics(factory).RecordAsync(Match(guestPlayer));

        using var denied = await Login(guest, "BusyLogin", confirmDiscard: false);
        Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
        using var login = await Login(guest, "BusyLogin");
        var state = (await login.Content.ReadFromJsonAsync<AuthStateResponse>())!;
        Assert.Equal(("kept-separate", null, accountPlayer), (state.Link!.Outcome, state.Link.IntentId, state.Player!.Id));
        Assert.Single(await Statistics(factory).GetHistoryAsync(guestPlayer));
        Assert.Single(await Statistics(factory).GetHistoryAsync(accountPlayer));
    }

    [Fact]
    public async Task LinkRequestsNeedTheServerIssuedIntentOfTheSameAccountAndRecentAuth()
    {
        var clock = new ControlledGameplayClock();
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        await Account(factory, "OwnerLogin");
        await Account(factory, "IntruderLogin");
        using var guest = Client(factory);
        var guestPlayer = await Guest(guest);
        await Statistics(factory).RecordAsync(Match(guestPlayer));

        // LNK-03: a guest session (not an account), arbitrary ids and body PlayerIds are never proof.
        using var asGuest = await Link(guest, "00000000000000000000000000000000");
        Assert.Equal(HttpStatusCode.Forbidden, asGuest.StatusCode);
        var offer = (await (await Login(guest, "OwnerLogin")).Content.ReadFromJsonAsync<AuthStateResponse>())!.Link!.IntentId!;
        using var injected = await guest.PostAsJsonAsync("/api/v1/accounts/link-guest", new { intentId = offer, confirm = true, playerId = guestPlayer });
        Assert.Equal(HttpStatusCode.BadRequest, injected.StatusCode);
        // LNK-04: another account cannot claim this guest with the intent.
        using var intruder = Client(factory);
        await Login(intruder, "IntruderLogin");
        using var stolen = await Link(intruder, offer);
        Assert.Equal(HttpStatusCode.NotFound, stolen.StatusCode);
        using var unknown = await Link(guest, Convert.ToHexString(Guid.NewGuid().ToByteArray()));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using var unconfirmed = await guest.PostAsJsonAsync("/api/v1/accounts/link-guest", new LinkGuestRequest(offer, false));
        Assert.Equal(HttpStatusCode.BadRequest, unconfirmed.StatusCode);

        // RecentAuth: the offer cannot be confirmed once the sign-in is older than 10 minutes.
        clock.Advance(TimeSpan.FromMinutes(11));
        using var stale = await Link(guest, offer);
        Assert.Equal(HttpStatusCode.Forbidden, stale.StatusCode);
        Assert.NotEqual(guestPlayer, (await State(guest)).Player!.Id);
        Assert.Single(await Statistics(factory).GetHistoryAsync(guestPlayer));
    }

    [Fact]
    public async Task CaseEAPlayerThatBelongsToAnotherAccountIsNeverLinkedAndRejectionsAreLogged()
    {
        var log = new CapturingLog();
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(log)));
        var (_, owner) = await Account(factory, "FirstOwner");
        await Account(factory, "SecondOwner");
        var accounts = factory.Services.GetRequiredService<IPlayerAccountStore>();
        var first = (await accounts.GetByUsernameAsync("FIRSTOWNER"))!;
        var second = (await accounts.GetByUsernameAsync("SECONDOWNER"))!;
        await Statistics(factory).RecordAsync(Match(second.PlayerId));

        // LNK-05: the case is decided from fresh reads, so a player owned by another account is Case E and never moves.
        var links = factory.Services.GetRequiredService<PlayerLinkService>();
        Assert.Equal(GuestLinkCase.E, await links.ClassifyAsync(second.PlayerId, first, CancellationToken.None));
        var session = new GuestSession(Guid.NewGuid(), first.PlayerId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1),
            CancellationToken.None, PlayerSessionKind.Account);
        var result = await links.LinkAsync(links.Offer(first, second.PlayerId, session.Id), first, session, CancellationToken.None);
        Assert.Equal((409, null), (result.Status, result.Account));
        Assert.Equal(second.PlayerId, (await accounts.GetByUsernameAsync("SECONDOWNER"))!.PlayerId);
        Assert.Equal(first.PlayerId, (await accounts.GetByUsernameAsync("FIRSTOWNER"))!.PlayerId);

        using var rejected = await Link(owner, "00000000000000000000000000000000");
        Assert.Equal(HttpStatusCode.NotFound, rejected.StatusCode);
        Assert.Contains(log.Events, entry => entry.Name == "GuestLinkRejected");
        Assert.Contains(log.Events, entry => entry.Name == "GuestLinked" && entry.Message.Contains("case A", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ConcurrentConfirmationsLinkExactlyOnce()
    {
        using var factory = new WordGameApiFactory();
        await Account(factory, "RaceOwner");
        using var guest = Client(factory);
        var guestPlayer = await Guest(guest);
        await Statistics(factory).RecordAsync(Match(guestPlayer));
        using var login = await Login(guest, "RaceOwner");
        var offer = (await login.Content.ReadFromJsonAsync<AuthStateResponse>())!.Link!.IntentId!;
        var cookie = Cookie(login);

        // LNK-06: parallel duplicates from the same session link exactly once. Duplicates still in flight receive the
        // committed result; ones that arrive after the session rotated are unauthenticated (401), and one that arrives
        // between the account move and the revocation of the previous player's sessions is forbidden (403), because
        // that session no longer owns an account. None links twice.
        var copies = Enumerable.Range(0, 4).Select(_ => Copy(factory, cookie)).ToArray();
        var responses = await Task.WhenAll(copies.Select(copy => Link(copy, offer)));
        Assert.All(responses, response => Assert.Contains(response.StatusCode,
            new[] { HttpStatusCode.OK, HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden }));
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var response in responses.Where(response => response.StatusCode == HttpStatusCode.OK))
        { Assert.Equal(guestPlayer, (await response.Content.ReadFromJsonAsync<AuthStateResponse>())!.Player!.Id); }
        var account = (await factory.Services.GetRequiredService<IPlayerAccountStore>().GetByUsernameAsync("RACEOWNER"))!;
        // Exactly one link: the move (version 1) and the write that marks its avatar and friend move done (R-09).
        Assert.Equal((guestPlayer, 2L, (Guid?)null), (account.PlayerId, account.Version, account.PendingMoveFrom));
        Assert.Single(await Statistics(factory).GetHistoryAsync(guestPlayer));
        foreach (var response in responses) { response.Dispose(); }
        foreach (var copy in copies) { copy.Dispose(); }
    }

    [Fact]
    public async Task AFailureWhileLinkingRollsBackAndKeepsBothPlayersIntact()
    {
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            var inner = services.Single(service => service.ServiceType == typeof(IPlayerAccountStore));
            services.Remove(inner);
            services.AddSingleton<IPlayerAccountStore>(provider =>
                new FailingMoveStore((IPlayerAccountStore)inner.ImplementationFactory!(provider)));
        }));
        var (previousPlayer, _) = await Account(factory, "RollbackLogin", "Rollback Name");
        using var guest = Client(factory);
        var guestPlayer = await Guest(guest);
        await Statistics(factory).RecordAsync(Match(guestPlayer));
        var offer = (await (await Login(guest, "RollbackLogin")).Content.ReadFromJsonAsync<AuthStateResponse>())!.Link!.IntentId!;

        using var link = await Link(guest, offer);
        Assert.Equal(HttpStatusCode.InternalServerError, link.StatusCode);
        var account = await factory.Services.GetRequiredService<IPlayerAccountStore>().GetByUsernameAsync("ROLLBACKLOGIN");
        Assert.Equal((previousPlayer, "Rollback Name"), (account!.PlayerId, account.DisplayName));
        Assert.Equal(("authenticated", previousPlayer), ((await State(guest)).State, (await State(guest)).Player!.Id));
        Assert.Single(await Statistics(factory).GetHistoryAsync(guestPlayer));
    }

    private static async Task<(Guid PlayerId, HttpClient Client)> Account(WebApplicationFactory<Program> factory, string username,
        string? displayName = null)
    {
        var client = Client(factory);
        var playerId = await Guest(client);
        using var register = await client.PostAsJsonAsync("/api/v1/accounts/register",
            new RegisterAccountRequest(username, displayName ?? username + " Name", Password, true));
        register.EnsureSuccessStatusCode();
        return (playerId, client);
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static HttpClient Copy(WebApplicationFactory<Program> factory, string cookie)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        return client;
    }

    private static string Cookie(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("__Host-wg.auth=", StringComparison.Ordinal)).Split(';')[0];

    private static async Task<(Guid PlayerId, string Cookie)> GuestWithCookie(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        response.EnsureSuccessStatusCode();
        return ((await response.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId, Cookie(response));
    }

    private static async Task<Guid> Guest(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId;
    }

    private static Task<HttpResponseMessage> Login(HttpClient client, string username, bool confirmDiscard = true) =>
        client.PostAsJsonAsync("/api/v1/accounts/login", new LoginAccountRequest(username, Password, confirmDiscard));

    private static Task<HttpResponseMessage> Link(HttpClient client, string intentId) =>
        client.PostAsJsonAsync("/api/v1/accounts/link-guest", new LinkGuestRequest(intentId, true));

    private static async Task<AuthStateResponse> State(HttpClient client) =>
        (await client.GetFromJsonAsync<AuthStateResponse>("/api/v1/auth/me"))!;

    private static Task<string> History(HttpClient client) => client.GetStringAsync("/api/v1/players/me/history");

    private static IOnlineStatisticsStore Statistics(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<IOnlineStatisticsStore>();

    private static OnlineMatchHistory Match(Guid playerId) =>
        new(Guid.NewGuid(), DateTimeOffset.UtcNow, MatchEndReason.Completed,
        [new OnlinePlayerResult(playerId, "Guest", 10, true, false, 1, 0),
         new OnlinePlayerResult(Guid.NewGuid(), "Opponent", 0, false, false, 0, 1)]);

    private sealed class FailingMoveStore(IPlayerAccountStore inner) : IPlayerAccountStore
    {
        public Task<PlayerAccount?> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) => inner.GetByPlayerIdAsync(playerId, cancellationToken);
        public Task<PlayerAccount?> GetByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken = default) => inner.GetByUsernameAsync(normalizedUsername, cancellationToken);
        public Task<IReadOnlyList<PlayerAccount>> GetPendingDeletionAsync(CancellationToken cancellationToken = default) => inner.GetPendingDeletionAsync(cancellationToken);
        public Task<bool> DisplayNameTakenAsync(string normalizedDisplayName, CancellationToken cancellationToken = default) => inner.DisplayNameTakenAsync(normalizedDisplayName, cancellationToken);
        public Task<PlayerAccount?> GetByDisplayNameAsync(string normalizedDisplayName, CancellationToken cancellationToken = default) => inner.GetByDisplayNameAsync(normalizedDisplayName, cancellationToken);
        public Task<bool> TryCreateAsync(PlayerAccount account, CancellationToken cancellationToken = default) => inner.TryCreateAsync(account, cancellationToken);
        public Task<bool> TryReplaceAsync(PlayerAccount account, long expectedVersion, CancellationToken cancellationToken = default) => inner.TryReplaceAsync(account, expectedVersion, cancellationToken);
        public Task<bool> TryMovePlayerAsync(PlayerAccount account, Guid previousPlayerId, long expectedVersion, CancellationToken cancellationToken = default) => throw new InvalidOperationException("Simulated database failure.");
        public Task<bool> TryDeleteAsync(Guid accountId, long expectedVersion, CancellationToken cancellationToken = default) => inner.TryDeleteAsync(accountId, expectedVersion, cancellationToken);
    }

    private sealed class CapturingLog : ILoggerProvider, ILogger
    {
        internal readonly ConcurrentBag<(string Name, string Message)> Events = [];
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Events.Add((eventId.Name ?? "", formatter(state, exception)));
        public void Dispose() { }
    }
}
