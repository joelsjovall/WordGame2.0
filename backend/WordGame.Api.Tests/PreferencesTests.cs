using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Tests.Fixtures;

namespace WordGame.Api.Tests;

// F064: registered players' preferences (guests keep theirs on the device).
public sealed class PreferencesTests
{
    private const string Password = "violet otters orbit the quiet moon 2026";
    private const string Path = "/api/v1/accounts/me/preferences";

    [Fact]
    public async Task AccountsSaveAndReadTheirPreferencesOnAnyDevice()
    {
        using var factory = new WordGameApiFactory();
        using var first = Client(factory);
        await Register(first, "PrefPlayer");
        Assert.Null((await first.GetFromJsonAsync<AccountPreferencesResponse>(Path))!.Preferences);

        var before = DateTimeOffset.UtcNow;
        using var saved = await first.PutAsJsonAsync(Path, new UpdatePreferencesRequest(true, false, false, true));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.True(saved.Headers.CacheControl!.NoStore);
        var stored = (await saved.Content.ReadFromJsonAsync<AccountPreferencesResponse>())!.Preferences!;
        Assert.Equal((true, false, false, true), (stored.SoundEffects, stored.Vibration, stored.LowTimeWarning, stored.MatchFoundNotification));
        Assert.True(stored.UpdatedAt >= before.AddSeconds(-1));

        using var second = Client(factory);
        using var login = await second.PostAsJsonAsync("/api/v1/accounts/login", new LoginAccountRequest("PrefPlayer", Password));
        login.EnsureSuccessStatusCode();
        Assert.Equal(stored, (await second.GetFromJsonAsync<AccountPreferencesResponse>(Path))!.Preferences);
        using var export = await second.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest(Password));
        Assert.Equal(stored, (await export.Content.ReadFromJsonAsync<AccountExportResponse>())!.Preferences);
    }

    [Fact]
    public async Task InviteNotificationIsOffByDefaultSavedAndKeptWhenOmitted()
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        await Register(client, "InvitePrefs");
        using var first = await client.PutAsJsonAsync(Path, new UpdatePreferencesRequest(true, true, true, false));
        Assert.False((await first.Content.ReadFromJsonAsync<AccountPreferencesResponse>())!.Preferences!.InviteNotification);

        using var on = await client.PutAsJsonAsync(Path, new UpdatePreferencesRequest(true, true, true, false, InviteNotification: true));
        Assert.True((await on.Content.ReadFromJsonAsync<AccountPreferencesResponse>())!.Preferences!.InviteNotification);
        // A client that does not know the field (or only changes another one) never resets it.
        using var omitted = await client.PutAsJsonAsync(Path, new UpdatePreferencesRequest(false, true, true, false));
        var kept = (await omitted.Content.ReadFromJsonAsync<AccountPreferencesResponse>())!.Preferences!;
        Assert.True(kept.InviteNotification);
        Assert.False(kept.SoundEffects);
        using var export = await client.PostAsJsonAsync("/api/v1/accounts/me/export", new ExportAccountRequest(Password));
        Assert.True((await export.Content.ReadFromJsonAsync<AccountExportResponse>())!.Preferences!.InviteNotification);
    }

    [Theory]
    [InlineData("""{"soundEffects":true,"vibration":true,"lowTimeWarning":true}""")]
    [InlineData("""{"soundEffects":true,"vibration":true,"lowTimeWarning":true,"matchFoundNotification":true,"inviteNotification":"yes"}""")]
    [InlineData("""{"soundEffects":"yes","vibration":true,"lowTimeWarning":true,"matchFoundNotification":true}""")]
    [InlineData("""{"soundEffects":1,"vibration":true,"lowTimeWarning":true,"matchFoundNotification":true}""")]
    [InlineData("""{"soundEffects":null,"vibration":true,"lowTimeWarning":true,"matchFoundNotification":true}""")]
    [InlineData("""{"soundEffects":true,"vibration":true,"lowTimeWarning":true,"matchFoundNotification":true,"music":true}""")]
    public async Task InvalidPreferencesAreRejectedAndNothingIsStored(string body)
    {
        using var factory = new WordGameApiFactory();
        using var client = Client(factory);
        await Register(client, "BadPrefs");
        using var response = await client.PutAsync(Path, new StringContent(body, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null((await client.GetFromJsonAsync<AccountPreferencesResponse>(Path))!.Preferences);
    }

    [Fact]
    public async Task OnlySignedInAccountsFromTheSameOriginCanUsePreferences()
    {
        using var factory = new WordGameApiFactory();
        using var anonymous = Client(factory);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Path)).StatusCode);
        using var guest = Client(factory);
        await Guest(guest);
        // Guests keep preferences on their device; the account endpoint is not theirs.
        Assert.Equal(HttpStatusCode.Forbidden, (await guest.GetAsync(Path)).StatusCode);
        using var guestWrite = await guest.PutAsJsonAsync(Path, new UpdatePreferencesRequest(true, true, true, true));
        Assert.Equal(HttpStatusCode.Forbidden, guestWrite.StatusCode);

        using var account = Client(factory);
        await Register(account, "OriginPrefs");
        using var request = new HttpRequestMessage(HttpMethod.Put, Path)
        { Content = JsonContent.Create(new UpdatePreferencesRequest(true, true, true, true)) };
        request.Headers.Add("Origin", "https://evil.example");
        using var crossSite = await account.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, crossSite.StatusCode);
        Assert.Null((await account.GetFromJsonAsync<AccountPreferencesResponse>(Path))!.Preferences);
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task Guest(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest());
        response.EnsureSuccessStatusCode();
    }

    private static async Task Register(HttpClient client, string username)
    {
        await Guest(client);
        using var response = await client.PostAsJsonAsync("/api/v1/accounts/register",
            new RegisterAccountRequest(username, username + "_dn", Password, true));
        response.EnsureSuccessStatusCode();
    }
}
