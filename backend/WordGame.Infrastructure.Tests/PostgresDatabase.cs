using Npgsql;

namespace WordGame.Infrastructure.Tests;

// Runs only when WORDGAME_TEST_POSTGRES names a server where the user may create databases. CI always sets it.
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(PostgresDatabase.ServerConnection))
        {
            Skip = "Set WORDGAME_TEST_POSTGRES to run PostgreSQL integration tests.";
        }
    }
}

// A throwaway database per test, dropped afterwards.
public sealed class PostgresDatabase : IAsyncDisposable
{
    internal static string? ServerConnection => Environment.GetEnvironmentVariable("WORDGAME_TEST_POSTGRES");

    private readonly string name = $"wordgame_test_{Guid.NewGuid():N}";

    private PostgresDatabase() { }

    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public static async Task<PostgresDatabase> CreateAsync()
    {
        var database = new PostgresDatabase();
        await ExecuteOnServerAsync($"CREATE DATABASE {database.name}");
        database.DataSource = NpgsqlDataSource.Create(
            new NpgsqlConnectionStringBuilder(ServerConnection) { Database = database.name }.ConnectionString);
        return database;
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var command = DataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<long> CountAsync(string table)
    {
        await using var command = DataSource.CreateCommand($"SELECT count(*) FROM {table}");
        return (long)(await command.ExecuteScalarAsync() ?? 0L);
    }

    public async ValueTask DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await ExecuteOnServerAsync($"DROP DATABASE IF EXISTS {name} WITH (FORCE)");
    }

    private static async Task ExecuteOnServerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ServerConnection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
