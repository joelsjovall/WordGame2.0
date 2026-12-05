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

    internal static void MapPlayerProfileEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/players/me").WithTags("Players").RequireAuthorization()
            .RequireRateLimiting(LobbyRateLimiting.General);
        group.MapGet("", ProfileAsync).WithName("GetMyPlayerProfile").Produces<PlayerProfileResponse>().Produces(401).Produces(429);
        group.MapGet("/matches", MatchesAsync).WithName("GetMyPlayerMatches")
            .Produces<PlayerMatchesResponse>().Produces(400).Produces(401).Produces(429);
    }

    private static async Task<IResult> ProfileAsync(HttpContext context, IPlayerAccountStore accounts, GuestAvatarStore guests,
        CancellationToken cancellationToken)
    {
        var session = PlayerAuthentication.Session(context);
        if (session is null) { return TypedResults.Unauthorized(); }
        context.Response.Headers.CacheControl = "no-store";
        var account = session.Kind == PlayerSessionKind.Account
            ? await accounts.GetByPlayerIdAsync(session.PlayerId, cancellationToken) : null;
        if (session.Kind == PlayerSessionKind.Account && account?.DeletionPendingAt is not null) { return TypedResults.Unauthorized(); }
        var avatar = account?.Avatar ?? guests.Get(session.PlayerId) ?? PlayerAvatarEndpoints.Default;
        return TypedResults.Ok(new PlayerProfileResponse(session.PlayerId, account is null ? "guest" : "account",
            account?.DisplayName, avatar, account?.CreatedAt, new PlayerRankResponse("unranked")));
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

    private static PlayerMatchResponse? Item(OnlineMatchHistory match, Guid playerId, string mode)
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
