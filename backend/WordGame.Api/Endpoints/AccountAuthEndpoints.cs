using System.Security.Claims;
using WordGame.Api.Authentication;
using WordGame.Api.Contracts.V1;
using WordGame.Application.Accounts;
using WordGame.Application.Sessions;

namespace WordGame.Api.Endpoints;

internal static class AccountAuthEndpoints
{
    internal static void MapAccountAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/accounts").WithTags("Accounts");
        group.MapPost("/register", RegisterAsync).RequireAuthorization().AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.Account).WithName("RegisterPlayerAccount")
            .Produces<RegisteredAccountResponse>().Produces(400).Produces(401).Produces(409).Produces(429);
        group.MapPost("/login", LoginAsync).AllowAnonymous().AddEndpointFilter<SameOriginWriteFilter>()
            .AddEndpointFilter<AccountAttemptLimitFilter>()
            .RequireRateLimiting(LobbyRateLimiting.Account).WithName("LoginPlayerAccount")
            .Produces<AccountResponse>().Produces(400).Produces(401).Produces(409).Produces(429);
        group.MapPost("/logout", LogoutAsync).RequireAuthorization().AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.Account).WithName("LogoutPlayerAccount").Produces(204).Produces(401);
        group.MapPost("/logout-all", LogoutAllAsync).RequireAuthorization(PlayerAuthentication.AccountPolicy).AddEndpointFilter<SameOriginWriteFilter>()
            .RequireRateLimiting(LobbyRateLimiting.AuthLoginAccount).WithName("LogoutAllPlayerAccountSessions").Produces(204).Produces(401);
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
        IPlayerAccountStore accounts, GuestAvatarStore guests, IGuestSessionStore sessions, TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            var current = PlayerAuthentication.Session(context);
            if (current is null) { return TypedResults.Unauthorized(); }
            if (!request.ConfirmLinkGuestHistory)
            { return AccountSecurity.Error(context, 400, "Confirm linking this guest identity and its Online history."); }
            if (!AccountSecurity.ValidUsername(request.Username) || !AccountSecurity.ValidPassword(request.Password))
            { return AccountSecurity.Error(context, 400, "Use a 3–24 character username and a 12–128 character password."); }
            if (await accounts.GetByPlayerIdAsync(current.PlayerId, cancellationToken) is not null)
            { return AccountSecurity.Error(context, 409, "This player already has an account."); }
            var codes = AccountSecurity.NewRecoveryCodes();
            var now = clock.GetUtcNow();
            var account = new PlayerAccount(Guid.NewGuid(), current.PlayerId, request.Username,
                AccountSecurity.Normalize(request.Username), "", now, codes.Hashed, null, 0,
                Avatar: guests.Get(current.PlayerId));
            account = account with { PasswordHash = AccountSecurity.HashPassword(account, request.Password) };
            if (!await accounts.TryCreateAsync(account, cancellationToken))
            { return AccountSecurity.Error(context, 409, "Unable to create account with these details."); }
            // The guest credential (and any copy of it) is revoked and the session rotates to an account session.
            await sessions.RevokeAllAsync(account.PlayerId, SessionRevocationReason.Rotated, CancellationToken.None);
            await PlayerAuthentication.SignInAsync(context, sessions, account.PlayerId, PlayerSessionKind.Account, persistent: false);
            return TypedResults.Ok(new RegisteredAccountResponse(account.PlayerId, account.Username, account.CreatedAt,
                false, codes.Plain, null));
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }

    private static async Task<IResult> LoginAsync(LoginAccountRequest request, HttpContext context,
        IPlayerAccountStore accounts, IGuestSessionStore sessions,
        CancellationToken cancellationToken)
    {
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            if (!AccountSecurity.ValidUsername(request.Username) || request.Password is null)
            { return AccountSecurity.Error(context, 401, "Invalid username or password."); }
            var account = await accounts.GetByUsernameAsync(AccountSecurity.Normalize(request.Username), cancellationToken);
            if (account is null || account.DeletionPendingAt is not null)
            {
                AccountSecurity.VerifyMissingAccountPassword(request.Password);
                return AccountSecurity.Error(context, 401, "Invalid username or password.");
            }
            if (!AccountSecurity.VerifyPassword(account, request.Password))
            { return AccountSecurity.Error(context, 401, "Invalid username or password."); }
            var guest = PlayerAuthentication.Session(context);
            if (guest is not null && guest.PlayerId != account.PlayerId && !request.ConfirmDiscardGuestHistory)
            { return AccountSecurity.Error(context, 409, "Switching accounts ends this guest session and does not link its games. Confirm to continue."); }
            if (guest?.PlayerId == account.PlayerId) { return TypedResults.Ok(AccountSecurity.Response(account)); }
            await AccountSecurity.SignInAsync(context, sessions, account.PlayerId);
            return TypedResults.Ok(AccountSecurity.Response(account));
        }
        finally { AccountSecurity.AuthMutationGate.Release(); }
    }

    private static async Task<IResult> LogoutAsync(HttpContext context, IPlayerAccountStore accounts,
        IGuestSessionStore sessions, CancellationToken cancellationToken)
    {
        if (await CurrentAsync(context, accounts, cancellationToken) is null) { return TypedResults.Unauthorized(); }
        await AccountSecurity.SignOutAsync(context, sessions);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> LogoutAllAsync(LogoutAllRequest request, HttpContext context,
        IPlayerAccountStore accounts, IGuestSessionStore sessions, CancellationToken cancellationToken)
    {
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            var account = await CurrentAsync(context, accounts, cancellationToken);
            if (account is null || request.Password is null || !AccountSecurity.VerifyPassword(account, request.Password))
            { return AccountSecurity.Error(context, 401, "Authentication required."); }
            await sessions.RevokeAllAsync(account.PlayerId, SessionRevocationReason.Logout, cancellationToken);
            await AccountSecurity.SignOutAsync(context, sessions);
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
        IPlayerAccountStore accounts, IGuestSessionStore sessions, RecoveryGrantStore grants,
        CancellationToken cancellationToken)
    {
        if (!AccountSecurity.ValidPassword(request.NewPassword))
        { return AccountSecurity.Error(context, 400, "Use a 12–128 character password."); }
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
        IPlayerAccountStore accounts, IGuestSessionStore sessions, CancellationToken cancellationToken)
    {
        await AccountSecurity.AuthMutationGate.WaitAsync(cancellationToken);
        try
        {
            var account = await CurrentAsync(context, accounts, cancellationToken);
            if (account is null || request.CurrentPassword is null || !AccountSecurity.VerifyPassword(account, request.CurrentPassword))
            { return AccountSecurity.Error(context, 401, "Authentication required."); }
            if (!AccountSecurity.ValidPassword(request.NewPassword))
            { return AccountSecurity.Error(context, 400, "Use a 12–128 character password."); }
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
