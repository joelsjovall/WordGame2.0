using Microsoft.AspNetCore.Mvc;
using WordGame.Api.Authentication;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Sessions;
using WordGame.Application.Accounts;
using WordGame.Application.Sessions;
using WordGame.Application.Statistics;

namespace WordGame.Api.Endpoints;

internal static class AccountProfileEndpoints
{
    internal static void MapAccountProfileEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/accounts/me").RequireAuthorization().WithTags("Accounts");
        group.MapGet("", GetAsync).WithName("GetPlayerAccount").Produces<AccountResponse>().Produces(401);
        group.MapPatch("", UpdateAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy).AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.ProfileWrite).WithName("UpdatePlayerAccount")
            .Produces<AccountResponse>().Produces(400).Produces(401).Produces(409);
        group.MapGet("/export", ExportAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy).RequireRateLimiting(LobbyRateLimiting.Export).WithName("ExportPlayerAccount")
            .Produces<AccountExportResponse>().Produces(401);
        group.MapDelete("", DeleteAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy).AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.AuthLoginAccount).WithName("DeletePlayerAccount")
            .Produces(204).Produces(400).Produces(401).Produces(409);
    }

    private static async Task<IResult> GetAsync(HttpContext context, IPlayerAccountStore accounts,
        CancellationToken cancellationToken)
    {
        var account = await AccountAuthEndpoints.CurrentAsync(context, accounts, cancellationToken);
        if (account is null) { return TypedResults.NotFound(); }
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(AccountSecurity.Response(account));
    }

    private static async Task<IResult> UpdateAsync(UpdateAccountRequest request, HttpContext context,
        IPlayerAccountStore accounts, CancellationToken cancellationToken)
    {
        var account = await AccountAuthEndpoints.CurrentAsync(context, accounts, cancellationToken);
        if (account is null) { return TypedResults.Unauthorized(); }
        if (request.CurrentPassword is null || !AccountSecurity.VerifyPassword(account, request.CurrentPassword))
        { return AccountSecurity.Error(context, 401, "Authentication required."); }
        if (!AccountSecurity.ValidUsername(request.Username))
        { return AccountSecurity.Error(context, 400, "Use a 3–24 character username."); }
        var next = account with
        {
            Username = request.Username,
            NormalizedUsername = AccountSecurity.Normalize(request.Username),
            Version = account.Version + 1
        };
        if (!await accounts.TryReplaceAsync(next, account.Version, cancellationToken))
        { return AccountSecurity.Error(context, 409, "Unable to update account with these details."); }
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(AccountSecurity.Response(next));
    }

    private static async Task<IResult> ExportAsync(HttpContext context, IPlayerAccountStore accounts,
        IOnlineStatisticsStore statistics, IPartyHistoryStore party, CancellationToken cancellationToken)
    {
        var account = await AccountAuthEndpoints.CurrentAsync(context, accounts, cancellationToken);
        if (account is null) { return TypedResults.Unauthorized(); }
        var history = await statistics.GetHistoryAsync(account.PlayerId, cancellationToken);
        var partyHistory = await party.GetHistoryAsync(account.PlayerId, cancellationToken);
        var calculated = OnlinePlayerStatistics.Calculate(account.PlayerId, history);
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(new AccountExportResponse(AccountSecurity.Response(account),
            new OnlineStatisticsResponse(calculated.MatchesPlayed, calculated.Wins, calculated.Losses,
                calculated.Draws, calculated.WinPercentage, calculated.SuccessfulBluffChallenges,
                calculated.FailedBluffChallenges), OnlineStatisticsEndpoints.ToResponse(history, 0, history.Count),
                OnlineStatisticsEndpoints.ToResponse(partyHistory, 0, partyHistory.Count)));
    }

    private static async Task<IResult> DeleteAsync([FromBody] DeleteAccountRequest request, HttpContext context,
        IPlayerAccountStore accounts, AccountDeletionService deletion, IGuestSessionStore sessions, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            var account = await AccountAuthEndpoints.CurrentAsync(context, accounts, cancellationToken);
            if (account is null) { return TypedResults.Unauthorized(); }
            if (request.Confirmation != "DELETE")
            { return AccountSecurity.Error(context, 400, "Type DELETE to confirm account deletion."); }
            if (request.Password is null || !AccountSecurity.VerifyPassword(account, request.Password))
            { return AccountSecurity.Error(context, 401, "Authentication required."); }
            // A durable pending state prevents concurrent updates and permits recovery after a failed erase.
            var pending = account with { DeletionPendingAt = clock.GetUtcNow(), Version = account.Version + 1 };
            if (!await accounts.TryReplaceAsync(pending, account.Version, cancellationToken))
            { return AccountSecurity.Error(context, 409, "Account changed. Please retry deletion."); }
            await sessions.RevokeAllAsync(account.PlayerId, SessionRevocationReason.AccountDeleted, cancellationToken);
            await deletion.CompleteAsync(pending, cancellationToken);
            await AccountSecurity.SignOutAsync(context, sessions);
            return TypedResults.NoContent();
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }
}
