using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WordGame.Application.Accounts;
using WordGame.Application.Statistics;
using WordGame.Domain;
using WordGame.Infrastructure.Accounts;
using WordGame.Infrastructure.Database;
using WordGame.Infrastructure.Players;
using WordGame.Infrastructure.Statistics;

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
    public async Task AvatarMigrationCopiesTheClosestPixelAvatarAndKeepsAccountData()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await database.ExecuteAsync(SchemaMigrator.Migrations[0].Sql);
        var withAvatar = Account();
        var without = Account();
        const string legacy = """{"CreatedAt":"2026-11-01T10:00:00+00:00","Avatar":{"Color":"sky","Eyes":"wink","Hair":"spiky","Mouth":"grin"}}""";
        await database.ExecuteAsync($"""
            INSERT INTO player_accounts (id, player_id, username_normalized, version, data) VALUES
                ('{withAvatar.Id}', '{withAvatar.PlayerId}', 'FIRST', 0, '{legacy}'),
                ('{without.Id}', '{without.PlayerId}', 'SECOND', 0, '{LegacyAccountJson}');
            """);

        await SchemaMigrator.ApplyAsync(database.DataSource);

        var avatars = await new PostgresPlayerAvatarStore(database.DataSource).GetAsync([withAvatar.PlayerId, without.PlayerId]);
        Assert.Equal(new PlayerAvatar("#F2B48C", "#5B3A29", "#4D9DFF", "mohawk", "none"), Assert.Single(avatars).Value);
        Assert.Equal(withAvatar.PlayerId, avatars.Keys.Single());
        Assert.Equal(1, await database.CountAsync("player_accounts WHERE data->'Avatar'->>'Color' = 'sky'"));
    }

    [PostgresFact]
    public async Task OnlineHistoryKeepsRecordedRoundsAndAnonymizesThem()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var store = new PostgresOnlineStatisticsStore(database.DataSource);
        var (me, opponent) = (Guid.NewGuid(), Guid.NewGuid());
        var round = new RecordedRound(1, "Capitals", me, 2, true, opponent, ChallengeOutcome.Failed, 1,
            [new RecordedWord("Oslo", WordSubmissionStatus.Accepted), new RecordedWord("Nope", WordSubmissionStatus.Rejected)],
            [new RecordedRoundPoints(opponent, 10)]);
        var match = new OnlineMatchHistory(Guid.NewGuid(), DateTimeOffset.UtcNow, MatchEndReason.Completed,
            [new OnlinePlayerResult(me, "Me", 0, false, false, 0, 0), new OnlinePlayerResult(opponent, "Them", 10, true, false, 1, 0)],
            DateTimeOffset.UtcNow.AddMinutes(-4), [round]);
        await store.RecordAsync(match);

        var stored = Assert.Single(await store.GetHistoryAsync(me));
        Assert.Equal(round.Words, stored.Rounds![0].Words);
        Assert.Equal(round.Points, stored.Rounds[0].Points);
        await store.AnonymizePlayerAsync(opponent);
        var anonymized = Assert.Single(await store.GetHistoryAsync(me)).Rounds![0];
        Assert.Equal((Guid.Empty, Guid.Empty), (anonymized.CallerId, anonymized.Points[0].PlayerId));
    }

    [PostgresFact]
    public async Task AvatarStoreWritesOnlyTheGivenPlayer()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var store = new PostgresPlayerAvatarStore(database.DataSource);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        var avatar = new PlayerAvatar("#7BD389", "#FF5D8F", "#2B2B2B", "long", "crown");

        await store.SetAsync(first, avatar);
        await store.SetAsync(first, avatar with { Hat = "cap" });

        Assert.Equal(avatar with { Hat = "cap" }, (await store.GetAsync([first, second]))[first]);
        Assert.False((await store.GetAsync([second])).ContainsKey(second));
        await store.RemoveAsync(first);
        Assert.Empty(await store.GetAsync([first]));
        Assert.Equal(1, await database.CountAsync($"players WHERE id = '{first}'"));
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
    public async Task HistoryPagesFollowTheKeysetWithoutGapsOrDuplicates()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var store = new PostgresOnlineStatisticsStore(database.DataSource);
        var player = Guid.NewGuid();
        var start = DateTimeOffset.UtcNow.AddDays(-1);
        var ids = new List<Guid>();
        for (var index = 0; index < 7; index++)
        {
            var match = new OnlineMatchHistory(Guid.NewGuid(), start.AddMinutes(index / 2), MatchEndReason.Completed,
                [new OnlinePlayerResult(player, "Me", 1, true, false, 0, 0), new OnlinePlayerResult(Guid.NewGuid(), "Other", 0, false, false, 0, 0)]);
            ids.Add(match.MatchId);
            await store.RecordAsync(match);
        }
        await store.RecordAsync(new OnlineMatchHistory(Guid.NewGuid(), start, MatchEndReason.Completed,
            [new OnlinePlayerResult(Guid.NewGuid(), "A", 1, true, false, 0, 0), new OnlinePlayerResult(Guid.NewGuid(), "B", 0, false, false, 0, 0)]));

        var seen = new List<OnlineMatchHistory>();
        OnlineHistoryCursor? cursor = null;
        while (true)
        {
            var page = await store.GetHistoryPageAsync(player, cursor, 3);
            seen.AddRange(page);
            if (page.Count < 3) { break; }
            cursor = new OnlineHistoryCursor(page[^1].CompletedAt, page[^1].MatchId);
        }
        Assert.Equal(ids.Order(), seen.Select(match => match.MatchId).Order());
        Assert.Equal(seen.Count, seen.Select(match => match.MatchId).Distinct().Count());
        Assert.Equal(seen.Select(match => match.CompletedAt).OrderDescending(), seen.Select(match => match.CompletedAt));
    }

    [PostgresFact]
    public async Task PartyHistoryIsIdempotentParticipantOnlyAndAnonymizedOnDeletion()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var store = new PostgresPartyHistoryStore(database.DataSource);
        Guid alice = Guid.NewGuid(), bob = Guid.NewGuid(), carol = Guid.NewGuid();
        var match = new OnlineMatchHistory(Guid.NewGuid(), DateTimeOffset.UtcNow, MatchEndReason.Completed,
            [new OnlinePlayerResult(alice, "Alice", 5, true, false, 1, 0), new OnlinePlayerResult(bob, "Bob", 3, false, false, 0, 1),
             new OnlinePlayerResult(carol, "Carol", 1, false, false, 0, 0)]);
        await store.RecordAsync(match);
        await Task.WhenAll(store.RecordAsync(match with { Reason = MatchEndReason.Forfeit }), store.RecordAsync(match));

        foreach (var participant in new[] { alice, bob, carol })
        {
            Assert.Equal(MatchEndReason.Completed, Assert.Single(await store.GetHistoryPageAsync(participant, null, 10)).Reason);
        }
        Assert.Empty(await store.GetHistoryAsync(Guid.NewGuid()));
        Assert.Empty(await store.GetHistoryPageAsync(alice, new OnlineHistoryCursor(match.CompletedAt, match.MatchId), 10));

        await store.AnonymizePlayerAsync(alice);
        Assert.Empty(await store.GetHistoryAsync(alice));
        var anonymized = Assert.Single(await store.GetHistoryAsync(bob));
        Assert.DoesNotContain(anonymized.Players, player => player.PlayerId == alice || player.DisplayName == "Alice");
        Assert.Contains(anonymized.Players, player => player.DisplayName == "Deleted player" && player.Score == 5);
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

    [PostgresFact]
    public async Task ReplacingAnAccountKeepsThePublicDisplayNameUniqueAndInStep()
    {
        await using var database = await PostgresDatabase.CreateAsync();
        await SchemaMigrator.ApplyAsync(database.DataSource);
        var store = new PostgresPlayerAccountStore(database.DataSource);
        var ada = Account() with { DisplayName = "Ada" };
        var bob = Account() with { Username = "Bob", NormalizedUsername = "BOB", DisplayName = "Bob" };
        Assert.True(await store.TryCreateAsync(ada));
        Assert.True(await store.TryCreateAsync(bob));

        var renamed = ada with { DisplayName = "Countess", DisplayNameChangedAt = DateTimeOffset.UtcNow, Version = 1 };
        Assert.True(await store.TryReplaceAsync(renamed, 0));
        Assert.True(await store.DisplayNameTakenAsync("COUNTESS"));
        Assert.False(await store.DisplayNameTakenAsync("ADA"));
        // The unique index rejects a taken name and leaves the account unchanged.
        Assert.False(await store.TryReplaceAsync(bob with { DisplayName = "countess", Version = 1 }, 0));
        Assert.Equal("Bob", (await store.GetByPlayerIdAsync(bob.PlayerId))!.DisplayName);
        Assert.Equal(0, (await store.GetByPlayerIdAsync(bob.PlayerId))!.Version);
    }

    private static PlayerAccount Account() => new(Guid.NewGuid(), Guid.NewGuid(), "Ada", "ADA", "hash",
        DateTimeOffset.Parse("2026-11-01T10:00:00+00:00", System.Globalization.CultureInfo.InvariantCulture),
        [new RecoveryCodeHash("code", DateTimeOffset.MaxValue)], null, 0);
}
