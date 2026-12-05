using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using WordGame.Application.Sessions;

namespace WordGame.Api.Authentication;

internal static class PlayerAuthentication
{
    internal const string SessionClaim = "wordgame.session";
    // The only claim trusted from the cookie: the opaque credential. Everything else is resolved from the server-side session.
    internal const string CredentialClaim = "wordgame.credential";
    internal const string KindClaim = "wordgame.session_kind";
    internal const string AuthTimeClaim = "auth_time";

    internal const string PlayerPolicy = "Player";
    internal const string AccountPolicy = "Account";
    internal const string RecentAuthPolicy = "RecentAuth";
    internal static readonly TimeSpan RecentAuthWindow = TimeSpan.FromMinutes(10);

    internal static GuestSession? Session(HttpContext context) =>
        Guid.TryParse(context.User.FindFirstValue(SessionClaim), out var id)
            ? context.RequestServices.GetRequiredService<IGuestSessionStore>().Get(id) : null;

    // Always issues a new credential (rotation); callers revoke the previous session first.
    internal static async Task<GuestSession> SignInAsync(HttpContext context, IGuestSessionStore sessions, Guid playerId,
        PlayerSessionKind kind, bool persistent = true)
    {
        var issued = await sessions.IssueAsync(playerId, kind,
            new SessionIssueOptions(persistent, DeviceLabels.From(context.Request.Headers.UserAgent.ToString())), context.RequestAborted);
        await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, Principal(issued.Session, issued.Credential),
            new AuthenticationProperties
            {
                IsPersistent = issued.Persistent,
                IssuedUtc = issued.Session.IssuedAt,
                ExpiresUtc = issued.Session.ExpiresAt
            });
        context.Response.Headers.CacheControl = "no-store";
        return issued.Session;
    }

    internal static ClaimsPrincipal Principal(GuestSession session, string credential) =>
        new(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, session.PlayerId.ToString()),
            new Claim(SessionClaim, session.Id.ToString()),
            new Claim(KindClaim, session.Kind == PlayerSessionKind.Account ? "account" : "guest"),
            new Claim(AuthTimeClaim, session.AuthenticatedAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
            new Claim(CredentialClaim, credential)], CookieAuthenticationDefaults.AuthenticationScheme));

    internal static void AddPlayerAuthentication(this WebApplicationBuilder builder)
    {
        var development = builder.Environment.IsDevelopment();
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            // __Host- requires Secure, Path=/ and no Domain; local HTTP development uses an unprefixed name.
            options.Cookie.Name = development ? "wg.auth" : "__Host-wg.auth";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = development ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            // The server-side session decides the lifetime; each sign-in sets the cookie expiry to match it.
            options.SlidingExpiration = false;
            options.Events.OnValidatePrincipal = async context =>
            {
                var credential = context.Principal?.FindFirstValue(CredentialClaim);
                var sessions = context.HttpContext.RequestServices.GetRequiredService<IGuestSessionStore>();
                var authentication = credential is null ? null
                    : await sessions.AuthenticateAsync(credential, context.HttpContext.RequestAborted);
                if (authentication is null)
                {
                    context.RejectPrincipal();
                    return;
                }
                // Identity claims come from the server-side session, never from the cookie's other claims.
                context.ReplacePrincipal(Principal(authentication.Session, credential!));
                if (authentication.Extended)
                {
                    context.Properties.IssuedUtc = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
                    context.Properties.ExpiresUtc = authentication.Session.ExpiresAt;
                    context.ShouldRenew = true;
                }
            };
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });
        builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationMiddlewareResultHandler, AuditingAuthorizationResultHandler>();
        builder.Services.AddAuthorizationBuilder()
            // Gameplay: an authenticated guest or account session resolved to exactly one player.
            .AddPolicy(PlayerPolicy, policy => policy.RequireAuthenticatedUser().RequireClaim(SessionClaim).RequireClaim(ClaimTypes.NameIdentifier))
            .AddPolicy(AccountPolicy, policy => policy.RequireAuthenticatedUser().RequireClaim(KindClaim, "account")
                .AddRequirements(new ActiveAccountRequirement()))
            .AddPolicy(RecentAuthPolicy, policy => policy.RequireAuthenticatedUser().RequireClaim(KindClaim, "account")
                .AddRequirements(new ActiveAccountRequirement(), new RecentAuthRequirement()))
            .SetDefaultPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().RequireClaim(SessionClaim).RequireClaim(ClaimTypes.NameIdentifier).Build());
        builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ActiveAccountHandler>();
        builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, RecentAuthHandler>();
    }
}
