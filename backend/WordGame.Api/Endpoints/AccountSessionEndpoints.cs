using WordGame.Api.Authentication;
using WordGame.Api.Contracts.V1;
using WordGame.Application.Accounts;
using WordGame.Application.Sessions;

namespace WordGame.Api.Endpoints;

// authentication.md §10: the caller's own active sessions. Ownership is checked against the session's player on every
// request; a session id from another player is indistinguishable from an unknown one (404).
internal static class AccountSessionEndpoints
{
    internal static void MapAccountSessionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/accounts/me/sessions").WithTags("Accounts")
            .RequireAuthorization(PlayerAuthentication.AccountPolicy).RequireRateLimiting(LobbyRateLimiting.General);
        group.MapGet("", ListAsync).WithName("ListMyAccountSessions")
            .Produces<IReadOnlyList<AccountSessionResponse>>().Produces(401).Produces(429);
        group.MapDelete("/{sessionId:guid}", RevokeAsync).AddEndpointFilter<SameOriginWriteFilter>()
            .WithName("RevokeMyAccountSession").Produces(204).Produces(400).Produces(401).Produces(404).Produces(429);
    }

    private static async Task<IResult> ListAsync(HttpContext context, IPlayerAccountStore accounts, IGuestSessionStore sessions,
        CancellationToken cancellationToken)
    {
        var account = await AccountAuthEndpoints.CurrentAsync(context, accounts, cancellationToken);
        var current = PlayerAuthentication.Session(context);
        if (account is null || current is null) { return TypedResults.Unauthorized(); }
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok((await sessions.ListAsync(account.PlayerId, cancellationToken))
            .Where(session => session.Kind == PlayerSessionKind.Account)
            .OrderByDescending(session => session.LastSeenAt)
            .Select(session => new AccountSessionResponse(session.Id, session.DeviceLabel, session.CreatedAt, session.LastSeenAt,
                session.Id == current.Id)).ToArray());
    }

    private static async Task<IResult> RevokeAsync(Guid sessionId, HttpContext context, IPlayerAccountStore accounts,
        IGuestSessionStore sessions, CancellationToken cancellationToken)
    {
        var account = await AccountAuthEndpoints.CurrentAsync(context, accounts, cancellationToken);
        var current = PlayerAuthentication.Session(context);
        if (account is null || current is null) { return TypedResults.Unauthorized(); }
        if (sessionId == current.Id) { return AccountSecurity.Error(context, 400, "Use Log out to end this session."); }
        var owned = (await sessions.ListAsync(account.PlayerId, cancellationToken)).Any(session => session.Id == sessionId);
        if (!owned) { return AccountSecurity.Error(context, 404, "Session not found."); }
        await sessions.RevokeAsync(sessionId, SessionRevocationReason.Logout, cancellationToken);
        SecurityEvents.SessionRevoked(SecurityEvents.Log(context), account.PlayerId, "one");
        return TypedResults.NoContent();
    }
}
