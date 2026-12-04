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
        var repository = new InMemoryGuestCredentialRepository();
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
        using var store = new GuestSessionStore(new InMemoryGuestCredentialRepository(), new Clock());
        Assert.Null(await store.AuthenticateAsync(credential));
    }

    [Fact]
    public async Task GuestCredentialsSlideFor90DaysAndAccountSessionsExpireAfterOneDay()
    {
        var clock = new Clock();
        using var store = new GuestSessionStore(new InMemoryGuestCredentialRepository(), clock);
        var guest = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
        var account = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Account);
        Assert.Equal(TimeSpan.FromDays(90), guest.Session.ExpiresAt - guest.Session.IssuedAt);
        Assert.Equal(TimeSpan.FromDays(1), account.Session.ExpiresAt - account.Session.IssuedAt);
        Assert.False((await store.AuthenticateAsync(guest.Credential))!.Extended);
        clock.Now = clock.Now.AddDays(60);
        Assert.Null(await store.AuthenticateAsync(account.Credential));
        Assert.True(account.Session.Revoked.IsCancellationRequested);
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
    public async Task GuestCredentialsSurviveARestartButRevocationsAndAccountSessionsDoNot()
    {
        var clock = new Clock();
        var repository = new InMemoryGuestCredentialRepository();
        var playerId = Guid.NewGuid();
        GuestSession original;
        IssuedGuestSession kept, revoked, account, otherDevice;
        using (var store = new GuestSessionStore(repository, clock))
        {
            kept = await store.IssueAsync(playerId, PlayerSessionKind.Guest);
            revoked = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
            account = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Account);
            otherDevice = await store.IssueAsync(revoked.Session.PlayerId, PlayerSessionKind.Guest);
            original = kept.Session;
            await store.RevokeAllAsync(revoked.Session.PlayerId);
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
        Assert.False(resumed.Session.Revoked.IsCancellationRequested);
        Assert.Null(await restarted.AuthenticateAsync(revoked.Credential));
        Assert.Null(await restarted.AuthenticateAsync(otherDevice.Credential));
        Assert.Null(await restarted.AuthenticateAsync(account.Credential));
        await restarted.RevokeAsync(original.Id);
        Assert.True(resumed.Session.Revoked.IsCancellationRequested);
        Assert.Null(await restarted.AuthenticateAsync(kept.Credential));
    }

    [Fact]
    public async Task IssuingPrunesExpiredSessionsAndPurgesExpiredAndRevokedCredentials()
    {
        var clock = new Clock();
        var repository = new InMemoryGuestCredentialRepository();
        using var store = new GuestSessionStore(repository, clock);
        var expired = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Account);
        var revoked = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
        var stale = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
        await store.RevokeAsync(revoked.Session.Id);
        clock.Now = clock.Now.AddDays(91);
        _ = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Guest);
        Assert.True(expired.Session.Revoked.IsCancellationRequested);
        Assert.True(stale.Session.Revoked.IsCancellationRequested);
        // Purged rows are gone even if the clock were rewound.
        Assert.Null(await repository.FindActiveAsync(SHA256.HashData(Base64Url.DecodeFromChars(stale.Credential)), DateTimeOffset.MinValue));
        Assert.Null(await repository.FindActiveAsync(SHA256.HashData(Base64Url.DecodeFromChars(revoked.Credential)), DateTimeOffset.MinValue));
    }

    private sealed class Clock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
