using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Tests.Fixtures;
using WordGame.Application.Games;
using WordGame.Application.Sessions;
using WordGame.Domain;

namespace WordGame.Api.Tests;

public sealed class GuestSessionTests
{
    private const string CredentialClaim = "wordgame.credential";

    [Fact]
    public async Task ProductionProxyAcceptsConfiguredHttpsOriginOnly()
    {
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Public:Origin"] = "https://wordgame.example" })));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("http://internal-host") });
        client.DefaultRequestHeaders.Add("Origin", "https://wordgame.example");
        using var accepted = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://foreign.example");
        using var rejected = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
    }

    [Fact]
    public async Task ServerExpiryRejectsAnOtherwiseProtectedCookieAndBootstrapDoesNotRenewItsPlayerId()
    {
        var clock = new ControlledGameplayClock();
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var original = await Identity(client);
        clock.Advance(TimeSpan.FromDays(90));
        using var denied = await client.GetAsync($"/api/v1/lobbies/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.NotEqual(original, await Identity(client));
    }

    [Fact]
    public async Task ResetRevokesCopiedCredentialsEndsLobbyStreamAndCreatesANewIdentityOnlyOnNextBootstrap()
    {
        using var factory = new WordGameApiFactory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var bootstrap = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        var identity = (await bootstrap.Content.ReadFromJsonAsync<GuestIdentityResponse>())!;
        var cookie = bootstrap.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        using var copied = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        copied.DefaultRequestHeaders.Add("Cookie", cookie);
        using var create = await client.PostAsJsonAsync("/api/v1/lobbies", new CreateLobbyRequest(Guid.NewGuid(), "Host"));
        using var room = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var lobbyId = room.RootElement.GetProperty("id").GetGuid();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var events = await client.GetAsync($"/api/v1/lobbies/{lobbyId}/events", HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        using var reader = new StreamReader(await events.Content.ReadAsStreamAsync(timeout.Token));
        await FirstEvent(reader, timeout.Token);
        using var reset = await client.PostAsJsonAsync("/api/v1/guests/reset", new CreateGuestRequest());
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.True(reset.Headers.CacheControl!.NoStore);
        Assert.Contains("expires=", reset.Headers.GetValues("Set-Cookie").Single(), StringComparison.OrdinalIgnoreCase);
        _ = await reader.ReadToEndAsync(timeout.Token);
        var lobby = await factory.Services.GetRequiredService<ILobbySessionStore>().GetAsync(lobbyId);
        Assert.False(lobby!.Roster.Members[identity.PlayerId].IsConnected);
        foreach (var browser in new[] { client, copied })
        {
            using var state = await browser.GetAsync($"/api/v1/lobbies/{lobbyId}");
            using var deniedReset = await browser.PostAsJsonAsync("/api/v1/guests/reset", new CreateGuestRequest());
            Assert.Equal(HttpStatusCode.Unauthorized, state.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, deniedReset.StatusCode);
        }
        using var renewed = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        Assert.NotEqual(identity.PlayerId, (await renewed.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId);
        using var noInheritance = await client.GetAsync($"/api/v1/lobbies/{lobbyId}");
        Assert.Equal(HttpStatusCode.NotFound, noInheritance.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SameGuestInfrastructureAuthorizesBothFormatsAndResetEndsGameSubscriptions(bool online)
    {
        using var factory = new WordGameApiFactory();
        using var alice = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var bob = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var aliceId = await Identity(alice);
        var bobId = await Identity(bob);
        Assert.NotEqual(aliceId, bobId);
        Assert.Equal(aliceId, await Identity(alice));
        var engine = factory.Services.GetRequiredService<GameEngine>();
        var game = await engine.CreateAsync([new Player(aliceId, "Alice"), new Player(bobId, "Bob")],
            online ? MatchSettings.Online() : MatchSettings.Party(1));
        var id = game.State!.Id;
        using var state = await alice.GetAsync($"/api/v1/games/{id}/state");
        Assert.Equal(HttpStatusCode.OK, state.StatusCode);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var events = await alice.GetAsync($"/api/v1/games/{id}/events", HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        using var reader = new StreamReader(await events.Content.ReadAsStreamAsync(timeout.Token));
        await FirstEvent(reader, timeout.Token);
        using var reset = await alice.PostAsJsonAsync("/api/v1/guests/reset", new CreateGuestRequest());
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        _ = await reader.ReadToEndAsync(timeout.Token);
        Assert.Equal(0, (await engine.GetStateAsync(id)).State!.Players.Single(player => player.PlayerId == aliceId).ConnectionCount);
        using var denied = await alice.GetAsync($"/api/v1/games/{id}/state");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var retained = await bob.GetAsync($"/api/v1/games/{id}/state");
        Assert.Equal(HttpStatusCode.OK, retained.StatusCode);
    }

    [Fact]
    public async Task ResetRequiresSameOriginAndCannotRevokeAPlayerChosenInTheBody()
    {
        using var factory = new WordGameApiFactory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var player = await Identity(client);
        client.DefaultRequestHeaders.Add("Origin", "https://foreign.example");
        using var foreign = await client.PostAsJsonAsync("/api/v1/guests/reset", new CreateGuestRequest());
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        client.DefaultRequestHeaders.Remove("Origin");
        using var spoofed = await client.PostAsJsonAsync("/api/v1/guests/reset", new { playerId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.BadRequest, spoofed.StatusCode);
        Assert.Equal(player, await Identity(client));
    }

    [Fact]
    public async Task TheCredentialAloneIdentifiesThePlayerAndAPlayerIdInTheTicketIsNeverTrusted()
    {
        using var factory = new WordGameApiFactory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var bootstrap = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        var me = (await bootstrap.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId;
        var setCookie = bootstrap.Headers.GetValues("Set-Cookie").Single();
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(me.ToString(), setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(me.ToString(), bootstrap.RequestMessage!.RequestUri!.ToString(), StringComparison.OrdinalIgnoreCase);
        var options = CookieOptions(factory);
        var credential = options.TicketDataFormat.Unprotect(setCookie.Split(';')[0].Split('=', 2)[1])!
            .Principal.FindFirstValue(CredentialClaim)!;
        Assert.Equal(32, Base64Url.DecodeFromChars(credential).Length);
        using var victimClient = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var victim = await Identity(victimClient);

        // A server-protected ticket that names the victim but carries the caller's credential still acts as the caller.
        using var forged = Client(factory, options, new Claim(ClaimTypes.NameIdentifier, victim.ToString()),
            new Claim(CredentialClaim, credential));
        Assert.Equal(me, await Identity(forged));
        // A ticket that names the victim without a credential (LNK-03) is not authenticated and cannot claim the victim (LNK-04).
        using var noCredential = Client(factory, options, new Claim(ClaimTypes.NameIdentifier, victim.ToString()));
        using var denied = await noCredential.GetAsync("/api/v1/players/me/statistics");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.NotEqual(victim, await Identity(noCredential));
        Assert.Equal(victim, await Identity(victimClient));
    }

    [Fact]
    public async Task GuestCredentialsSlideWhileUsedAndAnIdleCredentialLeadsToANewGuest()
    {
        var clock = new ControlledGameplayClock();
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var original = await Identity(client);
        clock.Advance(TimeSpan.FromDays(60));
        using (var renewed = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest()))
        {
            Assert.Equal(original, (await renewed.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId);
            Assert.Contains(renewed.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith("__Host-wg.auth=", StringComparison.Ordinal));
        }
        clock.Advance(TimeSpan.FromDays(60));
        Assert.Equal(original, await Identity(client));
        clock.Advance(TimeSpan.FromDays(91));
        using var expired = await client.GetAsync("/api/v1/players/me/statistics");
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        Assert.NotEqual(original, await Identity(client));
    }

    [Fact]
    public async Task RegistrationRotatesTheSessionAndRevokesEveryCopyOfTheGuestCredential()
    {
        var log = new CapturingLog();
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureLogging(logging =>
            logging.SetMinimumLevel(LogLevel.Trace).AddProvider(log)));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var bootstrap = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        var playerId = (await bootstrap.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId;
        var guestCookie = bootstrap.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        var credential = CookieOptions(factory).TicketDataFormat.Unprotect(guestCookie.Split('=', 2)[1])!
            .Principal.FindFirstValue(CredentialClaim)!;
        using var copied = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        copied.DefaultRequestHeaders.Add("Cookie", guestCookie);

        using var register = await client.PostAsJsonAsync("/api/v1/accounts/register",
            new RegisterAccountRequest("RotatedPlayer", "Rotated Player", "A-long-test-password-2026", true));
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        Assert.True(register.Headers.CacheControl!.NoStore);
        var accountCookie = register.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        Assert.NotEqual(guestCookie, accountCookie);
        using var statistics = await client.GetAsync("/api/v1/players/me/statistics");
        Assert.Equal(HttpStatusCode.OK, statistics.StatusCode);
        Assert.Equal(playerId, await Identity(client));
        using var stale = await copied.GetAsync("/api/v1/players/me/statistics");
        Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
        // GST-01: credentials and cookies never reach the logs.
        Assert.NotEmpty(log.Messages);
        Assert.DoesNotContain(log.Messages, message => message.Contains(credential, StringComparison.Ordinal)
            || message.Contains(guestCookie.Split('=', 2)[1], StringComparison.Ordinal)
            || message.Contains(accountCookie.Split('=', 2)[1], StringComparison.Ordinal));
    }

    private static CookieAuthenticationOptions CookieOptions(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);

    private static HttpClient Client(WebApplicationFactory<Program> factory, CookieAuthenticationOptions options, params Claim[] claims)
    {
        var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IssuedUtc = DateTimeOffset.UtcNow, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) },
            CookieAuthenticationDefaults.AuthenticationScheme);
        client.DefaultRequestHeaders.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
        return client;
    }

    private sealed class CapturingLog : ILoggerProvider, ILogger
    {
        internal readonly ConcurrentBag<string> Messages = [];
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception) + exception);
        public void Dispose() { }
    }

    private static async Task<Guid> Identity(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId;
    }
    private static async Task FirstEvent(StreamReader reader, CancellationToken cancellationToken)
    {
        var received = false;
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                received = true;
            }
            if (received && line.Length == 0)
            {
                return;
            }
        }
        Assert.Fail("Stream ended without an initial event.");
    }
}
