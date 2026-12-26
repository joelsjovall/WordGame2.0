using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using WordGame.Api.Authentication;
using WordGame.Api.Contracts.V1;
using WordGame.Application.Accounts;
using WordGame.Application.Sessions;
using WordGame.Application.Statistics;

namespace WordGame.Api.Endpoints;

internal static class AccountAuthEndpoints
{
    internal static void MapAccountAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/accounts").WithTags("Accounts");
        group.MapPost("/register", RegisterAsync).RequireAuthorization().AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.AuthRegister).WithName("RegisterPlayerAccount")
            .Produces<RegisteredAccountResponse>(201).Produces(400).Produces(401).Produces(409).Produces(429);
        group.MapPost("/login", LoginAsync).AllowAnonymous().AddEndpointFilter<SameOriginWriteFilter>()
            .AddEndpointFilter<AccountAttemptLimitFilter>()
            .RequireRateLimiting(LobbyRateLimiting.AuthLoginIp).WithName("LoginPlayerAccount")
            .Produces<AuthStateResponse>().Produces(400).Produces(401).Produces(409).Produces(429);
        group.MapPost("/logout", LogoutAsync).RequireAuthorization().AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.Account).WithName("LogoutPlayerAccount").Produces(204).Produces(401);
        group.MapPost("/logout-all", LogoutAllAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy).AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.AuthLoginAccount).WithName("LogoutAllPlayerAccountSessions").Produces(204).Produces(401);
        group.MapPost("/reauthenticate", ReauthenticateAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy)
            .AddEndpointFilter<SameOriginWriteFilter>().RequireRateLimiting(LobbyRateLimiting.AuthLoginAccount)
            .WithName("ReauthenticatePlayerAccount").Produces<AuthStateResponse>().Produces(401).Produces(403).Produces(429);
        group.MapPost("/link-guest", LinkGuestAsync).RequireAuthorization(PlayerAuthentication.RecentAuthPolicy)
            .AddEndpointFilter<SameOriginWriteFilter>().RequireRateLimiting(LobbyRateLimiting.AuthLink)
            .WithName("LinkGuestToPlayerAccount").Produces<AuthStateResponse>().Produces(400).Produces(401).Produces(403)
            .Produces(404).Produces(409).Produces(429);
        // The frontend's single source of authentication state (authentication.md §11); never 401.
        app.MapGet("/api/v1/auth/me", AuthStateAsync).AllowAnonymous().RequireRateLimiting(LobbyRateLimiting.General)
            .WithTags("Accounts").WithName("GetAuthState").Produces<AuthStateResponse>().Produces(429);
        group.MapPost("/recover", RecoverAsync).AllowAnonymous().AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.Recovery).WithName("RecoverPlayerAccount").Produces(204).Produces(400).Produces(429);
        group.MapPost("/recovery/start", BeginRecoveryAsync).AllowAnonymous().AddEndpointFilter<SameOriginWriteFilter>()
            .AddEndpointFilter<AccountAttemptLimitFilter>()
            .RequireRateLimiting(LobbyRateLimiting.Recovery).WithName("BeginPlayerAccountRecovery")
            .Produces<BeginRecoveryResponse>().Produces(429);
        group.MapPost("/recovery/verify", VerifyRecoveryAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy).AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.Recovery).WithName("VerifyPlayerRecovery").Produces<AccountResponse>().Produces(400).Produces(401);
        group.MapPost("/recovery/rotate", RotateRecoveryAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy).AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.Recovery).WithName("RotatePlayerRecoveryCodes")
            .Produces<RecoveryCodesResponse>().Produces(401);
        group.MapPost("/password", ChangePasswordAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy).AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.AuthLoginAccount).WithName("ChangePlayerAccountPassword")
            .Produces(204).Produces(400).Produces(401);
    }

    private static async Task<IResult> RegisterAsync(RegisterAccountRequest request, HttpContext context,
        IPlayerAccountStore accounts, IGuestSessionStore sessions, IBreachedPasswordCheck breached,
        PlayerLinkService links, TimeProvider clock, CancellationToken cancellationToken)
    {
        // authentication.md §3, adapted to D12: the account takes over the caller's verified guest player (Case A).
        // Validation happens before anything is written, so a failed registration leaves the guest untouched.
        var current = PlayerAuthentication.Session(context);
        if (current is null || current.Kind != PlayerSessionKind.Guest)
        { return AccountSecurity.Error(context, 409, "This player already has an account."); }
        if (!request.ConfirmLinkGuestHistory)
        { return AccountSecurity.Error(context, 400, "Confirm keeping this guest identity and its Online history."); }
        if (!AccountSecurity.ValidUsername(request.Username))
        { return AccountSecurity.Error(context, 400, "Use a username of 3–24 letters, numbers or underscores."); }
        if (!DisplayNames.IsValid(request.DisplayName))
        { return AccountSecurity.Error(context, 400, "Use a display name of 3–20 letters, numbers, spaces, '_', '-' or '.'. Some names are reserved."); }
        var displayName = DisplayNames.Clean(request.DisplayName);
        if (!AccountSecurity.ValidPassword(request.Password, request.Username, displayName))
        { return AccountSecurity.Error(context, 400, AccountSecurity.PasswordRule + " It cannot be your username or display name."); }
        if (await breached.IsBreachedAsync(request.Password, cancellationToken))
        { return AccountSecurity.Error(context, 400, AccountSecurity.BreachedPassword); }
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            if (await accounts.GetByPlayerIdAsync(current.PlayerId, cancellationToken) is not null)
            { return AccountSecurity.Error(context, 409, "This player already has an account."); }
            // Display names are public, so a conflict may be reported (§3); usernames get a generic message.
            if (await accounts.DisplayNameTakenAsync(DisplayNames.Normalize(displayName), cancellationToken))
            { return AccountSecurity.Error(context, 409, "That display name is taken. Choose another one."); }
            var codes = AccountSecurity.NewRecoveryCodes();
            var now = clock.GetUtcNow();
            var account = new PlayerAccount(Guid.NewGuid(), current.PlayerId, request.Username,
                AccountSecurity.Normalize(request.Username), "", now, codes.Hashed, null, 0,
                DisplayName: displayName);
            account = account with { PasswordHash = AccountSecurity.HashPassword(account, request.Password) };
            // Case A: created on the guest player; after commit every copy of the guest credential is revoked.
            if (!await links.RegisterAsync(account, cancellationToken))
            { return AccountSecurity.Error(context, 409, "Unable to create an account with these details. Try another username or display name."); }
            await PlayerAuthentication.SignInAsync(context, sessions, account.PlayerId, PlayerSessionKind.Account, persistent: false);
            var events = SecurityEvents.Log(context);
            SecurityEvents.AccountRegistered(events, account.PlayerId);
            SecurityEvents.GuestLinked(events, account.Id, account.PlayerId, "A");
            return TypedResults.Json(new RegisteredAccountResponse(account.PlayerId, account.Username, account.CreatedAt,
                false, codes.Plain, null, displayName), statusCode: StatusCodes.Status201Created);
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }

    private static async Task<IResult> LoginAsync(LoginAccountRequest request, HttpContext context,
        IPlayerAccountStore accounts, IGuestSessionStore sessions, PlayerLinkService links, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        // authentication.md §4: unknown, wrong, locked and deleted all return the same 401 after one hash verification.
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            var events = SecurityEvents.Log(context);
            var password = request.Password ?? "";
            var account = AccountSecurity.ValidUsername(request.Username)
                ? await accounts.GetByUsernameAsync(AccountSecurity.Normalize(request.Username), cancellationToken) : null;
            if (account is null || account.DeletionPendingAt is not null)
            {
                AccountSecurity.VerifyMissingAccountPassword(password);
                SecurityEvents.LoginFailed(events, null, "unknown");
                return AccountSecurity.Error(context, 401, AccountSecurity.InvalidLogin);
            }
            var failure = await VerifyWithLockoutAsync(account, password, accounts, clock, events, cancellationToken);
            if (failure is not null) { return failure(context); }
            // Guest linking (player-identity.md §4): this request proves control of both the guest and the account.
            var current = PlayerAuthentication.Session(context);
            var guest = current?.Kind == PlayerSessionKind.Guest && current.PlayerId != account.PlayerId ? current : null;
            var linkCase = guest is null ? (GuestLinkCase?)null
                : await links.ClassifyAsync(guest.PlayerId, account, cancellationToken);
            if (linkCase == GuestLinkCase.E)
            {
                SecurityEvents.GuestLinkRejected(events, account.Id, "guest-already-linked");
                return AccountSecurity.Error(context, 409, "Unable to log in from this session. Reload and try again.");
            }
            if (linkCase == GuestLinkCase.D && !request.ConfirmDiscardGuestHistory)
            { return AccountSecurity.Error(context, 409, "This account already has match history, so this guest session's games cannot be linked to it. Confirm to continue."); }
            // Every successful login rotates the session, including a repeat login on the same device.
            var session = await AccountSecurity.SignInAsync(context, sessions, account.PlayerId, request.RememberMe);
            SecurityEvents.LoginSucceeded(events, account.PlayerId, request.RememberMe ? "password+remember" : "password");
            var link = linkCase switch
            {
                GuestLinkCase.C => new GuestLinkResponse("offer", links.Offer(account, guest!.PlayerId, session.Id)),
                GuestLinkCase.D => new GuestLinkResponse("kept-separate", null),
                _ => null
            };
            return TypedResults.Ok(await AuthenticatedStateAsync(context, account) with { Link = link });
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }

    private static async Task<IResult> LinkGuestAsync(LinkGuestRequest request, HttpContext context,
        IPlayerAccountStore accounts, IGuestSessionStore sessions, PlayerLinkService links, CancellationToken cancellationToken)
    {
        // Case C: explicit confirmation, RecentAuth (policy) and the server-issued intent from the login that proved the guest.
        if (!request.Confirm) { return AccountSecurity.Error(context, 400, "Confirm keeping your guest progress."); }
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            var account = await CurrentAsync(context, accounts, cancellationToken);
            var session = PlayerAuthentication.Session(context);
            if (session is not null && links.CompletedFor(request.IntentId, session.Id) is { } linkedPlayer &&
                await accounts.GetByPlayerIdAsync(linkedPlayer, cancellationToken) is { DeletionPendingAt: null } linkedAccount)
            { return TypedResults.Ok(await AuthenticatedStateAsync(context, linkedAccount)); }
            if (account is null || session is null) { return AccountSecurity.Error(context, 401, "Authentication required."); }
            var events = SecurityEvents.Log(context);
            var result = await links.LinkAsync(request.IntentId, account, session, cancellationToken);
            if (result.Account is null)
            {
                SecurityEvents.GuestLinkRejected(events, account.Id, result.Status == 404 ? "intent" : "case");
                return AccountSecurity.Error(context, result.Status, result.Problem!);
            }
            if (result.Account.PlayerId != session.PlayerId)
            {
                var persistent = (await context.AuthenticateAsync()).Properties?.IsPersistent ?? false;
                await PlayerAuthentication.SignInAsync(context, sessions, result.Account.PlayerId, PlayerSessionKind.Account, persistent);
                SecurityEvents.GuestLinked(events, account.Id, result.Account.PlayerId, "C");
            }
            return TypedResults.Ok(await AuthenticatedStateAsync(context, result.Account));
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }

    private static async Task<IResult> ReauthenticateAsync(ReauthenticateRequest request, HttpContext context,
        IPlayerAccountStore accounts, IGuestSessionStore sessions, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        // Step-up for RecentAuth: a new session is issued, so auth_time is the time of this password check.
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            var account = await CurrentAsync(context, accounts, cancellationToken);
            if (account is null) { return AccountSecurity.Error(context, 401, "Authentication required."); }
            var events = SecurityEvents.Log(context);
            var failure = await VerifyWithLockoutAsync(account, request.Password ?? "", accounts, clock, events, cancellationToken);
            if (failure is not null) { return failure(context); }
            var persistent = (await context.AuthenticateAsync()).Properties?.IsPersistent ?? false;
            await AccountSecurity.SignInAsync(context, sessions, account.PlayerId, persistent);
            SecurityEvents.LoginSucceeded(events, account.PlayerId, "reauthenticate");
            return TypedResults.Ok(await AuthenticatedStateAsync(context, account));
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }

    // Returns null when the password is correct and the account is not locked; failures count towards the lockout.
    private static async Task<Func<HttpContext, IResult>?> VerifyWithLockoutAsync(PlayerAccount account, string password,
        IPlayerAccountStore accounts, TimeProvider clock, ILogger events, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var verified = AccountSecurity.VerifyPassword(account, password);
        if (AccountSecurity.LockedOut(account, now))
        {
            SecurityEvents.LoginFailed(events, account.PlayerId, "locked");
            return context => AccountSecurity.Error(context, 401, AccountSecurity.InvalidLogin);
        }
        if (!verified)
        {
            var next = AccountSecurity.RecordFailure(account, now);
            await accounts.TryReplaceAsync(next, account.Version, CancellationToken.None);
            SecurityEvents.LoginFailed(events, account.PlayerId, "password");
            if (next.LockedUntil is { } until) { SecurityEvents.LockedOut(events, account.PlayerId, until); }
            return context => AccountSecurity.Error(context, 401, AccountSecurity.InvalidLogin);
        }
        if (AccountSecurity.ClearFailures(account) is { } cleared)
        { await accounts.TryReplaceAsync(cleared, account.Version, cancellationToken); }
        return null;
    }

    private static async Task<IResult> AuthStateAsync(HttpContext context, IPlayerAccountStore accounts,
        PlayerAvatarService avatars, CancellationToken cancellationToken)
    {
        var session = PlayerAuthentication.Session(context);
        if (session?.Kind == PlayerSessionKind.Guest)
        {
            return TypedResults.Ok(new AuthStateResponse("guest",
                new AuthPlayerResponse(session.PlayerId, null, await avatars.GetAsync(session.PlayerId, cancellationToken),
                    (await PlayerProfileEndpoints.ProgressionAsync(
                        context.RequestServices.GetRequiredService<IOnlineStatisticsStore>(), session.PlayerId, cancellationToken)).Level)));
        }
        var account = session is null ? null : await CurrentAsync(context, accounts, cancellationToken);
        return TypedResults.Ok(account is null ? new AuthStateResponse("anonymous", null) : await AuthenticatedStateAsync(context, account));
    }

    private static async Task<AuthStateResponse> AuthenticatedStateAsync(HttpContext context, PlayerAccount account)
    {
        account = await context.RequestServices.GetRequiredService<PlayerLinkService>().CompletePendingMoveAsync(account);
        return new("authenticated", new AuthPlayerResponse(account.PlayerId, account.DisplayName,
            await context.RequestServices.GetRequiredService<PlayerAvatarService>().GetAsync(account.PlayerId, context.RequestAborted),
            (await PlayerProfileEndpoints.ProgressionAsync(context.RequestServices.GetRequiredService<IOnlineStatisticsStore>(),
                account.PlayerId, context.RequestAborted)).Level));
    }

    private static async Task<IResult> LogoutAsync(HttpContext context, IPlayerAccountStore accounts,
        IGuestSessionStore sessions, CancellationToken cancellationToken)
    {
        if (await CurrentAsync(context, accounts, cancellationToken) is null) { return TypedResults.Unauthorized(); }
        await AccountSecurity.SignOutAsync(context, sessions);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> LogoutAllAsync(LogoutAllRequest request, HttpContext context,
        IPlayerAccountStore accounts, IGuestSessionStore sessions, IAuthorizationService authorization,
        CancellationToken cancellationToken)
    {
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            // RecentAuth (signed in or re-authenticated within 10 minutes) or the current password.
            var account = await CurrentAsync(context, accounts, cancellationToken);
            var recent = (await authorization.AuthorizeAsync(context.User, PlayerAuthentication.RecentAuthPolicy)).Succeeded;
            if (account is null || (!recent && (request.Password is null || !AccountSecurity.VerifyPassword(account, request.Password))))
            { return AccountSecurity.Error(context, 401, "Authentication required."); }
            await sessions.RevokeAllAsync(account.PlayerId, SessionRevocationReason.Logout, cancellationToken);
            await AccountSecurity.SignOutAsync(context, sessions);
            SecurityEvents.SessionRevoked(SecurityEvents.Log(context), account.PlayerId, "all");
            return TypedResults.NoContent();
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }

    private static async Task<IResult> BeginRecoveryAsync(BeginRecoveryRequest request, HttpContext context,
        IPlayerAccountStore accounts, RecoveryGrantStore grants, TimeProvider clock, CancellationToken cancellationToken)
    {
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            if (AccountSecurity.ValidUsername(request.Username))
            {
                var account = await accounts.GetByUsernameAsync(AccountSecurity.Normalize(request.Username), cancellationToken);
                if (account is not null && account.DeletionPendingAt is null && account.RecoveryVerifiedAt is not null)
                {
                    var index = AccountSecurity.FindRecoveryCode(account, request.RecoveryCode, clock);
                    if (index >= 0)
                    {
                        context.Response.Headers.CacheControl = "no-store";
                        return TypedResults.Ok(new BeginRecoveryResponse(
                            grants.Issue(account.PlayerId, account.Version, account.RecoveryCodes[index].Hash)));
                    }
                }
            }
            AccountSecurity.VerifyMissingAccountPassword(request.RecoveryCode ?? "");
            context.Response.Headers.CacheControl = "no-store";
            return TypedResults.Ok(new BeginRecoveryResponse(RecoveryGrantStore.Dummy()));
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }

    private static async Task<IResult> RecoverAsync(RecoverAccountRequest request, HttpContext context,
        IPlayerAccountStore accounts, IGuestSessionStore sessions, RecoveryGrantStore grants, IBreachedPasswordCheck breached,
        CancellationToken cancellationToken)
    {
        if (!AccountSecurity.ValidPassword(request.NewPassword))
        { return AccountSecurity.Error(context, 400, AccountSecurity.PasswordRule); }
        if (await breached.IsBreachedAsync(request.NewPassword, cancellationToken))
        { return AccountSecurity.Error(context, 400, AccountSecurity.BreachedPassword); }
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            var grant = grants.Consume(request.RecoveryToken);
            var account = grant is null ? null : await accounts.GetByPlayerIdAsync(grant.Value.PlayerId, cancellationToken);
            if (account is not null && account.DeletionPendingAt is null && account.Version == grant!.Value.Version &&
                account.RecoveryCodes.Any(code => code.Hash == grant.Value.CodeHash))
            {
                var next = account with
                {
                    PasswordHash = AccountSecurity.HashPassword(account, request.NewPassword),
                    RecoveryCodes = [],
                    RecoveryVerifiedAt = null,
                    Version = account.Version + 1
                };
                if (await accounts.TryReplaceAsync(next, account.Version, cancellationToken)) { await sessions.RevokeAllAsync(account.PlayerId, SessionRevocationReason.RecoveryCompleted, cancellationToken); }
            }
            else { AccountSecurity.VerifyMissingAccountPassword(request.NewPassword); }
            context.Response.Headers.CacheControl = "no-store";
            return TypedResults.NoContent();
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }

    private static async Task<IResult> VerifyRecoveryAsync(VerifyRecoveryRequest request, HttpContext context,
        IPlayerAccountStore accounts, TimeProvider clock, CancellationToken cancellationToken)
    {
        var account = await CurrentAsync(context, accounts, cancellationToken);
        if (account is null) { return TypedResults.Unauthorized(); }
        var index = AccountSecurity.FindRecoveryCode(account, request.Code, clock);
        if (index < 0) { return AccountSecurity.Error(context, 400, "Invalid or expired recovery code."); }
        var next = account with
        {
            RecoveryCodes = account.RecoveryCodes.Where((_, position) => position != index).ToArray(),
            RecoveryVerifiedAt = clock.GetUtcNow(),
            Version = account.Version + 1
        };
        if (!await accounts.TryReplaceAsync(next, account.Version, cancellationToken))
        { return AccountSecurity.Error(context, 409, "Account changed. Please retry."); }
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(AccountSecurity.Response(next));
    }

    private static async Task<IResult> RotateRecoveryAsync(RotateRecoveryRequest request, HttpContext context,
        IPlayerAccountStore accounts, CancellationToken cancellationToken)
    {
        var account = await CurrentAsync(context, accounts, cancellationToken);
        if (account is null || request.Password is null || !AccountSecurity.VerifyPassword(account, request.Password))
        { return AccountSecurity.Error(context, 401, "Authentication required."); }
        var codes = AccountSecurity.NewRecoveryCodes();
        var next = account with { RecoveryCodes = codes.Hashed, RecoveryVerifiedAt = null, Version = account.Version + 1 };
        if (!await accounts.TryReplaceAsync(next, account.Version, cancellationToken))
        { return AccountSecurity.Error(context, 409, "Account changed. Please retry."); }
        context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(new RecoveryCodesResponse(codes.Plain, null));
    }

    private static async Task<IResult> ChangePasswordAsync(ChangePasswordRequest request, HttpContext context,
        IPlayerAccountStore accounts, IGuestSessionStore sessions, IBreachedPasswordCheck breached,
        CancellationToken cancellationToken)
    {
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            var account = await CurrentAsync(context, accounts, cancellationToken);
            if (account is null || request.CurrentPassword is null || !AccountSecurity.VerifyPassword(account, request.CurrentPassword))
            { return AccountSecurity.Error(context, 401, "Authentication required."); }
            if (!AccountSecurity.ValidPassword(request.NewPassword, account.Username, account.DisplayName))
            { return AccountSecurity.Error(context, 400, AccountSecurity.PasswordRule + " It cannot be your username or display name."); }
            if (await breached.IsBreachedAsync(request.NewPassword, cancellationToken))
            { return AccountSecurity.Error(context, 400, AccountSecurity.BreachedPassword); }
            var next = account with { PasswordHash = AccountSecurity.HashPassword(account, request.NewPassword), Version = account.Version + 1 };
            if (!await accounts.TryReplaceAsync(next, account.Version, cancellationToken))
            { return AccountSecurity.Error(context, 409, "Account changed. Please retry."); }
            await sessions.RevokeAllAsync(account.PlayerId, SessionRevocationReason.PasswordChanged, cancellationToken);
            await AccountSecurity.SignInAsync(context, sessions, account.PlayerId);
            return TypedResults.NoContent();
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }

    internal static async Task<PlayerAccount?> CurrentAsync(HttpContext context, IPlayerAccountStore accounts,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var playerId) ||
            PlayerAuthentication.Session(context) is null) { return null; }
        var account = await accounts.GetByPlayerIdAsync(playerId, cancellationToken);
        return account?.DeletionPendingAt is null ? account : null;
    }
}
