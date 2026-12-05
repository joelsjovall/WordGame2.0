namespace WordGame.Api.Contracts.V1;

public sealed record OnlineStatisticsResponse(int MatchesPlayed, int Wins, int Losses, int Draws,
    double WinPercentage, int SuccessfulBluffChallenges, int FailedBluffChallenges);
public sealed record OnlineHistoryPlayerResponse(Guid PlayerId, string DisplayName, int Score, bool Won, bool Draw,
    int SuccessfulBluffChallenges, int FailedBluffChallenges);
public sealed record OnlineHistoryMatchResponse(Guid MatchId, DateTimeOffset CompletedAt, ApiMatchEndReason Reason,
    IReadOnlyList<OnlineHistoryPlayerResponse> Players);
public sealed record OnlineHistoryResponse(IReadOnlyList<OnlineHistoryMatchResponse> Items, int? NextOffset);

// F075 private profile (owner only). Rank is "unranked" until the ranking system (F040) exists; never fabricated.
public sealed record PlayerProfileResponse(Guid Id, string Kind, string? DisplayName, WordGame.Application.Accounts.PlayerAvatar Avatar,
    DateTimeOffset? MemberSince, PlayerRankResponse Rank, PlayerProgressionResponse Progression);
// F065: level and XP derived from recorded Online matches. LevelXp and NextLevelXp are total-XP thresholds;
// NextLevelXp is null at the maximum level. Separate from Rank.
public sealed record PlayerProgressionResponse(int Level, int Xp, int LevelXp, int? NextLevelXp);
// PATCH /api/v1/players/me: an allow-list of one field; unknown members are rejected by strict JSON.
public sealed record UpdatePlayerProfileRequest(string DisplayName);
public sealed record PlayerRankResponse(string Status);
// Minimal history entry: opponents appear only by public display name ("Deleted player" after deletion).
public sealed record PlayerMatchResponse(Guid MatchId, string Mode, DateTimeOffset FinishedAt, string Result, int Score,
    ApiMatchEndReason Reason, IReadOnlyList<MatchOpponentResponse> Opponents);
public sealed record MatchOpponentResponse(string DisplayName, int Score);
public sealed record PlayerMatchesResponse(IReadOnlyList<PlayerMatchResponse> Items, string? NextCursor);
// F063 match detail (participants only). Players are referenced by seat, never by PlayerId; Rounds is null for
// matches recorded before round data was stored, so the client shows a summary instead of inventing rounds.
public sealed record PlayerMatchDetailResponse(Guid MatchId, string Mode, string Result, ApiMatchEndReason Reason,
    DateTimeOffset? StartedAt, DateTimeOffset FinishedAt, IReadOnlyList<MatchDetailPlayerResponse> Players,
    IReadOnlyList<MatchDetailRoundResponse>? Rounds);
public sealed record MatchDetailPlayerResponse(int Seat, string DisplayName, int Score, bool IsYou, bool Won,
    WordGame.Application.Accounts.PlayerAvatar Avatar);
public sealed record MatchDetailRoundResponse(int Number, string CategoryName, int? BidderSeat, int Bid, bool Risk, int? CallerSeat,
    ApiChallengeOutcome Outcome, int AcceptedWordCount, IReadOnlyList<SubmittedWordResponse> Words,
    IReadOnlyList<MatchDetailPointsResponse> Points);
public sealed record MatchDetailPointsResponse(int Seat, int Points);
