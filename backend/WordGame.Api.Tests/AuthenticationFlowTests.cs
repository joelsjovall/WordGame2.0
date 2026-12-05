using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using WordGame.Api.Authentication;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Tests.Fixtures;
using WordGame.Application.Accounts;

namespace WordGame.Api.Tests;

// F071: registration, login, logout, re-authentication and the auth state (authentication.md §2–§4, §11).
public sealed class AuthenticationFlowTests
{
    private const string Password = "violet otters orbit the quiet moon 2026";
    private const string BreachedPassword = "breached password example";

    [Fact]
    public async Task AuthStateFollowsAnonymousGuestAndAccountAndNeverExposesTheUsername()
    {
        using var factory = new WordGameApiFactory();
        using var client = factory.CreateClient();
        Assert.Equal("anonymous", (await State(client)).State);
        var guestId = await Guest(client);
        var guest = await State(client);
        Assert.Equal(("guest", guestId), (guest.State, guest.Player!.Id));

        using var register = await Register(client, "SecretLogin", "Public Name");
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        using var me = await client.GetAsync("/api/v1/auth/me");
        var body = await me.Content.ReadAsStringAsync();
        var state = (await me.Content.ReadFromJsonAsync<AuthStateResponse>())!;
        Assert.Equal(("authenticated", guestId, "Public Name"), (state.State, state.Player!.Id, state.Player.DisplayName));
        Assert.DoesNotContain("SecretLogin", body, StringComparison.OrdinalIgnoreCase);
        Assert.True(me.Headers.CacheControl!.NoStore);
    }

    [Theory]
    [InlineData("ValidUser", "Good Name", "fourteen chars")] // REG: 15-character minimum
    [InlineData("ValidUser", "Good Name", "an overly long password that exceeds the limit by a single character............................................................x")]
    [InlineData("ValidUser", "Good Name", "good name")] // equals the display name after trimming and case
    [InlineData("ValidUser", "Guest_4821", Password)] // reserved display name
    [InlineData("ValidUser", "<b>x</b>", Password)] // XSS-01: markup is not a valid display name
    [InlineData("ValidUser", " .Dots", Password)]
    [InlineData("bad user!", "Good Name", Password)]
    [InlineData("ValidUser", "Good Name", BreachedPassword)]
    public async Task InvalidRegistrationIsRejectedAndLeavesTheGuestUntouched(string username, string displayName, string password)
    {
        using var root = new WordGameApiFactory();
        using var factory = WithBreachList(root);
        using var client = factory.CreateClient();
        var guestId = await Guest(client);
        using var response = await Register(client, username, displayName, password);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var state = await State(client);
        Assert.Equal(("guest", guestId), (state.State, state.Player!.Id));
    }

    [Fact]
    public async Task RegistrationIgnoresIdentityInTheBodyAndReportsOnlyPublicDisplayNameConflicts()
    {
        using var factory = new WordGameApiFactory();
        using var first = factory.CreateClient();
        await Guest(first);
        (await Register(first, "FirstLogin", "Shared Name")).EnsureSuccessStatusCode();

        // AUZ-03: identity fields in the body are rejected; the guest comes from the session only.
        using var second = factory.CreateClient();
        var guestId = await Guest(second);
        using var injected = await second.PostAsJsonAsync("/api/v1/accounts/register", new
        {
            username = "SecondLogin",
            displayName = "Second Name",
            password = Password,
            confirmLinkGuestHistory = true,
            playerId = Guid.NewGuid()
        });
        Assert.Equal(HttpStatusCode.BadRequest, injected.StatusCode);
        using var taken = await Register(second, "SecondLogin", "shared name");
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Contains("display name", (await taken.Content.ReadFromJsonAsync<ApiProblemDetails>())!.Title, StringComparison.Ordinal);
        using var usernameTaken = await Register(second, "firstlogin", "Other Name");
        Assert.Equal(HttpStatusCode.Conflict, usernameTaken.StatusCode);
        Assert.Equal(guestId, (await State(second)).Player!.Id);
        using var ok = await Register(second, "SecondLogin", "Second Name");
        Assert.Equal(guestId, (await ok.Content.ReadFromJsonAsync<RegisteredAccountResponse>())!.PlayerId);
    }

