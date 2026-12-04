using System.Buffers.Text;
using System.Security.Cryptography;
using WordGame.Application.Sessions;
using WordGame.Infrastructure.Sessions;

namespace WordGame.Infrastructure.Tests;

public sealed class GuestSessionStoreTests
{
    [Fact]
    public async Task CredentialsAreRandom256BitSecretsStoredOnlyAsHashes()
    {
        var repository = new InMemoryAuthSessionRepository();
        using var store = new GuestSessionStore(repository, new Clock());
        var first = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
        var second = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
        var secret = Base64Url.DecodeFromChars(first.Credential);
        Assert.Equal(32, secret.Length);
        Assert.NotEqual(first.Credential, second.Credential);
        Assert.DoesNotContain(first.Session.PlayerId.ToString(), first.Credential, StringComparison.OrdinalIgnoreCase);
        // Lookup works by hash only; the raw secret is not a stored value.
        Assert.Equal(first.Session.PlayerId, (await repository.FindActiveAsync(SHA256.HashData(secret), DateTimeOffset.UtcNow))!.PlayerId);
        Assert.Null(await repository.FindActiveAsync(secret, DateTimeOffset.UtcNow));
        Assert.Equal(first.Session.PlayerId, (await store.AuthenticateAsync(first.Credential))!.Session.PlayerId);
        await Assert.ThrowsAsync<ArgumentException>(() => store.IssueAsync(Guid.Empty, PlayerSessionKind.Guest));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-credential")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task UnknownOrMalformedCredentialsAreRejected(string credential)
    {
        using var store = new GuestSessionStore(new InMemoryAuthSessionRepository(), new Clock());
        Assert.Null(await store.AuthenticateAsync(credential));
    }

    [Fact]
    public async Task GuestCredentialsSlideFor90DaysAndBrowserAccountSessionsEndAfter24Hours()
    {
        var clock = new Clock();
        using var store = new GuestSessionStore(new InMemoryAuthSessionRepository(), clock);
        var guest = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
        var account = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Account, new SessionIssueOptions(Persistent: false));
        Assert.True(guest.Persistent);
        Assert.False(account.Persistent);
        Assert.Equal(TimeSpan.FromDays(90), guest.Session.ExpiresAt - guest.Session.IssuedAt);
        Assert.Equal(TimeSpan.FromHours(24), account.Session.ExpiresAt - account.Session.IssuedAt);
        Assert.Equal(PlayerSessionKind.Account, (await store.AuthenticateAsync(account.Credential))!.Session.Kind);
        clock.Now = clock.Now.AddHours(23);
        Assert.False((await store.AuthenticateAsync(account.Credential))!.Extended);
        clock.Now = clock.Now.AddHours(1);
        Assert.Null(await store.AuthenticateAsync(account.Credential));
        Assert.True(account.Session.Revoked.IsCancellationRequested);
        clock.Now = clock.Now.AddDays(59);
        var extended = (await store.AuthenticateAsync(guest.Credential))!;
        Assert.True(extended.Extended);
        Assert.Equal(clock.Now.AddDays(90), extended.Session.ExpiresAt);
        clock.Now = clock.Now.AddDays(89);
        Assert.NotNull(await store.AuthenticateAsync(guest.Credential));
        clock.Now = clock.Now.AddDays(91);
        Assert.Null(await store.AuthenticateAsync(guest.Credential));
        Assert.Null(store.Get(guest.Session.Id));
        Assert.True(guest.Session.Revoked.IsCancellationRequested);
    }

