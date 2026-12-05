using System.Collections.Concurrent;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Errors;

namespace WordGame.Api.Authentication;

// The IP limit is a backstop. This limit follows the attempted username after JSON binding: auth-login-account
// (10 login attempts per 15 minutes per username, security.md §4) and 5 recovery attempts per minute.
internal sealed class AccountAttemptLimiter(TimeProvider clock)
{
    private sealed class Window
    {
        internal DateTimeOffset Started;
        internal int Count;
    }

    private static readonly TimeSpan LoginWindow = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RecoveryWindow = TimeSpan.FromMinutes(1);
    private readonly ConcurrentDictionary<string, Window> windows = new(StringComparer.Ordinal);

    internal bool TryAcquire(string? username, bool recovery)
    {
        var key = (recovery ? "recovery:" : "login:") +
            (username is { Length: > 0 and <= 128 } ? username.ToUpperInvariant() : "invalid");
        var now = clock.GetUtcNow();
        var window = windows.GetOrAdd(key, _ => new Window { Started = now });
        lock (window)
        {
            if (now - window.Started >= (recovery ? RecoveryWindow : LoginWindow))
            {
                window.Started = now;
                window.Count = 0;
            }
            if (window.Count >= (recovery ? 5 : 10)) { return false; }
            window.Count++;
        }
        if (windows.Count > 10_000)
        {
            foreach (var pair in windows)
            {
                if (now - pair.Value.Started >= LoginWindow) { windows.TryRemove(pair.Key, out _); }
            }
        }
        return true;
    }
}

internal sealed class AccountAttemptLimitFilter(AccountAttemptLimiter limiter,
    ILogger<AccountAttemptLimitFilter> logger) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var login = context.Arguments.OfType<LoginAccountRequest>().FirstOrDefault();
        var recovery = context.Arguments.OfType<BeginRecoveryRequest>().FirstOrDefault();
        if (limiter.TryAcquire(login?.Username ?? recovery?.Username, recovery is not null))
        { return next(context); }
        logger.LogWarning("Account attempt limit exceeded for {Operation}", recovery is null ? "login" : "recovery");
        context.HttpContext.Response.Headers.RetryAfter = recovery is null ? "900" : "60";
        return ValueTask.FromResult<object?>(Results.Json(
            ApiProblems.Create(context.HttpContext, 429, "Too many attempts. Please try again later."),
            statusCode: 429, contentType: "application/problem+json"));
    }
}
