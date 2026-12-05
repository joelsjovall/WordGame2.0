using WordGame.Api.Contracts.V1;
using WordGame.Application.Statistics;

namespace WordGame.Api.Endpoints;

internal static class OnlineStatisticsEndpoints
{
    internal static void MapOnlineStatisticsEndpoints(this WebApplication app)
    {
        app.MapGet("/api/v1/players/me/statistics", StatisticsAsync).RequireAuthorization()
            .WithTags("Players").WithName("GetOnlinePlayerStatistics").Produces<OnlineStatisticsResponse>().Produces(400).Produces(401);
        app.MapGet("/api/v1/players/me/history", HistoryAsync).RequireAuthorization()
            .WithTags("Players").WithName("GetOnlinePlayerHistory").Produces<OnlineHistoryResponse>().Produces(401);
    }

    // mode=online (default) or mode=party. Party results are calculated separately and never change Online statistics.
    private static async Task<IResult> StatisticsAsync(HttpContext context, IOnlineStatisticsStore store, IPartyHistoryStore party,
        string? mode, CancellationToken cancellationToken)
    {
        var actor = LobbyRequests.Actor(context);
        if (actor == Guid.Empty) { return TypedResults.Unauthorized(); }
        if (mode is not null && mode != "online" && mode != "party") { return TypedResults.BadRequest(); }
        context.Response.Headers.CacheControl = "no-store";
        var history = mode == "party"
            ? await party.GetHistoryAsync(actor, cancellationToken) : await store.GetHistoryAsync(actor, cancellationToken);
        var statistics = OnlinePlayerStatistics.Calculate(actor, history);
        return TypedResults.Ok(new OnlineStatisticsResponse(statistics.MatchesPlayed, statistics.Wins, statistics.Losses,
            statistics.Draws, statistics.WinPercentage, statistics.SuccessfulBluffChallenges, statistics.FailedBluffChallenges));
    }

    private static async Task<IResult> HistoryAsync(HttpContext context, IOnlineStatisticsStore store,
        int? offset, int? limit, CancellationToken cancellationToken)
    {
        var actor = LobbyRequests.Actor(context);
        if (actor == Guid.Empty) { return TypedResults.Unauthorized(); }
        if (offset is < 0 || limit is < 1 or > 50) { return TypedResults.BadRequest(); }
        context.Response.Headers.CacheControl = "no-store";
        var matches = await store.GetHistoryAsync(actor, cancellationToken);
        var start = offset ?? 0;
        var pageSize = limit ?? 50;
        return TypedResults.Ok(ToResponse(matches, start, pageSize));
    }

    internal static OnlineHistoryResponse ToResponse(IReadOnlyList<OnlineMatchHistory> matches, int start, int pageSize)
    {
        var page = matches.Skip(start).Take(pageSize).ToArray();
        return new OnlineHistoryResponse(page.Select(match => new OnlineHistoryMatchResponse(
            match.MatchId, match.CompletedAt, Enum.Parse<ApiMatchEndReason>(match.Reason.ToString()), match.Players.Select(player =>
                new OnlineHistoryPlayerResponse(player.PlayerId, player.DisplayName, player.Score, player.Won, player.Draw,
                    player.SuccessfulBluffChallenges, player.FailedBluffChallenges)).ToArray())).ToArray(),
            start + page.Length < matches.Count ? start + page.Length : null);
    }
}
