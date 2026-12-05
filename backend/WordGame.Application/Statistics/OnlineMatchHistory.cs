using WordGame.Application.Sessions;
using WordGame.Domain;

namespace WordGame.Application.Statistics;

public sealed record OnlinePlayerResult(Guid PlayerId, string DisplayName, int Score, bool Won, bool Draw,
    int SuccessfulBluffChallenges, int FailedBluffChallenges);

// F063: what was recorded for one completed round. Words are game content, kept as long as the match record.
public sealed record RecordedWord(string Text, WordSubmissionStatus Status);
public sealed record RecordedRoundPoints(Guid PlayerId, int Points);
public sealed record RecordedRound(int Number, string CategoryName, Guid BidderId, int Bid, bool Risk, Guid CallerId,
    ChallengeOutcome Outcome, int AcceptedWordCount, IReadOnlyList<RecordedWord> Words, IReadOnlyList<RecordedRoundPoints> Points);

// StartedAt and Rounds exist only for Online matches recorded after F063; older records keep a summary (null).
public sealed record OnlineMatchHistory(Guid MatchId, DateTimeOffset CompletedAt, MatchEndReason Reason,
    IReadOnlyList<OnlinePlayerResult> Players, DateTimeOffset? StartedAt = null, IReadOnlyList<RecordedRound>? Rounds = null)
{
    public OnlineMatchHistory AnonymizePlayer(Guid playerId)
    {
        Guid Id(Guid id) => id == playerId ? Guid.Empty : id;
        return this with
        {
            Players = Players.Select(player => player.PlayerId == playerId
                ? player with { PlayerId = Guid.Empty, DisplayName = "Deleted player" } : player).ToArray(),
            Rounds = Rounds?.Select(round => round with
            {
                BidderId = Id(round.BidderId),
                CallerId = Id(round.CallerId),
                Points = round.Points.Select(points => points with { PlayerId = Id(points.PlayerId) }).ToArray()
            }).ToArray()
        };
    }

    // Party matches use the same record (player-identity.md §7) but are stored separately and never feed Online statistics.
    public static OnlineMatchHistory? From(SessionSnapshot session, MatchFormat format = MatchFormat.Online)
    {
        if (session.Status != SessionStatus.Completed || session.Game.Result is not { } result || result.Format != format)
        {
            return null;
        }
        return new(session.Id, session.EndedAt!.Value, result.Reason, result.Standings.Select(standing =>
            new OnlinePlayerResult(standing.PlayerId, standing.DisplayName, standing.Score,
                !result.IsTie && result.WinnerIds.Contains(standing.PlayerId), result.IsTie,
                session.Game.RoundResults.Values.Count(round => round.CallerId == standing.PlayerId && round.Outcome == ChallengeOutcome.Failed),
                session.Game.RoundResults.Values.Count(round => round.CallerId == standing.PlayerId && round.Outcome == ChallengeOutcome.Succeeded))).ToArray(),
            format == MatchFormat.Online ? session.CreatedAt : null,
            format == MatchFormat.Online ? session.Game.RoundResults.Values.OrderBy(round => round.RoundNumber).Select(round =>
                new RecordedRound(round.RoundNumber, round.Category.Name, round.BidderId, round.RequiredWordCount, round.Risk,
                    round.CallerId, round.Outcome, round.AcceptedWordCount,
                    round.Submissions.Select(word => new RecordedWord(word.Text, word.Status)).ToArray(),
                    round.Scores.Select(score => new RecordedRoundPoints(score.PlayerId, score.PointsAwarded)).ToArray())).ToArray() : null);
    }
}

public sealed record OnlinePlayerStatistics(int MatchesPlayed, int Wins, int Losses, int Draws,
    double WinPercentage, int SuccessfulBluffChallenges, int FailedBluffChallenges)
{
    public static OnlinePlayerStatistics Calculate(Guid playerId, IEnumerable<OnlineMatchHistory> matches)
    {
        var results = matches.SelectMany(match => match.Players.Where(player => player.PlayerId == playerId)).ToArray();
        var wins = results.Count(player => player.Won);
        var draws = results.Count(player => player.Draw);
        return new(results.Length, wins, results.Length - wins - draws, draws,
            results.Length == 0 ? 0 : Math.Round(100d * wins / results.Length, 2),
            results.Sum(player => player.SuccessfulBluffChallenges), results.Sum(player => player.FailedBluffChallenges));
    }
}
