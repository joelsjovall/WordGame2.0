using WordGame.Api.Authentication;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Errors;
using WordGame.Application.Daily;

namespace WordGame.Api.Endpoints;

internal static class DailyChallengeEndpoints
{
    internal static void MapDailyChallengeEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/daily").WithTags("Daily challenge").RequireAuthorization()
            .RequireRateLimiting(LobbyRateLimiting.Gameplay);
        group.MapGet("", GetAsync).WithName("GetDailyChallenge").Produces<DailyChallengeResponse>();
        group.MapPost("/start", StartAsync).WithName("StartDailyChallenge").AddEndpointFilter<SameOriginWriteFilter>()
            .Produces<DailyChallengeResponse>();
        group.MapPost("/words", SubmitAsync).WithName("SubmitDailyWord").AddEndpointFilter<SameOriginWriteFilter>()
            .Produces<DailyChallengeResponse>().Produces<ApiProblemDetails>(400, "application/problem+json");
    }

    private static async Task<IResult> GetAsync(HttpContext context, DailyChallengeService service, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(Map(await service.GetAsync(LobbyRequests.Actor(context), cancellationToken)));
    }

    private static async Task<IResult> StartAsync(HttpContext context, DailyChallengeService service, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(Map(await service.StartAsync(LobbyRequests.Actor(context), cancellationToken)));
    }

    private static async Task<IResult> SubmitAsync(DailyWordRequest request, HttpContext context,
        DailyChallengeService service, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (string.IsNullOrWhiteSpace(request.Word) || request.Word.Length > 80)
        {
            return ApiProblems.Result(context, 400, "Enter a word of at most 80 characters.");
        }

        var result = await service.SubmitAsync(LobbyRequests.Actor(context), request.Word, cancellationToken);
        return result is null ? ApiProblems.Result(context, 409, "Start today's challenge before submitting words.")
            : TypedResults.Ok(Map(result));
    }

    private static DailyChallengeResponse Map(DailyChallengeState state) => new(state.Day, state.CategoryId,
        state.CategoryName, state.Target, state.ServerTime, state.Deadline, state.Accepted, state.Finished,
        state.Words.Select(word => new DailyWordResponse(word.Text, Enum.Parse<ApiSubmissionStatus>(word.Status.ToString()))).ToArray());
}
