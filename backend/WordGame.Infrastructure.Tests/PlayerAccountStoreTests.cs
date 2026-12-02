using WordGame.Application.Accounts;
using WordGame.Infrastructure.Accounts;

namespace WordGame.Infrastructure.Tests;

public sealed class PlayerAccountStoreTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "wordgame-account-tests", Guid.NewGuid().ToString("N"));
    private string Pathname => Path.Combine(directory, "accounts.json");

    [Fact]
    public async Task AccountPersistsAndRejectsDuplicateIdentityOrUsername()
    {
        var store = new JsonPlayerAccountStore(Pathname);
        var account = Account();
        Assert.True(await store.TryCreateAsync(account));
        Assert.False(await store.TryCreateAsync(account with { Id = Guid.NewGuid(), PlayerId = Guid.NewGuid() }));
        Assert.False(await store.TryCreateAsync(account with { Id = Guid.NewGuid(), NormalizedUsername = "OTHER" }));
        var reopened = new JsonPlayerAccountStore(Pathname);
        var saved = Assert.IsType<PlayerAccount>(await reopened.GetByPlayerIdAsync(account.PlayerId));
        Assert.Equal(account.Id, saved.Id);
        Assert.Equal(account.PasswordHash, saved.PasswordHash);
        Assert.Equal(account.RecoveryCodes[0], Assert.Single(saved.RecoveryCodes));
        Assert.Equal(account.Id, (await reopened.GetByUsernameAsync(account.NormalizedUsername))?.Id);
    }

    [Fact]
    public async Task VersionGuardMakesRecoveryCodeConsumptionAndDeletionSingleUse()
    {
        var store = new JsonPlayerAccountStore(Pathname);
        var account = Account();
        Assert.True(await store.TryCreateAsync(account));
        var consumed = account with { RecoveryCodes = [], Version = 1 };
        Assert.True(await store.TryReplaceAsync(consumed, 0));
        Assert.False(await store.TryReplaceAsync(consumed, 0));
        Assert.False(await store.TryDeleteAsync(account.Id, 0));
        Assert.False(await store.TryDeleteAsync(account.Id, 1));
        var pending = consumed with { DeletionPendingAt = DateTimeOffset.UtcNow, Version = 2 };
        Assert.True(await store.TryReplaceAsync(pending, 1));
        Assert.False(await store.TryReplaceAsync(pending with { Version = 3 }, 2));
        Assert.Equal(account.Id, Assert.Single(await store.GetPendingDeletionAsync()).Id);
        Assert.True(await store.TryDeleteAsync(account.Id, 2));
        Assert.Null(await new JsonPlayerAccountStore(Pathname).GetByPlayerIdAsync(account.PlayerId));
    }

    private static PlayerAccount Account() => new(Guid.NewGuid(), Guid.NewGuid(), "Player", "PLAYER",
        "hashed-password", DateTimeOffset.UtcNow, [new("hashed-code", DateTimeOffset.UtcNow.AddDays(1))], null, 0);

    public void Dispose() { if (Directory.Exists(directory)) { Directory.Delete(directory, recursive: true); } }
}