    [Fact]
    public async Task RememberedAccountSessionsSlideForSevenDaysWithinA30DayMaximum()
    {
        var clock = new Clock();
        using var store = new GuestSessionStore(new InMemoryAuthSessionRepository(), clock);
        var issued = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Account, new SessionIssueOptions(Persistent: true));
        Assert.Equal(TimeSpan.FromDays(7), issued.Session.ExpiresAt - issued.Session.IssuedAt);
        for (var day = 0; day < 4; day++)
        {
            clock.Now = clock.Now.AddDays(6);
            Assert.NotNull(await store.AuthenticateAsync(issued.Credential));
        }
        clock.Now = clock.Now.AddDays(6);
        Assert.Null(await store.AuthenticateAsync(issued.Credential));
    }

    [Fact]
    public async Task SessionsSurviveARestartButRevocationsDoNotAndListingShowsOnlyActiveSessions()
    {
        var clock = new Clock();
        var repository = new InMemoryAuthSessionRepository();
        var playerId = Guid.NewGuid();
        GuestSession original;
        IssuedGuestSession kept, account, revoked, otherDevice;
        using (var store = new GuestSessionStore(repository, clock))
        {
            kept = await store.IssueAsync(playerId, PlayerSessionKind.Guest);
            account = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Account, new SessionIssueOptions(false, "Firefox on Linux"));
            revoked = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
            otherDevice = await store.IssueAsync(revoked.Session.PlayerId, PlayerSessionKind.Guest);
            original = kept.Session;
            Assert.Equal(2, (await store.ListAsync(revoked.Session.PlayerId)).Count);
            await store.RevokeAllAsync(revoked.Session.PlayerId, SessionRevocationReason.Logout);
            Assert.Empty(await store.ListAsync(revoked.Session.PlayerId));
            Assert.True(revoked.Session.Revoked.IsCancellationRequested);
            Assert.True(otherDevice.Session.Revoked.IsCancellationRequested);
        }
        Assert.True(original.Revoked.IsCancellationRequested);
        using var restarted = new GuestSessionStore(repository, clock);
        Assert.Null(restarted.Get(original.Id));
        var resumed = (await restarted.AuthenticateAsync(kept.Credential))!;
        Assert.Equal(playerId, resumed.Session.PlayerId);
        Assert.Equal(original.Id, resumed.Session.Id);
        Assert.NotNull(restarted.Get(original.Id));
        var resumedAccount = (await restarted.AuthenticateAsync(account.Credential))!;
        Assert.Equal(PlayerSessionKind.Account, resumedAccount.Session.Kind);
        Assert.Equal("Firefox on Linux", (await restarted.ListAsync(account.Session.PlayerId)).Single().DeviceLabel);
        Assert.Null(await restarted.AuthenticateAsync(revoked.Credential));
        Assert.Null(await restarted.AuthenticateAsync(otherDevice.Credential));
        await restarted.RevokeAsync(original.Id, SessionRevocationReason.GuestReset);
        Assert.True(resumed.Session.Revoked.IsCancellationRequested);
        Assert.Null(await restarted.AuthenticateAsync(kept.Credential));
    }

    [Fact]
    public async Task RevalidationEndsCachedSessionsRevokedByAnotherInstance()
    {
        var repository = new InMemoryAuthSessionRepository();
        var clock = new Clock();
        using var first = new GuestSessionStore(repository, clock);
        using var second = new GuestSessionStore(repository, clock);
        var issued = await first.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Account);
        var kept = await first.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
        await second.RevokeAllAsync(issued.Session.PlayerId, SessionRevocationReason.PasswordChanged);
        Assert.NotNull(first.Get(issued.Session.Id));
        await first.RevalidateAsync();
        Assert.Null(first.Get(issued.Session.Id));
        Assert.True(issued.Session.Revoked.IsCancellationRequested);
        Assert.NotNull(first.Get(kept.Session.Id));
    }

    [Fact]
    public async Task PurgeDeletesEndedGuestCredentialsAndAccountSessionsAfter30Days()
    {
        var clock = new Clock();
        var repository = new InMemoryAuthSessionRepository();
        using var store = new GuestSessionStore(repository, clock);
        var revokedGuest = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
        var revokedAccount = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Account);
        var activeGuest = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
        await store.RevokeAsync(revokedGuest.Session.Id, SessionRevocationReason.GuestReset);
        await store.RevokeAsync(revokedAccount.Session.Id, SessionRevocationReason.Logout);
        await store.PurgeAsync();
        Assert.Equal(2, repository.Count);
        clock.Now = clock.Now.AddDays(31);
        await store.PurgeAsync();
        Assert.Equal(1, repository.Count);
        Assert.NotNull(await store.AuthenticateAsync(activeGuest.Credential));
        clock.Now = clock.Now.AddDays(91);
        await store.PurgeAsync();
        Assert.Equal(0, repository.Count);
    }

    private sealed class Clock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
