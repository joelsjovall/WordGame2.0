using System.Text.Json;
using WordGame.Application.Accounts;

namespace WordGame.Infrastructure.Accounts;

// Development storage for the single-instance server. Writes replace one complete snapshot atomically.
public sealed class JsonPlayerAccountStore(string path) : IPlayerAccountStore
{
    private readonly string path = Path.GetFullPath(path);
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task<PlayerAccount?> GetByPlayerIdAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try { return (await ReadAsync(cancellationToken)).FirstOrDefault(account => account.PlayerId == playerId); }
        finally { gate.Release(); }
    }

    public async Task<PlayerAccount?> GetByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try { return (await ReadAsync(cancellationToken)).FirstOrDefault(account => account.NormalizedUsername == normalizedUsername); }
        finally { gate.Release(); }
    }

    public async Task<IReadOnlyList<PlayerAccount>> GetPendingDeletionAsync(CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try { return (await ReadAsync(cancellationToken)).Where(account => account.DeletionPendingAt is not null).ToArray(); }
        finally { gate.Release(); }
    }

    public async Task<bool> DisplayNameTakenAsync(string normalizedDisplayName, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try { return (await ReadAsync(cancellationToken)).Any(existing => Taken(existing, normalizedDisplayName)); }
        finally { gate.Release(); }
    }

    public async Task<PlayerAccount?> GetByDisplayNameAsync(string normalizedDisplayName, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try { return (await ReadAsync(cancellationToken)).FirstOrDefault(account => Taken(account, normalizedDisplayName)); }
        finally { gate.Release(); }
    }

    private static bool Taken(PlayerAccount account, string? normalizedDisplayName) =>
        normalizedDisplayName is not null && account.DisplayName is not null &&
        DisplayNames.Normalize(account.DisplayName) == normalizedDisplayName;

    public async Task<bool> TryCreateAsync(PlayerAccount account, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var accounts = await ReadAsync(cancellationToken);
            if (accounts.Any(existing => existing.Id == account.Id || existing.PlayerId == account.PlayerId ||
                existing.NormalizedUsername == account.NormalizedUsername ||
                Taken(existing, account.DisplayName is null ? null : DisplayNames.Normalize(account.DisplayName)))) { return false; }
            accounts.Add(account);
            await WriteAsync(accounts, cancellationToken);
            return true;
        }
        finally { gate.Release(); }
    }

    public async Task<bool> TryReplaceAsync(PlayerAccount account, long expectedVersion, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var accounts = await ReadAsync(cancellationToken);
            var index = accounts.FindIndex(existing => existing.Id == account.Id && existing.Version == expectedVersion);
            if (index < 0 || accounts[index].DeletionPendingAt is not null || account.Version != expectedVersion + 1 ||
                accounts.Any(existing => existing.Id != account.Id && (existing.NormalizedUsername == account.NormalizedUsername ||
                    Taken(existing, account.DisplayName is null ? null : DisplayNames.Normalize(account.DisplayName)))))
            { return false; }
            accounts[index] = account;
            await WriteAsync(accounts, cancellationToken);
            return true;
        }
        finally { gate.Release(); }
    }

    public async Task<bool> TryMovePlayerAsync(PlayerAccount account, Guid previousPlayerId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var accounts = await ReadAsync(cancellationToken);
            var index = accounts.FindIndex(existing => existing.Id == account.Id && existing.Version == expectedVersion &&
                existing.PlayerId == previousPlayerId);
            if (index < 0 || accounts[index].DeletionPendingAt is not null || account.Version != expectedVersion + 1 ||
                accounts.Any(existing => existing.Id != account.Id && existing.PlayerId == account.PlayerId))
            { return false; }
            accounts[index] = account;
            await WriteAsync(accounts, cancellationToken);
            return true;
        }
        finally { gate.Release(); }
    }

    public async Task<bool> TryDeleteAsync(Guid accountId, long expectedVersion, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var accounts = await ReadAsync(cancellationToken);
            if (accounts.RemoveAll(account => account.Id == accountId && account.Version == expectedVersion &&
                account.DeletionPendingAt is not null) != 1)
            { return false; }
            await WriteAsync(accounts, cancellationToken);
            return true;
        }
        finally { gate.Release(); }
    }

    private async Task<List<PlayerAccount>> ReadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(path)) { return []; }
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return await JsonSerializer.DeserializeAsync<List<PlayerAccount>>(stream, cancellationToken: cancellationToken)
            ?? throw new InvalidDataException("The account file is empty.");
    }

    private async Task WriteAsync(List<PlayerAccount> accounts, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, accounts, cancellationToken: cancellationToken);
                stream.Flush(flushToDisk: true);
            }
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) { File.Delete(temporary); } }
    }
}
