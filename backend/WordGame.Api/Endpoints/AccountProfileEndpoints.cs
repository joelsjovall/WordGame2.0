using Microsoft.AspNetCore.Authorization;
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
        // POST: RecentAuth or the current password (privacy.md §5); never cached.
        group.MapPost("/export", ExportAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy).AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.Export).WithName("ExportPlayerAccount")
            .Produces<AccountExportResponse>().Produces(401).Produces(429);
        group.MapGet("/preferences", PreferencesAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy)
            .WithName("GetAccountPreferences").Produces<AccountPreferencesResponse>().Produces(401);
        group.MapPut("/preferences", SavePreferencesAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy)
            .AddEndpointFilter<SameOriginWriteFilter>().RequireRateLimiting(LobbyRateLimiting.Account)
            .WithName("SaveAccountPreferences").Produces<AccountPreferencesResponse>().Produces(400).Produces(401).Produces(409).Produces(429);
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

    internal static PreferencesResponse? Preferences(PlayerAccount account) => account.Preferences is { } value
        ? new(value.SoundEffects, value.Vibration, value.LowTimeWarning, value.MatchFoundNotification, value.UpdatedAt,
            value.FriendInvites, value.InviteNotification) : null;

    private static async Task<IResult> PreferencesAsync(HttpContext context, IPlayerAccountStore accounts,
        CancellationToken cancellationToken)
    {
        var account = await AccountAuthEndpoints.CurrentAsync(context, accounts, cancellationToken);
        if (account is null) { return TypedResults.Unauthorized(); }
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(new AccountPreferencesResponse(Preferences(account)));
    }

    // The whole set is replaced; the server stamps the time used for the login merge.
    private static async Task<IResult> SavePreferencesAsync(UpdatePreferencesRequest request, HttpContext context,
        IPlayerAccountStore accounts, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (request is not
            {
                SoundEffects: { } sound, Vibration: { } vibration, LowTimeWarning: { } warning,
                MatchFoundNotification: { } notification
            })
        { return AccountSecurity.Error(context, 400, "Send every preference as true or false."); }
        // A concurrent account change (for example a login counter) only needs a fresh read, not a client retry.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var account = await AccountAuthEndpoints.CurrentAsync(context, accounts, cancellationToken);
            if (account is null) { return TypedResults.Unauthorized(); }
            var next = account with
            {
                Preferences = new PlayerPreferences(sound, vibration, warning, notification, clock.GetUtcNow(),
                    request.FriendInvites ?? account.Preferences?.FriendInvites ?? true,
                    request.InviteNotification ?? account.Preferences?.InviteNotification ?? false),
                Version = account.Version + 1
            };
            if (await accounts.TryReplaceAsync(next, account.Version, cancellationToken))
            {
                context.Response.Headers.CacheControl = "no-store";
                return TypedResults.Ok(new AccountPreferencesResponse(Preferences(next)));
            }
        }
        return AccountSecurity.Error(context, 409, "Your preferences changed at the same time. Try again.");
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

    private static async Task<IResult> ExportAsync(ExportAccountRequest request, HttpContext context, IPlayerAccountStore accounts,
        IOnlineStatisticsStore statistics, IPartyHistoryStore party, IGuestSessionStore sessions, PlayerAvatarService avatars,
        IAuthorizationService authorization, Friends.FriendService friends, TimeProvider clock, CancellationToken cancellationToken)
    {
        var account = await AccountAuthEndpoints.CurrentAsync(context, accounts, cancellationToken);
        var recent = (await authorization.AuthorizeAsync(context.User, PlayerAuthentication.RecentAuthPolicy)).Succeeded;
        if (account is null || (!recent && (request.Password is null || !AccountSecurity.VerifyPassword(account, request.Password))))
        { return AccountSecurity.Error(context, 401, "Authentication required."); }
        var current = PlayerAuthentication.Session(context);
        var online = await statistics.GetHistoryAsync(account.PlayerId, cancellationToken);
        var partyHistory = await party.GetHistoryAsync(account.PlayerId, cancellationToken);
        var activeSessions = (await sessions.ListAsync(account.PlayerId, cancellationToken))
            .Where(session => session.Kind == PlayerSessionKind.Account)
            .Select(session => new AccountSessionResponse(session.Id, session.DeviceLabel, session.CreatedAt, session.LastSeenAt,
                session.Id == current?.Id)).ToArray();
        context.Response.Headers.CacheControl = "no-store";
        SecurityEvents.DataExported(SecurityEvents.Log(context), account.PlayerId);
        return TypedResults.Ok(new AccountExportResponse(1, clock.GetUtcNow(), AccountSecurity.Response(account),
            await avatars.GetAsync(account.PlayerId, cancellationToken), account.DisplayNameChangedAt,
            activeSessions, Statistics(account.PlayerId, online), Statistics(account.PlayerId, partyHistory),
            Matches(online, account.PlayerId, "online"), Matches(partyHistory, account.PlayerId, "party"), Preferences(account),
            await friends.ExportAsync(account.PlayerId, cancellationToken)));
    }

    private static OnlineStatisticsResponse Statistics(Guid playerId, IReadOnlyList<OnlineMatchHistory> history)
    {
        var calculated = OnlinePlayerStatistics.Calculate(playerId, history);
        return new OnlineStatisticsResponse(calculated.MatchesPlayed, calculated.Wins, calculated.Losses, calculated.Draws,
            calculated.WinPercentage, calculated.SuccessfulBluffChallenges, calculated.FailedBluffChallenges);
    }

    private static PlayerMatchResponse[] Matches(IReadOnlyList<OnlineMatchHistory> history, Guid playerId, string mode) =>
        history.Select(match => PlayerProfileEndpoints.Item(match, playerId, mode)).OfType<PlayerMatchResponse>().ToArray();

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
            SecurityEvents.AccountDeleted(SecurityEvents.Log(context), account.PlayerId);
            return TypedResults.NoContent();
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }
}
