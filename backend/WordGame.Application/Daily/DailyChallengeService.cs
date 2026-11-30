using System.Collections.Concurrent;
using WordGame.Application.Categories;
using WordGame.Application.Words;
using WordGame.Domain;

namespace WordGame.Application.Daily;

public sealed record DailyChallengeState(DateOnly Day, string CategoryId, string CategoryName,
    int Target, DateTimeOffset ServerTime, DateTimeOffset? Deadline, int Accepted, bool Finished, IReadOnlyList<DailyWord> Words);
public sealed record DailyWord(string Text, WordSubmissionStatus Status);

// Daily attempts are deliberately scoped to the current single-instance session store.
public sealed class DailyChallengeService(ICategoryProvider categories, IWordValidationService words, TimeProvider clock)
{
    private const int Target = 5;
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(60);
    private readonly ConcurrentDictionary<(DateOnly Day, Guid PlayerId), Attempt> attempts = new();

    public async Task<DailyChallengeState> GetAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var (day, category) = await TodayAsync(cancellationToken);
        var key = (day, playerId);
        if (attempts.TryGetValue(key, out var attempt))
        {
            lock (attempt)
            {
                return Snapshot(day, category, attempt, clock.GetUtcNow());
            }
        }
        return new DailyChallengeState(day, category.Category.Id, category.Category.Name, Target, clock.GetUtcNow(), null, 0, false, []);
    }

    public async Task<DailyChallengeState> StartAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var (day, category) = await TodayAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var attempt = attempts.GetOrAdd((day, playerId), _ => new Attempt(now.Add(Duration)));
        lock (attempt)
        {
            return Snapshot(day, category, attempt, now);
        }
    }

    public async Task<DailyChallengeState?> SubmitAsync(Guid playerId, string? text, CancellationToken cancellationToken = default)
    {
        var (day, category) = await TodayAsync(cancellationToken);
        if (!attempts.TryGetValue((day, playerId), out var attempt))
        {
            return null;
        }

        lock (attempt)
        {
            var now = clock.GetUtcNow();
            if (now >= attempt.Deadline || attempt.Finished)
            {
                return Snapshot(day, category, attempt, now);
            }

            if (string.IsNullOrWhiteSpace(text) || text.Length > 80)
            {
                throw new ArgumentException("Enter a word of at most 80 characters.", nameof(text));
            }

            var validation = words.Validate(category, text, attempt.Words);
            attempt.Words.Add(new SubmittedWord(playerId, text.Trim(), now, validation.Status, validation.CanonicalAnswerId));
            if (attempt.Words.Count(word => word.Status == WordSubmissionStatus.Accepted) >= Target)
            {
                attempt.Finished = true;
            }

            return Snapshot(day, category, attempt, now);
        }
    }

    private async Task<(DateOnly Day, CategoryDefinition Category)> TodayAsync(CancellationToken cancellationToken)
    {
        var day = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        foreach (var key in attempts.Keys)
        {
            if (key.Day < day)
            {
                attempts.TryRemove(key, out _);
            }
        }

        var catalog = await categories.GetCategoriesAsync(cancellationToken: cancellationToken);
        var eligible = new List<CategoryDefinition>();
        foreach (var item in catalog)
        {
            var definition = await categories.GetByIdAsync(item.Id, cancellationToken);
            if (definition is not null && definition.Answers.Count >= Target)
            {
                eligible.Add(definition);
            }
        }
        if (eligible.Count == 0)
        {
            throw new InvalidOperationException("The daily challenge needs a category with at least five answers.");
        }

        eligible.Sort((left, right) => StringComparer.Ordinal.Compare(left.Category.Id, right.Category.Id));
        return (day, eligible[day.DayNumber % eligible.Count]);
    }

    private static DailyChallengeState Snapshot(DateOnly day, CategoryDefinition category, Attempt? attempt, DateTimeOffset now) =>
        new(day, category.Category.Id, category.Category.Name, Target, now, attempt?.Deadline,
            attempt?.Words.Count(word => word.Status == WordSubmissionStatus.Accepted) ?? 0,
            attempt is not null && (attempt.Finished || now >= attempt.Deadline),
            attempt?.Words.Select(word => new DailyWord(word.Text, word.Status)).ToArray() ?? []);

    private sealed class Attempt(DateTimeOffset deadline)
    {
        public DateTimeOffset Deadline { get; } = deadline;
        public List<SubmittedWord> Words { get; } = [];
        public bool Finished { get; set; }
    }
}
