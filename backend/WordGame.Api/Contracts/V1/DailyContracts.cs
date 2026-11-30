namespace WordGame.Api.Contracts.V1;

public sealed record DailyChallengeResponse(DateOnly Day, string CategoryId, string CategoryName,
    int Target, DateTimeOffset ServerTime, DateTimeOffset? Deadline, int Accepted, bool Finished, IReadOnlyList<DailyWordResponse> Words);
public sealed record DailyWordResponse(string Text, ApiSubmissionStatus Status);
public sealed record DailyWordRequest(string Word);
