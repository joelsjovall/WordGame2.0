using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Tests.Fixtures;
using WordGame.Application.Accounts;

namespace WordGame.Api.Tests;

// F078: coverage gaps found by the security review (docs/accounts/security-review.md).
public sealed class SecurityReviewTests
{
    private const string Password = "quiet herons count the river stones 2026";
    private const string NewPassword = "amber kites drift over the salt marsh 2027";

    [Fact]
    public async Task ChangingThePasswordSignsOutOtherDevicesAndKeepsThisOne()
    {
        // SES-06, E2E-05 (API level)
        using var factory = new WordGameApiFactory();
        using var laptop = Client(factory);
        await Register(laptop, "pw_owner", "Pw Owner");
        using var phone = Client(factory);
        await Guest(phone);
        (await Login(phone, "pw_owner", Password)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await ChangePassword(laptop, "not the current password", NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ChangePassword(laptop, Password, "too short")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ChangePassword(laptop, Password, NewPassword)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/v1/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync("/api/v1/accounts/me")).StatusCode);
        using var other = Client(factory);
        await Guest(other);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(other, "pw_owner", Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(other, "pw_owner", NewPassword)).StatusCode);
    }

    [Fact]
    public async Task PendingDeletionAccountsCannotUseProtectedFeatures()
    {
        // AUZ-04
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        var playerId = await Register(client, "pending_owner", "Pending Owner");
        var accounts = factory.Services.GetRequiredService<IPlayerAccountStore>();
        var account = (await accounts.GetByPlayerIdAsync(playerId))!;
        Assert.True(await accounts.TryReplaceAsync(account with { DeletionPendingAt = DateTimeOffset.UtcNow, Version = account.Version + 1 }, account.Version));

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/players/me")).StatusCode);
        // The Account policy itself rejects a pending account (403); endpoints that resolve it later answer 401.
        Denied(await client.GetAsync("/api/v1/accounts/me/sessions"));
        Denied(await client.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest(Password)));
        Denied(await client.PatchAsJsonAsync("/api/v1/players/me", new UpdatePlayerProfileRequest("Renamed")));
        Assert.Equal("Pending Owner", (await accounts.GetByPlayerIdAsync(playerId))!.DisplayName);
        // F078 delta: features added after the first review are closed to a pending account too.
        Denied(await client.GetAsync("/api/v1/accounts/me/preferences"));
        Denied(await client.PutAsJsonAsync("/api/v1/accounts/me/preferences", new UpdatePreferencesRequest(false, false, false, false)));
        Denied(await client.GetAsync("/api/v1/friends"));
        Denied(await client.GetAsync("/api/v1/friends/invites"));
        Denied(await client.PostAsJsonAsync("/api/v1/friends/requests", new SendFriendRequestRequest("Someone")));
        Denied(await client.PutAsJsonAsync("/api/v1/players/me/avatar", new PlayerAvatar("#5C3A1E", "#F4F1FF", "#2B2B2B", "long", "cap")));
        using var other = Client(factory);
        await Guest(other);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(other, "pending_owner", Password)).StatusCode);
    }

    [Fact]
    public async Task PasswordsAreSaltedHashesAndNeverReturned()
    {
        // REG-06, REG-07
        using var factory = new WordGameApiFactory();
        using var first = Client(factory);
        using var second = Client(factory);
        await Guest(first);
        using var registered = await first.PostAsJsonAsync("/api/v1/accounts/register",
            new RegisterAccountRequest("salt_one", "Salt One", Password, true));
        registered.EnsureSuccessStatusCode();
        var body = await registered.Content.ReadAsStringAsync();
        foreach (var secret in new[] { "passwordHash", "PasswordHash", "securityStamp", Password })
        { Assert.DoesNotContain(secret, body, StringComparison.Ordinal); }
        await Register(second, "salt_two", "Salt Two");

        var accounts = factory.Services.GetRequiredService<IPlayerAccountStore>();
        var one = (await accounts.GetByUsernameAsync("SALT_ONE"))!.PasswordHash;
        var two = (await accounts.GetByUsernameAsync("SALT_TWO"))!.PasswordHash;
        Assert.NotEqual(one, two);
        Assert.DoesNotContain(Password, one, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheAccountCookieIsHostOnlySecureHttpOnlyAndLax()
    {
        // SES-04
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        await Register(client, "cookie_owner", "Cookie Owner");
        using var login = await Login(client, "cookie_owner", Password);
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), value => value.StartsWith("__Host-wg.auth=", StringComparison.Ordinal));
        foreach (var attribute in new[] { "secure", "httponly", "samesite=lax", "path=/" })
        { Assert.Contains(attribute, cookie, StringComparison.OrdinalIgnoreCase); }
        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OversizedAuthRequestsAreRefusedBeforeBinding()
    {
        // security.md §11
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        await Guest(client);
        using var response = await client.PostAsJsonAsync("/api/v1/accounts/login",
            new LoginAccountRequest("someone", new string('x', 20_000), false));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task ForbiddenRequestsAndRateLimitsAreRecordedAsSecurityEvents()
    {
        // security.md §9: AuthorizationFailed and RateLimited
        var log = new CapturingLog();
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(log));
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["RateLimits:auth-register:PermitLimit"] = "1" }));
        });
        using var client = Client(factory);
        await Guest(client);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/accounts/me/sessions")).StatusCode);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            (await client.PostAsJsonAsync("/api/v1/accounts/register", new RegisterAccountRequest("x", "y", "z", true))).Dispose();
        }
        Assert.Contains(log.Events, entry => entry.Category == "WordGame.SecurityEvents" && entry.Name == "AuthorizationFailed");
        Assert.Contains(log.Events, entry => entry.Category == "WordGame.SecurityEvents" && entry.Name == "RateLimited");
    }

    private static void Denied(HttpResponseMessage response)
    {
        using (response) { Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden }); }
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task Guest(HttpClient client) =>
        (await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest())).EnsureSuccessStatusCode();

    private static async Task<Guid> Register(HttpClient client, string username, string displayName)
    {
        await Guest(client);
        using var response = await client.PostAsJsonAsync("/api/v1/accounts/register",
            new RegisterAccountRequest(username, displayName, Password, true));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RegisteredAccountResponse>())!.PlayerId;
    }

    private static Task<HttpResponseMessage> Login(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync("/api/v1/accounts/login", new LoginAccountRequest(username, password, false));

    private static Task<HttpResponseMessage> ChangePassword(HttpClient client, string current, string next) =>
        client.PostAsJsonAsync("/api/v1/accounts/password", new { currentPassword = current, newPassword = next });

    private sealed class CapturingLog : ILoggerProvider
    {
        internal readonly ConcurrentBag<(string Category, string Name)> Events = [];
        public ILogger CreateLogger(string categoryName) => new Logger(categoryName, Events);
        public void Dispose() { }

        private sealed class Logger(string category, ConcurrentBag<(string, string)> events) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) => events.Add((category, eventId.Name ?? ""));
        }
    }
}
