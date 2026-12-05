using WordGame.Domain;

namespace WordGame.Application.Statistics;

// F065: XP and levels are derived on the server from the recorded Online match history, like statistics.
// A match is stored once under its MatchId, so it is counted once; nothing is stored separately, so retries,
// concurrent completions and guest linking (which keeps the PlayerId) cannot double count or lose XP.
// Progression is not ranking (F040) and never feeds a rating.
public sealed record PlayerProgression(int Level, int Xp, int LevelXp, int? NextLevelXp)
{
    // The single source of the progression rules.
    public const int CompletedMatchXp = 20;
    public const int WinXp = 15;
    public const int DrawXp = 5;
    public const int SuccessfulBluffCallXp = 5;
    public const int MaxLevel = 50;
    // Anti-farming: a match that ends early (forfeit, expired reconnection) rewards only the remaining player,
    // and only when enough rounds were played; old records without rounds do not qualify.
    public const int MinimumRoundsForEarlyEnd = 3;
    // Anti-farming: rewarded matches against the same opponent per UTC day.
    public const int DailyMatchesPerOpponent = 5;

    // XP needed to go from level n to n + 1.
    public static int XpForNextLevel(int level) => 100 + 25 * (level - 1);

    // Total XP at which a level starts.
    public static int LevelThreshold(int level)
    {
        var total = 0;
        for (var current = 1; current < level; current++) { total += XpForNextLevel(current); }
        return total;
    }

    public static PlayerProgression FromXp(int xp)
    {
        var level = 1;
        while (level < MaxLevel && xp >= LevelThreshold(level + 1)) { level++; }
        return new(level, xp, LevelThreshold(level), level == MaxLevel ? null : LevelThreshold(level + 1));
    }

    public static PlayerProgression Calculate(Guid playerId, IEnumerable<OnlineMatchHistory> matches) =>
        FromXp(TotalXp(playerId, matches));

    public static int TotalXp(Guid playerId, IEnumerable<OnlineMatchHistory> matches)
    {
        var rewarded = new Dictionary<(DateOnly Day, Guid Opponent), int>();
        var xp = 0;
        foreach (var match in matches.DistinctBy(match => match.MatchId)
            .OrderBy(match => match.CompletedAt).ThenBy(match => match.MatchId))
        {
            var self = match.Players.FirstOrDefault(player => player.PlayerId == playerId);
            // A match without another player (including one against itself) awards nothing.
            var opponents = match.Players.Where(player => player.PlayerId != playerId).Select(player => player.PlayerId).ToArray();
            if (self is null || opponents.Length == 0 || match.Players.Count(player => player.PlayerId == playerId) > 1) { continue; }
            if (match.Reason != MatchEndReason.Completed
                && (!(self.Won || self.Draw) || (match.Rounds?.Count ?? 0) < MinimumRoundsForEarlyEnd)) { continue; }
            var day = DateOnly.FromDateTime(match.CompletedAt.UtcDateTime);
            if (opponents.Any(opponent => rewarded.GetValueOrDefault((day, opponent)) >= DailyMatchesPerOpponent)) { continue; }
            foreach (var opponent in opponents) { rewarded[(day, opponent)] = rewarded.GetValueOrDefault((day, opponent)) + 1; }
            xp += MatchXp(self);
        }
        return xp;
    }

    public static int MatchXp(OnlinePlayerResult player) =>
        CompletedMatchXp + (player.Won ? WinXp : player.Draw ? DrawXp : 0)
        + SuccessfulBluffCallXp * player.SuccessfulBluffChallenges;
}
