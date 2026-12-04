using WordGame.Api.Errors;
using WordGame.Application.Sessions;

namespace WordGame.Api.Sessions;

// Revalidates cached sessions against storage (revocations and expiry from other instances reach open streams within
// one interval) and purges ended sessions per privacy.md retention.
public sealed class AuthSessionMaintenanceWorker(IGuestSessionStore sessions, TimeProvider clock, IConfiguration configuration,
    ILogger<AuthSessionMaintenanceWorker> logger, IHostEnvironment environment) : BackgroundService
{
    private static readonly TimeSpan PurgeInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = configuration.GetValue("Sessions:RevalidationInterval", TimeSpan.FromMinutes(5));
        if (interval <= TimeSpan.Zero || interval > TimeSpan.FromMinutes(5))
        {
            throw new InvalidOperationException("Sessions:RevalidationInterval must be positive and at most 5 minutes.");
        }
        using var timer = new PeriodicTimer(interval, clock);
        var nextPurge = DateTimeOffset.MinValue;
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await sessions.RevalidateAsync(stoppingToken);
                    if (clock.GetUtcNow() >= nextPurge)
                    {
                        await sessions.PurgeAsync(stoppingToken);
                        nextPurge = clock.GetUtcNow() + PurgeInterval;
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    SafeErrorLogging.Log(logger, environment, exception, "Auth session maintenance");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal host shutdown.
        }
    }
}
