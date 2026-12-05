using WordGame.Application.Friends;

namespace WordGame.Infrastructure.Friends;

// Development and test storage when no database is configured; production always uses PostgreSQL.
public sealed class InMemoryFriendStore : IFriendStore
{
    private readonly object gate = new();
    private readonly List<FriendLink> links = [];

    public Task<IReadOnlyList<FriendLink>> GetAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            return Task.FromResult<IReadOnlyList<FriendLink>>(
                links.Where(link => link.PlayerId == playerId || link.OtherPlayerId == playerId).ToArray());
        }
    }

    public Task<T> UpdatePairAsync<T>(Guid a, Guid b, Func<IReadOnlyList<FriendLink>, (FriendChange Change, T Result)> update,
        CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            var pair = links.Where(link => link.PlayerId == a && link.OtherPlayerId == b
                || link.PlayerId == b && link.OtherPlayerId == a).ToArray();
            var (change, result) = update(pair);
            foreach (var removed in change.Remove) { links.Remove(removed); }
            links.AddRange(change.Add);
            return Task.FromResult(result);
        }
    }

    public Task MovePlayerAsync(Guid fromPlayerId, Guid toPlayerId, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            for (var index = 0; index < links.Count; index++)
            {
                var link = links[index];
                if (link.PlayerId == fromPlayerId) { links[index] = link = link with { PlayerId = toPlayerId }; }
                if (link.OtherPlayerId == fromPlayerId) { links[index] = link with { OtherPlayerId = toPlayerId }; }
            }
        }
        return Task.CompletedTask;
    }

    public Task RemovePlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        lock (gate) { links.RemoveAll(link => link.PlayerId == playerId || link.OtherPlayerId == playerId); }
        return Task.CompletedTask;
    }
}
