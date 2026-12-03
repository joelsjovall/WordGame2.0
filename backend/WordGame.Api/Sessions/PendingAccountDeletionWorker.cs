using WordGame.Application.Accounts;

namespace WordGame.Api.Sessions;

internal sealed class PendingAccountDeletionWorker(IPlayerAccountStore accounts,
    AccountDeletionService deletion, ILogger<PendingAccountDeletionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await SweepAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken)) { await SweepAsync(stoppingToken); }
    }

    private async Task SweepAsync(CancellationToken cancellationToken)
    {
        try
        {
            foreach (var pending in await accounts.GetPendingDeletionAsync(cancellationToken))
            {
                try { await deletion.CompleteAsync(pending, cancellationToken); }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (Exception) { logger.LogError("Pending account deletion will be retried."); }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception) { logger.LogError("Pending account deletion scan will be retried."); }
    }
}
