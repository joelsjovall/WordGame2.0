namespace WordGame.Application.Statistics;

// A match ID is the durable idempotency key; implementations must never replace a recorded result.
public interface IOnlineStatisticsStore
{
    Task RecordAsync(OnlineMatchHistory match, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OnlineMatchHistory>> GetHistoryAsync(Guid playerId, CancellationToken cancellationToken = default);
    // Keyset page ordered by (CompletedAt DESC, MatchId DESC); `before` is the last match of the previous page.
    Task<IReadOnlyList<OnlineMatchHistory>> GetHistoryPageAsync(Guid playerId, OnlineHistoryCursor? before, int limit,
        CancellationToken cancellationToken = default);
    Task AnonymizePlayerAsync(Guid playerId, CancellationToken cancellationToken = default);
}

// Party history (player-identity.md §7): same contract, separate storage, 2–4 participants per match.
public interface IPartyHistoryStore
{
    Task RecordAsync(OnlineMatchHistory match, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OnlineMatchHistory>> GetHistoryAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OnlineMatchHistory>> GetHistoryPageAsync(Guid playerId, OnlineHistoryCursor? before, int limit,
        CancellationToken cancellationToken = default);
    Task AnonymizePlayerAsync(Guid playerId, CancellationToken cancellationToken = default);
}

public readonly record struct OnlineHistoryCursor(DateTimeOffset CompletedAt, Guid MatchId);
