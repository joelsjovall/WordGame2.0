using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using WordGame.Application.Accounts;

namespace WordGame.Api.Authentication;

// Account policy: the session belongs to an account that still exists and is not pending deletion.
internal sealed class ActiveAccountRequirement : IAuthorizationRequirement;

internal sealed class ActiveAccountHandler(IPlayerAccountStore accounts) : AuthorizationHandler<ActiveAccountRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ActiveAccountRequirement requirement)
    {
        if (Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var playerId)
            && await accounts.GetByPlayerIdAsync(playerId) is { DeletionPendingAt: null })
        {
            context.Succeed(requirement);
        }
    }
}

// RecentAuth policy: the session was issued by a sign-in or re-authentication within the last 10 minutes.
internal sealed class RecentAuthRequirement : IAuthorizationRequirement;

internal sealed class RecentAuthHandler(TimeProvider clock) : AuthorizationHandler<RecentAuthRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, RecentAuthRequirement requirement)
    {
        if (long.TryParse(context.User.FindFirstValue(PlayerAuthentication.AuthTimeClaim), NumberStyles.None, CultureInfo.InvariantCulture,
                out var seconds)
            && clock.GetUtcNow() - DateTimeOffset.FromUnixTimeSeconds(seconds) <= PlayerAuthentication.RecentAuthWindow)
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
}

// Coarse device label for the session list: browser family and OS only (privacy.md).
internal static class DeviceLabels
{
    internal static string? From(string userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent)) { return null; }
        var browser = userAgent.Contains("Edg/", StringComparison.Ordinal) ? "Edge"
            : userAgent.Contains("Firefox/", StringComparison.Ordinal) ? "Firefox"
            : userAgent.Contains("Chrome/", StringComparison.Ordinal) ? "Chrome"
            : userAgent.Contains("Safari/", StringComparison.Ordinal) ? "Safari" : "Other browser";
        var os = userAgent.Contains("Windows", StringComparison.Ordinal) ? "Windows"
            : userAgent.Contains("iPhone", StringComparison.Ordinal) || userAgent.Contains("iPad", StringComparison.Ordinal) ? "iOS"
            : userAgent.Contains("Android", StringComparison.Ordinal) ? "Android"
            : userAgent.Contains("Mac OS X", StringComparison.Ordinal) ? "macOS"
            : userAgent.Contains("Linux", StringComparison.Ordinal) ? "Linux" : "Other OS";
        return $"{browser} on {os}";
    }
}
