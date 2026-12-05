using System.Globalization;
using System.Threading.RateLimiting;
using WordGame.Api.Errors;

namespace WordGame.Api.Authentication;

internal static class LobbyRateLimiting
{
    internal const string Create = "lobby-create";
    internal const string Join = "lobby-join";
    internal const string Guest = "guest-session";
    internal const string Matchmaking = "matchmaking-join";
    internal const string MatchmakingRead = "matchmaking-read";
    internal const string Gameplay = "gameplay-actions";
    internal const string Account = "account-auth";
    internal const string Recovery = "account-recovery";

    // security.md §4 policies. IP partitions use the trusted client IP (forwarded headers from known proxies only).
    internal const string AuthLoginIp = "auth-login-ip";
    internal const string AuthLoginAccount = "auth-login-account";
    internal const string AuthRegister = "auth-register";
    internal const string AuthToken = "auth-token";
    internal const string AuthLink = "auth-link";
    internal const string ProfileWrite = "profile-write";
    internal const string Export = "export";
    internal const string General = "general";
    internal const string FriendRequest = "friend-request";
    internal const string FriendInvite = "friend-invite";

    internal static void AddLobbyRateLimiting(this WebApplicationBuilder builder)
    {
        builder.Services.AddRateLimiter(options =>
        {
            // Behind Render without verified forwarded headers every client shares the proxy address, so strict IP limits
            // would let one client lock everyone out. Until then, IP policies use the account backstop limit.
            var trustedClientIp = WebSecurity.ForwardedHeadersConfigured(builder.Configuration) ||
                string.IsNullOrEmpty(builder.Configuration["RENDER"]);

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                SecurityEvents.RateLimited(SecurityEvents.Log(context.HttpContext),
                    AuditingAuthorizationResultHandler.EndpointName(context.HttpContext));
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }
                await ApiProblems.WriteAsync(context.HttpContext,
                    ApiProblems.Create(context.HttpContext, 429, "Too many attempts. Please try again later."), cancellationToken);
            };
            AddPolicy(Create, "CreatePermitsPerMinute", 20);
            AddPolicy(Join, "JoinPermitsPerMinute", 30);
            AddPolicy(Guest, "GuestPermitsPerMinute", 60);
            AddPolicy(Matchmaking, "MatchmakingPermitsPerMinute", 30);
            AddPolicy(MatchmakingRead, "MatchmakingReadPermitsPerMinute", 300);
            AddPolicy(Gameplay, "GameplayPermitsPerMinute", 240);
            AddPolicy(Account, "AccountPermitsPerMinute", 300);
            AddPolicy(Recovery, "RecoveryPermitsPerMinute", 120);
            AddWindow(AuthLoginIp, 20, TimeSpan.FromMinutes(5), byUser: false);
            AddWindow(AuthLoginAccount, 10, TimeSpan.FromMinutes(15), byUser: true);
            AddWindow(AuthRegister, 5, TimeSpan.FromHours(1), byUser: false);
            AddWindow(AuthToken, 10, TimeSpan.FromMinutes(15), byUser: false);
            AddWindow(AuthLink, 10, TimeSpan.FromHours(1), byUser: true);
            AddWindow(ProfileWrite, 20, TimeSpan.FromHours(1), byUser: true);
            AddWindow(Export, 2, TimeSpan.FromDays(1), byUser: true);
            AddWindow(General, 600, TimeSpan.FromMinutes(1), byUser: true);
            AddWindow(FriendRequest, 20, TimeSpan.FromHours(1), byUser: true);
            AddWindow(FriendInvite, 60, TimeSpan.FromHours(1), byUser: true);

            void AddWindow(string policy, int defaultPermits, TimeSpan defaultWindow, bool byUser)
            {
                if (!byUser && !trustedClientIp)
                {
                    defaultPermits = builder.Configuration.GetValue("LobbyRateLimits:AccountPermitsPerMinute", 300);
                    defaultWindow = TimeSpan.FromMinutes(1);
                }
                var permits = builder.Configuration.GetValue($"RateLimits:{policy}:PermitLimit", defaultPermits);
                var window = builder.Configuration.GetValue($"RateLimits:{policy}:Window", defaultWindow);
                if (permits <= 0 || window <= TimeSpan.Zero)
                {
                    throw new InvalidOperationException($"RateLimits:{policy} must have a positive limit and window.");
                }
                options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(
                    byUser ? UserOrClient(context) : Client(context),
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0, AutoReplenishment = true }));
            }

            void AddPolicy(string policy, string setting, int defaultPermits)
            {
                var permits = builder.Configuration.GetValue($"LobbyRateLimits:{setting}", defaultPermits);
                if (permits <= 0)
                {
                    throw new InvalidOperationException($"LobbyRateLimits:{setting} must be positive.");
                }
                options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(
                    // Never partition by a caller-supplied header, cookie, lobby code, or invitation.
                    Client(context),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permits,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));
            }
        });
    }

    private static string Client(HttpContext context) => "ip:" + (context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown");

    // The authenticated player (from the validated session) or, for anonymous callers, the client IP.
    private static string UserOrClient(HttpContext context) =>
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value is { } player ? "player:" + player : Client(context);
}
