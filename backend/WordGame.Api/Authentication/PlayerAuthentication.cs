using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using WordGame.Application.Sessions;

namespace WordGame.Api.Authentication;

internal static class PlayerAuthentication
{
    internal const string SessionClaim = "wordgame.session";
    // The only claim trusted from the cookie: the opaque credential. The player is resolved from it on every request.
    internal const string CredentialClaim = "wordgame.credential";

    internal static GuestSession? Session(HttpContext context) =>
        Guid.TryParse(context.User.FindFirstValue(SessionClaim), out var id)
            ? context.RequestServices.GetRequiredService<IGuestSessionStore>().Get(id) : null;

    internal static async Task SignInAsync(HttpContext context, IGuestSessionStore sessions, Guid playerId, PlayerSessionKind kind)
    {
        var issued = await sessions.IssueAsync(playerId, kind, context.RequestAborted);
        var scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        await context.SignInAsync(scheme, Principal(issued.Session, issued.Credential), new AuthenticationProperties
        { IsPersistent = true, IssuedUtc = issued.Session.IssuedAt, ExpiresUtc = issued.Session.ExpiresAt });
        context.Response.Headers.CacheControl = "no-store";
    }

    internal static ClaimsPrincipal Principal(GuestSession session, string credential) =>
        new(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, session.PlayerId.ToString()),
            new Claim(SessionClaim, session.Id.ToString()),
            new Claim(CredentialClaim, credential)], CookieAuthenticationDefaults.AuthenticationScheme));

    internal static void AddPlayerAuthentication(this WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = "wordgame.player";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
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
        builder.Services.AddAuthorization();
    }
}
