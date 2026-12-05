using System.Text.Json;
using WordGame.Application.Statistics;

namespace WordGame.Infrastructure.Statistics;

// Immutable per-match records avoid aggregate read/modify/write races. Suitable for the single-instance launch.
// Party history uses a separate instance and directory.
public sealed class JsonOnlineStatisticsStore(string directory) : IOnlineStatisticsStore, IPartyHistoryStore
{
    private readonly string directory = Path.GetFullPath(directory);
    private readonly SemaphoreSlim gate = new(1, 1);
    private string DeletedPath => Path.Combine(directory, ".deleted-players");

    public async Task RecordAsync(OnlineMatchHistory match, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(directory);
            foreach (var deleted in await ReadDeletedAsync(cancellationToken)) { match = match.AnonymizePlayer(deleted); }
            var destination = Path.Combine(directory, $"{match.MatchId:D}.json");
            if (File.Exists(destination)) { return; }
            var temporary = Path.Combine(directory, $"{match.MatchId:D}.{Guid.NewGuid():N}.tmp");
            try
            {
                await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
                {
                    await JsonSerializer.SerializeAsync(stream, match, cancellationToken: cancellationToken);
                    stream.Flush(flushToDisk: true);
                }
                cancellationToken.ThrowIfCancellationRequested();
                try { File.Move(temporary, destination, overwrite: false); }
                catch (IOException) when (File.Exists(destination)) { /* A concurrent writer already recorded this match. */ }
            }
            finally { if (File.Exists(temporary)) { File.Delete(temporary); } }
        }
        finally { gate.Release(); }
    }

    public async Task<IReadOnlyList<OnlineMatchHistory>> GetHistoryAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var matches = new List<OnlineMatchHistory>();
            if (!Directory.Exists(directory)) { return matches; }
            var deleted = await ReadDeletedAsync(cancellationToken);
            foreach (var path in Directory.EnumerateFiles(directory, "*.json"))
            {
                if (!Guid.TryParse(Path.GetFileNameWithoutExtension(path), out _)) { continue; }
                await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                var match = await JsonSerializer.DeserializeAsync<OnlineMatchHistory>(stream, cancellationToken: cancellationToken)
                    ?? throw new InvalidDataException("A stored Online match is empty.");
                foreach (var deletedPlayer in deleted) { match = match.AnonymizePlayer(deletedPlayer); }
                if (match.Players.Any(player => player.PlayerId == playerId)) { matches.Add(match); }
            }
            return matches.OrderByDescending(match => match.CompletedAt).ThenBy(match => match.MatchId).ToArray();
        }
        finally { gate.Release(); }
    }

    public async Task<IReadOnlyList<OnlineMatchHistory>> GetHistoryPageAsync(Guid playerId, OnlineHistoryCursor? before, int limit,
        CancellationToken cancellationToken = default) =>
        (await GetHistoryAsync(playerId, cancellationToken))
            .OrderByDescending(match => match.CompletedAt).ThenByDescending(match => match.MatchId)
            .Where(match => before is not { } cursor || match.CompletedAt < cursor.CompletedAt ||
                (match.CompletedAt == cursor.CompletedAt && match.MatchId.CompareTo(cursor.MatchId) < 0))
            .Take(limit).ToArray();

    public async Task AnonymizePlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(directory);
            var deleted = await ReadDeletedAsync(cancellationToken);
            if (deleted.Add(playerId))
            {
                var temporary = DeletedPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(deleted), cancellationToken);
                    File.Move(temporary, DeletedPath, overwrite: true);
                }
                finally { if (File.Exists(temporary)) { File.Delete(temporary); } }
            }
            foreach (var path in Directory.EnumerateFiles(directory, "*.json"))
            {
                if (!Guid.TryParse(Path.GetFileNameWithoutExtension(path), out _)) { continue; }
                await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                var match = await JsonSerializer.DeserializeAsync<OnlineMatchHistory>(stream, cancellationToken: cancellationToken)
                    ?? throw new InvalidDataException("A stored Online match is empty.");
                if (!match.Players.Any(player => player.PlayerId == playerId)) { continue; }
                await stream.DisposeAsync();
                var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(match.AnonymizePlayer(playerId)), cancellationToken);
                    File.Move(temporary, path, overwrite: true);
                }
                finally { if (File.Exists(temporary)) { File.Delete(temporary); } }
            }
        }
        finally { gate.Release(); }
    }

    private async Task<HashSet<Guid>> ReadDeletedAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(DeletedPath)) { return []; }
        await using var stream = File.OpenRead(DeletedPath);
        return await JsonSerializer.DeserializeAsync<HashSet<Guid>>(stream, cancellationToken: cancellationToken)
            ?? throw new InvalidDataException("The deleted player file is empty.");
    }
}
