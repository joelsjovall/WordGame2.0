using System.Buffers.Binary;
using Microsoft.AspNetCore.WebUtilities;
using WordGame.Api.Authentication;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Errors;
using WordGame.Application.Accounts;
using WordGame.Application.Sessions;
using WordGame.Application.Statistics;

namespace WordGame.Api.Endpoints;

// player-identity.md §5–§6: the caller's own profile and history. The player always comes from the session;
// there is no player id parameter, so other players' data cannot be requested.
internal static class PlayerProfileEndpoints
{
    internal const int DefaultPageSize = 20;
    internal const int MaximumPageSize = 50;
    // player-identity.md §2: one change per 30 days; changes within 24 h of registration are free.
    internal static readonly TimeSpan DisplayNameCooldown = TimeSpan.FromDays(30);
    internal static readonly TimeSpan DisplayNameGrace = TimeSpan.FromHours(24);

    internal static void MapPlayerProfileEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/players/me").WithTags("Players").RequireAuthorization()
            .RequireRateLimiting(LobbyRateLimiting.General);
        group.MapGet("", ProfileAsync).WithName("GetMyPlayerProfile").Produces<PlayerProfileResponse>().Produces(401).Produces(429);
        group.MapPatch("", UpdateAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy)
            .AddEndpointFilter<SameOriginWriteFilter>().RequireRateLimiting(LobbyRateLimiting.ProfileWrite)
            .WithName("UpdateMyPlayerProfile").Produces<PlayerProfileResponse>().Produces(400).Produces(401).Produces(409).Produces(429);
        group.MapGet("/matches", MatchesAsync).WithName("GetMyPlayerMatches")
            .Produces<PlayerMatchesResponse>().Produces(400).Produces(401).Produces(429);
        group.MapGet("/matches/{matchId:guid}", MatchAsync).WithName("GetMyPlayerMatch")
            .Produces<PlayerMatchDetailResponse>().Produces(401).Produces(404).Produces(429);
    }

    // F063: Online only. The match is looked up in the caller's own history, so a match the caller did not play
    // is indistinguishable from one that does not exist (404, never 403).
    private static async Task<IResult> MatchAsync(Guid matchId, HttpContext context, IOnlineStatisticsStore online,
        PlayerAvatarService avatars, CancellationToken cancellationToken)
    {
        var session = PlayerAuthentication.Session(context);
        if (session is null) { return TypedResults.Unauthorized(); }
        context.Response.Headers.CacheControl = "no-store";
        var match = (await online.GetHistoryAsync(session.PlayerId, cancellationToken)).FirstOrDefault(item => item.MatchId == matchId);
        var self = match?.Players.FirstOrDefault(player => player.PlayerId == session.PlayerId);
        if (match is null || self is null)
        {
            return TypedResults.Json(ApiProblems.Create(context, 404, "Match not found."), statusCode: 404,
                contentType: "application/problem+json");
        }
        var current = await avatars.GetManyAsync(match.Players.Select(player => player.PlayerId), cancellationToken);
        var seats = match.Players.Select((player, seat) => (player.PlayerId, seat))
            .Where(item => item.PlayerId != Guid.Empty).ToDictionary(item => item.PlayerId, item => item.seat);
        int? Seat(Guid playerId) => seats.TryGetValue(playerId, out var seat) ? seat : null;
        // Deleted players are stored as Guid.Empty; in a two-player match the remaining unknown seat is theirs.
        var deletedSeats = match.Players.Select((player, seat) => (player, seat)).Where(item => item.player.PlayerId == Guid.Empty)
            .Select(item => item.seat).ToArray();
        int? deletedSeat = deletedSeats.Length == 1 ? deletedSeats[0] : null;
        int? Resolve(Guid playerId) => playerId == Guid.Empty ? deletedSeat : Seat(playerId);
        return TypedResults.Ok(new PlayerMatchDetailResponse(match.MatchId, "online", self.Draw ? "draw" : self.Won ? "win" : "loss",
            Enum.Parse<ApiMatchEndReason>(match.Reason.ToString()), match.StartedAt, match.CompletedAt,
            match.Players.Select((player, seat) => new MatchDetailPlayerResponse(seat, player.DisplayName, player.Score,
                player.PlayerId == session.PlayerId, player.Won,
                player.PlayerId == Guid.Empty ? PlayerAvatarCatalog.ForNewPlayer(Guid.Empty) : current[player.PlayerId])).ToArray(),
            match.Rounds?.Select(round => new MatchDetailRoundResponse(round.Number, round.CategoryName, Resolve(round.BidderId),
                round.Bid, round.Risk, Resolve(round.CallerId),
                round.Outcome == WordGame.Domain.ChallengeOutcome.Succeeded ? ApiChallengeOutcome.Succeeded : ApiChallengeOutcome.Failed,
                round.AcceptedWordCount, round.Words.Select(word => new SubmittedWordResponse(word.Text, word.Status switch
                {
                    WordGame.Domain.WordSubmissionStatus.Accepted => ApiSubmissionStatus.Accepted,
                    WordGame.Domain.WordSubmissionStatus.Duplicate => ApiSubmissionStatus.Duplicate,
                    _ => ApiSubmissionStatus.Rejected
                })).ToArray(),
                round.Points.Where(points => Resolve(points.PlayerId) is not null)
                    .Select(points => new MatchDetailPointsResponse(Resolve(points.PlayerId)!.Value, points.Points)).ToArray())).ToArray()));
    }

    internal static async Task<PlayerProgression> ProgressionAsync(IOnlineStatisticsStore online, Guid playerId,
        CancellationToken cancellationToken) =>
        PlayerProgression.Calculate(playerId, await online.GetHistoryAsync(playerId, cancellationToken));

    private static async Task<PlayerProgressionResponse> ProgressionResponseAsync(IOnlineStatisticsStore online, Guid playerId,
        CancellationToken cancellationToken)
    {
        var progression = await ProgressionAsync(online, playerId, cancellationToken);
        return new(progression.Level, progression.Xp, progression.LevelXp, progression.NextLevelXp);
    }

    private static async Task<IResult> ProfileAsync(HttpContext context, IPlayerAccountStore accounts, PlayerAvatarService avatars,
        IOnlineStatisticsStore online, CancellationToken cancellationToken)
    {
        var session = PlayerAuthentication.Session(context);
        if (session is null) { return TypedResults.Unauthorized(); }
        context.Response.Headers.CacheControl = "no-store";
        var account = session.Kind == PlayerSessionKind.Account
            ? await accounts.GetByPlayerIdAsync(session.PlayerId, cancellationToken) : null;
        if (session.Kind == PlayerSessionKind.Account && account?.DeletionPendingAt is not null) { return TypedResults.Unauthorized(); }
        var avatar = await avatars.GetAsync(session.PlayerId, cancellationToken);
        return TypedResults.Ok(new PlayerProfileResponse(session.PlayerId, account is null ? "guest" : "account",
            account?.DisplayName, avatar, account?.CreatedAt, new PlayerRankResponse("unranked"),
            await ProgressionResponseAsync(online, session.PlayerId, cancellationToken)));
    }

    private static async Task<IResult> UpdateAsync(UpdatePlayerProfileRequest request, HttpContext context,
        IPlayerAccountStore accounts, PlayerAvatarService avatars, IOnlineStatisticsStore online, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (!DisplayNames.IsValid(request.DisplayName))
        { return AccountSecurity.Error(context, 400, "Use a display name of 3–20 letters, numbers, spaces, '_', '-' or '.'. Some names are reserved."); }
        var displayName = DisplayNames.Clean(request.DisplayName);
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            var account = await AccountAuthEndpoints.CurrentAsync(context, accounts, cancellationToken);
            if (account is null) { return TypedResults.Unauthorized(); }
            var now = clock.GetUtcNow();
            if (account.DisplayName != displayName)
            {
                var free = now < account.CreatedAt + DisplayNameGrace;
                if (!free && account.DisplayNameChangedAt is { } changed && now < changed + DisplayNameCooldown)
                {
                    return AccountSecurity.Error(context, 409,
                        $"You can change your display name again after {(changed + DisplayNameCooldown):yyyy-MM-dd}.");
                }
                var normalized = DisplayNames.Normalize(displayName);
                // A case-only change keeps the caller's own name, which is not a conflict.
                if (normalized != (account.DisplayName is null ? null : DisplayNames.Normalize(account.DisplayName)) &&
                    await accounts.DisplayNameTakenAsync(normalized, cancellationToken))
                { return AccountSecurity.Error(context, 409, "That display name is taken. Choose another one."); }
                var next = account with
                {
                    DisplayName = displayName,
                    DisplayNameChangedAt = free ? account.DisplayNameChangedAt : now,
                    Version = account.Version + 1
                };
                if (!await accounts.TryReplaceAsync(next, account.Version, cancellationToken))
                { return AccountSecurity.Error(context, 409, "That display name is taken. Choose another one."); }
                SecurityEvents.DisplayNameChanged(SecurityEvents.Log(context), account.PlayerId);
                account = next;
            }
            context.Response.Headers.CacheControl = "no-store";
            return TypedResults.Ok(new PlayerProfileResponse(account.PlayerId, "account", account.DisplayName,
                await avatars.GetAsync(account.PlayerId, cancellationToken), account.CreatedAt,
                new PlayerRankResponse("unranked"), await ProgressionResponseAsync(online, account.PlayerId, cancellationToken)));
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }

    // mode=online (default) or mode=party; Party matches are read only through the caller's participant rows.
    private static async Task<IResult> MatchesAsync(HttpContext context, IOnlineStatisticsStore online, IPartyHistoryStore party,
        string? mode, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var session = PlayerAuthentication.Session(context);
        if (session is null) { return TypedResults.Unauthorized(); }
        var pageSize = limit ?? DefaultPageSize;
        OnlineHistoryCursor? before = null;
        var isParty = mode == "party";
        if ((mode is not null && mode != "online" && !isParty) || pageSize is < 1 or > MaximumPageSize ||
            (cursor is not null && (before = Decode(cursor)) is null))
        {
            return TypedResults.Json(ApiProblems.Create(context, 400, "Invalid page request."), statusCode: 400,
                contentType: "application/problem+json");
        }
        context.Response.Headers.CacheControl = "no-store";
        // One extra row tells whether another page exists without counting the whole history.
        var page = isParty
            ? await party.GetHistoryPageAsync(session.PlayerId, before, pageSize + 1, cancellationToken)
            : await online.GetHistoryPageAsync(session.PlayerId, before, pageSize + 1, cancellationToken);
        var items = page.Take(pageSize).Select(match => Item(match, session.PlayerId, isParty ? "party" : "online")).OfType<PlayerMatchResponse>().ToArray();
        var last = page.Count > pageSize ? page[pageSize - 1] : null;
        return TypedResults.Ok(new PlayerMatchesResponse(items,
            last is null ? null : Encode(new OnlineHistoryCursor(last.CompletedAt, last.MatchId))));
    }

    internal static PlayerMatchResponse? Item(OnlineMatchHistory match, Guid playerId, string mode)
    {
        var self = match.Players.FirstOrDefault(player => player.PlayerId == playerId);
        if (self is null) { return null; }
        return new PlayerMatchResponse(match.MatchId, mode, match.CompletedAt,
            self.Draw ? "draw" : self.Won ? "win" : "loss", self.Score, Enum.Parse<ApiMatchEndReason>(match.Reason.ToString()),
            match.Players.Where(player => player.PlayerId != playerId)
                .Select(player => new MatchOpponentResponse(player.DisplayName, player.Score)).ToArray());
    }

    // Opaque cursor: UTC ticks and the match id, base64url. It only positions the caller's own history.
    internal static string Encode(OnlineHistoryCursor cursor)
    {
        Span<byte> bytes = stackalloc byte[24];
        BinaryPrimitives.WriteInt64BigEndian(bytes, cursor.CompletedAt.UtcTicks);
        cursor.MatchId.TryWriteBytes(bytes[8..]);
        return WebEncoders.Base64UrlEncode(bytes.ToArray());
    }

    internal static OnlineHistoryCursor? Decode(string value)
    {
        if (value.Length != 32) { return null; }
        try
        {
            var bytes = WebEncoders.Base64UrlDecode(value);
            var ticks = BinaryPrimitives.ReadInt64BigEndian(bytes);
            if (bytes.Length != 24 || ticks < DateTimeOffset.MinValue.UtcTicks || ticks > DateTimeOffset.MaxValue.UtcTicks) { return null; }
            return new OnlineHistoryCursor(new DateTimeOffset(ticks, TimeSpan.Zero), new Guid(bytes.AsSpan(8)));
        }
        catch (FormatException) { return null; }
    }
}
