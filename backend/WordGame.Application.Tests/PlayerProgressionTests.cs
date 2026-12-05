using WordGame.Application.Statistics;
using WordGame.Domain;

namespace WordGame.Application.Tests;

public sealed class PlayerProgressionTests
{
    private static readonly Guid Me = Guid.NewGuid();
    private static readonly Guid Rival = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static OnlineMatchHistory Match(bool won = false, bool draw = false, int calls = 0,
        MatchEndReason reason = MatchEndReason.Completed, int? rounds = null, Guid? opponent = null,
        DateTimeOffset? at = null, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), at ?? Day, reason,
            [new OnlinePlayerResult(Me, "Me", 3, won, draw, calls, 0),
             new OnlinePlayerResult(opponent ?? Rival, "Rival", 1, !won && !draw, draw, 0, 0)],
            Day.AddMinutes(-10), rounds is null ? null : Enumerable.Range(1, rounds.Value).Select(number =>
                new RecordedRound(number, "Fruit", Me, 2, false, Rival, ChallengeOutcome.Succeeded, 2, [], [])).ToArray());

    [Fact]
    public void AwardsXpForCompletionWinsDrawsAndSuccessfulCalls()
    {
        Assert.Equal(20, PlayerProgression.TotalXp(Me, [Match()]));
        Assert.Equal(35, PlayerProgression.TotalXp(Me, [Match(won: true)]));
        Assert.Equal(25, PlayerProgression.TotalXp(Me, [Match(draw: true)]));
        Assert.Equal(45, PlayerProgression.TotalXp(Me, [Match(won: true, calls: 2)]));
        Assert.Equal(0, PlayerProgression.TotalXp(Me, []));
    }

    [Fact]
    public void LevelThresholdsGrowAndStopAtTheMaximumLevel()
    {
        Assert.Equal(new PlayerProgression(1, 0, 0, 100), PlayerProgression.FromXp(0));
        Assert.Equal(new PlayerProgression(1, 99, 0, 100), PlayerProgression.FromXp(99));
        Assert.Equal(new PlayerProgression(2, 100, 100, 225), PlayerProgression.FromXp(100));
        Assert.Equal(new PlayerProgression(3, 230, 225, 375), PlayerProgression.FromXp(230));
        var max = PlayerProgression.FromXp(int.MaxValue / 2);
        Assert.Equal((PlayerProgression.MaxLevel, (int?)null), (max.Level, max.NextLevelXp));
    }

    [Fact]
    public void TheSameMatchIsCountedOnce()
    {
        var id = Guid.NewGuid();
        Assert.Equal(35, PlayerProgression.TotalXp(Me, [Match(won: true, id: id), Match(won: true, id: id)]));
    }

    [Fact]
    public void InstantForfeitsAndLeaversEarnNothing()
    {
        // Ended early after too few rounds, or with no recorded rounds (older records): nobody earns XP.
        Assert.Equal(0, PlayerProgression.TotalXp(Me, [Match(won: true, reason: MatchEndReason.Forfeit, rounds: 1)]));
        Assert.Equal(0, PlayerProgression.TotalXp(Me, [Match(won: true, reason: MatchEndReason.Forfeit)]));
        // The player who left never earns XP for it.
        Assert.Equal(0, PlayerProgression.TotalXp(Me, [Match(reason: MatchEndReason.Forfeit, rounds: 5)]));
        Assert.Equal(0, PlayerProgression.TotalXp(Me, [Match(reason: MatchEndReason.ReconnectionExpired, rounds: 5)]));
        // The remaining player earns XP once enough of the match was played.
        Assert.Equal(35, PlayerProgression.TotalXp(Me,
            [Match(won: true, reason: MatchEndReason.Forfeit, rounds: PlayerProgression.MinimumRoundsForEarlyEnd)]));
    }

    [Fact]
    public void RepeatedMatchesAgainstTheSameOpponentAreCappedPerDay()
    {
        var sameDay = Enumerable.Range(0, 8).Select(minute => Match(at: Day.AddMinutes(minute))).ToArray();
        Assert.Equal(20 * PlayerProgression.DailyMatchesPerOpponent, PlayerProgression.TotalXp(Me, sameDay));
        // Another opponent, or the next UTC day, is rewarded again.
        Assert.Equal(20 * (PlayerProgression.DailyMatchesPerOpponent + 2), PlayerProgression.TotalXp(Me,
            [.. sameDay, Match(opponent: Guid.NewGuid()), Match(at: Day.AddDays(1))]));
    }

    [Fact]
    public void MatchesWithoutARealOpponentEarnNothing()
    {
        var self = new OnlineMatchHistory(Guid.NewGuid(), Day, MatchEndReason.Completed,
            [new OnlinePlayerResult(Me, "Me", 3, true, false, 0, 0), new OnlinePlayerResult(Me, "Me", 1, false, false, 0, 0)]);
        Assert.Equal(0, PlayerProgression.TotalXp(Me, [self]));
        Assert.Equal(0, PlayerProgression.TotalXp(Guid.NewGuid(), [Match(won: true)]));
    }
}
