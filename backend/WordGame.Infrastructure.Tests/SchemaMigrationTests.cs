using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WordGame.Application.Accounts;
using WordGame.Infrastructure.Accounts;
using WordGame.Infrastructure.Database;

namespace WordGame.Infrastructure.Tests;

public sealed class SchemaMigrationTests
{
    private const string EmptyJson = "{}";
    private const string LegacyAccountJson = """{"CreatedAt":"2026-11-01T10:00:00+00:00"}""";

    [Fact]
    public void EmbeddedMigrationsAreOrderedFromTheBaseline()
    {
        Assert.Equal(Enumerable.Range(1, SchemaMigrator.Migrations.Count), SchemaMigrator.Migrations.Select(migration => migration.Version));
        Assert.Equal("0001_baseline", SchemaMigrator.Migrations[0].Name);
    }

    [PostgresFact]
    public async Task MigrationsApplyToAnEmptyDatabaseAndAreIdempotent()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        Assert.Equal(SchemaMigrator.Migrations.Count, (await SchemaMigrator.PendingAsync(database.DataSource)).Count);

        await SchemaMigrator.ApplyAsync(database.DataSource);
        await SchemaMigrator.ApplyAsync(database.DataSource);

        Assert.Empty(await SchemaMigrator.PendingAsync(database.DataSource));
        Assert.Equal(SchemaMigrator.Migrations.Count, await database.CountAsync("schema_migrations"));
    }

    [PostgresFact]
    public async Task MigrationsKeepExistingRowsAndBackfillAccountPlayers()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        // The schema the stores created at runtime before versioned migrations existed.
        await database.ExecuteAsync(SchemaMigrator.Migrations[0].Sql);
        var account = Account();
        await database.ExecuteAsync($"""
            INSERT INTO player_accounts (id, player_id, username_normalized, version, data)
            VALUES ('{account.Id}', '{account.PlayerId}', 'LEGACY', 0, '{LegacyAccountJson}');
            INSERT INTO online_match_history (match_id, completed_at, player_one, player_two, result)
            VALUES ('{Guid.NewGuid()}', now(), '{account.PlayerId}', '{Guid.NewGuid()}', '{EmptyJson}');
            INSERT INTO deleted_players (player_id) VALUES ('{Guid.NewGuid()}');
            """);

        await SchemaMigrator.ApplyAsync(database.DataSource);

        Assert.Equal(1, await database.CountAsync("player_accounts"));
        Assert.Equal(1, await database.CountAsync("online_match_history"));
        Assert.Equal(1, await database.CountAsync("deleted_players"));
        Assert.Equal(1, await database.CountAsync($"players WHERE id = '{account.PlayerId}' AND created_at = '2026-11-01T10:00:00+00:00'"));
    }

    [PostgresFact]
    public async Task ConstraintsKeepPlayersAndAccountsOneToOneAndDisplayNamesUnique()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await database.ExecuteAsync($"""
            INSERT INTO players (id, display_name, normalized_display_name) VALUES ('{first}', 'Ada', 'ADA');
            INSERT INTO players (id) VALUES ('{second}'), ('{Guid.NewGuid()}');
            INSERT INTO player_accounts (id, player_id, username_normalized, version, data)
            VALUES ('{Guid.NewGuid()}', '{first}', 'FIRST', 0, '{EmptyJson}');
            """);

        await AssertViolationAsync(database, PostgresErrorCodes.UniqueViolation,
            $"UPDATE players SET display_name = 'ada', normalized_display_name = 'ADA' WHERE id = '{second}'");
        await AssertViolationAsync(database, PostgresErrorCodes.UniqueViolation, $"""
            INSERT INTO player_accounts (id, player_id, username_normalized, version, data)
            VALUES ('{Guid.NewGuid()}', '{first}', 'OTHER', 0, '{EmptyJson}')
            """);
        await AssertViolationAsync(database, PostgresErrorCodes.ForeignKeyViolation, $"""
            INSERT INTO player_accounts (id, player_id, username_normalized, version, data)
            VALUES ('{Guid.NewGuid()}', '{Guid.NewGuid()}', 'ORPHAN', 0, '{EmptyJson}')
            """);
        await AssertViolationAsync(database, PostgresErrorCodes.CheckViolation,
            $"UPDATE players SET display_name = 'Bob' WHERE id = '{second}'");
    }

    [PostgresFact]
    public async Task AccountStoreClaimsTheDisplayNameAtomicallyAndRollsBackOnAConflict()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var store = new PostgresPlayerAccountStore(database.DataSource);
        var first = Account() with { DisplayName = "Ada Lovelace" };
        Assert.True(await store.TryCreateAsync(first));
        Assert.True(await store.DisplayNameTakenAsync("ADA LOVELACE"));
        Assert.Equal("Ada Lovelace", (await store.GetByPlayerIdAsync(first.PlayerId))?.DisplayName);

        var second = Account() with { Username = "Other", NormalizedUsername = "OTHER", DisplayName = "ada lovelace" };
        Assert.False(await store.TryCreateAsync(second));
        Assert.Null(await store.GetByPlayerIdAsync(second.PlayerId));
        Assert.Equal(1, await database.CountAsync("player_accounts"));
        Assert.Equal(1, await database.CountAsync("players"));
    }

    [PostgresFact]
    public async Task AccountStoreMovesToTheGuestPlayerWithItsDisplayNameOnceAndAtomically()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var store = new PostgresPlayerAccountStore(database.DataSource);
        var account = Account() with { DisplayName = "Ada Lovelace" };
        var other = Account() with { Username = "Other", NormalizedUsername = "OTHER", DisplayName = "Other Name" };
        Assert.True(await store.TryCreateAsync(account));
        Assert.True(await store.TryCreateAsync(other));
        var guestPlayer = Guid.NewGuid();

        var moved = account with { PlayerId = guestPlayer, Version = 1 };
        Assert.True(await store.TryMovePlayerAsync(moved, account.PlayerId, 0));
        Assert.Equal(account.Id, (await store.GetByPlayerIdAsync(guestPlayer))?.Id);
        Assert.Null(await store.GetByPlayerIdAsync(account.PlayerId));
        Assert.Equal(1, await database.CountAsync($"players WHERE id = '{guestPlayer}' AND normalized_display_name = 'ADA LOVELACE'"));
        Assert.Equal(1, await database.CountAsync($"players WHERE id = '{account.PlayerId}' AND display_name IS NULL"));

        // A repeated or stale move, or a move onto a player that belongs to another account, changes nothing.
        Assert.False(await store.TryMovePlayerAsync(moved with { Version = 2 }, account.PlayerId, 1));
        Assert.False(await store.TryMovePlayerAsync(moved with { PlayerId = other.PlayerId, Version = 2 }, guestPlayer, 1));
        Assert.Equal(guestPlayer, (await store.GetByPlayerIdAsync(guestPlayer))?.PlayerId);
        Assert.Equal(1, await database.CountAsync($"players WHERE id = '{guestPlayer}' AND normalized_display_name = 'ADA LOVELACE'"));
    }

    [PostgresFact]
    public async Task AccountStoreCreatesThePlayerAndDeletionKeepsItWithoutAPublicName()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var store = new PostgresPlayerAccountStore(database.DataSource);
        var account = Account();

        Assert.True(await store.TryCreateAsync(account));
        Assert.False(await store.TryCreateAsync(account with { Id = Guid.NewGuid(), PlayerId = Guid.NewGuid() }));
        Assert.Equal(1, await database.CountAsync("players"));
        Assert.Equal(account.Id, (await store.GetByPlayerIdAsync(account.PlayerId))?.Id);

        await database.ExecuteAsync(
            $"UPDATE players SET display_name = 'Ada', normalized_display_name = 'ADA' WHERE id = '{account.PlayerId}'");
        var pending = account with { Version = 1, DeletionPendingAt = account.CreatedAt };
        Assert.True(await store.TryReplaceAsync(pending, 0));
        Assert.True(await store.TryDeleteAsync(account.Id, 1));

        Assert.Null(await store.GetByPlayerIdAsync(account.PlayerId));
        Assert.Equal(1, await database.CountAsync($"players WHERE id = '{account.PlayerId}' AND display_name IS NULL"));
    }

    [PostgresFact]
    public async Task DataProtectionKeyRingSurvivesAnApplicationRestart()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);

        var cookie = Provider(database.DataSource).CreateProtector("cookie").Protect("session");
        var restarted = Provider(database.DataSource).CreateProtector("cookie");

        Assert.Equal("session", restarted.Unprotect(cookie));
        Assert.Equal(1, await database.CountAsync("data_protection_keys"));
    }

    private static IDataProtectionProvider Provider(NpgsqlDataSource dataSource)
    {
        var services = new ServiceCollection();
        services.AddDataProtection().SetApplicationName("WordGame");
        services.Configure<KeyManagementOptions>(options => options.XmlRepository = new PostgresXmlRepository(dataSource));
        return services.BuildServiceProvider().GetRequiredService<IDataProtectionProvider>();
    }

    private static async Task AssertViolationAsync(PostgresDatabase database, string sqlState, string sql)
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(() => database.ExecuteAsync(sql));
        Assert.Equal(sqlState, exception.SqlState);
    }

    private static PlayerAccount Account() => new(Guid.NewGuid(), Guid.NewGuid(), "Ada", "ADA", "hash",
        DateTimeOffset.Parse("2026-11-01T10:00:00+00:00", System.Globalization.CultureInfo.InvariantCulture),
        [new RecoveryCodeHash("code", DateTimeOffset.MaxValue)], null, 0);
}
