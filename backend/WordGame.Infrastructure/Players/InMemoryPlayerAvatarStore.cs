using System.Collections.Concurrent;
using WordGame.Application.Accounts;

namespace WordGame.Infrastructure.Players;

// Development and test storage when no database is configured; production always uses PostgreSQL.
public sealed class InMemoryPlayerAvatarStore : IPlayerAvatarStore
{
    private readonly ConcurrentDictionary<Guid, PlayerAvatar> avatars = new();

    public Task<IReadOnlyDictionary<Guid, PlayerAvatar>> GetAsync(IReadOnlyCollection<Guid> playerIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, PlayerAvatar>>(playerIds.Distinct()
            .Where(avatars.ContainsKey).ToDictionary(id => id, id => avatars[id]));

    public Task SetAsync(Guid playerId, PlayerAvatar avatar, CancellationToken cancellationToken = default)
    {
        avatars[playerId] = avatar;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        avatars.TryRemove(playerId, out _);
        return Task.CompletedTask;
    }
}
