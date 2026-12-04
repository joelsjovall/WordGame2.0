using System.Buffers.Text;
using System.Security.Cryptography;
using Npgsql;
using WordGame.Application.Sessions;
using WordGame.Infrastructure.Database;
using WordGame.Infrastructure.Sessions;

namespace WordGame.Infrastructure.Tests;

public sealed class GuestCredentialPostgresTests
{
    [PostgresFact]
    public async Task GuestCredentialsPersistOnlyAHashCreateThePlayerAndSurviveARestart()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var repository = new PostgresGuestCredentialRepository(database.DataSource);
        var playerId = Guid.NewGuid();
        IssuedGuestSession issued;
        using (var store = new GuestSessionStore(repository, TimeProvider.System))
        {
            issued = await store.IssueAsync(playerId, PlayerSessionKind.Guest);
            _ = await store.IssueAsync(Guid.NewGuid(), PlayerSessionKind.Account);
        }
        Assert.Equal(1, await database.CountAsync("guest_credentials"));
        Assert.Equal(1, await database.CountAsync($"players WHERE id = '{playerId}'"));
        await using (var command = database.DataSource.CreateCommand("SELECT secret_hash FROM guest_credentials"))
        {
            var stored = (byte[])(await command.ExecuteScalarAsync())!;
            var secret = Base64Url.DecodeFromChars(issued.Credential);
            Assert.Equal(SHA256.HashData(secret), stored);
            Assert.NotEqual(secret, stored);
        }
        using var restarted = new GuestSessionStore(new PostgresGuestCredentialRepository(database.DataSource), TimeProvider.System);
        Assert.Equal(playerId, (await restarted.AuthenticateAsync(issued.Credential))!.Session.PlayerId);
    }

    [PostgresFact]
    public async Task RevocationSlidingExpiryAndPurgeAreStored()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var repository = new PostgresGuestCredentialRepository(database.DataSource);
        var now = DateTimeOffset.UtcNow;
        var playerId = Guid.NewGuid();
        var first = Record(playerId, now);
        var second = Record(playerId, now);
        var other = Record(Guid.NewGuid(), now);
        foreach (var record in new[] { first, second, other }) { await repository.CreateAsync(record); }

        await repository.TouchAsync(other.Id, now.AddDays(10), now.AddDays(100));
        Assert.Equal(now.AddDays(100).UtcTicks / 10, (await repository.FindActiveAsync(other.SecretHash, now.AddDays(95)))!.ExpiresAt.UtcTicks / 10);
        Assert.Null(await repository.FindActiveAsync(first.SecretHash, now.AddDays(90)));

        await repository.RevokeAllAsync(playerId, now);
        Assert.Null(await repository.FindActiveAsync(first.SecretHash, now));
        Assert.Null(await repository.FindActiveAsync(second.SecretHash, now));
        Assert.NotNull(await repository.FindActiveAsync(other.SecretHash, now));
        await repository.RevokeAsync(other.Id, now);
        Assert.Null(await repository.FindActiveAsync(other.SecretHash, now));

        await repository.PurgeAsync(now);
        Assert.Equal(0, await database.CountAsync("guest_credentials"));
        Assert.Equal(2, await database.CountAsync("players"));
    }

    [PostgresFact]
    public async Task TheSchemaRejectsDuplicateHashesUnknownPlayersAndShortHashes()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var repository = new PostgresGuestCredentialRepository(database.DataSource);
        var record = Record(Guid.NewGuid(), DateTimeOffset.UtcNow);
        await repository.CreateAsync(record);
        await Assert.ThrowsAsync<PostgresException>(() => repository.CreateAsync(record with { Id = Guid.NewGuid() }));
        await Assert.ThrowsAsync<PostgresException>(() => database.ExecuteAsync(
            $"INSERT INTO guest_credentials VALUES ('{Guid.NewGuid()}', '{Guid.NewGuid()}', '\\x{new string('0', 64)}', now(), now(), now(), NULL)"));
        await Assert.ThrowsAsync<PostgresException>(() => database.ExecuteAsync(
            $"INSERT INTO guest_credentials VALUES ('{Guid.NewGuid()}', '{record.PlayerId}', '\\x00', now(), now(), now(), NULL)"));
        Assert.Equal(1, await database.CountAsync("guest_credentials"));
    }

    private static GuestCredentialRecord Record(Guid playerId, DateTimeOffset now) =>
        new(Guid.NewGuid(), playerId, SHA256.HashData(RandomNumberGenerator.GetBytes(32)), now, now, now.AddDays(90));
}
