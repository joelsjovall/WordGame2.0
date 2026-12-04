using System.Buffers.Text;
using System.Security.Cryptography;
using Npgsql;
using WordGame.Application.Sessions;
using WordGame.Infrastructure.Database;
using WordGame.Infrastructure.Sessions;

namespace WordGame.Infrastructure.Tests;

public sealed class AuthSessionPostgresTests
{
    [PostgresFact]
    public async Task SessionsPersistOnlyAHashCreateTheGuestPlayerAndSurviveARestart()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var repository = new PostgresAuthSessionRepository(database.DataSource);
        var playerId = Guid.NewGuid();
        IssuedGuestSession guest, account;
        using (var store = new GuestSessionStore(repository, TimeProvider.System))
        {
            guest = await store.IssueAsync(playerId, PlayerSessionKind.Guest);
            account = await store.IssueAsync(playerId, PlayerSessionKind.Account, new SessionIssueOptions(false, "Chrome on Windows"));
        }
        Assert.Equal(2, await database.CountAsync("auth_sessions"));
        Assert.Equal(1, await database.CountAsync($"players WHERE id = '{playerId}'"));
        await using (var command = database.DataSource.CreateCommand("SELECT secret_hash FROM auth_sessions WHERE kind = 'guest'"))
        {
            var stored = (byte[])(await command.ExecuteScalarAsync())!;
            var secret = Base64Url.DecodeFromChars(guest.Credential);
            Assert.Equal(SHA256.HashData(secret), stored);
            Assert.NotEqual(secret, stored);
        }
        using var restarted = new GuestSessionStore(new PostgresAuthSessionRepository(database.DataSource), TimeProvider.System);
        Assert.Equal(playerId, (await restarted.AuthenticateAsync(guest.Credential))!.Session.PlayerId);
        var resumed = (await restarted.AuthenticateAsync(account.Credential))!;
        Assert.Equal(PlayerSessionKind.Account, resumed.Session.Kind);
        Assert.False(resumed.Persistent);
        var listed = await restarted.ListAsync(playerId);
        Assert.Equal(2, listed.Count);
        Assert.Contains(listed, session => session.DeviceLabel == "Chrome on Windows");
    }

    [PostgresFact]
    public async Task RevocationSlidingExpiryRevalidationAndPurgeAreStored()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var repository = new PostgresAuthSessionRepository(database.DataSource);
        var now = DateTimeOffset.UtcNow;
        var playerId = Guid.NewGuid();
        var first = Record(playerId, now);
        var second = Record(playerId, now) with { Kind = PlayerSessionKind.Account, AbsoluteExpiresAt = now.AddDays(1) };
        var other = Record(Guid.NewGuid(), now);
        foreach (var record in new[] { first, second, other }) { await repository.CreateAsync(record); }

        await repository.TouchAsync(other.Id, now.AddDays(10), now.AddDays(100));
        Assert.Equal(now.AddDays(100).UtcTicks / 10, (await repository.FindActiveAsync(other.SecretHash, now.AddDays(95)))!.ExpiresAt.UtcTicks / 10);
        Assert.Null(await repository.FindActiveAsync(first.SecretHash, now.AddDays(90)));
        Assert.Equal(new HashSet<Guid> { first.Id, second.Id, other.Id }, await repository.ActiveIdsAsync([first.Id, second.Id, other.Id], now));

        await repository.RevokeAllAsync(playerId, now, SessionRevocationReason.PasswordChanged);
        Assert.Null(await repository.FindActiveAsync(first.SecretHash, now));
        Assert.Null(await repository.FindActiveAsync(second.SecretHash, now));
        Assert.Equal(new HashSet<Guid> { other.Id }, await repository.ActiveIdsAsync([first.Id, second.Id, other.Id], now));
        Assert.Equal(2, await database.CountAsync("auth_sessions WHERE revoked_reason = 'PasswordChanged'"));
        await repository.RevokeAsync(other.Id, now, SessionRevocationReason.GuestReset);
        Assert.Null(await repository.FindActiveAsync(other.SecretHash, now));

        // Revoked guest credentials go at once; account sessions are kept for 30 days after they end.
        await repository.PurgeAsync(now);
        Assert.Equal(1, await database.CountAsync("auth_sessions"));
        await repository.PurgeAsync(now.AddDays(31));
        Assert.Equal(0, await database.CountAsync("auth_sessions"));
        Assert.Equal(2, await database.CountAsync("players"));
    }

    [PostgresFact]
    public async Task MigrationKeepsExistingGuestCredentialsAndTheSchemaRejectsInvalidRows()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var repository = new PostgresAuthSessionRepository(database.DataSource);
        var record = Record(Guid.NewGuid(), DateTimeOffset.UtcNow);
        await repository.CreateAsync(record);
        await Assert.ThrowsAsync<PostgresException>(() => repository.CreateAsync(record with { Id = Guid.NewGuid() }));
        await Assert.ThrowsAsync<PostgresException>(() => repository.CreateAsync(Record(Guid.NewGuid(), DateTimeOffset.UtcNow) with
        { SecretHash = new byte[1] }));
        await Assert.ThrowsAsync<PostgresException>(() => database.ExecuteAsync(
            $"UPDATE auth_sessions SET kind = 'admin' WHERE id = '{record.Id}'"));
        await Assert.ThrowsAsync<PostgresException>(() => database.ExecuteAsync(
            $"INSERT INTO auth_sessions (id, player_id, kind, persistent, secret_hash, created_at, last_seen_at, expires_at) VALUES ('{Guid.NewGuid()}', '{Guid.NewGuid()}', 'guest', true, '\\x{new string('0', 64)}', now(), now(), now())"));
        Assert.Equal(1, await database.CountAsync("auth_sessions"));
    }

    [PostgresFact]
    public async Task Migration5RenamesGuestCredentialsWithoutLosingRows()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        var throughFour = SchemaMigrator.Migrations.Where(migration => migration.Version <= 4).ToArray();
        foreach (var migration in throughFour) { await database.ExecuteAsync(migration.Sql); }
        var playerId = Guid.NewGuid();
        await database.ExecuteAsync($"INSERT INTO players (id) VALUES ('{playerId}')");
        await database.ExecuteAsync($"""
            INSERT INTO guest_credentials (id, player_id, secret_hash, created_at, last_used_at, expires_at)
            VALUES ('{Guid.NewGuid()}', '{playerId}', '\x{new string('a', 64)}', now(), now(), now() + interval '90 days')
            """);
        await database.ExecuteAsync(SchemaMigrator.Migrations.Single(migration => migration.Version == 5).Sql);
        Assert.Equal(1, await database.CountAsync("auth_sessions WHERE kind = 'guest' AND persistent AND absolute_expires_at IS NULL"));
    }

    private static AuthSessionRecord Record(Guid playerId, DateTimeOffset now) =>
        new(Guid.NewGuid(), playerId, PlayerSessionKind.Guest, true, SHA256.HashData(RandomNumberGenerator.GetBytes(32)),
            now, now, now.AddDays(90), null, null);
}
