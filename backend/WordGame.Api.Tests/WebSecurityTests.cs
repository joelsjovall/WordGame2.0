using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Tests.Fixtures;

namespace WordGame.Api.Tests;

public sealed class WebSecurityTests
{
    private const string Password = "A-long-test-password-2026";
    private const string Without = TestAntiforgeryStartupFilter.OptOutHeader;

    [Fact]
    public async Task UnsafeRequestsRequireAnAntiforgeryTokenBoundToTheCaller()
    {
        using var factory = new WordGameApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(Without, "1");

        // CSRF-01: no token, a token without its cookie, or a forged token are all rejected before the endpoint runs.
        using var missing = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        await AssertAntiforgeryRejected(missing);
        using (var cookieless = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false }))
        {
            cookieless.DefaultRequestHeaders.Add(Without, "1");
            var orphan = await Token(cookieless);
            using var request = Post("/api/v1/guests", orphan);
            await AssertAntiforgeryRejected(await cookieless.SendAsync(request));
        }
        using (var forged = Post("/api/v1/guests", "forged"))
        {
            await AssertAntiforgeryRejected(await client.SendAsync(forged));
        }

        // CSRF-02: the SPA flow works; the token is bound to the identity it was issued for.
        var anonymousToken = await Token(client);
        using var bootstrap = await client.SendAsync(Post("/api/v1/guests", anonymousToken));
        Assert.Equal(HttpStatusCode.OK, bootstrap.StatusCode);
        using var stale = await client.SendAsync(Post("/api/v1/guests/reset", anonymousToken));
        await AssertAntiforgeryRejected(stale);
        using var reset = await client.SendAsync(Post("/api/v1/guests/reset", await Token(client)));
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
    }

    [Fact]
    public async Task AntiforgeryTokensAreNotCachedAndTheirCookieIsHostOnlyStrictAndHttpOnly()
    {
        using var factory = new WordGameApiFactory();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/antiforgery");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var cookie = response.Headers.GetValues("Set-Cookie").Single();
        Assert.StartsWith("__Host-wg.af=", cookie, StringComparison.Ordinal);
        foreach (var attribute in new[] { "secure", "httponly", "samesite=strict", "path=/" })
        {
            Assert.Contains(attribute, cookie, StringComparison.OrdinalIgnoreCase);
        }
        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrEmpty((await response.Content.ReadFromJsonAsync<AntiforgeryTokenResponse>())!.Token));
    }

    [Fact]
    public async Task ResponsesCarrySecurityHeadersAndPrivateApiResponsesAreNotCached()
    {
        using var factory = new WordGameApiFactory();
        using var client = factory.CreateClient();
        using var api = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        using var health = await client.GetAsync("/health");
        foreach (var response in new[] { api, health })
        {
            Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("strict-origin-when-cross-origin", response.Headers.GetValues("Referrer-Policy").Single());
            Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
            Assert.Equal("max-age=15552000", response.Headers.GetValues("Strict-Transport-Security").Single());
            var csp = response.Headers.GetValues("Content-Security-Policy").Single();
            Assert.Contains("default-src 'self'", csp, StringComparison.Ordinal);
            Assert.Contains("frame-ancestors 'none'", csp, StringComparison.Ordinal);
            Assert.DoesNotContain("unsafe-inline", csp, StringComparison.Ordinal);
        }
        Assert.True(api.Headers.CacheControl!.NoStore);
        var cookie = api.Headers.GetValues("Set-Cookie").Single();
        Assert.StartsWith("__Host-wg.auth=", cookie, StringComparison.Ordinal);
        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("samesite=none", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CorsIsClosedByDefaultAndOpensOnlyForConfiguredOrigins()
    {
        using var closed = new WordGameApiFactory();
        using var preflight = await Preflight(closed.CreateClient(), "https://evil.example");
        Assert.False(preflight.Headers.Contains("Access-Control-Allow-Origin"));

        using var root = new WordGameApiFactory();
        using var configured = Configure(root, new() { ["Cors:AllowedOrigins:0"] = "https://play.example" });
        using var allowed = await Preflight(configured.CreateClient(), "https://play.example");
        Assert.Equal("https://play.example", allowed.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("true", allowed.Headers.GetValues("Access-Control-Allow-Credentials").Single());
        using var foreign = await Preflight(configured.CreateClient(), "https://evil.example");
        Assert.False(foreign.Headers.Contains("Access-Control-Allow-Origin"));

        using var wildcardRoot = new WordGameApiFactory();
        using var wildcard = Configure(wildcardRoot, new() { ["Cors:AllowedOrigins:0"] = "*" });
        Assert.ThrowsAny<Exception>(() => wildcard.CreateClient());
    }

    [Fact]
    public async Task RealtimeStreamsRejectForeignOrigins()
    {
        using var factory = new WordGameApiFactory();
        using var client = factory.CreateClient();
        using var bootstrap = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/matchmaking/events");
        request.Headers.Add("Origin", "https://evil.example");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AccountPolicyRejectsGuestsAndRecentAuthNeedsAFreshSignIn()
    {
        var clock = new ControlledGameplayClock();
        using var root = new WordGameApiFactory();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(clock)));
        using var client = factory.CreateClient();
        var playerId = (await (await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest()))
            .Content.ReadFromJsonAsync<GuestIdentityResponse>())!.PlayerId;
        using var guestExport = await client.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest());
        Assert.Equal(HttpStatusCode.Forbidden, guestExport.StatusCode);
        using var register = await client.PostAsJsonAsync("/api/v1/accounts/register", new RegisterAccountRequest("PolicyPlayer", "Policy Player", Password, true));
        register.EnsureSuccessStatusCode();
        using var accountExport = await client.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest());
        Assert.Equal(HttpStatusCode.OK, accountExport.StatusCode);
        // AUZ-05: after RecentAuth lapses the export needs the current password.
        clock.Advance(TimeSpan.FromMinutes(11));
        using var stale = await client.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest());
        Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
        using var wrong = await client.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest("not the password at all"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        using var withPassword = await client.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest(Password));
        Assert.Equal(HttpStatusCode.OK, withPassword.StatusCode);

        var authorization = factory.Services.GetRequiredService<IAuthorizationService>();
        Assert.True((await authorization.AuthorizeAsync(Account(playerId, clock.GetUtcNow()), "RecentAuth")).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(Account(playerId, clock.GetUtcNow().AddMinutes(-11)), "RecentAuth")).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(Account(Guid.NewGuid(), clock.GetUtcNow()), "Account")).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(Account(playerId, clock.GetUtcNow(), "guest"), "Account")).Succeeded);
        Assert.True((await authorization.AuthorizeAsync(Account(playerId, clock.GetUtcNow()), "Account")).Succeeded);
    }

    [Fact]
    public async Task PerPlayerRateLimitsReturn429WithRetryAfter()
    {
        using var root = new WordGameApiFactory();
        using var factory = Configure(root, new() { ["RateLimits:export:PermitLimit"] = "1" });
        using var client = factory.CreateClient();
        using var bootstrap = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        using var register = await client.PostAsJsonAsync("/api/v1/accounts/register", new RegisterAccountRequest("LimitedPlayer", "Limited Player", Password, true));
        register.EnsureSuccessStatusCode();
        using var first = await client.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest());
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var limited = await client.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest());
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(int.Parse(limited.Headers.GetValues("Retry-After").Single(), CultureInfo.InvariantCulture) > 0);
    }

    private static ClaimsPrincipal Account(Guid playerId, DateTimeOffset authTime, string kind = "account") =>
        new(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, playerId.ToString()),
            new Claim("wordgame.session", Guid.NewGuid().ToString()),
            new Claim("wordgame.session_kind", kind),
            new Claim("auth_time", authTime.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))], "Test"));

    private static WebApplicationFactory<Program> Configure(WordGameApiFactory root, Dictionary<string, string?> settings) =>
        root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings)));

    private static async Task<HttpResponseMessage> Preflight(HttpClient client, string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/guests");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-xsrf-token");
        using (client)
        {
            return await client.SendAsync(request);
        }
    }

    private static async Task<string> Token(HttpClient client) =>
        (await client.GetFromJsonAsync<AntiforgeryTokenResponse>("/api/v1/antiforgery"))!.Token;

    private static HttpRequestMessage Post(string path, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(new CreateGuestRequest()) };
        request.Headers.Add("X-XSRF-TOKEN", token);
        return request;
    }

    private static async Task AssertAntiforgeryRejected(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Invalid or missing antiforgery token.", (await response.Content.ReadFromJsonAsync<ApiProblemDetails>())!.Title);
    }
}