    [Fact]
    public async Task LongPassphrasesAreAcceptedAndConcurrentDisplayNamesProduceOneAccount()
    {
        using var factory = new WordGameApiFactory();
        var clients = Enumerable.Range(0, 4).Select(_ => factory.CreateClient()).ToArray();
        foreach (var client in clients) { await Guest(client); }
        var passphrase = new string('p', 64) + " still fine";
        var responses = await Task.WhenAll(clients.Select((client, index) =>
            Register(client, "RaceLogin" + index, "Race Name", passphrase)));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.All(responses.Where(response => response.StatusCode != HttpStatusCode.Created),
            response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
        foreach (var response in responses) { response.Dispose(); }
        foreach (var client in clients) { client.Dispose(); }
    }

    [Fact]
    public async Task AStoreFailureDuringRegistrationLeavesTheGuestSessionWorking()
    {
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            var inner = services.Single(service => service.ServiceType == typeof(IPlayerAccountStore));
            services.Remove(inner);
            services.AddSingleton<IPlayerAccountStore>(provider =>
                new FailingCreateStore((IPlayerAccountStore)inner.ImplementationFactory!(provider)));
        }));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        { BaseAddress = new Uri("https://localhost") });
        var guestId = await Guest(client);
        using var response = await Register(client, "FailingLogin", "Failing Name");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var state = await State(client);
        Assert.Equal(("guest", guestId), (state.State, state.Player!.Id));
    }

    [Fact]
    public async Task LoginFailuresAreGenericAndFiveFailuresLockTheAccountTemporarily()
    {
        var clock = new ControlledGameplayClock();
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var owner = factory.CreateClient();
        await Guest(owner);
        (await Register(owner, "LockedLogin", "Locked Name")).EnsureSuccessStatusCode();

        using var attacker = factory.CreateClient();
        using var unknown = await Login(attacker, "NoSuchLogin", Password);
        var unknownBody = await unknown.Content.ReadFromJsonAsync<ApiProblemDetails>();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await Login(attacker, "LockedLogin", "wrong password attempt");
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
            Assert.Equal(unknownBody!.Title, (await wrong.Content.ReadFromJsonAsync<ApiProblemDetails>())!.Title);
        }
        // Locked: even the correct password returns the same generic 401.
        using var locked = await Login(attacker, "LockedLogin", Password);
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Equal(unknownBody!.Title, (await locked.Content.ReadFromJsonAsync<ApiProblemDetails>())!.Title);
        Assert.Equal("anonymous", (await State(attacker)).State);

        clock.Advance(TimeSpan.FromMinutes(16));
        using var unlocked = await Login(attacker, "LockedLogin", Password);
        Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);
        Assert.Equal("authenticated", (await unlocked.Content.ReadFromJsonAsync<AuthStateResponse>())!.State);
    }

    [Fact]
    public async Task LoginRotatesTheSessionAndRememberMeIssuesAPersistentCookie()
    {
        using var factory = new WordGameApiFactory();
        using var owner = factory.CreateClient();
        await Guest(owner);
        (await Register(owner, "RememberLogin", "Remember Name")).EnsureSuccessStatusCode();

        using var browser = factory.CreateClient();
        using var session = await Login(browser, "RememberLogin", Password);
        Assert.DoesNotContain("expires=", Cookie(session), StringComparison.OrdinalIgnoreCase);
        using var remembered = await Login(factory.CreateClient(), "RememberLogin", Password, rememberMe: true);
        Assert.Contains("expires=", Cookie(remembered), StringComparison.OrdinalIgnoreCase);

        // SES-01: logging in again on the same device replaces the session; the old cookie stops working.
        using var copied = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        copied.DefaultRequestHeaders.Add("Cookie", Cookie(session).Split(';')[0]);
        Assert.Equal("authenticated", (await State(copied)).State);
        using var again = await Login(browser, "RememberLogin", Password);
        again.EnsureSuccessStatusCode();
        Assert.Equal("anonymous", (await State(copied)).State);
    }

    [Fact]
    public async Task LogoutEndsOneDeviceAndLogoutAllNeedsRecentAuthOrThePassword()
    {
        var clock = new ControlledGameplayClock();
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var phone = factory.CreateClient();
        await Guest(phone);
        (await Register(phone, "DevicesLogin", "Devices Name")).EnsureSuccessStatusCode();
        using var laptop = factory.CreateClient();
        (await Login(laptop, "DevicesLogin", Password)).EnsureSuccessStatusCode();
        using var tablet = factory.CreateClient();
        (await Login(tablet, "DevicesLogin", Password)).EnsureSuccessStatusCode();

        var tabletCookie = Cookie(await Login(tablet, "DevicesLogin", Password)).Split(';')[0];
        using var logout = await tablet.PostAsJsonAsync("/api/v1/accounts/logout", new { });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal("anonymous", (await State(tablet)).State);
        // SES-05: replaying the logged-out cookie is rejected server-side.
        using var replay = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        replay.DefaultRequestHeaders.Add("Cookie", tabletCookie);
        Assert.Equal("anonymous", (await State(replay)).State);
        Assert.Equal("authenticated", (await State(laptop)).State);

        // SES-06: without recent authentication, logout-all needs the password; re-authentication refreshes auth_time.
        clock.Advance(TimeSpan.FromMinutes(11));
        using var stale = await laptop.PostAsJsonAsync("/api/v1/accounts/logout-all", new LogoutAllRequest());
        Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
        using var wrong = await laptop.PostAsJsonAsync("/api/v1/accounts/reauthenticate", new ReauthenticateRequest("not the password"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        using var step = await laptop.PostAsJsonAsync("/api/v1/accounts/reauthenticate", new ReauthenticateRequest(Password));
        Assert.Equal(HttpStatusCode.OK, step.StatusCode);
        using var all = await laptop.PostAsJsonAsync("/api/v1/accounts/logout-all", new LogoutAllRequest());
        Assert.Equal(HttpStatusCode.NoContent, all.StatusCode);
        Assert.Equal("anonymous", (await State(laptop)).State);
        Assert.Equal("anonymous", (await State(phone)).State);
    }

    [Fact]
    public async Task GuestsCannotReauthenticateOrLogOutEverywhere()
    {
        using var factory = new WordGameApiFactory();
        using var client = factory.CreateClient();
        await Guest(client);
        using var step = await client.PostAsJsonAsync("/api/v1/accounts/reauthenticate", new ReauthenticateRequest(Password));
        Assert.Equal(HttpStatusCode.Forbidden, step.StatusCode);
        using var all = await client.PostAsJsonAsync("/api/v1/accounts/logout-all", new LogoutAllRequest(Password));
        Assert.Equal(HttpStatusCode.Forbidden, all.StatusCode);
    }

    [Fact]
    public async Task AuthEndpointsRequireAntiforgeryTokens()
    {
        using var factory = new WordGameApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAntiforgeryStartupFilter.OptOutHeader, "1");
        foreach (var path in new[] { "/api/v1/accounts/register", "/api/v1/accounts/login", "/api/v1/accounts/reauthenticate",
            "/api/v1/accounts/logout", "/api/v1/accounts/logout-all" })
        {
            using var response = await client.PostAsJsonAsync(path, new { username = "x", password = Password });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task RegistrationIsRateLimitedPerClient()
    {
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["RateLimits:auth-register:PermitLimit"] = "1" })));
        using var client = factory.CreateClient();
        await Guest(client);
        using var first = await Register(client, "x", "Rate Name");
        Assert.Equal(HttpStatusCode.BadRequest, first.StatusCode);
        using var limited = await Register(client, "RateLogin", "Rate Name");
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [Fact]
    public async Task SecurityEventsAreLoggedWithoutPasswordsOrUsernames()
    {
        var log = new CapturingLog();
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(log)));
        using var client = factory.CreateClient();
        await Guest(client);
        (await Register(client, "EventLogin", "Event Name")).EnsureSuccessStatusCode();
        (await Login(factory.CreateClient(), "EventLogin", "wrong password attempt")).Dispose();
        (await Login(factory.CreateClient(), "UnknownEventLogin", Password)).Dispose();
        (await Login(factory.CreateClient(), "EventLogin", Password)).EnsureSuccessStatusCode();

        var events = log.Events.ToArray();
        foreach (var name in new[] { "AccountRegistered", "LoginFailed", "LoginSucceeded" })
        { Assert.Contains(events, entry => entry.Name == name); }
        Assert.DoesNotContain(log.Events, entry => entry.Message.Contains(Password, StringComparison.Ordinal) ||
            entry.Message.Contains("wrong password", StringComparison.Ordinal) ||
            entry.Message.Contains("EventLogin", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task PwnedPasswordsCheckSendsOnlyTheHashPrefixAndFailsOpen()
    {
        // SHA-1("password") = 5BAA61E4C9B93F3F0682250B6CF8331B7EE68FD8
        var handler = new RangeHandler("1E4C9B93F3F0682250B6CF8331B7EE68FD8:42\r\n0000000000000000000000000000000000A:0");
        var check = new PwnedPasswordsCheck(new HttpClient(handler) { BaseAddress = PwnedPasswordsCheck.BaseAddress },
            NullLogger<PwnedPasswordsCheck>.Instance);
        Assert.True(await check.IsBreachedAsync("password", CancellationToken.None));
        Assert.Equal("/range/5BAA6", handler.Path);
        Assert.False(await check.IsBreachedAsync("a password that is not in the list", CancellationToken.None));

        var failing = new PwnedPasswordsCheck(new HttpClient(new RangeHandler(null)) { BaseAddress = PwnedPasswordsCheck.BaseAddress },
            NullLogger<PwnedPasswordsCheck>.Instance);
        Assert.False(await failing.IsBreachedAsync("password", CancellationToken.None));
    }

    private static WebApplicationFactory<Program> WithBreachList(WordGameApiFactory root) =>
        root.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<IBreachedPasswordCheck>(new ListedBreaches(BreachedPassword))));

    private static async Task<Guid> Guest(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId;
    }

    private static Task<HttpResponseMessage> Register(HttpClient client, string username, string displayName, string password = Password) =>
        client.PostAsJsonAsync("/api/v1/accounts/register", new RegisterAccountRequest(username, displayName, password, true));

    private static Task<HttpResponseMessage> Login(HttpClient client, string username, string password, bool rememberMe = false) =>
        client.PostAsJsonAsync("/api/v1/accounts/login", new LoginAccountRequest(username, password, true, rememberMe));

    private static async Task<AuthStateResponse> State(HttpClient client) =>
        (await client.GetFromJsonAsync<AuthStateResponse>("/api/v1/auth/me"))!;

    private static string Cookie(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("__Host-wg.auth=", StringComparison.Ordinal));

    private sealed class FailingCreateStore(IPlayerAccountStore inner) : IPlayerAccountStore
    {
        public Task<PlayerAccount?> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default) => inner.GetByPlayerIdAsync(playerId, cancellationToken);
        public Task<PlayerAccount?> GetByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken = default) => inner.GetByUsernameAsync(normalizedUsername, cancellationToken);
        public Task<IReadOnlyList<PlayerAccount>> GetPendingDeletionAsync(CancellationToken cancellationToken = default) => inner.GetPendingDeletionAsync(cancellationToken);
        public Task<bool> DisplayNameTakenAsync(string normalizedDisplayName, CancellationToken cancellationToken = default) => inner.DisplayNameTakenAsync(normalizedDisplayName, cancellationToken);
        public Task<PlayerAccount?> GetByDisplayNameAsync(string normalizedDisplayName, CancellationToken cancellationToken = default) => inner.GetByDisplayNameAsync(normalizedDisplayName, cancellationToken);
        public Task<bool> TryCreateAsync(PlayerAccount account, CancellationToken cancellationToken = default) => throw new InvalidOperationException("Simulated database failure.");
        public Task<bool> TryReplaceAsync(PlayerAccount account, long expectedVersion, CancellationToken cancellationToken = default) => inner.TryReplaceAsync(account, expectedVersion, cancellationToken);
        public Task<bool> TryMovePlayerAsync(PlayerAccount account, Guid previousPlayerId, long expectedVersion, CancellationToken cancellationToken = default) => inner.TryMovePlayerAsync(account, previousPlayerId, expectedVersion, cancellationToken);
        public Task<bool> TryDeleteAsync(Guid accountId, long expectedVersion, CancellationToken cancellationToken = default) => inner.TryDeleteAsync(accountId, expectedVersion, cancellationToken);
    }

    private sealed class ListedBreaches(string breached) : IBreachedPasswordCheck
    {
        public Task<bool> IsBreachedAsync(string password, CancellationToken cancellationToken) => Task.FromResult(password == breached);
    }

    private sealed class RangeHandler(string? body) : HttpMessageHandler
    {
        internal string? Path { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Path = request.RequestUri!.AbsolutePath;
            if (body is null) { throw new HttpRequestException("offline"); }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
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
